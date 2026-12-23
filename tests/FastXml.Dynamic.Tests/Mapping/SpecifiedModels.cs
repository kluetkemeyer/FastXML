using System.Xml.Serialization;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Small independent consumers of the CLR member name plus Specified convention.</summary>
public static class SpecifiedModels
{
    /// <summary>The optional member pattern used by schema-generated models.</summary>
    public sealed class OptionalOrder
    {
        /// <summary>The optional order.</summary>
        public string? FirstOrder { get; set; }

        /// <summary>Controls the order element.</summary>
        [XmlIgnore]
        public bool FirstOrderSpecified { get; set; }
    }

    /// <summary>A nillable string distinguishes omission, nil, empty and ordinary text.</summary>
    public sealed class Comment
    {
        /// <summary>Gets or sets the optional text.</summary>
        [XmlElement(IsNullable = true)]
        public string? Text { get; set; } = "initial";

        /// <summary>Gets or sets whether to include the text.</summary>
        [XmlIgnore]
        public bool TextSpecified { get; set; }
    }

    /// <summary>The XML name and namespace differ from the CLR property name.</summary>
    public sealed class Quantity
    {
        /// <summary>Gets or sets the count.</summary>
        [XmlElement("qty", Namespace = "urn:order")]
        public int Count { get; set; } = 9;

        /// <summary>Gets or sets whether the count was supplied.</summary>
        [XmlIgnore]
        public bool CountSpecified { get; set; }
    }

    /// <summary>A nullable scalar has a third, absent state.</summary>
    public sealed class Discount
    {
        /// <summary>Gets or sets the discount.</summary>
        public decimal? Value { get; set; } = 5m;

        /// <summary>Controls the nullable amount.</summary>
        [XmlIgnore]
        public bool ValueSpecified { get; set; }
    }

    /// <summary>A struct stores independent flags for an attribute and an element.</summary>
    public struct Options
    {
        /// <summary>The optional label.</summary>
        [XmlAttribute("label")]
        public string? Name { get; set; }

        /// <summary>Gets or sets whether the label was supplied.</summary>
        [XmlIgnore]
        public bool NameSpecified { get; set; }

        /// <summary>Gets or sets the enabled state.</summary>
        public bool Enabled { get; set; }

        /// <summary>Controls the switch.</summary>
        [XmlIgnore]
        public bool EnabledSpecified { get; set; }
    }

    /// <summary>A nillable child has its own optional member.</summary>
    public sealed class Shipment
    {
        /// <summary>Gets or sets the child.</summary>
        [XmlElement(IsNullable = true)]
        public OptionalOrder? Order { get; set; } = new();

        /// <summary>Gets or sets whether the child was supplied.</summary>
        [XmlIgnore]
        public bool OrderSpecified { get; set; }
    }

    /// <summary>A single flag applies to the whole array wrapper.</summary>
    public sealed class Batch
    {
        /// <summary>Gets or sets the wrapped numbers.</summary>
        [XmlArray(IsNullable = true)]
        public int[]? Values { get; set; }

        /// <summary>Gets or sets whether the wrapper was supplied.</summary>
        [XmlIgnore]
        public bool ValuesSpecified { get; set; }
    }

    /// <summary>Flat sequences can signal presence only through an item.</summary>
    public sealed class Labels
    {
        /// <summary>Gets or sets the repeated labels.</summary>
        [XmlElement("label", IsNullable = true)]
        public List<string?> Values { get; set; } = [];

        /// <summary>Gets or sets whether any item was supplied.</summary>
        [XmlIgnore]
        public bool ValuesSpecified { get; set; }
    }

    /// <summary>A status with custom XML tokens.</summary>
    public enum State
    {
        /// <summary>The initial state.</summary>
        [XmlEnum("new")]
        New,

        /// <summary>The final state.</summary>
        [XmlEnum("done")]
        Done
    }

    /// <summary>A base property is paired with its flag before derived members are visited.</summary>
    public class Record
    {
        /// <summary>Gets or sets the status.</summary>
        [XmlAttribute]
        public State Status { get; set; }

        /// <summary>Gets or sets whether the status was supplied.</summary>
        [XmlIgnore]
        public bool StatusSpecified { get; set; }

        /// <summary>Controls a member declared by the derived class.</summary>
        [XmlIgnore]
        public bool RevisionSpecified { get; set; }
    }

    /// <summary>A derived member can use an inherited public flag.</summary>
    public sealed class Versioned : Record
    {
        /// <summary>The optional revision number.</summary>
        public int Revision { get; set; }
    }

    /// <summary>One of two named alternatives can fill a single slot.</summary>
    public sealed class Choice
    {
        /// <summary>Gets or sets the selected entry.</summary>
        [XmlElement("record", typeof(Record)), XmlElement("version", typeof(Versioned))]
        public Record? Item { get; set; }

        /// <summary>Gets or sets whether the choice was present.</summary>
        [XmlIgnore]
        public bool ItemSpecified { get; set; }
    }

    /// <summary>Absence preserves both initialized members.</summary>
    public sealed class Initialized
    {
        /// <summary>Gets or sets the value.</summary>
        public int Value { get; set; } = 42;

        /// <summary>Gets or sets whether to write the value.</summary>
        [XmlIgnore]
        public bool ValueSpecified { get; set; } = true;
    }

    /// <summary>A read-only property can gate a getter with side effects.</summary>
    public sealed class Computed
    {
        /// <summary>Gets or sets the backing value.</summary>
        [XmlIgnore]
        public int Stored { get; set; }

        /// <summary>Gets or sets the value when enabled.</summary>
        public int Value
        {
            get => ValueSpecified ? Stored : throw new InvalidOperationException();
            set => Stored = value;
        }

        /// <summary>Gets whether to emit positive numbers.</summary>
        [XmlIgnore]
        public bool ValueSpecified => Stored > 0;
    }

    /// <summary>Without XmlIgnore, the flag also has its own wire representation.</summary>
    public sealed class Visible
    {
        /// <summary>The optional number.</summary>
        public int Value { get; set; }

        /// <summary>The visible flag.</summary>
        public bool ValueSpecified { get; set; }
    }

    /// <summary>Text content has no child element to mark as present.</summary>
    public sealed class Caption
    {
        /// <summary>Gets or sets the text.</summary>
        [XmlText]
        public string? Value { get; set; } = "initial";

        /// <summary>Gets or sets whether to emit the text.</summary>
        [XmlIgnore]
        public bool ValueSpecified { get; set; }
    }

    /// <summary>Observes the flag values inside the two kinds of setters.</summary>
    public sealed class Assignment
    {
        /// <summary>Gets or sets the attribute value and records the flag at assignment.</summary>
        [XmlAttribute]
        public int Id
        {
            get;
            set
            {
                AttributeFlag = IdSpecified;
                field = value;
            }
        }

        /// <summary>Gets or sets the element value and records the flag at assignment.</summary>
        public string? Name
        {
            get;
            set
            {
                ElementFlag = NameSpecified;
                field = value;
            }
        }

        /// <summary>Gets or sets whether the attribute is present.</summary>
        [XmlIgnore]
        public bool IdSpecified { get; set; }

        /// <summary>Gets or sets whether the element is present.</summary>
        [XmlIgnore]
        public bool NameSpecified { get; set; }

        /// <summary>Gets the flag observed in the attribute setter.</summary>
        [XmlIgnore]
        public bool? AttributeFlag { get; private set; }

        /// <summary>Gets the flag observed in the element setter.</summary>
        [XmlIgnore]
        public bool? ElementFlag { get; private set; }
    }

    /// <summary>A non-public namesake cannot suppress a member.</summary>
    public sealed class PrivateFlag
    {
        /// <summary>The value.</summary>
        public int Value { get; set; }

        private static bool ValueSpecified => false;
    }

    /// <summary>A non-Boolean companion is invalid even with XmlIgnore.</summary>
    public sealed class Invalid
    {
        /// <summary>The value.</summary>
        public int Value { get; set; }

        /// <summary>The invalid flag.</summary>
        [XmlIgnore]
        public int ValueSpecified { get; set; }
    }
}
