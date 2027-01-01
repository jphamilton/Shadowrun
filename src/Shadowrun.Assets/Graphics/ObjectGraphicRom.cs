namespace Shadowrun.Assets.Graphics;

public static class ObjectGraphicRom
{
    public const int Count = 658;
    public const int TableBank = 0x96;
    public const int TableAddress = 0xC45E;
    public const int TableEndAddress = 0xCC14;
    public const int DepthPerRowBit = 0x80;
    public const int PaletteMask = 0x7F;

    public static ObjectGraphicRecord[] ReadAll(ReadOnlySpan<byte> rom)
    {
        int tablePc = UsaRom.ToPc(TableBank, TableAddress);
        int tableEnd = UsaRom.ToPc(TableBank, TableEndAddress);
        if (tableEnd - tablePc != Count * 3)
        {
            throw new InvalidDataException("Object graphic table size does not match 658 long pointers.");
        }

        var graphics = new ObjectGraphicRecord[Count];
        for (int index = 0; index < Count; index++)
        {
            int entry = tablePc + index * 3;
            ushort address = (ushort)(rom[entry] | (rom[entry + 1] << 8));
            int bank = rom[entry + 2];
            graphics[index] = Read(rom, index, UsaRom.ToPc(bank, address));
        }

        return graphics;
    }

    private static ObjectGraphicRecord Read(ReadOnlySpan<byte> rom, int index, int pc)
    {
        byte size = rom[pc];
        byte attribute = rom[pc + 1];
        int rows = (size & 0x0F) + 1;
        int columns = (size >> 4) + 1;
        bool depthPerRow = (attribute & DepthPerRowBit) != 0;
        byte palette = (byte)(attribute & PaletteMask);
        int cursor = pc + 2;
        var cells = new ObjectGraphicCell[rows * columns];
        byte rowDepth = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                byte depth;
                if (!depthPerRow || column == 0)
                {
                    depth = rom[cursor++];
                    rowDepth = depth;
                }
                else
                {
                    depth = rowDepth;
                }

                ushort tile = (ushort)(rom[cursor] | (rom[cursor + 1] << 8));
                cursor += 2;
                cells[row * columns + column] = new ObjectGraphicCell(depth, tile);
            }
        }

        return new ObjectGraphicRecord(index, palette, depthPerRow, columns, rows, cells);
    }
}
