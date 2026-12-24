using System.Text;
using System.Xml.Serialization;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Runs identical graphs in separate assemblies so runtime generation cannot use a registration.</summary>
public sealed class RecursiveGraphTests
{
    private const string _payload = "synthetic-private-value";

    /// <summary>Different instances with equal keys may occur on one active path.</summary>
    [Fact]
    public void EqualAncestorsAreDistinct()
    {
        var root = new Node { Key = "same", Next = new Node { Key = "same" } };
        Assert.Equal(root, root.Next);
        Assert.NotSame(root, root.Next);
        // The framework writer reports a cycle for this model, so use independent XML.
        using var output = new MemoryStream();
        GraphSerializer.Serialize(output, root, new FastXmlSerializerOptions { PrettyPrint = false, WriteXmlDeclaration = false });
        Assert.Equal("""<Node Key="same"><Next Key="same"/></Node>""", Encoding.UTF8.GetString(output.ToArray()));
    }

    /// <summary>Rejects cycles by identity, reports only mapped members and accepts the repaired instance.</summary>
    [Theory]
    [InlineData("Next")]
    [InlineData("Edge.Target")]
    [InlineData("Children")]
    public void CycleReportsPathAndAllowsRetry(string path)
    {
        var root = new Node { Key = _payload };
        switch (path)
        {
            case "Next":
                root.Next = root;
                break;
            case "Edge.Target":
                root.Edge = new Edge { Target = root };
                break;
            case "Children":
                root.Children = [root];
                break;
        }

        AssertFailure(root, "Cyclic object graph.", path);
        root.Next = null;
        root.Edge = null;
        root.Children = null;
        Assert.Equal(_payload, GraphFixture.CrossRead(root, $"""<Node Key="{_payload}"/>""").Key);
    }

    /// <summary>Counts the root once and a wrapper plus its item twice, in both directions.</summary>
    [Theory]
    [InlineData(127, false)]
    [InlineData(128, false)]
    [InlineData(129, false)]
    [InlineData(127, true)]
    [InlineData(128, true)]
    [InlineData(129, true)]
    public void InclusiveXmlDepth(int depth, bool wrapped)
    {
        int links = depth - (wrapped ? 3 : 1);
        var root = new Node();
        var tail = root;
        for (int i = 0; i < links; i++)
        {
            tail = tail.Next = new Node();
        }

        if (wrapped)
        {
            tail.Children = [new Node()];
        }

        string xml = "<Node>" + string.Concat(Enumerable.Repeat("<Next>", links)) +
            (wrapped ? "<Children><Node/></Children>" : "") +
            string.Concat(Enumerable.Repeat("</Next>", links)) + "</Node>";
        if (depth > 128)
        {
            string path = string.Join(".", Enumerable.Repeat("Next", links)) + (wrapped ? ".Children" : "");
            AssertFailure(root, "XML depth limit exceeded.", path);
            using var input = new MemoryStream(Encoding.UTF8.GetBytes(xml));
            Assert.Throws<FastXmlSerializationException>(() => GraphSerializer.Deserialize<Node>(input));
            Assert.True(input.CanRead);
            tail.Children = null;
            root.Next = null;
            Assert.Null(GraphFixture.CrossRead(root, "<Node/>").Next);
            return;
        }

        var copy = GraphFixture.CrossRead(root, xml);
        for (int i = 0; i < links; i++)
        {
            copy = Assert.IsType<Node>(copy.Next);
        }

        Assert.Null(copy.Next);
        if (wrapped)
        {
            Assert.Single(copy.Children!);
        }
    }

    /// <summary>Checks diagnostic category, model path, redaction and ownership of the failed destination.</summary>
    private static void AssertFailure(Node root, string category, string path)
    {
        using var output = new MemoryStream();
        var error = Assert.Throws<FastXmlSerializationException>(() => GraphSerializer.Serialize(output, root));
        Assert.True(output.CanWrite);
        Assert.DoesNotContain(_payload, error.ToString(), StringComparison.Ordinal);
        Assert.Contains(category, error.Message, StringComparison.Ordinal);
        Assert.Contains("Node." + path, error.Message, StringComparison.Ordinal);
    }

    /// <summary>Recursive model with optional value equality.</summary>
    public sealed class Node
    {
        /// <summary>Gets or sets the synthetic comparison key.</summary>
        [XmlAttribute]
        public string? Key { get; set; }

        /// <summary>Gets or sets the next link.</summary>
        public Node? Next { get; set; }

        /// <summary>Gets or sets an indirect link.</summary>
        public Edge? Edge { get; set; }

        /// <summary>Gets or sets a wrapped sequence.</summary>
        public Node[]? Children { get; set; }

        /// <inheritdoc />
        public override bool Equals(object? obj) =>
            ReferenceEquals(this, obj) || (Key != null && obj is Node other && Key == other.Key);

        /// <inheritdoc />
        public override int GetHashCode() => Key?.GetHashCode(StringComparison.Ordinal) ?? 0;
    }

    /// <summary>Returns to a node through another model type.</summary>
    public sealed class Edge
    {
        /// <summary>Gets or sets the target node.</summary>
        public Node? Target { get; set; }
    }
}
