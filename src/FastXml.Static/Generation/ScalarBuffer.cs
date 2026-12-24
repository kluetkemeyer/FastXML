using System.Xml;

namespace FastXml.Generation;

/// <summary>Shares scratch space across model types during a synchronous document read.</summary>
internal static class ScalarBuffer
{
    // A nested Deserialize call saves and restores this slot, even on the same thread.
    [ThreadStatic]
    internal static (XmlReader? Reader, char[]? Buffer) Current;
}
