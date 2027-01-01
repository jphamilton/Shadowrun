namespace Shadowrun.Assets.Graphics;

public sealed record WindowStyleRecord(
    IReadOnlyList<byte[]> Tiles,
    IReadOnlyList<ushort> MenuPalette,
    IReadOnlyList<ushort> SpeechPalette,
    IReadOnlyList<ushort> MessagePalette,
    IReadOnlyList<ushort> StyleColors);

public static class WindowStyleRom
{
    public const int TileCount = 23;
    public const int TileBank = 0x95;
    public const int TileAddress = 0xF160;
    public const int ColorBank = 0x84;
    public const int ColorAddress = 0xFF5E;
    public const int StyleColorBytes = 6;

    public static WindowStyleRecord Read(ReadOnlySpan<byte> rom, FontRecord font)
    {
        int tilePc = UsaRom.ToPc(TileBank, TileAddress);
        var tiles = new byte[TileCount][];
        for (int tile = 0; tile < TileCount; tile++)
        {
            tiles[tile] = InterleavedPlanar2bpp.DecodeTile(
                rom.Slice(tilePc + tile * InterleavedPlanar2bpp.TileBytes, InterleavedPlanar2bpp.TileBytes));
        }

        if (font.Palette.Count < 12)
        {
            throw new InvalidDataException("Font palette is missing the menu, speech and message rows.");
        }

        int colorPc = UsaRom.ToPc(ColorBank, ColorAddress);
        var styleColors = new ushort[3];
        for (int i = 0; i < 3; i++)
        {
            styleColors[i] = SnesPalette.ReadWord(rom, colorPc + i * 2);
        }

        return new WindowStyleRecord(
            tiles,
            font.Palette.Take(4).ToArray(),
            font.Palette.Skip(4).Take(4).ToArray(),
            font.Palette.Skip(8).Take(4).ToArray(),
            styleColors);
    }
}
