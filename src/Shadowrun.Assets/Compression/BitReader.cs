namespace Shadowrun.Assets.Compression;

internal ref struct BitReader
{
    private readonly ReadOnlySpan<byte> _source;
    private int _byteOffset;
    private int _bitsRemaining;
    private byte _window;

    public BitReader(ReadOnlySpan<byte> source, int startOffset)
    {
        if ((uint)startOffset > (uint)source.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(startOffset));
        }

        _source = source;
        _byteOffset = startOffset;
        _bitsRemaining = 0;
        _window = 0;
    }

    public int ByteOffset => _byteOffset;

    public ushort ReadUInt16LittleEndian()
    {
        EnsureBytes(2);
        ushort value = (ushort)(_source[_byteOffset] | (_source[_byteOffset + 1] << 8));
        _byteOffset += 2;
        return value;
    }

    public ReadOnlySpan<byte> ReadBytes(int count)
    {
        EnsureBytes(count);
        ReadOnlySpan<byte> slice = _source.Slice(_byteOffset, count);
        _byteOffset += count;
        return slice;
    }

    public int ReadBit()
    {
        if (_bitsRemaining == 0)
        {
            EnsureBytes(1);
            _window = _source[_byteOffset++];
            _bitsRemaining = 8;
        }

        _bitsRemaining--;
        return (_window >> _bitsRemaining) & 1;
    }

    public int ReadBits(int count)
    {
        int value = 0;
        for (int i = 0; i < count; i++)
        {
            value = (value << 1) | ReadBit();
        }

        return value;
    }

    public int ReadGolomb()
    {
        int value = 1;
        while (ReadBit() == 0)
        {
            value = (value << 1) | ReadBit();
        }

        return value;
    }

    public void AlignToByte()
    {
        _bitsRemaining = 0;
    }

    private void EnsureBytes(int count)
    {
        if (_byteOffset + count > _source.Length)
        {
            throw new InvalidDataException("Bit stream ended before the read completed.");
        }
    }
}
