using System.Text;
using Xunit;
using static FastXml.Tests.Writer.WriterFixture;

namespace FastXml.Tests.Writer;

/// <summary>Tests ownership, flushing, errors and steady-state allocations.</summary>
public sealed class WriterLifecycleTests
{
    /// <summary>Null streams, read-only streams and empty caller buffers are invalid.</summary>
    [Fact]
    public void InvalidDestinationsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
        {
            using var writer = new FastXmlWriter(null!);
        });
        using var readOnly = new MemoryStream([], writable: false);
        Assert.Throws<ArgumentException>(() =>
        {
            using var writer = new FastXmlWriter(readOnly);
        });
        Assert.Throws<ArgumentException>(() =>
        {
            using var writer = new FastXmlWriter(Stream.Null, Span<byte>.Empty);
        });
    }

    /// <summary>Flushing does not close an element or require a seekable destination.</summary>
    [Fact]
    public void FlushLeavesWriterAndDestinationUsable()
    {
        using var output = new ProbeStream();
        using (var writer = new FastXmlWriter(output, Safe))
        {
            writer.WriteStartElement("r");
            writer.WriteText("one");
            writer.Flush();
            Assert.True(output.Flushed);
            Assert.Equal("<r>one", Encoding.UTF8.GetString(output.ToArray()));
            writer.WriteText("two");
            writer.WriteEndElement("r");
            writer.Complete();
            AssertDocument("<r>onetwo</r>", output.ToArray());
        }

        Assert.True(output.CanWrite);
    }

    /// <summary>Disposal drains output exactly once and never invents missing closing tags.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DisposeIsIdempotentAndDoesNotRepairIncompleteXml(bool safe)
    {
        using var output = new MemoryStream();
        var writer = new FastXmlWriter(output, Compact with { SafeWrite = safe });
        writer.WriteStartElement("r");
        writer.WriteText("pending");
        writer.Dispose();
        writer.Dispose();
        Assert.Equal("<r>pending", Encoding.UTF8.GetString(output.ToArray()));
        Assert.True(output.CanWrite);
    }

    /// <summary>Committing the document prevents later writes, even without structural checks.</summary>
    [Fact]
    public void CompletionRejectsFurtherWrites()
    {
        Assert.Throws<InvalidOperationException>(() =>
        {
            using var writer = new FastXmlWriter(Stream.Null, Compact);
            writer.WriteEmptyElement("root");
            writer.Complete();
            writer.WriteEmptyElement("extra");
        });
    }

    /// <summary>A disposed writer cannot use potentially returned storage.</summary>
    [Fact]
    public void DisposalRejectsFurtherWrites()
    {
        Assert.Throws<ObjectDisposedException>(() =>
        {
            var writer = new FastXmlWriter(Stream.Null, Compact);
            writer.Dispose();
            writer.WriteText("late");
        });
    }

    /// <summary>Both write and flush failures propagate without transferring ownership.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DestinationFailuresPropagate(bool failWrite)
    {
        using var output = new ProbeStream { FailWrite = failWrite, FailFlush = !failWrite };
        Assert.Throws<IOException>(() =>
        {
            using var writer = new FastXmlWriter(output, Safe);
            writer.WriteElement("r", "text");
            writer.Flush();
        });
        Assert.True(output.CanWrite);
    }

    /// <summary>Counts complete unchecked lifetimes after warming the code and preallocating output.</summary>
    [Fact]
    public void UncheckedWriterWithCallerBufferAllocatesNoManagedMemory()
    {
        using var output = new MemoryStream(1024);
        Span<byte> buffer = stackalloc byte[256];
        WriteSample(output, buffer);
        AssertDocument("<root id=\"42\"><name>A &amp; B</name></root>", output.ToArray());

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            WriteSample(output, buffer);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    /// <summary>Reuses the destination while constructing a fresh writer for each document.</summary>
    private static void WriteSample(MemoryStream output, Span<byte> buffer)
    {
        output.SetLength(0);
        using var writer = new FastXmlWriter(output, buffer, Compact);
        writer.WriteStartElement("root"u8);
        writer.WriteAttribute("id"u8, 42);
        writer.WriteElement("name"u8, "A & B"u8);
        writer.WriteEndElement("root"u8);
        writer.Complete();
    }

    /// <summary>A forward-only destination with deterministic failure injection.</summary>
    private sealed class ProbeStream : MemoryStream
    {
        /// <inheritdoc/>
        public override bool CanSeek => false;

        /// <summary>Gets whether the caller flushed the destination.</summary>
        public bool Flushed { get; private set; }

        /// <summary>Gets whether writes fail.</summary>
        public bool FailWrite { get; init; }

        /// <summary>Gets whether flushes fail.</summary>
        public bool FailFlush { get; init; }

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Flush()
        {
            if (FailFlush)
            {
                throw new IOException("Synthetic flush failure.");
            }

            Flushed = true;
            base.Flush();
        }

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (FailWrite)
            {
                throw new IOException("Synthetic write failure.");
            }

            base.Write(buffer, offset, count);
        }

        /// <inheritdoc/>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (FailWrite)
            {
                throw new IOException("Synthetic write failure.");
            }

            base.Write(buffer);
        }
    }
}
