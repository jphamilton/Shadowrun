namespace Shadowrun.Assets.Graphics;

public sealed record FontRecord(
    IReadOnlyList<byte[]> Glyphs,
    IReadOnlyList<byte> Widths,
    IReadOnlyList<ushort> Palette);

public static class FontRom
{
    public const int GlyphCount = 142;
    public const int GlyphBytes = 8;
    public const int WidthCount = 128;
    public const int PaletteWords = 24;
    public const int GlyphBank = 0x95;
    public const int GlyphAddress = 0xF2D0;
    public const int WidthBank = 0x81;
    public const int WidthAddress = 0xABC8;
    public const int PaletteBank = 0x95;
    public const int PaletteAddress = 0xF140;

    public static FontRecord Read(ReadOnlySpan<byte> rom)
    {
        int glyphPc = UsaRom.ToPc(GlyphBank, GlyphAddress);
        int widthPc = UsaRom.ToPc(WidthBank, WidthAddress);
        int palettePc = UsaRom.ToPc(PaletteBank, PaletteAddress);
        var glyphs = new byte[GlyphCount][];
        for (int glyph = 0; glyph < GlyphCount; glyph++)
        {
            glyphs[glyph] = rom.Slice(glyphPc + glyph * GlyphBytes, GlyphBytes).ToArray();
        }

        byte[] widths = rom.Slice(widthPc, WidthCount).ToArray();
        var palette = new ushort[PaletteWords];
        for (int i = 0; i < PaletteWords; i++)
        {
            palette[i] = SnesPalette.ReadWord(rom, palettePc + i * 2);
        }

        return new FontRecord(glyphs, widths, palette);
    }
}
