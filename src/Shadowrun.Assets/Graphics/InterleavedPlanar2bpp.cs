namespace Shadowrun.Assets.Graphics;

/// <summary>2bpp 8×8 tiles whose rows are a plane 0 byte followed by a plane 1 byte.</summary>
public static class InterleavedPlanar2bpp
{
    public const int TileSize = 8;
    public const int TileBytes = 16;

    public static byte[] DecodeTile(ReadOnlySpan<byte> planar)
    {
        if (planar.Length < TileBytes)
        {
            throw new InvalidDataException("A 2bpp tile needs 16 planar bytes.");
        }

        byte[] pixels = new byte[TileSize * TileSize];
        for (int y = 0; y < TileSize; y++)
        {
            byte plane0 = planar[y * 2];
            byte plane1 = planar[y * 2 + 1];
            for (int x = 0; x < TileSize; x++)
            {
                int bit = TileSize - 1 - x;
                pixels[y * TileSize + x] = (byte)(((plane0 >> bit) & 1) | (((plane1 >> bit) & 1) << 1));
            }
        }

        return pixels;
    }
}
