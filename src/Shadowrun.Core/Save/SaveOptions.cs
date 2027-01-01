namespace Shadowrun.Core.Save;

public static class SaveOptions
{
    public const int Offset = 0x1FFC;
    public const int Size = 4;
    public const byte ChecksumSeed = 0xEB;
    public const byte ChecksumXor = 0x5A;
    public const byte StereoDefault = 0x80;
    public const byte ControlDefault = 0x00;
    public const byte MusicDefault = 0x03;
    public const byte StereoBit = 0x80;
    public const byte ControlBit = 0x01;

    public static byte ComputeChecksum(ReadOnlySpan<byte> sram)
    {
        // Each sum past 255 adds one to the next.
        int sum = ChecksumSeed + sram[Offset + 2];
        sum = (byte)sum + (sum >> 8) + sram[Offset + 1];
        sum = (byte)sum + (sum >> 8) + sram[Offset];
        return (byte)((byte)sum ^ ChecksumXor);
    }

    public static bool Matches(ReadOnlySpan<byte> sram) =>
        sram.Length >= SaveChecksum.SramSize && sram[Offset + 3] == ComputeChecksum(sram);

    public static void WriteDefaults(Span<byte> sram)
    {
        sram[Offset] = StereoDefault;
        sram[Offset + 1] = ControlDefault;
        sram[Offset + 2] = MusicDefault;
        WriteChecksum(sram);
    }

    public static void WriteChecksum(Span<byte> sram) => sram[Offset + 3] = ComputeChecksum(sram);

    public static void EnsureValid(Span<byte> sram)
    {
        sram[Offset] &= StereoBit;
        sram[Offset + 1] &= ControlBit;
        if (!Matches(sram))
        {
            WriteDefaults(sram);
        }
    }

    public static bool SlotOccupied(ReadOnlySpan<byte> sram, int slotIndex)
    {
        int offset = slotIndex * SaveChecksum.SlotStride;
        return SaveChecksum.SlotMatches(sram.Slice(offset, SaveChecksum.SlotSize));
    }
}
