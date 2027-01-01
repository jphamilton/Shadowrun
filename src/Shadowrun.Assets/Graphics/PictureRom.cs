namespace Shadowrun.Assets.Graphics;

public static class PictureRom
{
    public const int LowBank = 0x9B;
    public const int HighBank = 0x9C;
    public const int EmptyBit = 0x20;
    public const int FlipHorizontalBit = 0x40;
    public const int FlipVerticalBit = 0x80;
    public const int ShadowMask = 0x07;
    public const int ExpectedPictureCount = 2329;

    public static (int Bank, int Address) Locate(ushort picture)
    {
        int bank = (picture & 0x8000) != 0 ? HighBank : LowBank;
        return (bank, picture | 0x8000);
    }

    public static ActorPictureRecord Read(
        ReadOnlySpan<byte> rom,
        ushort picture,
        Dictionary<(ushort Top, ushort Bottom), int> partIndex,
        List<byte[]> parts)
    {
        (int bank, int address) = Locate(picture);
        int pc = UsaRom.ToPc(bank, address);
        int tileCount = rom[pc];
        var pairs = new (ushort Top, ushort Bottom)[tileCount];
        for (int tile = 0; tile < tileCount; tile++)
        {
            int pairPc = pc + 1 + tile * 4;
            pairs[tile] = (ReadWord(rom, pairPc), ReadWord(rom, pairPc + 2));
        }

        int layoutPc = pc + 1 + tileCount * 4;
        byte width = rom[layoutPc];
        byte height = rom[layoutPc + 1];
        byte packed = rom[layoutPc + 2];
        int rows = packed >> 4;
        int columns = packed & 0x0F;
        if (rows == 0 || columns == 0)
        {
            throw new InvalidDataException($"Picture ${picture:X4} has an empty layout.");
        }

        var cells = new byte[rows * columns];
        for (int cell = 0; cell < cells.Length; cell++)
        {
            cells[cell] = rom[layoutPc + 3 + cell];
        }

        int filled = cells.Count(cell => (cell & EmptyBit) == 0);
        if (filled != tileCount)
        {
            throw new InvalidDataException(
                $"Picture ${picture:X4} names {tileCount} tiles and {filled} filled cells.");
        }

        sbyte? shadow = null;
        if ((cells[0] & ShadowMask) != 0)
        {
            shadow = unchecked((sbyte)rom[pc - 1]);
        }

        var partIds = new int[cells.Length];
        int nextTile = 0;
        for (int column = 0; column < columns; column++)
        {
            for (int row = 0; row < rows; row++)
            {
                int cellIndex = column * rows + row;
                byte cell = cells[cellIndex];
                if ((cell & EmptyBit) != 0)
                {
                    partIds[cellIndex] = -1;
                    continue;
                }

                (ushort top, ushort bottom) = pairs[nextTile++];
                partIds[cellIndex] = GetOrAddPart(rom, top, bottom, cell, partIndex, parts);
            }
        }

        return new ActorPictureRecord(picture, width, height, rows, columns, shadow, cells, partIds);
    }

    private static int GetOrAddPart(
        ReadOnlySpan<byte> rom,
        ushort top,
        ushort bottom,
        byte cell,
        Dictionary<(ushort Top, ushort Bottom), int> partIndex,
        List<byte[]> parts)
    {
        bool flipHorizontal = (cell & FlipHorizontalBit) != 0;
        bool flipVertical = (cell & FlipVerticalBit) != 0;
        var key = (top, bottom);
        if (!flipHorizontal && !flipVertical && partIndex.TryGetValue(key, out int existing))
        {
            return existing;
        }

        byte[] pixels = SnesObjChr.DecodePart(rom, top, bottom);
        SnesObjChr.Flip(pixels, flipHorizontal, flipVertical);
        if (!flipHorizontal && !flipVertical)
        {
            partIndex[key] = parts.Count;
        }

        parts.Add(pixels);
        return parts.Count - 1;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));
}
