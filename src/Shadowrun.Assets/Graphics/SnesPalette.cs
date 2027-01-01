namespace Shadowrun.Assets.Graphics;

public static class SnesPalette
{
    public const int ColorsPerRow = 16;

    public static ColorRgb ToRgb(ushort bgr555)
    {
        int red = bgr555 & 0x1F;
        int green = (bgr555 >> 5) & 0x1F;
        int blue = (bgr555 >> 10) & 0x1F;
        return new ColorRgb(Expand(red), Expand(green), Expand(blue));
    }

    public static ushort ReadWord(ReadOnlySpan<byte> rom, int offset) =>
        (ushort)(rom[offset] | (rom[offset + 1] << 8));

    private static byte Expand(int channel) => (byte)((channel << 3) | (channel >> 2));
}

public readonly record struct ColorRgb(byte R, byte G, byte B);
