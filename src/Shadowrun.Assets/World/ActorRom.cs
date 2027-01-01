namespace Shadowrun.Assets.World;

public static class ActorRom
{
    public const int Count = 1191;
    public const int Bytes = 7;
    public const int Bank = 0x8D;
    public const int TableAddress = 0xB031;
    public const int TableEndAddress = 0xD0C2;
    public const int RecordBytes = 5;
    public const int RecordCount = 703;
    public const int RecordWramBase = 0x2E00;

    public static ActorRecord[] ReadAll(ReadOnlySpan<byte> rom)
    {
        int start = UsaRom.ToPc(Bank, TableAddress);
        int end = UsaRom.ToPc(Bank, TableEndAddress);
        if (end - start != Count * Bytes)
        {
            throw new InvalidDataException("Actor table size does not match the documented USA span.");
        }

        var actors = new ActorRecord[Count];
        for (int index = 0; index < Count; index++)
        {
            int pc = start + index * Bytes;
            ushort recordAddress = ReadWord(rom, pc + 1);
            actors[index] = new ActorRecord(
                index,
                rom[pc],
                RecordIndex(recordAddress),
                ReadWord(rom, pc + 3),
                ReadWord(rom, pc + 5));
        }

        return actors;
    }

    public static int? RecordIndex(ushort recordAddress)
    {
        if (recordAddress == 0)
        {
            return null;
        }

        int offset = recordAddress - RecordWramBase;
        if (offset < 0 || offset % RecordBytes != 0 || offset / RecordBytes >= RecordCount)
        {
            throw new InvalidDataException($"Actor state record ${recordAddress:X4} is outside the new-game pool.");
        }

        return offset / RecordBytes;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));
}
