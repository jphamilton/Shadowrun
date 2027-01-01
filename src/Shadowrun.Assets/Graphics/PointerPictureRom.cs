namespace Shadowrun.Assets.Graphics;

/// <summary>The three pointer pictures, 16 by 16 colour indices each: crosshair, action glove, spell glove.</summary>
public static class PointerPictureRom
{
    public const int Bank = 0x8D;
    public const int Address = 0xFB8A;
    public const int Count = 3;
    public const int Size = 16;
    public const int PicturePixels = Size * Size;
    private const int TilesPerPicture = 4;

    public static byte[] Read(ReadOnlySpan<byte> rom)
    {
        var pixels = new byte[Count * PicturePixels];
        int start = UsaRom.ToPc(Bank, Address);
        for (int tile = 0; tile < Count * TilesPerPicture; tile++)
        {
            byte[] decoded = DecodeTile(rom.Slice(start + (tile * LinearPlanar4bpp.TileBytes), LinearPlanar4bpp.TileBytes));
            int picture = tile / TilesPerPicture;
            int left = (tile & 1) * LinearPlanar4bpp.TileWidth;
            int top = ((tile >> 1) & 1) * LinearPlanar4bpp.TileHeight;
            for (int pixel = 0; pixel < decoded.Length; pixel++)
            {
                int x = left + (pixel % LinearPlanar4bpp.TileWidth);
                int y = top + (pixel / LinearPlanar4bpp.TileWidth);
                pixels[(picture * PicturePixels) + (y * Size) + x] = decoded[pixel];
            }
        }

        return pixels;
    }

    private static byte[] DecodeTile(ReadOnlySpan<byte> tile)
    {
        var pixels = new byte[LinearPlanar4bpp.TilePixels];
        for (int y = 0; y < LinearPlanar4bpp.TileHeight; y++)
        {
            for (int x = 0; x < LinearPlanar4bpp.TileWidth; x++)
            {
                int bit = 7 - x;
                int low = ((tile[y * 2] >> bit) & 1) | (((tile[(y * 2) + 1] >> bit) & 1) << 1);
                int high = ((tile[16 + (y * 2)] >> bit) & 1) | (((tile[17 + (y * 2)] >> bit) & 1) << 1);
                pixels[(y * LinearPlanar4bpp.TileWidth) + x] = (byte)(low | (high << 2));
            }
        }

        return pixels;
    }
}
