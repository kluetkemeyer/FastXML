using System.Linq.Expressions;
using System.Reflection;
using System.Xml;
using FastXml.Mapping;

namespace FastXml.Generation;

/// <summary>Executes compiled member operations using the same streaming and validation hooks as static code.</summary>
internal sealed partial class RuntimeSerializer<T> : FastXmlObjectSerializer<T>, IRuntimeNode
{
    private readonly IRuntimeNode[] _nodes;
    private readonly Slot[] _slots;
    private readonly Slot[] _writeOrder;
    private readonly Func<T> _create;
    private readonly bool _ordered;
    private readonly bool _track;
    private readonly Dictionary<(string Name, string? Namespace, bool Attribute), int>? _lookup;

    /// <summary>Binds all typed operations once. The graph array is filled before the root is published.</summary>
    public RuntimeSerializer(TypeMapping mapping, RuntimeBinding[] bindings, IRuntimeNode[] nodes, bool track)
        : base(mapping.Root, mapping.Nullable, bindings.Length)
    {
        Mapping = mapping;
        _nodes = nodes;
        _track = track;
        _ordered = mapping.Members.Any(m => m.Order.HasValue);
        TextSlot = Array.FindIndex(bindings, b => b.Mapping.Text);
        _create = mapping.Abstract ? static () => throw new FastXmlSerializationException("A concrete XML type is required.") :
            Expression.Lambda<Func<T>>(Expression.New(typeof(T))).Compile();

        // Small, single-name mappings can compare slots directly without hashing expanded names.
        if (bindings.Length > 4 || mapping.Members.Any(m => m.NamedChoices || m.Text))
        {
            _lookup = [];
        }

        _slots = new Slot[bindings.Length];
        for (int i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];
            var member = binding.Mapping;
            _slots[i] = CreateSlot(binding, i);
            if (_lookup is null)
            {
                continue;
            }

            if (member.NamedChoices)
            {
                foreach (var choice in member.Choices)
                {
                    _lookup.Add((choice.Name, choice.XmlNamespace, false), i);
                }
            }
            else if (!member.Text)
            {
                _lookup.Add((member.XmlName, member.XmlNamespace ?? (member.Attribute ? "" : null), member.Attribute), i);
            }
        }

        _writeOrder = [.. _slots.OrderByDescending(s => s.Member.Attribute)];
    }

    /// <inheritdoc />
    public Type ModelType => typeof(T);

    /// <inheritdoc />
    public TypeMapping Mapping { get; }

    /// <inheritdoc />
    protected override string RootNamespace => Mapping.RootNamespace;

    /// <inheritdoc />
    protected override int TextSlot { get; }

    /// <inheritdoc />
    public object Read(XmlReader reader, bool allowType) => ReadObject(reader, false, allowType)!;

    /// <inheritdoc />
    public object ReadPayload(XmlReader reader) => ReadExact(reader)!;

    /// <inheritdoc />
    public bool Write(ref FastXmlWriter writer, object model, int depth, HashSet<object>? path) =>
        WriteContents(ref writer, (T)model, depth, path);

    /// <inheritdoc />
    protected override T Create() => _create();

    /// <inheritdoc />
    protected override bool IsRepeated(int slot) => _slots[slot].Member.Collection?.Flat == true;

    /// <inheritdoc />
    protected override bool Accepts(Type type) => type == typeof(T) || Included(type) != null;

    /// <inheritdoc />
    protected override T ReadTyped(XmlReader reader, string name, string xmlNamespace)
    {
        foreach (int index in Mapping.Included)
        {
            var node = _nodes[index];
            if (node.Mapping.XmlType == name && (node.Mapping.TypeNamespace ?? reader.NamespaceURI) == xmlNamespace)
            {
                return (T)node.ReadPayload(reader);
            }
        }

        return base.ReadTyped(reader, name, xmlNamespace);
    }

    /// <inheritdoc />
    protected override void WriteMembers(ref FastXmlWriter writer, T model) =>
        WriteContents(ref writer, model, 0, _track ? new HashSet<object>(ReferenceEqualityComparer.Instance) : null);

    /// <inheritdoc />
    protected override int FindMember(string name, string xmlNamespace, bool attribute, string inherited)
    {
        if (_lookup is null)
        {
            // Unqualified attributes never inherit the enclosing element namespace.
            string fallback = attribute ? "" : inherited;
            for (int i = 0; i < _slots.Length; i++)
            {
                var member = _slots[i].Member;
                if (member.Attribute == attribute && member.XmlName == name &&
                    (member.XmlNamespace ?? fallback) == xmlNamespace)
                {
                    return i;
                }
            }

            return -1;
        }

        if (_lookup.TryGetValue((name, xmlNamespace, attribute), out int slot))
        {
            return slot;
        }

        return !attribute && xmlNamespace == inherited && _lookup.TryGetValue((name, null, false), out slot) ? slot : -1;
    }

    /// <inheritdoc />
    protected override void Assign(ref T model, int slot, string text) => _slots[slot].Assign(ref model, text);

    /// <inheritdoc />
    protected override void ReadElements(XmlReader reader, ref T model, Span<bool> seen, string inherited)
    {
        // Flat sequences may interleave. Allocate their builders only on first presence in this object.
        object?[]? pending = null;
        int previous = -1;
        while (reader.MoveToContent() == XmlNodeType.Element)
        {
            int index = Resolve(reader, seen, inherited);
            if (_ordered && index < previous)
            {
                throw new FastXmlSerializationException("Unexpected element order.");
            }

            previous = index;
            var slot = _slots[index];
            if (slot.Member.Collection?.Flat == true)
            {
                pending ??= new object?[_slots.Length];
            }

            slot.Read(reader, ref model, inherited, pending);
        }

        if (pending != null)
        {
            for (int i = 0; i < pending.Length; i++)
            {
                if (pending[i] is { } items)
                {
                    _slots[i].Finish(ref model, items);
                }
            }
        }
    }

    /// <summary>Resolves an exact permitted descendant without examining CLR metadata on the hot path.</summary>
    private IRuntimeNode? Included(Type type)
    {
        foreach (int index in Mapping.Included)
        {
            if (_nodes[index].ModelType == type)
            {
                return _nodes[index];
            }
        }

        return null;
    }

    /// <summary>Dispatches a permitted subtype before entering the active reference path.</summary>
    private bool WriteContents(ref FastXmlWriter writer, T model, int depth, HashSet<object>? path)
    {
        if (!Mapping.Struct && model!.GetType() != typeof(T))
        {
            var child = Included(model.GetType()) ?? throw new FastXmlSerializationException("Unexpected derived type.");
            var ns = child.Mapping.TypeNamespace;
            WriteType(ref writer, string.IsNullOrEmpty(ns) ? child.Mapping.XmlType : "t:" + child.Mapping.XmlType, ns);
            return child.Write(ref writer, model, depth, path);
        }

        if (!Mapping.Struct && path != null && !path.Add(model!))
        {
            throw new FastXmlSerializationException("Cyclic object graph.");
        }

        foreach (var slot in _writeOrder)
        {
            try
            {
                slot.Write(ref writer, model, depth + 1, path);
            }
            catch (FastXmlSerializationException error)
            {
                PrependWriteMember(error, slot.Member.Name);
                throw;
            }
        }

        if (!Mapping.Struct)
        {
            path?.Remove(model!);
        }

        return TextSlot >= 0;
    }

    /// <summary>Closes the slot over the actual scalar, object or item type during graph construction.</summary>
    private Slot CreateSlot(RuntimeBinding binding, int index) =>
        (Slot)Activator.CreateInstance(typeof(TypedSlot<>).MakeGenericType(typeof(T), binding.ValueType),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DoNotWrapExceptions, null, [this, binding, index], null)!;

    /// <summary>Opens a validated element with an optional namespace reset.</summary>
    private static void Start(ref FastXmlWriter writer, string name, string? ns, int depth)
    {
        CheckDepth(depth);
        writer.WriteStartElement(name, depth);
        if (ns != null)
        {
            writer.WriteAttribute("xmlns"u8, ns);
        }
    }
}
