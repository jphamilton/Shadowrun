using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Matrix;

namespace Shadowrun.Assets.Catalog;

public sealed record MatrixAsset(
    int SystemCount,
    int TextCount,
    IReadOnlyList<MatrixMapAsset> Systems,
    IReadOnlyList<string> Texts,
    IReadOnlyList<int> LoginTexts,
    IReadOnlyList<int> CharacterMap,
    IReadOnlyList<int> FarMap,
    MatrixSceneAsset Scene);

public sealed record MatrixMapAsset(
    int System,
    int StartColumn,
    int StartRow,
    IReadOnlyList<int> Tiles,
    IReadOnlyList<int> Palettes);

public static class MatrixAssetMaps
{
    public static MatrixAsset ToAsset(MatrixCatalogRecord catalog, MatrixSceneAsset scene) =>
        new(
            catalog.Systems.Count,
            catalog.Texts.Count,
            catalog.Systems.Select(map => new MatrixMapAsset(
                map.System,
                map.StartColumn,
                map.StartRow,
                map.Tiles.Select(tile => (int)tile).ToArray(),
                map.Palettes.Select(palette => (int)palette).ToArray())).ToArray(),
            catalog.Texts,
            catalog.LoginTexts,
            catalog.CharacterMap.Select(word => (int)word).ToArray(),
            catalog.FarMap.Select(word => (int)word).ToArray(),
            scene);

    public static MatrixCatalogRecord FromAsset(MatrixAsset asset)
    {
        if (asset.SystemCount != asset.Systems.Count || asset.Systems.Count != MatrixRom.SystemCount)
        {
            throw new InvalidDataException("Matrix system count does not match the stored maps.");
        }

        if (asset.TextCount != asset.Texts.Count || asset.Texts.Count != MatrixRom.TextCount)
        {
            throw new InvalidDataException("Matrix text count does not match the stored texts.");
        }

        if (asset.LoginTexts.Count != MatrixRom.LoginCount)
        {
            throw new InvalidDataException("Matrix login list count does not match.");
        }

        if (asset.CharacterMap.Count != MatrixRom.CharacterMapWords
            || asset.FarMap.Count != MatrixRom.FarMapWords)
        {
            throw new InvalidDataException("Matrix character and far maps do not match the documented USA sizes.");
        }

        return new MatrixCatalogRecord(
            asset.Systems.Select(map => new MatrixMapRecord(
                map.System,
                map.StartColumn,
                map.StartRow,
                map.Tiles.Select(tile => (ushort)tile).ToArray(),
                map.Palettes.Select(palette => (byte)palette).ToArray())).ToArray(),
            asset.Texts,
            asset.LoginTexts,
            asset.CharacterMap.Select(word => (ushort)word).ToArray(),
            asset.FarMap.Select(word => (ushort)word).ToArray(),
            new SceneListRecord(
                MatrixRom.SceneBank,
                MatrixRom.SceneAddress,
                asset.Scene.Commands.Select(command => new SceneListCommandRecord(
                    command.Opcode,
                    command.StreamIndex,
                    command.VramWord,
                    command.PaletteStart,
                    command.Palette,
                    command.Register,
                    command.Value)).ToArray()),
            []);
    }
}
