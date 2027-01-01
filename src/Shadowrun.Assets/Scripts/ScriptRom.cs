namespace Shadowrun.Assets.Scripts;

public sealed record ScriptRecord(
    int Index,
    byte ScratchBytes,
    byte StackBytes,
    byte ArgumentBytes,
    byte ReturnBytes,
    byte[] Bytecode);

public static class ScriptRom
{
    public const int Count = 936;
    public const int Bank = 0x82;
    public const int BanksAddress = 0xD970;
    public const int PointersAddress = 0xDD18;
    public const int ReturnBytesAddress = 0xE468;
    public const int ArgumentBytesAddress = 0xE810;

    public static ScriptRecord[] ReadAll(ReadOnlySpan<byte> rom)
    {
        int banks = UsaRom.ToPc(Bank, BanksAddress);
        int pointers = UsaRom.ToPc(Bank, PointersAddress);
        int returns = UsaRom.ToPc(Bank, ReturnBytesAddress);
        int arguments = UsaRom.ToPc(Bank, ArgumentBytesAddress);
        var starts = new (byte Bank, ushort Pointer)[Count];
        for (int index = 0; index < Count; index++)
        {
            starts[index] = (rom[banks + index], ReadWord(rom, pointers + index * 2));
        }

        var scripts = new ScriptRecord[Count];
        for (int index = 0; index < Count; index++)
        {
            (byte bank, ushort pointer) = starts[index];
            int length = SpanLength(starts, bank, pointer);
            int pc = UsaRom.ToPc(bank, pointer);
            if (pc + length > rom.Length || length < 2)
            {
                throw new InvalidDataException($"Script {index} bytecode span is outside the ROM.");
            }

            scripts[index] = new ScriptRecord(
                index,
                rom[pc],
                rom[pc + 1],
                rom[arguments + index],
                rom[returns + index],
                rom.Slice(pc + 2, length - 2).ToArray());
        }

        return scripts;
    }

    private static int SpanLength((byte Bank, ushort Pointer)[] starts, byte bank, ushort pointer)
    {
        int next = 0x10000;
        foreach ((byte otherBank, ushort otherPointer) in starts)
        {
            if (otherBank == bank && otherPointer > pointer && otherPointer < next)
            {
                next = otherPointer;
            }
        }

        return next - pointer;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));
}
