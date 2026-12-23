using System.Xml;
using FastXml.Mapping;

namespace FastXml.Generation;

/// <summary>Bridges model types at validated graph edges, including recursive references.</summary>
internal interface IRuntimeNode
{
    public Type ModelType { get; }
    public TypeMapping Mapping { get; }

    /// <summary>Reads a non-nil element whose name may have already selected its concrete type.</summary>
    public object Read(XmlReader reader, bool allowType);

    /// <summary>Reads the payload after the declaring node resolved its discriminator.</summary>
    public object ReadPayload(XmlReader reader);

    /// <summary>Writes an object's content and indicates whether its end tag belongs on the current line.</summary>
    public bool Write(ref FastXmlWriter writer, object model, int depth, HashSet<object>? path);
}
