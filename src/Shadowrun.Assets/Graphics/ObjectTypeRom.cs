namespace Shadowrun.Assets.Graphics;

public static class ObjectTypeRom
{
    public const int Count = 548;
    public const int Bank = 0x8A;
    public const int TableAddress = 0xC36A;
    public const int DataAddress = 0x883E;
    public const int TableEndAddress = 0xC7B2;
    public const int GraphicMask = 0x7FFF;
    public const int FlipBit = 0x8000;

    public static ObjectTypeRecord[] ReadAll(ReadOnlySpan<byte> rom)
    {
        int tablePc = UsaRom.ToPc(Bank, TableAddress);
        int expected = UsaRom.ToPc(Bank, DataAddress);
        var types = new ObjectTypeRecord[Count];
        for (int index = 0; index < Count; index++)
        {
            ushort pointer = ReadWord(rom, tablePc + index * 2);
            int pc = UsaRom.ToPc(Bank, pointer);
            if (pc != expected)
            {
                throw new InvalidDataException($"Object type {index} is not packed against the previous definition.");
            }

            types[index] = Read(rom, index, ref pc);
            expected = pc;
        }

        if (expected != tablePc)
        {
            throw new InvalidDataException("Object type definitions do not end at the type table.");
        }

        return types;
    }

    private static ObjectTypeRecord Read(ReadOnlySpan<byte> rom, int index, ref int pc)
    {
        int partCount = rom[pc];
        short hotspot = ReadSignedWord(rom, pc + 1);
        short hotspotFlipped = ReadSignedWord(rom, pc + 3);
        short depthBias = ReadSignedWord(rom, pc + 5);
        int boxCount = rom[pc + 7];
        pc += 8;
        var parts = new ObjectPart[partCount];
        for (int i = 0; i < partCount; i++)
        {
            ushort word = ReadWord(rom, pc);
            parts[i] = new ObjectPart(word & GraphicMask, (word & FlipBit) != 0, rom[pc + 2], rom[pc + 3], rom[pc + 4]);
            pc += 5;
        }

        var boxes = new ObjectBox[boxCount];
        for (int i = 0; i < boxCount; i++)
        {
            boxes[i] = new ObjectBox(
                ReadSignedByte(rom[pc]),
                rom[pc + 1],
                ReadSignedByte(rom[pc + 2]),
                rom[pc + 3],
                ReadSignedByte(rom[pc + 4]),
                rom[pc + 5]);
            pc += 6;
        }

        return new ObjectTypeRecord(index, hotspot, hotspotFlipped, depthBias, parts, boxes);
    }

    private static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));

    private static short ReadSignedWord(ReadOnlySpan<byte> rom, int offset) =>
        (short)ReadWord(rom, offset);

    private static int ReadSignedByte(byte value) => value >= 128 ? value - 256 : value;
}
