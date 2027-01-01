using Shadowrun.Assets.Compression;

namespace Shadowrun.Assets.Graphics;

public sealed record PortraitRecord(
    int Pointer,
    IReadOnlyList<ushort> Colors,
    byte[] Pixels);

public static class PortraitRom
{
    public const int RecordBytes = 33;
    public const int ColorCount = 15;
    public const int StreamBytes = 2048;
    public const int TileCount = 64;
    public const int TilesPerSide = 8;
    public const int PixelSize = 64;

    public static PortraitRecord Read(ReadOnlySpan<byte> rom, int pointer)
    {
        int recordPc = ToPc(pointer);
        if (recordPc + RecordBytes > rom.Length)
        {
            throw new InvalidDataException($"Portrait record ${pointer:X6} is outside the ROM.");
        }

        int streamPointer = rom[recordPc] | (rom[recordPc + 1] << 8) | (rom[recordPc + 2] << 16);
        var colors = new ushort[ColorCount];
        for (int i = 0; i < ColorCount; i++)
        {
            colors[i] = SnesPalette.ReadWord(rom, recordPc + 3 + i * 2);
        }

        GolombLzBlock block = GolombLz.DecompressBlock(rom, ToPc(streamPointer));
        if (block.Data.Length != StreamBytes)
        {
            throw new InvalidDataException(
                $"Portrait stream ${streamPointer:X6} unpacked to {block.Data.Length} bytes, expected {StreamBytes}.");
        }

        return new PortraitRecord(pointer, colors, DecodePixels(block.Data));
    }

    public static int ToPc(int pointer)
    {
        int bank = (pointer >> 16) & 0xFF;
        int address = pointer & 0xFFFF;
        return UsaRom.ToPc(bank, address);
    }

    private static byte[] DecodePixels(ReadOnlySpan<byte> tiles)
    {
        byte[] pixels = new byte[PixelSize * PixelSize];
        for (int tile = 0; tile < TileCount; tile++)
        {
            SnesObjChr.DecodeTile(
                tiles.Slice(tile * SnesObjChr.TileBytes, SnesObjChr.TileBytes),
                pixels,
                PixelSize,
                destX: tile % TilesPerSide * 8,
                destY: tile / TilesPerSide * 8);
        }

        return pixels;
    }
}
