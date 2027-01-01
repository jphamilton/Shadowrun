namespace Shadowrun.Assets.World;

public static class WaveTableRom
{
    public const int Bank = 0x80;
    public const int Address = 0xD399;
    public const int Length = 512;
    public const int RomOffset = 0x5399;
    public const string Sha256 = "101f05255318a13a48d4135e1420aa7d340b24c849d78e172d60b4a893eece8a";

    public static byte[] Read(ReadOnlySpan<byte> rom)
    {
        int pc = UsaRom.ToPc(Bank, Address);
        if (pc != RomOffset || pc + Length > rom.Length)
        {
            throw new InvalidDataException("USA wave table is outside the ROM.");
        }

        return rom.Slice(pc, Length).ToArray();
    }
}
