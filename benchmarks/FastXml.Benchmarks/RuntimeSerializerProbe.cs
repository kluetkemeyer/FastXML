using System.Diagnostics;
using FastXml.Dynamic.Tests.Fixtures;

namespace FastXml.Benchmarks;

/// <summary>Measures first use in a fresh process and checks the same unregistered model after warmup.</summary>
internal static class RuntimeSerializerProbe
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Times a single direction using a preallocated buffer and independent compact book XML.</summary>
    internal static void Run(bool read)
    {
        ReadOnlySpan<byte> expected = """<book id="42"><title>A &amp; B 🛰</title><price>3.50</price><available>true</available></book>"""u8;
        var book = new Book { Id = 42, Title = "A & B 🛰", Price = 3.50m, Available = true };
        using var buffer = new MemoryStream(8192);
        buffer.Write(expected);

        Measure(read, buffer, book, 1, "First");
        Validate(buffer, expected, book);
        Measure(read, buffer, book, 10_000, "Warmup");
        Measure(read, buffer, book, 100_000, "Warm");
        Validate(buffer, expected, book);
    }

    /// <summary>Includes stream reset, dispatch and returned model allocations, excluding validation and logging.</summary>
    private static void Measure(bool read, MemoryStream buffer, Book book, int count, string phase)
    {
        long checksum = 0;
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; i++)
        {
            if (read)
            {
                buffer.Position = 0;
                checksum += FastDynamicXmlSerializer.Deserialize<Book>(buffer).Id;
            }
            else
            {
                buffer.SetLength(0);
                FastDynamicXmlSerializer.Serialize(buffer, book, _compact);
                checksum += buffer.Length;
            }
        }

        var elapsed = Stopwatch.GetElapsedTime(start);
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        if (checksum != count * (read ? book.Id : buffer.Length))
        {
            throw new InvalidOperationException("Unexpected runtime serializer checksum.");
        }

        Console.WriteLine($"{phase} {(read ? "read" : "write")} {elapsed.TotalNanoseconds / count:F0} ns/op, {allocated / count} B/op");
    }

    /// <summary>Checks exact output bytes and every deserialized member outside the timed interval.</summary>
    private static void Validate(MemoryStream buffer, ReadOnlySpan<byte> expected, Book book)
    {
        buffer.Position = 0;
        var copy = FastDynamicXmlSerializer.Deserialize<Book>(buffer);
        if (!buffer.GetBuffer().AsSpan(0, (int)buffer.Length).SequenceEqual(expected) ||
            copy.Id != book.Id || copy.Title != book.Title || copy.Price != book.Price || copy.Available != book.Available)
        {
            throw new InvalidOperationException("Unexpected runtime book round trip.");
        }
    }
}
