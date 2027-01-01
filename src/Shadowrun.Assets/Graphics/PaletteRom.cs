namespace Shadowrun.Assets.Graphics;

public static class PaletteRom
{
    public const int Bank = 0x8C;
    public const int TableAddress = 0xF622;
    public const int UploadAddress = 0xF624;
    public const int TableEndAddress = 0xFF62;
    public const int RowCount = (TableEndAddress - TableAddress) / (SnesPalette.ColorsPerRow * 2);

    public static ushort[][] ReadRows(ReadOnlySpan<byte> rom)
    {
        int start = UsaRom.ToPc(Bank, TableAddress);
        int end = UsaRom.ToPc(Bank, TableEndAddress);
        if (end - start != RowCount * SnesPalette.ColorsPerRow * 2)
        {
            throw new InvalidDataException("Background palette table size does not match the documented USA span.");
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
