using System.Buffers;
using System.Diagnostics.Tracing;
using System.Text;
using FastXml.Fixtures;
using Xunit;

namespace FastXml.Tests.Serialization;

/// <summary>Checks scratch storage ownership across nested objects and scalar conversions.</summary>
public sealed class ScalarBufferTests
{
    /// <summary>Counts only the shared character pool on this synchronous reader thread.</summary>
    [Theory]
    [InlineData("true")]
    [InlineData("invalid")]
    public void OneRentalCoversTheDocumentEvenOnFailure(string token)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(
            $"<shelf><books><book><title>longer<![CDATA[ title]]></title><price>1.25</price><available>{token}</available></book></books><section>7</section></shelf>"));
        using var events = new PoolEvents();
        if (token == "true")
        {
            var shelf = FastStaticXmlSerializer.Deserialize<BookShelf>(input);
            Assert.Equal("longer title", Assert.Single(shelf.Books).Title);
            Assert.Equal(7, Assert.Single(shelf.Sections));
        }
        else
        {
            Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Deserialize<BookShelf>(input));
        }

        Assert.Equal(1, events.Rents);
        Assert.Equal(1, events.Returns);
        Assert.True(input.CanRead);
    }

    /// <summary>A failing inner call must restore the outer partially filled scalar buffer.</summary>
    [Fact]
    public void ReentrantStreamPreservesOuterText()
    {
        using var stream = new NestedReadStream();
        using var events = new PoolEvents();
        var book = FastStaticXmlSerializer.Deserialize<Book>(stream);
        Assert.Equal("first second", book.Title);
        Assert.True(book.Available);
        Assert.Equal(2, events.Rents);
        Assert.Equal(2, events.Returns);
    }

    /// <summary>Interrupts the outer title between two text nodes.</summary>
    private sealed class NestedReadStream : MemoryStream
    {
        private const string _first = "<book><title><![CDATA[first]]><!--split-->";
        private bool _nested;

        /// <summary>Creates a document with a second scalar after the interrupted title.</summary>
        internal NestedReadStream() : base(Encoding.UTF8.GetBytes(_first + " second</title><available>true</available></book>"))
        {
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (Position < _first.Length)
            {
                count = Math.Min(count, _first.Length - (int)Position);
            }
            else if (!_nested)
            {
                _nested = true;
                using var inner = new MemoryStream("<book><price>invalid</price></book>"u8.ToArray());
                Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Deserialize<Book>(inner));
            }

            return base.Read(buffer, offset, count);
        }
    }

    /// <summary>Observes the 128-character scratch bucket without replacing the production pool.</summary>
    private sealed class PoolEvents : EventListener
    {
        private readonly int _thread = Environment.CurrentManagedThreadId;
        private readonly int _pool = ArrayPool<char>.Shared.GetHashCode();

        /// <summary>Gets observed rentals.</summary>
        internal int Rents { get; private set; }

        /// <summary>Gets observed returns.</summary>
        internal int Returns { get; private set; }

        /// <inheritdoc />
        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == "System.Buffers.ArrayPoolEventSource")
            {
                EnableEvents(eventSource, EventLevel.Verbose);
            }
        }

        /// <inheritdoc />
        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            if (_thread == Environment.CurrentManagedThreadId && eventData.Payload is [_, 128, int pool, ..] && pool == _pool)
            {
                if (eventData.EventName == "BufferRented")
                {
                    Rents++;
                }
                else if (eventData.EventName == "BufferReturned")
                {
                    Returns++;
                }
            }
        }
    }
}
