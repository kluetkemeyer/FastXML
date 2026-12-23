using System.Text;

namespace FastXml;

/// <summary>Owns UTF-8 copies of open names and the current attribute list in SafeWrite mode.</summary>
internal sealed class WriterPath
{
    private readonly Stack<int> _elements = new();
    private readonly List<int> _attributes = [];
    private byte[] _names = new byte[256];
    private int _length;
    private bool _hasRoot;

    /// <summary>Rejects a second root and records names only for elements closed by a later call.</summary>
    internal void Start(XmlInput name, bool keepOpen)
    {
        if (_elements.Count == 0 && _hasRoot)
        {
            throw new InvalidOperationException("Only one root element is allowed.");
        }

        _hasRoot = true;
        if (keepOpen)
        {
            _elements.Push(_length);
            _length += CopyName(name).Length;
        }
    }

    /// <summary>Checks the closing name before allowing any closing bytes to be emitted.</summary>
    internal void Pop(XmlInput name)
    {
        if (!_elements.TryPeek(out int start))
        {
            throw new InvalidOperationException("There is no open element to close.");
        }

        // CopyName can grow the array. Take the span over the previous name afterwards.
        var closing = CopyName(name);
        if (!closing.SequenceEqual(_names.AsSpan(start, _length - start)))
        {
            throw new InvalidOperationException("The closing name does not match the open element.");
        }

        _length = _elements.Pop();
    }

    /// <summary>Checks for exact duplicates among the attributes of this start tag.</summary>
    internal void AddAttribute(XmlInput name)
    {
        var candidate = CopyName(name);
        int end = _length;
        for (int i = _attributes.Count - 1; i >= 0; i--)
        {
            int start = _attributes[i];
            if (candidate.SequenceEqual(_names.AsSpan(start, end - start)))
            {
                throw new InvalidOperationException("Duplicate attribute name.");
            }

            end = start;
        }

        _attributes.Add(_length);
        _length += candidate.Length;
    }

    /// <summary>Reclaims the attribute suffix before a child starts or the element closes.</summary>
    internal void FinishAttributes()
    {
        if (_attributes.Count > 0)
        {
            _length = _attributes[0];
            _attributes.Clear();
        }
    }

    /// <summary>Rejects character data outside an element.</summary>
    internal void CheckContent()
    {
        if (_elements.Count == 0)
        {
            throw new InvalidOperationException("Character data requires an open element.");
        }
    }

    /// <summary>Requires exactly one closed root when the caller completes the document.</summary>
    internal void CheckComplete()
    {
        if (!_hasRoot || _elements.Count != 0)
        {
            throw new InvalidOperationException("The document requires exactly one complete root element.");
        }
    }

    /// <summary>Copies a validated name into free space without advancing the logical end.</summary>
    private ReadOnlySpan<byte> CopyName(XmlInput name)
    {
        int size = name.Text is null ? name.Bytes.Length : Encoding.UTF8.GetByteCount(name.Text);
        int required = checked(_length + size);
        if (required > _names.Length)
        {
            Array.Resize(ref _names, Math.Max(required, (int)Math.Min(Array.MaxLength, 2L * _names.Length)));
        }

        var destination = _names.AsSpan(_length, size);
        if (name.Text is null)
        {
            name.Bytes.CopyTo(destination);
        }
        else
        {
            Encoding.UTF8.GetBytes(name.Text, destination);
        }

        return destination;
    }
}
