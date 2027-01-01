using Shadowrun.Assets.Compression;

namespace Shadowrun.Assets.Graphics;

public sealed record DrawingRecord(
    int Index,
    ushort Backdrop,
    byte Tileset,
    IReadOnlyList<OccupancyShape> Shapes,
    IReadOnlyList<DrawingObject> FirstLayer,
    IReadOnlyList<DrawingObject> SecondLayer);

public sealed record OccupancyShape(
    int GridOffset,
    bool Rectangle,
    bool Alternate,
    byte Value,
    byte WidthOrLength,
    byte Height);

public sealed record DrawingObject(
    int Type,
    bool FlipHorizontal,
    int X,
    int Y,
    int Z);

public static class DrawingRom
{
    public const int Count = 165;
    public const int TableBank = 0x8B;
    public const int TableAddress = 0xFA53;
    public const int MagicShopIndex = 50;
    public const int MorgueIndex = 100;
    public const int MorgueDoorIndex = 87;
    public const int ObjectTypeMask = 0x1FFF;
    public const int ObjectFlip = 0x8000;
    public const int ObjectXHigh = 0x2000;
    public const int ObjectYHigh = 0x4000;

    public static DrawingRecord Parse(int index, ReadOnlySpan<byte> data)
    {
        if (data.Length < 4)
        {
            throw new InvalidDataException("Drawing record is shorter than its header.");
        }

        int offset = 0;
        ushort backdrop = (ushort)(data[offset] | (data[offset + 1] << 8));
        offset += 2;
        byte tileset = data[offset++];
        int shapeCount = data[offset++];
        var shapes = new OccupancyShape[shapeCount];
        for (int i = 0; i < shapeCount; i++)
        {
            ushort word = ReadWord(data, ref offset);
            bool rectangle = (word & 0x8000) != 0;
            bool alternate = (word & 0x4000) != 0;
            int gridOffset = word & 0x3FFE;
            byte value = data[offset++];
            if (rectangle)
            {
                byte width = data[offset++];
                byte height = data[offset++];
                shapes[i] = new OccupancyShape(gridOffset, true, alternate, value, width, height);
            }
            else
            {
                byte length = data[offset++];
                shapes[i] = new OccupancyShape(gridOffset, false, alternate, value, length, 0);
            }
        }

        DrawingObject[] first = ReadObjects(data, ref offset);
        DrawingObject[] second = ReadObjects(data, ref offset);
        if (offset != data.Length)
        {
            throw new InvalidDataException(
                $"Drawing {index} has {data.Length - offset} leftover bytes after both object lists.");
        }

        return new DrawingRecord(index, backdrop, tileset, shapes, first, second);
    }

    public static DrawingRecord[] ReadAll(ReadOnlySpan<byte> rom)
    {
        var drawings = new DrawingRecord[Count];
        for (int index = 0; index < Count; index++)
        {
            drawings[index] = Parse(index, GolombLz.Decompress(rom, PointerPc(rom, index)));
        }

        return drawings;
    }

    public static int PointerPc(ReadOnlySpan<byte> rom, int index)
    {
        if ((uint)index >= Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        int entry = UsaRom.ToPc(TableBank, TableAddress) + index * 3;
        int address = rom[entry] | (rom[entry + 1] << 8);
        int bank = rom[entry + 2];
        return UsaRom.ToPc(bank, address);
    }

    private static DrawingObject[] ReadObjects(ReadOnlySpan<byte> data, ref int offset)
    {
        int count = data[offset++];
        var objects = new DrawingObject[count];
        for (int i = 0; i < count; i++)
        {
            ushort word = ReadWord(data, ref offset);
            int z = data[offset++];
            int x = data[offset++];
            int y = data[offset++];
            if ((word & ObjectXHigh) != 0)
            {
                x |= ~0xFF;
            }

            if ((word & ObjectYHigh) != 0)
            {
                y |= ~0xFF;
            }

            if ((z & 0x80) != 0)
            {
                z |= ~0xFF;
            }

            objects[i] = new DrawingObject(word & ObjectTypeMask, (word & ObjectFlip) != 0, x, y, z);
        }

        return objects;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> data, ref int offset)
    {
        ushort value = (ushort)(data[offset] | (data[offset + 1] << 8));
        offset += 2;
        return value;
    }
}
