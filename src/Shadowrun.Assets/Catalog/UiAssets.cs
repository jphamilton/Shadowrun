namespace Shadowrun.Assets.Catalog;

public sealed record FontAsset(
    int GlyphCount,
    IReadOnlyList<IReadOnlyList<byte>> Glyphs,
    IReadOnlyList<byte> Widths,
    IReadOnlyList<string> Palette);

public sealed record WindowStyleAsset(
    IReadOnlyList<IReadOnlyList<byte>> Tiles,
    IReadOnlyList<string> MenuPalette,
    IReadOnlyList<string> SpeechPalette,
    IReadOnlyList<string> MessagePalette,
    IReadOnlyList<string> StyleColors);

public sealed record PortraitsAsset(
    int Count,
    int PixelSize,
    IReadOnlyList<PortraitAsset> Portraits);

public sealed record PortraitAsset(
    int Pointer,
    IReadOnlyList<string> Colors,
    int PixelOffset);
