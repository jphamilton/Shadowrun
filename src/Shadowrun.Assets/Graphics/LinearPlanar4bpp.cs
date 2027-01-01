namespace Shadowrun.Assets.Graphics;

public static class LinearPlanar4bpp
{
    public const int TileWidth = 8;
    public const int TileHeight = 8;
    public const int TileBytes = 32;
    public const int TilePixels = TileWidth * TileHeight;

    public static byte[] DecodeTile(ReadOnlySpan<byte> planar, bool flipHorizontal, bool flipVertical)
    {
        if (planar.Length < TileBytes)
        {
            throw new InvalidDataException("A 4bpp tile needs 32 planar bytes.");
        }

        byte[] pixels = new byte[TilePixels];
        for (int y = 0; y < TileHeight; y++)
        {
            int sourceY = flipVertical ? TileHeight - 1 - y : y;
            for (int x = 0; x < TileWidth; x++)
            {
                int sourceX = flipHorizontal ? TileWidth - 1 - x : x;
                int bit = 7 - sourceX;
                int value = 0;
                for (int plane = 0; plane < 4; plane++)
                {
                    value |= ((planar[plane * TileHeight + sourceY] >> bit) & 1) << plane;
                }

                pixels[y * TileWidth + x] = (byte)value;
            }
        }

        return pixels;
    }
}
