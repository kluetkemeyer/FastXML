using System.Diagnostics;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using FastXml.Fixtures;
using RuntimeBook = FastXml.Dynamic.Tests.Fixtures.Book;

namespace FastXml.Benchmarks;

/// <summary>Measures first use in a fresh process and checks the same book after warmup.</summary>
internal static class BookSerializerProbe
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Times a single direction using a preallocated buffer and independent compact book XML.</summary>
    internal static void Run(string path, bool read)
    {
        byte[] expected = """<book id="42"><title>A &amp; B 🛰</title><price>3.50</price><available>true</available></book>"""u8.ToArray();
        var book = new Book { Id = 42, Title = "A & B 🛰", Price = 3.50m, Available = true };
        var runtime = BookSerializerBenchmarks.CopyBook(book);
        using var buffer = new MemoryStream(8192);
        buffer.Write(expected);
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), OmitXmlDeclaration = true };
        var input = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 64 * 1024 * 1024
        };
        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add("", "");
        // Charge framework construction to the first operation, then reuse the instance.
        XmlSerializer? reference = null;
        Book? copy = null;
        RuntimeBook? runtimeCopy = null;
        Action operation = (path, read) switch
        {
            ("--runtime", true) => () => runtimeCopy = FastDynamicXmlSerializer.Deserialize<RuntimeBook>(buffer),
            ("--runtime", false) => () => FastDynamicXmlSerializer.Serialize(buffer, runtime, _compact),
            ("--static", true) => () => copy = FastStaticXmlSerializer.Deserialize<Book>(buffer),
            ("--static", false) => () => FastStaticXmlSerializer.Serialize(buffer, book, _compact),
            ("--framework", true) => () =>
            {
                reference ??= new XmlSerializer(typeof(Book));
                using var reader = XmlReader.Create(buffer, input);
                copy = (Book)reference.Deserialize(reader)!;
            }
            ,
            ("--framework", false) => () =>
            {
                reference ??= new XmlSerializer(typeof(Book));
                using var writer = XmlWriter.Create(buffer, settings);
                reference.Serialize(writer, book, namespaces);
            }
            ,
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        };

        Measure(1, "First");
        Validate();
        Measure(10_000, "Warmup");
        Measure(100_000, "Warm");
        Validate();

        // Include stream reset and dispatch, excluding validation and logging.
        void Measure(int count, string phase)
        {
            long checksum = 0;
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++)
            {
                if (read)
                {
                    buffer.Position = 0;
                }
                else
                {
                    buffer.SetLength(0);
                }

                operation();
                checksum += read ? (copy?.Id ?? runtimeCopy!.Id) : buffer.Length;
            }

            var elapsed = Stopwatch.GetElapsedTime(start);
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            if (checksum != count * (read ? book.Id : buffer.Length))
            {
                throw new InvalidOperationException("Unexpected serializer checksum.");
            }

            Console.WriteLine($"{phase} {(read ? "read" : "write")} {elapsed.TotalNanoseconds / count:F0} ns/op, {allocated / count} B/op");
        }

        // Check the actual result without warming the opposite direction.
        void Validate()
        {
            if (!read)
            {
                if (!buffer.GetBuffer().AsSpan(0, (int)buffer.Length).SequenceEqual(expected))
                {
                    throw new InvalidOperationException("Unexpected book XML.");
                }
            }
            else if (runtimeCopy is not null)
            {
                BookSerializerBenchmarks.CheckBook(book, runtimeCopy);
            }
            else
            {
                BookSerializerBenchmarks.CheckBook(book, copy!);
            }
        }
    }
}
