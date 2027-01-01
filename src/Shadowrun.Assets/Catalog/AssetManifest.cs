namespace Shadowrun.Assets.Catalog;

public sealed record AssetManifest(
    string Format,
    string SourceRom,
    int SourceRomSize,
    AssetManifestFiles Files,
    AssetManifestBlocks Blocks);

public sealed record AssetManifestFiles(
    string Lines,
    string Keywords,
    string TextNumbers,
    string Dialogs,
    string MagicShopDrawing,
    string MorgueDrawing,
    string NewGameObjectPool,
    string SaveSchema,
    string OccupancyTiles,
    string Tilesets,
    string Palettes,
    string Drawings,
    string Locations,
    string ObjectTypes,
    string ObjectGraphics,
    string Actors,
    string Kinds,
    string WaveTable,
    string Scripts,
    string Matrix,
    string Sound,
    string Samples,
    string Font,
    string WindowStyles,
    string Portraits,
    string PortraitPixels,
    string Actions,
    string ActorPictures,
    string ActorParts,
    string ObjPalettes,
    string PointerPictures,
    string Cutscenes,
    string Frontend,
    string PaletteCycles,
    string MatrixScene);

public sealed record AssetManifestBlocks(
    AssetManifestBlock MagicShopDrawing,
    AssetManifestBlock MorgueDrawing,
    AssetManifestBlock NewGameObjectPool,
    AssetManifestBlock OccupancyTiles,
    AssetManifestBlock Samples,
    AssetManifestBlock PortraitPixels,
    AssetManifestBlock ActorParts);

public sealed record AssetManifestBlock(
    string File,
    int RomOffset,
    int Size,
    string Sha256);
