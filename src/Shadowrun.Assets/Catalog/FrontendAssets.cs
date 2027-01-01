using Shadowrun.Assets.Frontend;
using Shadowrun.Assets.Graphics;
using Shadowrun.Core.Frontend;

namespace Shadowrun.Assets.Catalog;

public sealed record FrontendAsset(
    IReadOnlyList<FrontendListAsset> Lists,
    IReadOnlyList<FrontendStreamAsset> Streams,
    IReadOnlyList<string> IntroLines,
    IReadOnlyList<IReadOnlyList<string>> CreditsPages,
    FrontendMenuTexts MenuTexts,
    IReadOnlyList<int> IntroMap,
    IReadOnlyList<int> CreditsMap,
    FrontendPictureStreams Pictures,
    TitleFireTable Fires);

public sealed record FrontendListAsset(
    string Name,
    IReadOnlyList<CutsceneCommandAsset> Commands);

public sealed record FrontendStreamAsset(string File, int Size);

public sealed record PaletteCyclesAsset(
    int Count,
    IReadOnlyList<PaletteCycleAsset> Cycles);

public sealed record PaletteCycleAsset(
    byte Palette,
    ushort FirstColor,
    ushort Length,
    ushort Speed,
    ushort Steps,
    IReadOnlyList<byte> Colors);

public sealed record MatrixSceneAsset(
    IReadOnlyList<CutsceneCommandAsset> Commands,
    IReadOnlyList<FrontendStreamAsset> Streams);

public static class FrontendAssetMaps
{
    public static FrontendAsset ToAsset(
        FrontendCatalogRecord catalog,
        IReadOnlyList<FrontendStreamAsset> streams) =>
        new(
            catalog.Lists.Select(list => new FrontendListAsset(
                list.Name,
                list.List.Commands.Select(command => new CutsceneCommandAsset(
                    command.Opcode,
                    command.StreamIndex,
                    command.VramWord,
                    command.PaletteStart,
                    command.Palette,
                    command.Register,
                    command.Value)).ToArray())).ToArray(),
            streams,
            catalog.IntroLines,
            catalog.CreditsPages,
            catalog.MenuTexts,
            catalog.IntroMap.Select(word => (int)word).ToArray(),
            catalog.CreditsMap.Select(word => (int)word).ToArray(),
            catalog.Pictures,
            catalog.Fires);

    public static PaletteCyclesAsset ToAsset(IReadOnlyList<PaletteCycleRecord> cycles) =>
        new(cycles.Count, cycles.Select(cycle => new PaletteCycleAsset(
            cycle.Palette,
            cycle.FirstColor,
            cycle.Length,
            cycle.Speed,
            cycle.Steps,
            cycle.Colors)).ToArray());
}
