namespace Shadowrun.Assets.Catalog;

public sealed record TextLinesAsset(
    int Count,
    IReadOnlyList<TextLineAsset> Lines);

public sealed record TextLineAsset(int Index, string Text);

public sealed record KeywordsAsset(
    int Count,
    IReadOnlyList<string> Names);

public sealed record TextNumbersAsset(
    int Count,
    IReadOnlyList<string> Texts);
