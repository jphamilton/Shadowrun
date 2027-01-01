namespace Shadowrun.Assets.Graphics;

public static class SnesObjChr
{
    public const int HalfBytes = 64;
    public const int TileBytes = 32;
    public const int PartSize = 16;
    public const int PartPixels = PartSize * PartSize;
    public const int FirstBank = 0x8E;
    public const int BankMask = 0x3F;
    public const int AddressMask = 0xFFC0;

    public static byte[] DecodePart(ReadOnlySpan<byte> rom, ushort topWord, ushort bottomWord)
    {
        byte[] pixels = new byte[PartPixels];
        DecodeHalf(rom, topWord, pixels, destY: 0);
        DecodeHalf(rom, bottomWord, pixels, destY: 8);
        return pixels;
    }

    public static void Flip(Span<byte> pixels, bool flipHorizontal, bool flipVertical)
    {
        if (flipHorizontal)
        {
            for (int y = 0; y < PartSize; y++)
            {
                int row = y * PartSize;
                for (int x = 0; x < PartSize / 2; x++)
                {
                    int left = row + x;
                    int right = row + (PartSize - 1 - x);
                    (pixels[left], pixels[right]) = (pixels[right], pixels[left]);
                }
            }
        }

        if (flipVertical)
        {
            for (int y = 0; y < PartSize / 2; y++)
            {
                int top = y * PartSize;
                int bottom = (PartSize - 1 - y) * PartSize;
                for (int x = 0; x < PartSize; x++)
                {
                    (pixels[top + x], pixels[bottom + x]) = (pixels[bottom + x], pixels[top + x]);
                }
            }
        }
    }

    private static void DecodeHalf(ReadOnlySpan<byte> rom, ushort word, Span<byte> dest, int destY)
    {
        int bank = FirstBank + (word & BankMask);
        int address = word & AddressMask;
        if (address < 0x8000)
        {
            throw new InvalidDataException($"OBJ character ${word:X4} is outside ROM.");
        }

        int pc = UsaRom.ToPc(bank, address);
        if (pc + HalfBytes > rom.Length)
        {
            throw new InvalidDataException($"OBJ character ${word:X4} leaves the ROM.");
        }

        DecodeTile(rom.Slice(pc, TileBytes), dest, PartSize, destX: 0, destY);
        DecodeTile(rom.Slice(pc + TileBytes, TileBytes), dest, PartSize, destX: 8, destY);
    }

    public static void DecodeTile(ReadOnlySpan<byte> planar, Span<byte> dest, int destWidth, int destX, int destY)
    {
        for (int y = 0; y < 8; y++)
        {
            byte plane0 = planar[y * 2];
            byte plane1 = planar[y * 2 + 1];
            byte plane2 = planar[16 + y * 2];
            byte plane3 = planar[16 + y * 2 + 1];
            for (int x = 0; x < 8; x++)
            {
                int bit = 7 - x;
                int value = ((plane0 >> bit) & 1)
                    | (((plane1 >> bit) & 1) << 1)
                    | (((plane2 >> bit) & 1) << 2)
                    | (((plane3 >> bit) & 1) << 3);
                dest[(destY + y) * destWidth + destX + x] = (byte)value;
            }
        }
    }
}
