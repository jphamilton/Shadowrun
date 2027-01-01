namespace Shadowrun.Core.Keywords;

public sealed class KeywordList
{
    public const int Capacity = 64;

    private readonly List<KeywordId> _known = [];

    public IReadOnlyList<KeywordId> Known => _known;

    public bool Knows(KeywordId id) => _known.Contains(id);

    public bool Learn(KeywordId id)
    {
        if ((byte)id >= Capacity)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "Keyword id is outside the 64 named keywords.");
        }

        int index = _known.BinarySearch(id);
        if (index >= 0)
        {
            return false;
        }

        _known.Insert(~index, id);
        return true;
    }

    public bool Forget(KeywordId id) => _known.Remove(id);

    public void Replace(IEnumerable<KeywordId> ids)
    {
        _known.Clear();
        foreach (KeywordId id in ids)
        {
            Learn(id);
        }
    }

    public byte[] ToSavedBytes(int size, byte terminator)
    {
        var bytes = new byte[size];
        int count = Math.Min(_known.Count, size - 1);
        for (int i = 0; i < count; i++)
        {
            bytes[i] = (byte)_known[i];
        }

        bytes[count] = terminator;
        for (int i = count + 1; i < size; i++)
        {
            bytes[i] = terminator;
        }

        return bytes;
    }

    public static KeywordList FromSavedBytes(ReadOnlySpan<byte> bytes, byte terminator)
    {
        var list = new KeywordList();
        foreach (byte value in bytes)
        {
            if (value == terminator)
            {
                break;
            }

            list.Learn((KeywordId)value);
        }

        return list;
    }
}
