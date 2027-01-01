using Shadowrun.Assets.Text;

namespace Shadowrun.Assets.World;

public static class KindRom
{
    public const int Count = 275;
    public const int Bytes = 6;
    public const int Bank = 0x8C;
    public const int TableAddress = 0xEFB0;
    public const int TableEndAddress = 0xF622;
    public const int ActionTableAddress = 0xED8A;
    public const int NoName = 0xFFFF;
    public const int ActionRecordBytes = 8;

    public static KindRecord[] ReadAll(ReadOnlySpan<byte> rom, HuffmanSymbolTree tree)
    {
        int start = UsaRom.ToPc(Bank, TableAddress);
        int end = UsaRom.ToPc(Bank, TableEndAddress);
        int actionStart = UsaRom.ToPc(Bank, ActionTableAddress);
        if (end - start != Count * Bytes || start - actionStart != Count * 2)
        {
            throw new InvalidDataException("Kind or action-list table size does not match the documented USA span.");
        }

        var kinds = new KindRecord[Count];
        for (int index = 0; index < Count; index++)
        {
            int pc = start + index * Bytes;
            ushort namePointer = ReadWord(rom, pc);
            string? name = namePointer == NoName
                ? null
                : HuffmanText.ReadLineAtPointer(rom, namePointer, tree).Text;
            (sbyte x0, sbyte x1, sbyte y0, sbyte y1, byte height) = ReadIdleBox(rom, actionStart, index);
            kinds[index] = new KindRecord(
                index,
                name,
                ReadWord(rom, pc + 2),
                ReadWord(rom, pc + 4),
                x0,
                x1,
                y0,
                y1,
                height);
        }

        return kinds;
    }

    private static (sbyte X0, sbyte X1, sbyte Y0, sbyte Y1, byte Height) ReadIdleBox(
        ReadOnlySpan<byte> rom,
        int actionStart,
        int kind)
    {
        ushort listAddress = ReadWord(rom, actionStart + kind * 2);
        ushort recordAddress = ReadWord(rom, UsaRom.ToPc(Bank, listAddress));
        int recordPc = UsaRom.ToPc(Bank, recordAddress);
        return (
            unchecked((sbyte)rom[recordPc + 3]),
            unchecked((sbyte)rom[recordPc + 4]),
            unchecked((sbyte)rom[recordPc + 5]),
            unchecked((sbyte)rom[recordPc + 6]),
            rom[recordPc + 7]);
    }

    private static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));
}
