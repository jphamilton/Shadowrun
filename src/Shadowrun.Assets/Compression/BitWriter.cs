namespace Shadowrun.Assets.Compression;

internal sealed class BitWriter
{
    private readonly List<byte> _bytes = [];
    private int _bitCount;
    private byte _window;

    public int BitCount => _bitCount;

    public void WriteBit(int bit)
    {
        _window = (byte)((_window << 1) | (bit & 1));
        _bitCount++;
        if ((_bitCount & 7) == 0)
        {
            _bytes.Add(_window);
            _window = 0;
        }
    }

    public void WriteBits(int value, int count)
    {
        for (int i = count - 1; i >= 0; i--)
        {
            WriteBit((value >> i) & 1);
        }
    }

    public void WriteGolomb(int value)
    {
        if (value < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Golomb values start at 1.");
        }

        int width = BitWidth(value);
        for (int i = width - 2; i >= 0; i--)
        {
            WriteBit(0);
            WriteBit((value >> i) & 1);
        }

        WriteBit(1);
    }

    public byte[] ToArray(int skipBits)
    {
        if (skipBits < 0 || skipBits > _bitCount)
        {
            throw new ArgumentOutOfRangeException(nameof(skipBits));
        }

        int remaining = _bitCount - skipBits;
        if (remaining == 0)
        {
            return [];
        }

        byte[] packed = new byte[(remaining + 7) / 8];
        for (int i = 0; i < remaining; i++)
        {
            int sourceIndex = skipBits + i;
            int bit = ReadPackedBit(sourceIndex);
            if (bit != 0)
            {
                packed[i / 8] |= (byte)(0x80 >> (i % 8));
            }
        }

        return packed;
    }

    private int ReadPackedBit(int index)
    {
        int byteIndex = index / 8;
        int bitIndex = 7 - (index % 8);
        byte value = byteIndex < _bytes.Count ? _bytes[byteIndex] : _window;
        if (byteIndex == _bytes.Count)
        {
            int used = _bitCount & 7;
            value = (byte)(_window << (8 - used));
        }

        return (value >> bitIndex) & 1;
    }

    private static int BitWidth(int value)
    {
        int width = 0;
        while (value > 0)
        {
            width++;
            value >>= 1;
        }

        return width;
    }
}
