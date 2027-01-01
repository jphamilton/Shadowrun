namespace Shadowrun.Assets;

public static class AssetPaths
{
    public const string ManifestFileName = "manifest.json";
    public const string LinesRelativePath = "text/lines.json";
    public const string KeywordsRelativePath = "text/keywords.json";
    public const string TextNumbersRelativePath = "text/text-numbers.json";
    public const string DialogsRelativePath = "conversations/dialogs.json";
    public const string MagicShopDrawingRelativePath = "blocks/magic-shop-drawing.bin";
    public const string MorgueDrawingRelativePath = "blocks/morgue-drawing.bin";
    public const string NewGameObjectPoolRelativePath = "blocks/new-game-object-pool.bin";
    public const string SaveSchemaRelativePath = "save/schema.json";
    public const string OccupancyTilesRelativePath = "graphics/occupancy-tiles.bin";
    public const string TilesetsRelativePath = "graphics/tilesets.json";
    public const string PalettesRelativePath = "graphics/palettes.json";
    public const string DrawingsRelativePath = "drawings/drawings.json";
    public const string LocationsRelativePath = "locations/locations.json";
    public const string ObjectTypesRelativePath = "graphics/object-types.json";
    public const string ObjectGraphicsRelativePath = "graphics/object-graphics.json";
    public const string ActorsRelativePath = "world/actors.json";
    public const string KindsRelativePath = "world/kinds.json";
    public const string WaveTableRelativePath = "world/wave-table.bin";
    public const string ScriptsRelativePath = "scripts/scripts.json";
    public const string MatrixRelativePath = "matrix/matrix.json";
    public const string SoundRelativePath = "audio/sound.json";
    public const string SamplesRelativePath = "audio/samples.bin";
    public const string FontRelativePath = "graphics/font.json";
    public const string WindowStylesRelativePath = "graphics/window-styles.json";
    public const string PortraitsRelativePath = "graphics/portraits.json";
    public const string PortraitPixelsRelativePath = "graphics/portraits.bin";
    public const string ActionsRelativePath = "world/actions.json";
    public const string ActorPicturesRelativePath = "graphics/actor-pictures.json";
    public const string ActorPartsRelativePath = "graphics/actor-parts.bin";
    public const string PointerPicturesRelativePath = "graphics/pointer-pictures.bin";
    public const string ObjPalettesRelativePath = "graphics/obj-palettes.json";
    public const string CutscenesRelativePath = "cutscenes/cutscenes.json";
    public const string CutsceneStreamsRelativeDirectory = "cutscenes/streams";
    public const string FrontendRelativePath = "frontend/frontend.json";
    public const string FrontendStreamsRelativeDirectory = "frontend/streams";
    public const string PaletteCyclesRelativePath = "graphics/palette-cycles.json";
    public const string MatrixSceneRelativePath = "matrix/scene.json";
    public const string MatrixSceneStreamsRelativeDirectory = "matrix/streams";

    public static string FindRepositoryRoot(string? startDirectory = null)
    {
        DirectoryInfo? directory = new(startDirectory ?? AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Shadowrun.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the repository root (Shadowrun.slnx).");
    }

    public static string FindAssetsDirectory(string? startDirectory = null)
    {
        DirectoryInfo? directory = new(startDirectory ?? AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "assets");
            if (File.Exists(Path.Combine(candidate, ManifestFileName)))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "assets/manifest.json was not found. Put the USA ROM in rom/ and run: dotnet run --project src/Shadowrun.Assets");
    }

    public static string RepositoryAssetsDirectory(string? startDirectory = null) =>
        Path.Combine(FindRepositoryRoot(startDirectory), "assets");
}
