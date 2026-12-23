using System.Text;
using FastXml.Mapping;
using static FastXml.SourceGenerator.SerializerEmitter;

namespace FastXml.SourceGenerator;

/// <summary>Emits typed reads for child objects and repeated members.</summary>
internal static class CollectionReaderEmitter
{
    /// <summary>These scalar elements have a direct parser over the reader's temporary buffer.</summary>
    private static bool DirectScalar(MemberMapping member) => !member.Attribute && !member.Text &&
        member.Scalar is ScalarKind.Boolean or ScalarKind.SByte or ScalarKind.Byte or ScalarKind.Int16 or ScalarKind.UInt16 or
            ScalarKind.Int32 or ScalarKind.UInt32 or ScalarKind.Int64 or ScalarKind.UInt64 or ScalarKind.Decimal;

    /// <summary>Generates an element loop only when the scalar base implementation needs extending.</summary>
    internal static void Emit(StringBuilder source, TypeMapping model, string prefix)
    {
        if (!model.Members.Any(m => m.Collection is not null || m.NestedIndex >= 0 || m.Nullable || DirectScalar(m) || m.Choices.Count > 0 || m.XmlNamespace is not null))
        {
            return;
        }

        var flat = model.Members.Where(m => m.Collection?.Flat == true).ToArray();
        if (flat.Length != 0)
        {
            source.AppendLine("    /// <inheritdoc />");
            source.AppendLine("    protected override bool IsRepeated(int slot) => slot is " +
                string.Join(" or ", model.Members.Select((m, i) => (Member: m, Index: i))
                    .Where(p => p.Member.Collection?.Flat == true).Select(p => p.Index)) + ";");
        }

        if (model.Members.Any(m => m.XmlNamespace is not null || m.NamedChoices))
        {
            source.AppendLine("    /// <inheritdoc />");
            source.AppendLine("    protected override string ElementNamespace(int slot, string name, string inherited) => (slot, name) switch");
            source.AppendLine("    {");
            for (int i = 0; i < model.Members.Count; i++)
            {
                var member = model.Members[i];
                if (member.NamedChoices)
                {
                    foreach (var choice in member.Choices.Where(c => c.XmlNamespace is not null))
                    {
                        source.AppendLine($"        ({i}, {Literal(choice.Name)}) => {Literal(choice.XmlNamespace)},");
                    }
                }
                else if (member.XmlNamespace is string ns)
                {
                    source.AppendLine($"        ({i}, _) => {Literal(ns)},");
                }
            }

            source.AppendLine("        _ => inherited");
            source.AppendLine("    };");
        }

        source.AppendLine("    /// <inheritdoc />");
        source.AppendLine($"    protected override void ReadElements(global::System.Xml.XmlReader reader, {model.TypeName} model, global::System.Span<bool> seen, string inherited)");
        source.AppendLine("    {");
        foreach (var member in flat)
        {
            source.AppendLine($"        global::System.Collections.Generic.List<{member.Collection!.ItemType}>? items_{member.Name} = null;");
        }

        source.AppendLine("        while (reader.MoveToContent() == global::System.Xml.XmlNodeType.Element)");
        source.AppendLine("        {");
        source.AppendLine("            int slot = Resolve(reader, seen, inherited);");
        source.AppendLine("            switch (slot)");
        source.AppendLine("            {");
        for (int i = 0; i < model.Members.Count; i++)
        {
            var member = model.Members[i];
            if (member.Collection is null && member.NestedIndex < 0 && !member.Nullable && member.Choices.Count == 0 && !DirectScalar(member))
            {
                continue;
            }

            source.AppendLine($"                case {i}:");
            source.AppendLine("                {");
            if (member.Collection is null)
            {
                source.AppendLine($"                    model.@{member.Name} = {ReadValue(member, member.Nullable, prefix)};");
            }
            else if (member.Collection.Flat)
            {
                string list = "items_" + member.Name;
                source.AppendLine($"                    {list} ??= new();");
                source.AppendLine($"                    CheckCount({list}.Count + 1);");
                source.AppendLine($"                    {list}.Add({ReadValue(member, member.Collection.ItemNullable, prefix)});");
            }
            else
            {
                EmitWrapper(source, member, prefix);
            }

            source.AppendLine("                    break;");
            source.AppendLine("                }");
        }

        source.AppendLine("                default: Assign(model, slot, ReadScalar(reader)); break;");
        source.AppendLine("            }");
        source.AppendLine("        }");
        foreach (var member in flat)
        {
            string list = "items_" + member.Name;
            source.AppendLine($"        if ({list} is not null)");
            source.AppendLine("        {");
            source.AppendLine($"            model.@{member.Name} = {Finish(member, list)};");
            source.AppendLine("        }");
        }

        source.AppendLine("    }");
    }

    /// <summary>Replaces a wrapped sequence only after its full content has been consumed.</summary>
    private static void EmitWrapper(StringBuilder source, MemberMapping member, string prefix)
    {
        var sequence = member.Collection!;
        string check = member.Choices.Count == 0
            ? $"CheckItem(reader, {Literal(sequence.ItemName)}, itemNamespace, items.Count);"
            : "CheckCount(items.Count + 1);";
        string itemNamespace = member.Choices.Count != 0 || sequence.ItemNamespace is null ? "reader.NamespaceURI" : Literal(sequence.ItemNamespace);
        source.AppendLine($$"""
                                if (ReadNil(reader, {{Boolean(member.Nullable)}}))
                                {
                                    model.@{{member.Name}} = null!;
                                    break;
                                }

                                string itemNamespace = {{itemNamespace}};
                                var items = new global::System.Collections.Generic.List<{{sequence.ItemType}}>();
                                if (StartContainer(reader))
                                {
                                    while (reader.MoveToContent() == global::System.Xml.XmlNodeType.Element)
                                    {
                                        {{check}}
                                        items.Add({{ReadValue(member, sequence.ItemNullable, prefix)}});
                                    }

                                    reader.ReadEndElement();
                                }

                                model.@{{member.Name}} = {{Finish(member, "items")}};
            """);
    }

    /// <summary>Materializes an array once or transfers the populated list directly.</summary>
    private static string Finish(MemberMapping member, string list) => member.Collection!.Array ? list + ".ToArray()" : list;

    /// <summary>Dispatches to the nested model or applies the scalar conversion after the nil check.</summary>
    private static string ReadValue(MemberMapping member, bool nullable, string prefix)
    {
        if (member.Choices.Count > 0)
        {
            string inherited = member.NamedChoices ? "inherited" : "itemNamespace";
            var cases = member.Choices.Select(choice =>
            {
                string ns = choice.XmlNamespace is null ? inherited : Literal(choice.XmlNamespace);
                return $"{Literal(choice.Name)} when reader.NamespaceURI == {ns} => " +
                    $"{prefix}{choice.Index}.ReadNode(reader, {Boolean(choice.Nullable)}, false)";
            });
            return "reader.LocalName switch { " + string.Join(", ", cases) +
                ", _ => throw new global::FastXml.FastXmlSerializationException(\"Unexpected element choice.\") }";
        }

        if (member.NestedIndex >= 0)
        {
            return $"{prefix}{member.NestedIndex}.ReadNode(reader, {Boolean(nullable)})";
        }

        string value = member.Scalar switch
        {
            ScalarKind.Boolean => "ReadBoolean(reader)",
            _ when DirectScalar(member) => $"ReadNumber<global::System.{member.Scalar}>(reader)",
            _ => ConvertValue(member, "ReadScalar(reader)")
        };
        return nullable ? "ReadNil(reader, true) ? null! : " + value : value;
    }
}
