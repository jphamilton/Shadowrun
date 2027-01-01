namespace Shadowrun.Assets.Graphics;

public sealed record PaletteCycleRecord(
    byte Palette,
    ushort FirstColor,
    ushort Length,
    ushort Speed,
    ushort Steps,
    IReadOnlyList<byte> Colors);

public static class PaletteCycleRom
{
    public const int Bank = 0x8B;
    public const int TableAddress = 0xFDE5;
    public const int Count = 6;
    public const int TableBytes = 0x12;
    public const int RecordsAddress = 0xFDF7;
    public const int RecordsEndAddress = 0xFE85;
    public const int HeaderBytes = 8;

    public static PaletteCycleRecord[] ReadAll(ReadOnlySpan<byte> rom)
    {
        int tablePc = UsaRom.ToPc(Bank, TableAddress);
        var records = new PaletteCycleRecord[Count];
        var ordered = new (int Address, int Index)[Count];
        for (int index = 0; index < Count; index++)
        {
            int entry = tablePc + index * 3;
            byte palette = rom[entry];
            int address = SnesPalette.ReadWord(rom, entry + 1);
            records[index] = Read(rom, palette, address);
            ordered[index] = (address, index);
        }

        Array.Sort(ordered);
        if (ordered[0].Address != RecordsAddress)
        {
            throw new InvalidDataException(
                $"Palette cycle records must start at ${RecordsAddress:X4}, found ${ordered[0].Address:X4}.");
        }

        for (int i = 0; i < Count; i++)
        {
            PaletteCycleRecord record = records[ordered[i].Index];
            int size = HeaderBytes + record.Colors.Count;
            int end = ordered[i].Address + size;
            int expectedEnd = i + 1 < Count ? ordered[i + 1].Address : RecordsEndAddress;
            if (end != expectedEnd)
            {
                throw new InvalidDataException(
                    $"Palette cycle ${record.Palette:X2} ends at ${end:X4}, expected ${expectedEnd:X4}.");
            }
        }

        return records;
    }

    private static PaletteCycleRecord Read(ReadOnlySpan<byte> rom, byte palette, int address)
    {
        int pc = UsaRom.ToPc(Bank, address);
        ushort firstColor = SnesPalette.ReadWord(rom, pc);
        ushort length = SnesPalette.ReadWord(rom, pc + 2);
        ushort speed = SnesPalette.ReadWord(rom, pc + 4);
        ushort steps = SnesPalette.ReadWord(rom, pc + 6);
        if (steps == 0)
        {
            throw new InvalidDataException($"Palette cycle ${palette:X2} has no steps.");
        }

        int colorBytes = 2 * (steps - 1) + length;
        var colors = rom.Slice(pc + HeaderBytes, colorBytes).ToArray();
        return new PaletteCycleRecord(palette, firstColor, length, speed, steps, colors);
    }
}
