using System.Diagnostics;
using System.Runtime.CompilerServices;
using FastXml.Fixtures;

namespace FastXml.AotSmoke;

/// <summary>Exercises generated XML mapping in JIT and native processes.</summary>
internal static class Program
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Fails on an incorrect dispatch, missing native compilation or unexpected type fallback.</summary>
    private static void Main(string[] args)
    {
        if (args.Contains("--require-native") && RuntimeFeature.IsDynamicCodeSupported)
        {
            throw new InvalidOperationException("Expected a native executable.");
        }

        // Let the external timer observe process startup through entry and shutdown only.
        if (args.Contains("--startup"))
        {
            return;
        }

        using var buffer = new MemoryStream(4096);
        CheckRoundTrip(buffer, new Book { Id = 7, Title = "A & B", Price = 3.25m, Available = true },
            """<book id="7"><title>A &amp; B</title><price>3.25</price><available>true</available></book>"""u8);
        CheckRoundTrip(buffer, new Book { Id = 8, Price = 9m },
            """<book id="8"><price>9</price><available>false</available></book>"""u8);
        CheckMissingRegistration();
        CheckShelf(buffer);
        CheckPolymorphism(buffer);
        CheckPosition(buffer);
        CheckRecursion(buffer);
        Console.WriteLine("Generated book, shelf, catalog, ordered struct and recursive serializers passed.");
        if (args.Contains("--benchmark"))
        {
            var book = new Book { Title = "A & B", Price = 9.95m };
            int warmup = args.Contains("--extended") ? 300_000 : 10_000;
            Measure(buffer, book, book, warmup);
            var shelf = new BookShelf { Featured = book, Books = [book, new Book { Id = 15 }], Sections = [1, 2, 1] };
            Measure(buffer, shelf, book, warmup);
        }
    }

    /// <summary>Rejects a cycle, then reuses the native mapping at the inclusive XML depth limit.</summary>
    private static void CheckRecursion(MemoryStream buffer)
    {
        var root = new Link();
        root.Next = root;
        try
        {
            FastStaticXmlSerializer.Serialize(Stream.Null, root, _compact);
            throw new InvalidOperationException("Accepted a cycle.");
        }
        catch (FastXmlSerializationException error) when (error.Message.Contains("Link.Next", StringComparison.Ordinal))
        {
            root.Next = null;
        }

        for (int i = 1; i < 128; i++)
        {
            root = new Link { Next = root };
        }

        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, root, _compact);
        buffer.Position = 0;
        int count = 0;
        for (Link? link = FastStaticXmlSerializer.Deserialize<Link>(buffer); link != null; link = link.Next)
        {
            count++;
        }

        if (count != 128)
        {
            throw new InvalidOperationException("Incorrect recursive round trip.");
        }
    }

    /// <summary>Checks namespace, order and value-type mutation together in the native executable.</summary>
    private static void CheckPosition(MemoryStream buffer)
    {
        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, new Position { Shelf = 2, Row = 4, RowSpecified = true, Section = 6 }, _compact);
        buffer.Position = 0;
        var copy = FastStaticXmlSerializer.Deserialize<Position>(buffer);
        if (copy.Shelf != 2 || copy.Row != 4 || !copy.RowSpecified || copy.Section != 6)
        {
            throw new InvalidOperationException("Incorrect ordered struct round trip.");
        }

        buffer.SetLength(0);
        copy.RowSpecified = false;
        FastStaticXmlSerializer.Serialize(buffer, copy, _compact);
        buffer.Position = 0;
        if (FastStaticXmlSerializer.Deserialize<Position>(buffer) is not { Row: 0, RowSpecified: false, Shelf: 2, Section: 6 })
        {
            throw new InvalidOperationException("Unexpected optional row.");
        }
    }

    /// <summary>Checks two independent subtype selections and scalar conversions under trimming.</summary>
    private static void CheckPolymorphism(MemoryStream buffer)
    {
        Publication value = new Magazine { Frequency = Schedule.Weekly, Issue = 4, Preview = [0, 1, 255] };
        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, value, _compact);
        buffer.Position = 0;
        if (FastStaticXmlSerializer.Deserialize<Publication>(buffer) is not Magazine
            { Frequency: Schedule.Weekly, Issue: 4, Preview: [0, 1, 255] })
        {
            throw new InvalidOperationException("Incorrect included publication.");
        }

        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, new Catalog { Entries = [value, new PublicationNote()] }, _compact);
        buffer.Position = 0;
        if (FastStaticXmlSerializer.Deserialize<Catalog>(buffer).Entries is not [Magazine { Issue: 4 }, PublicationNote])
        {
            throw new InvalidOperationException("Incorrect catalog alternatives.");
        }
    }

    /// <summary>Exercises a shared book instance, two list entries and repeated section numbers.</summary>
    private static void CheckShelf(MemoryStream buffer)
    {
        var book = new Book { Id = 9, Title = "A & B", Price = 1.25m };
        var shelf = new BookShelf { Featured = book, Books = [book, new Book { Id = 2 }], Sections = [3, 5, 3] };
        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, shelf, _compact);
        buffer.Position = 0;
        var result = FastStaticXmlSerializer.Deserialize<BookShelf>(buffer);
        if (result.Featured?.Title != book.Title || result.Books.Count != 2 || result.Books[0].Price != book.Price ||
            result.Books[1].Id != 2 || !result.Sections.AsSpan().SequenceEqual(shelf.Sections) || buffer.Position != buffer.Length)
        {
            throw new InvalidOperationException("Incorrect nested shelf round trip.");
        }
    }

    /// <summary>Checks the bytes and value using the same caller-owned stream.</summary>
    private static void CheckRoundTrip(MemoryStream buffer, Book value, ReadOnlySpan<byte> expected)
    {
        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, value, _compact);
        if (!buffer.GetBuffer().AsSpan(0, (int)buffer.Length).SequenceEqual(expected))
        {
            throw new InvalidOperationException("Unexpected output bytes.");
        }

        buffer.Position = 0;
        var result = FastStaticXmlSerializer.Deserialize<Book>(buffer);
        if (result.Id != value.Id || result.Title != value.Title || result.Price != value.Price ||
            result.Available != value.Available || buffer.Position != buffer.Length)
        {
            throw new InvalidOperationException("Incorrect static round trip.");
        }
    }

    /// <summary>Checks that an unregistered type fails without runtime fallback.</summary>
    private static void CheckMissingRegistration()
    {
        try
        {
            FastStaticXmlSerializer.Deserialize<int>(Stream.Null);
        }
        catch (FastXmlSerializationException)
        {
            return;
        }

        throw new InvalidOperationException("An unregistered model was accepted.");
    }

    /// <summary>Times generated XML round trips with preallocated destination storage.</summary>
    private static void Measure<T>(MemoryStream buffer, T value, Book book, int warmup)
    {
        const int iterations = 100_000;
        RunPairs(buffer, value, book, warmup);
        // Initialize the platform timer before measuring thread allocations.
        _ = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp());
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        long checksum = RunPairs(buffer, value, book, iterations);
        long end = Stopwatch.GetTimestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var elapsed = Stopwatch.GetElapsedTime(start, end);
        if (checksum != (long)iterations * (iterations - 1) / 2)
        {
            throw new InvalidOperationException("Invalid round-trip checksum.");
        }

        string mode = RuntimeFeature.IsDynamicCodeSupported ? "JIT" : "Native AOT";
        Console.WriteLine($"{mode} generated {typeof(T).Name} XML, {iterations} pairs, {elapsed.TotalNanoseconds / iterations:F2} ns/pair, {(double)allocated / iterations:F2} managed bytes/pair.");
    }

    /// <summary>Formats a changing ID and accumulates the IDs parsed from the documents.</summary>
    private static long RunPairs<T>(MemoryStream buffer, T value, Book book, int iterations)
    {
        long checksum = 0;
        for (int i = 0; i < iterations; i++)
        {
            buffer.SetLength(0);
            book.Id = i;
            FastStaticXmlSerializer.Serialize(buffer, value, _compact);
            buffer.Position = 0;
            checksum += FastStaticXmlSerializer.Deserialize<T>(buffer) switch
            {
                Book copy => copy.Id,
                BookShelf shelf => shelf.Books[0].Id,
                _ => throw new InvalidOperationException("Unexpected benchmark model.")
            };
        }

        return checksum;
    }
}
