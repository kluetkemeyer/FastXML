using FastXml.Fixtures;

namespace FastXml.Benchmarks;

/// <summary>Compares warmed serialization and deserialization of the same small catalog entry.</summary>
public class BookSerializerBenchmarks : GeneratedSerializerBenchmarks<Book>
{
    /// <inheritdoc />
    protected override Book CreateDocument() => new() { Id = 42, Title = "A & B 🛰", Price = 3.50m, Available = true };

    /// <inheritdoc />
    protected override void ValidateReference(ReadOnlySpan<byte> expected)
    {
        if (!expected.SequenceEqual("""<book id="42"><title>A &amp; B 🛰</title><price>3.50</price><available>true</available></book>"""u8))
        {
            throw new InvalidOperationException("Unexpected book XML.");
        }
    }

    /// <inheritdoc />
    protected override void ValidateValue(Book expected, Book actual) => CheckBook(expected, actual);

    /// <summary>Checks every mapped book member in both book and shelf workloads.</summary>
    internal static void CheckBook(Book expected, Book actual)
    {
        if (actual.Id != expected.Id || actual.Title != expected.Title ||
            actual.Price != expected.Price || actual.Available != expected.Available)
        {
            throw new InvalidOperationException("Book round trip failed.");
        }
    }
}
