namespace Shadowrun.Assets.Graphics;

public static class ObjPaletteRom
{
    public const int Bank = 0x8D;
    public const int TableAddress = 0xF1CC;
    public const int TableEndAddress = 0xFB8C;
    public const int RowCount = (TableEndAddress - TableAddress) / (SnesPalette.ColorsPerRow * 2);

    public static ushort[][] ReadRows(ReadOnlySpan<byte> rom)
    {
        int start = UsaRom.ToPc(Bank, TableAddress);
        int end = UsaRom.ToPc(Bank, TableEndAddress);
        if (end - start != RowCount * SnesPalette.ColorsPerRow * 2)
        {
            throw new InvalidDataException("OBJ palette table size does not match the documented USA span.");
        }

        var rows = new ushort[RowCount][];
        for (int row = 0; row < RowCount; row++)
        {
            var colors = new ushort[SnesPalette.ColorsPerRow];
            for (int color = 0; color < SnesPalette.ColorsPerRow; color++)
            {
                colors[color] = SnesPalette.ReadWord(rom, start + (row * SnesPalette.ColorsPerRow + color) * 2);
            }

            rows[row] = colors;
        }

        return rows;
    }
}
