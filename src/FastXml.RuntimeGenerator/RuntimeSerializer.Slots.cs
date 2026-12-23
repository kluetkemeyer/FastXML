using System.Linq.Expressions;
using System.Reflection;
using System.Xml;
using FastXml.Mapping;

namespace FastXml.Generation;

internal sealed partial class RuntimeSerializer<T>
{
    /// <summary>One operation group per wire position, independent of the slot's CLR value type.</summary>
    private abstract class Slot
    {
        /// <summary>Records the validated wire contract.</summary>
        protected Slot(MemberMapping member) => Member = member;

        internal MemberMapping Member { get; }

        /// <summary>Writes the complete member, including any wrapper and namespace declarations.</summary>
        internal abstract void Write(ref FastXmlWriter writer, T model, int depth, HashSet<object>? path);

        /// <summary>Converts text or an attribute into the target slot.</summary>
        internal abstract void Assign(ref T model, string text);

        /// <summary>Consumes a singleton, wrapper or individual flat item.</summary>
        internal abstract void Read(XmlReader reader, ref T model, string inherited, object?[]? pending);

        /// <summary>Transfers a completed sequence to its destination member.</summary>
        internal abstract void Finish(ref T model, object items);
    }

    /// <summary>Compiles typed field and property access, preserving struct mutations through by-reference setters.</summary>
    private sealed class Access<TValue>
    {
        /// <summary>Assigns directly to the live model, including value-type roots.</summary>
        internal delegate void Setter(ref T model, TValue value);

        /// <summary>Builds both accessors once, allowing read-only presence flags to omit the setter.</summary>
        internal Access(MemberInfo info, bool writable = true)
        {
            var model = Expression.Parameter(typeof(T));
            var member = Expression.MakeMemberAccess(model, info);
            Get = Expression.Lambda<Func<T, TValue>>(Expression.Convert(member, typeof(TValue)), model).Compile();
            if (writable)
            {
                var target = Expression.Parameter(typeof(T).MakeByRefType());
                var value = Expression.Parameter(typeof(TValue));
                var assignment = Expression.Assign(Expression.MakeMemberAccess(target, info), Expression.Convert(value, member.Type));
                Set = Expression.Lambda<Setter>(assignment, target, value).Compile();
            }
        }

        internal Func<T, TValue> Get { get; }
        internal Setter? Set { get; }
    }

    /// <summary>Specializes both stream directions for one element or sequence item type.</summary>
    private sealed partial class TypedSlot<TValue> : Slot
    {
        private readonly RuntimeSerializer<T> _owner;
        private readonly int _index;
        private readonly Access<bool>? _flag;
        private readonly Access<TValue>? _value;
        private readonly Access<IList<TValue>?>? _sequence;
        private readonly string? _attribute;
        private readonly string? _declaration;

        /// <summary>Compiles a member's accessors, enum tokens and attribute prefix.</summary>
        public TypedSlot(RuntimeSerializer<T> owner, RuntimeBinding binding, int index) : base(binding.Mapping)
        {
            _owner = owner;
            _index = index;
            if (binding.Flag != null)
            {
                _flag = new Access<bool>(binding.Flag, Member.Specified == SpecifiedAccess.ReadWrite);
            }

            if (Member.Collection == null)
            {
                _value = new Access<TValue>(binding.Member);
            }
            else
            {
                _sequence = new Access<IList<TValue>?>(binding.Member);
            }

            if (Member.Scalar == ScalarKind.Enum)
            {
                _tokens = new EnumTokens(Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue));
            }

            if (Member.Attribute)
            {
                _attribute = Member.XmlName;
                if (!string.IsNullOrEmpty(Member.XmlNamespace))
                {
                    bool reserved = Member.XmlNamespace == "http://www.w3.org/XML/1998/namespace";
                    string prefix = reserved ? "xml" : "a" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    _declaration = reserved ? null : "xmlns:" + prefix;
                    _attribute = prefix + ":" + _attribute;
                }
            }
        }

        /// <inheritdoc />
        internal override void Write(ref FastXmlWriter writer, T model, int depth, HashSet<object>? path)
        {
            // A suppressed value may have an expensive or even throwing getter.
            if (_flag != null && !_flag.Get(model))
            {
                return;
            }

            if (Member.Collection is not { } sequence)
            {
                WriteValue(ref writer, _value!.Get(model), Member.XmlName, Member.XmlNamespace, Member.Nullable, depth, path);
                return;
            }

            var items = _sequence!.Get(model);
            if (items == null)
            {
                if (!sequence.Flat && Member.Nullable)
                {
                    WriteNil(ref writer, Member.XmlName, depth, Member.XmlNamespace);
                }

                return;
            }

            int count = items.Count;
            CheckCount(count);
            if (!sequence.Flat)
            {
                Start(ref writer, Member.XmlName, Member.XmlNamespace, depth);
            }

            for (int i = 0; i < count; i++)
            {
                WriteValue(ref writer, items[i], sequence.ItemName, sequence.ItemNamespace, sequence.ItemNullable,
                    sequence.Flat ? depth : depth + 1, path);
            }

            if (!sequence.Flat)
            {
                writer.WriteEndElement(Member.XmlName, depth);
            }
        }

        /// <inheritdoc />
        internal override void Assign(ref T model, string text)
        {
            _value!.Set!(ref model, Parse(text));
            if (Member.Attribute)
            {
                _flag?.Set?.Invoke(ref model, true);
            }
        }

        /// <inheritdoc />
        internal override void Read(XmlReader reader, ref T model, string inherited, object?[]? pending)
        {
            // Element presence precedes the setter, including for nil or empty wrappers.
            _flag?.Set?.Invoke(ref model, true);
            if (Member.Collection is not { } sequence)
            {
                _value!.Set!(ref model, ReadValue(reader, inherited, Member.Nullable));
                return;
            }

            if (sequence.Flat)
            {
                var list = (List<TValue>)(pending![_index] ??= new List<TValue>());
                CheckCount(list.Count + 1);
                list.Add(ReadValue(reader, inherited, sequence.ItemNullable));
                return;
            }

            if (_owner.ReadNil(reader, Member.Nullable))
            {
                _sequence!.Set!(ref model, null);
                return;
            }

            string ns = reader.NamespaceURI;
            var items = new List<TValue>();
            if (_owner.StartContainer(reader))
            {
                while (reader.MoveToContent() == XmlNodeType.Element)
                {
                    CheckDepth(reader.Depth);
                    CheckCount(items.Count + 1);
                    if (Member.Choices.Count == 0 && !reader.IsStartElement(sequence.ItemName, sequence.ItemNamespace ?? ns))
                    {
                        throw new FastXmlSerializationException("Unexpected collection item.");
                    }

                    items.Add(ReadValue(reader, ns, sequence.ItemNullable));
                }

                reader.ReadEndElement();
            }

            Finish(ref model, items);
        }

        /// <inheritdoc />
        internal override void Finish(ref T model, object items)
        {
            var list = (List<TValue>)items;
            _sequence!.Set!(ref model, Member.Collection!.Array ? list.ToArray() : list);
        }

        /// <summary>Checks the local element choice before consuming a nil marker or nested payload.</summary>
        private TValue ReadValue(XmlReader reader, string inherited, bool nullable)
        {
            int target = Member.NestedIndex;
            if (Member.Choices.Count != 0)
            {
                foreach (var choice in Member.Choices)
                {
                    if (reader.IsStartElement(choice.Name, choice.XmlNamespace ?? inherited))
                    {
                        target = choice.Index;
                        nullable = choice.Nullable;
                        break;
                    }
                }

                if (target < 0)
                {
                    throw new FastXmlSerializationException("Unexpected element choice.");
                }
            }

            if (nullable && _owner.ReadNil(reader, true))
            {
                return default!;
            }

            return target < 0 ? ReadScalarValue(reader) : (TValue)_owner._nodes[target].Read(reader, Member.Choices.Count == 0);
        }

        /// <summary>Writes one scalar or nested object, allowing only exact local alternatives.</summary>
        private void WriteValue(ref FastXmlWriter writer, TValue value, string name, string? ns, bool nullable,
            int depth, HashSet<object>? path)
        {
            if (value is null)
            {
                if (nullable)
                {
                    WriteNil(ref writer, name, depth, ns);
                }
                else if (Member.Collection != null)
                {
                    throw new FastXmlSerializationException("Null collection item.");
                }

                return;
            }

            if (Member.Attribute || Member.Text)
            {
                if (_declaration != null)
                {
                    writer.WriteAttribute(_declaration, ns!);
                }

                WriteScalar(ref writer, value);
                return;
            }

            int target = Member.NestedIndex;
            if (Member.Choices.Count != 0)
            {
                foreach (var choice in Member.Choices)
                {
                    if (_owner._nodes[choice.Index].ModelType == value.GetType())
                    {
                        target = choice.Index;
                        name = choice.Name;
                        ns = choice.XmlNamespace;
                        break;
                    }
                }

                if (target < 0)
                {
                    throw new FastXmlSerializationException("Unexpected element type.");
                }
            }

            Start(ref writer, name, ns, depth);
            bool inline = true;
            if (target >= 0)
            {
                inline = _owner._nodes[target].Write(ref writer, value, depth, path);
            }
            else
            {
                WriteScalar(ref writer, value);
            }

            writer.WriteEndElement(name, inline ? FastXmlWriter.Inline : depth);
        }
    }
}
