using Shadowrun.Assets.Compression;

namespace Shadowrun.Assets.Graphics;

public static class OccupancyChr
{
    public const int StreamCount = 1536;
    public const int StreamsPerBank = 256;
    public const int StreamBytes = 128;
    public const int TilesPerStream = 4;
    public const int TileCount = StreamCount * TilesPerStream;
    public const int FirstBank = 0x82;
    public const int PointerTableBank = 0x8D;
    public const int PointerTableAddress = 0xA431;
    public const int TileMask = 0x3FFF;
    public const int FlipHorizontal = 0x4000;
    public const int FlipVertical = 0x8000;

    public static byte[] UnpackStreams(ReadOnlySpan<byte> rom)
    {
        byte[] unpacked = new byte[StreamCount * StreamBytes];
        int tablePc = UsaRom.ToPc(PointerTableBank, PointerTableAddress);
        for (int stream = 0; stream < StreamCount; stream++)
        {
            ushort pointer = SnesPalette.ReadWord(rom, tablePc + stream * 2);
            int bank = FirstBank + stream / StreamsPerBank;
            int bodyAddress = pointer + 2;
            if (bodyAddress > 0xFFFF)
            {
                throw new InvalidDataException($"Occupancy stream {stream} body leaves its bank.");
            }

            int bodyPc = bodyAddress >= 0x8000
                ? UsaRom.ToPc(bank, bodyAddress)
                : throw new InvalidDataException($"Occupancy stream {stream} body is outside ROM.");
            int headerPc = bodyPc - 2;
            GolombLzBlock block = GolombLz.DecompressFixed(rom, headerPc, StreamBytes);
            block.Data.CopyTo(unpacked, stream * StreamBytes);
        }

        return unpacked;
    }

    public static byte[] DecodeTiles(ReadOnlySpan<byte> unpackedStreams)
    {
        if (unpackedStreams.Length != StreamCount * StreamBytes)
        {
            throw new InvalidDataException("Occupancy CHR must contain 1536 unpacked 128-byte streams.");
        }

        byte[] tiles = new byte[TileCount * LinearPlanar4bpp.TilePixels];
        for (int tile = 0; tile < TileCount; tile++)
        {
            int stream = tile / TilesPerStream;
            int quarter = tile % TilesPerStream;
            ReadOnlySpan<byte> planar = unpackedStreams.Slice(
                stream * StreamBytes + quarter * LinearPlanar4bpp.TileBytes,
                LinearPlanar4bpp.TileBytes);
            LinearPlanar4bpp.DecodeTile(planar, flipHorizontal: false, flipVertical: false)
                .CopyTo(tiles, tile * LinearPlanar4bpp.TilePixels);
        }

        return tiles;
    }

    public static byte[] DecodeTileWord(ReadOnlySpan<byte> decodedTiles, ushort tileWord)
    {
        int tileId = tileWord & TileMask;
        if ((uint)tileId >= TileCount)
        {
            throw new InvalidDataException($"Occupancy tile id {tileId} is outside the CHR.");
        }

        byte[] pixels = decodedTiles
            .Slice(tileId * LinearPlanar4bpp.TilePixels, LinearPlanar4bpp.TilePixels)
            .ToArray();
        bool flipH = (tileWord & FlipHorizontal) != 0;
        bool flipV = (tileWord & FlipVertical) != 0;
        if (!flipH && !flipV)
        {
            return pixels;
        }

        byte[] flipped = new byte[LinearPlanar4bpp.TilePixels];
        for (int y = 0; y < LinearPlanar4bpp.TileHeight; y++)
        {
            int sourceY = flipV ? LinearPlanar4bpp.TileHeight - 1 - y : y;
            for (int x = 0; x < LinearPlanar4bpp.TileWidth; x++)
            {
                int sourceX = flipH ? LinearPlanar4bpp.TileWidth - 1 - x : x;
                flipped[y * LinearPlanar4bpp.TileWidth + x] =
                    pixels[sourceY * LinearPlanar4bpp.TileWidth + sourceX];
            }
        }

        return flipped;
    }
}
