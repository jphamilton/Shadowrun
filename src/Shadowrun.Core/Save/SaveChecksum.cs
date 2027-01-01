namespace Shadowrun.Core.Save;

public static class SaveChecksum
{
    public const int SlotSize = 0x0F04;
    public const int PayloadSize = 0x0F02;
    public const int SlotStride = 0x0FFE;
    public const int SramSize = 0x2000;
    public const int SlotCount = 2;
    public const byte Sum1Seed = 0x00;
    public const byte Sum2Seed = 0xAD;
    public const ushort XorMask = 0xABE6;

    public static ushort Compute(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < PayloadSize)
        {
            throw new ArgumentException($"Save payload needs {PayloadSize} bytes.", nameof(payload));
        }

        byte sum1 = Sum1Seed;
        byte sum2 = Sum2Seed;
        for (int i = 0; i < PayloadSize; i++)
        {
            sum1 = AddFix(sum1, payload[i]);
            sum2 = AddFix(sum2, sum1);
        }

        byte low = (byte)(AddFix(sum1, sum2) ^ 0xFF);
        byte high = (byte)(AddFix(low, sum1) ^ 0xFF);
        return (ushort)((low | (high << 8)) ^ XorMask);
    }

    public static bool SlotMatches(ReadOnlySpan<byte> slot)
    {
        if (slot.Length < SlotSize)
        {
            return false;
        }

        ushort stored = (ushort)(slot[0] | (slot[1] << 8));
        return stored == Compute(slot[2..]);
    }

    private static byte AddFix(byte left, byte right)
    {
        int sum = left + right;
        byte value = (byte)sum;
        if (sum > 0xFF)
        {
            value++;
        }

        if (value == 0xFF)
        {
            value++;
        }

        return value;
    }
}
