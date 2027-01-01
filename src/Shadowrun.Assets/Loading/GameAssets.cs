using Shadowrun.Assets.Audio;
using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Frontend;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Matrix;
using Shadowrun.Assets.Scripts;
using Shadowrun.Assets.Text;
using Shadowrun.Assets.World;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.World;

namespace Shadowrun.Assets.Loading;

public sealed class GameAssets
{
    public AssetManifest Manifest { get; }
    public IReadOnlyList<string> Lines { get; }
    public IReadOnlyList<string> Keywords { get; }
    public IReadOnlyList<string> TextNumbers { get; }
    public IReadOnlyList<ConversationDialogAsset> Dialogs { get; }
    public byte[] MagicShopDrawing { get; }
    public byte[] MorgueDrawing { get; }
    public byte[] NewGameObjectPool { get; }
    public SaveSchemaAsset SaveSchema { get; }
    public byte[] OccupancyTiles { get; }
    public IReadOnlyList<TilesetRecord> Tilesets { get; }
    public IReadOnlyList<ushort[]> Palettes { get; }
    public IReadOnlyList<DrawingRecord> Drawings { get; }
    public DrawingRecord MagicShop { get; }
    public DrawingRecord Morgue { get; }
    public LocationCatalog Locations { get; }
    public IReadOnlyList<ObjectTypeRecord> ObjectTypes { get; }
    public IReadOnlyList<ObjectGraphicRecord> ObjectGraphics { get; }
    public IReadOnlyList<ActorRecord> Actors { get; }
    public IReadOnlyList<KindRecord> Kinds { get; }
    public byte[] WaveTable { get; }
    public IReadOnlyList<ScriptRecord> Scripts { get; }
    public MatrixCatalogRecord Matrix { get; }
    public SoundCatalogRecord Sound { get; }
    public FontAsset Font { get; }
    public WindowStyleAsset WindowStyle { get; }
    public PortraitsAsset Portraits { get; }
    public byte[] PortraitPixels { get; }
    public IReadOnlyList<KindActions> KindActions { get; }
    public IReadOnlyList<IReadOnlyList<ActionTiming>> ActionTimings { get; }
    public IReadOnlyList<ActorPictureRecord> ActorPictures { get; }
    public byte[] ActorParts { get; }
    public IReadOnlyList<ushort[]> ObjPalettes { get; }
    public byte[] PointerPictures { get; }
    public CutsceneCatalog Cutscenes { get; }
    public CutscenesAsset CutsceneLists { get; }
    public IReadOnlyList<byte[]> CutsceneStreams { get; }
    public FrontendAsset Frontend { get; }
    public IReadOnlyList<byte[]> FrontendStreams { get; }
    public PaletteCyclesAsset PaletteCycles { get; }
    public IReadOnlyList<byte[]> MatrixSceneStreams { get; }

    private GameAssets(
        AssetManifest manifest,
        IReadOnlyList<string> lines,
        IReadOnlyList<string> keywords,
        IReadOnlyList<string> textNumbers,
        IReadOnlyList<ConversationDialogAsset> dialogs,
        byte[] magicShopDrawing,
        byte[] morgueDrawing,
        byte[] newGameObjectPool,
        SaveSchemaAsset saveSchema,
        byte[] occupancyTiles,
        IReadOnlyList<TilesetRecord> tilesets,
        IReadOnlyList<ushort[]> palettes,
        IReadOnlyList<DrawingRecord> drawings,
        LocationCatalog locations,
        IReadOnlyList<ObjectTypeRecord> objectTypes,
        IReadOnlyList<ObjectGraphicRecord> objectGraphics,
        IReadOnlyList<ActorRecord> actors,
        IReadOnlyList<KindRecord> kinds,
        byte[] waveTable,
        IReadOnlyList<ScriptRecord> scripts,
        MatrixCatalogRecord matrix,
        SoundCatalogRecord sound,
        FontAsset font,
        WindowStyleAsset windowStyle,
        PortraitsAsset portraits,
        byte[] portraitPixels,
        IReadOnlyList<KindActions> kindActions,
        IReadOnlyList<ActorPictureRecord> actorPictures,
        byte[] actorParts,
        IReadOnlyList<ushort[]> objPalettes,
        byte[] pointerPictures,
        CutsceneCatalog cutscenes,
        CutscenesAsset cutsceneLists,
        IReadOnlyList<byte[]> cutsceneStreams,
        FrontendAsset frontend,
        IReadOnlyList<byte[]> frontendStreams,
        PaletteCyclesAsset paletteCycles,
        IReadOnlyList<byte[]> matrixSceneStreams)
    {
        Manifest = manifest;
        Lines = lines;
        Keywords = keywords;
        TextNumbers = textNumbers;
        Dialogs = dialogs;
        MagicShopDrawing = magicShopDrawing;
        MorgueDrawing = morgueDrawing;
        NewGameObjectPool = newGameObjectPool;
        SaveSchema = saveSchema;
        OccupancyTiles = occupancyTiles;
        Tilesets = tilesets;
        Palettes = palettes;
        Drawings = drawings;
        MagicShop = drawings[DrawingRom.MagicShopIndex];
        Morgue = drawings[DrawingRom.MorgueIndex];
        Locations = locations;
        ObjectTypes = objectTypes;
        ObjectGraphics = objectGraphics;
        Actors = actors;
        Kinds = kinds;
        WaveTable = waveTable;
        Scripts = scripts;
        Matrix = matrix;
        Sound = sound;
        Font = font;
        WindowStyle = windowStyle;
        Portraits = portraits;
        PortraitPixels = portraitPixels;
        KindActions = kindActions;
        ActionTimings = kindActions.Select(kind =>
            (IReadOnlyList<ActionTiming>)kind.Actions.Select(action =>
                ActionTiming.FromExtracted(action.Speed, action.FrameCount, action.Loop)).ToArray()).ToArray();
        ActorPictures = actorPictures;
        ActorParts = actorParts;
        ObjPalettes = objPalettes;
        PointerPictures = pointerPictures;
        Cutscenes = cutscenes;
        CutsceneLists = cutsceneLists;
        CutsceneStreams = cutsceneStreams;
        Frontend = frontend;
        FrontendStreams = frontendStreams;
        PaletteCycles = paletteCycles;
        MatrixSceneStreams = matrixSceneStreams;
        _picturesById = actorPictures.ToDictionary(picture => picture.Id);
    }

    private readonly Dictionary<ushort, ActorPictureRecord> _picturesById;

    public static GameAssets Load(string? assetsDirectory = null)
    {
        string root = assetsDirectory ?? AssetPaths.FindAssetsDirectory();
        AssetManifest manifest = AssetJson.Read<AssetManifest>(Path.Combine(root, AssetPaths.ManifestFileName));
        if (!string.Equals(manifest.Format, Extract.AssetExtractor.Format, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Unsupported asset format '{manifest.Format}'.");
        }

        TextLinesAsset lines = AssetJson.Read<TextLinesAsset>(Path.Combine(root, manifest.Files.Lines));
        KeywordsAsset keywords = AssetJson.Read<KeywordsAsset>(Path.Combine(root, manifest.Files.Keywords));
        TextNumbersAsset textNumbers = AssetJson.Read<TextNumbersAsset>(Path.Combine(root, manifest.Files.TextNumbers));
        ConversationDialogsAsset dialogs = AssetJson.Read<ConversationDialogsAsset>(Path.Combine(root, manifest.Files.Dialogs));
        byte[] magicShop = File.ReadAllBytes(Path.Combine(root, manifest.Files.MagicShopDrawing));
        byte[] morgueBytes = File.ReadAllBytes(Path.Combine(root, manifest.Files.MorgueDrawing));
        byte[] objectPool = File.ReadAllBytes(Path.Combine(root, manifest.Files.NewGameObjectPool));
        SaveSchemaAsset schema = AssetJson.Read<SaveSchemaAsset>(Path.Combine(root, manifest.Files.SaveSchema));
        byte[] occupancyTiles = File.ReadAllBytes(Path.Combine(root, manifest.Files.OccupancyTiles));
        TilesetRecord[] tilesets = GraphicsAssetMaps.FromAsset(
            AssetJson.Read<TilesetsAsset>(Path.Combine(root, manifest.Files.Tilesets)));
        ushort[][] palettes = GraphicsAssetMaps.FromAsset(
            AssetJson.Read<PalettesAsset>(Path.Combine(root, manifest.Files.Palettes)));
        DrawingRecord[] drawings = GraphicsAssetMaps.FromAsset(
            AssetJson.Read<DrawingsAsset>(Path.Combine(root, manifest.Files.Drawings)));
        if (drawings.Length != DrawingRom.Count)
        {
            throw new InvalidDataException($"Expected {DrawingRom.Count} drawings, found {drawings.Length}.");
        }
        LocationCatalog locations = WorldAssetMaps.FromAsset(
            AssetJson.Read<LocationsAsset>(Path.Combine(root, manifest.Files.Locations)));
        ObjectTypeRecord[] objectTypes = WorldAssetMaps.FromAsset(
            AssetJson.Read<ObjectTypesAsset>(Path.Combine(root, manifest.Files.ObjectTypes)));
        ObjectGraphicRecord[] objectGraphics = WorldAssetMaps.FromAsset(
            AssetJson.Read<ObjectGraphicsAsset>(Path.Combine(root, manifest.Files.ObjectGraphics)));
        ActorRecord[] actors = WorldAssetMaps.FromAsset(
            AssetJson.Read<ActorsAsset>(Path.Combine(root, manifest.Files.Actors)));
        KindRecord[] kinds = WorldAssetMaps.FromAsset(
            AssetJson.Read<KindsAsset>(Path.Combine(root, manifest.Files.Kinds)));
        byte[] waveTable = File.ReadAllBytes(Path.Combine(root, manifest.Files.WaveTable));
        if (waveTable.Length != WaveTableRom.Length)
        {
            throw new InvalidDataException($"Expected {WaveTableRom.Length} wave-table bytes, found {waveTable.Length}.");
        }

        ScriptRecord[] scripts = ScriptAssetMaps.FromAsset(
            AssetJson.Read<ScriptsAsset>(Path.Combine(root, manifest.Files.Scripts)));
        MatrixCatalogRecord matrix = MatrixAssetMaps.FromAsset(
            AssetJson.Read<MatrixAsset>(Path.Combine(root, manifest.Files.Matrix)));
        byte[] packedSamples = File.ReadAllBytes(Path.Combine(root, manifest.Files.Samples));
        SoundCatalogRecord sound = SoundAssetMaps.FromAsset(
            AssetJson.Read<SoundAsset>(Path.Combine(root, manifest.Files.Sound)),
            packedSamples);
        FontAsset font = AssetJson.Read<FontAsset>(Path.Combine(root, manifest.Files.Font));
        WindowStyleAsset windowStyle = AssetJson.Read<WindowStyleAsset>(Path.Combine(root, manifest.Files.WindowStyles));
        PortraitsAsset portraits = AssetJson.Read<PortraitsAsset>(Path.Combine(root, manifest.Files.Portraits));
        byte[] portraitPixels = File.ReadAllBytes(Path.Combine(root, manifest.Files.PortraitPixels));
        KindActions[] kindActions = ActorGraphicsAssetMaps.FromAsset(
            AssetJson.Read<ActionsAsset>(Path.Combine(root, manifest.Files.Actions)));
        ActorPictureRecord[] actorPictures = ActorGraphicsAssetMaps.FromAsset(
            AssetJson.Read<ActorPicturesAsset>(Path.Combine(root, manifest.Files.ActorPictures)));
        byte[] actorParts = File.ReadAllBytes(Path.Combine(root, manifest.Files.ActorParts));
        ushort[][] objPalettes = GraphicsAssetMaps.FromAsset(
            AssetJson.Read<PalettesAsset>(Path.Combine(root, manifest.Files.ObjPalettes)));
        byte[] pointerPictures = File.ReadAllBytes(Path.Combine(root, manifest.Files.PointerPictures));
        if (pointerPictures.Length != PointerPictureRom.Count * PointerPictureRom.PicturePixels)
        {
            throw new InvalidDataException($"Unexpected pointer picture size {pointerPictures.Length}.");
        }

        if (lines.Count != lines.Lines.Count)
        {
            throw new InvalidDataException("Text line count does not match the stored lines.");
        }

        if (keywords.Count != keywords.Names.Count)
        {
            throw new InvalidDataException("Keyword count does not match the stored names.");
        }

        if (textNumbers.Count != TextNumberRom.Count || textNumbers.Texts.Count != TextNumberRom.Count)
        {
            throw new InvalidDataException($"Expected {TextNumberRom.Count} text numbers, found {textNumbers.Texts.Count}.");
        }

        if (dialogs.DialogCount != dialogs.Dialogs.Count)
        {
            throw new InvalidDataException("Dialog count does not match the stored dialogs.");
        }

        if (occupancyTiles.Length != OccupancyChr.TileCount * LinearPlanar4bpp.TilePixels)
        {
            throw new InvalidDataException("Occupancy tile sheet size does not match 6144 decoded 8×8 tiles.");
        }

        if (actors.Length != ActorRom.Count)
        {
            throw new InvalidDataException($"Expected {ActorRom.Count} actors, found {actors.Length}.");
        }

        if (kinds.Length != KindRom.Count)
        {
            throw new InvalidDataException($"Expected {KindRom.Count} kinds, found {kinds.Length}.");
        }

        if (scripts.Length != ScriptRom.Count)
        {
            throw new InvalidDataException($"Expected {ScriptRom.Count} scripts, found {scripts.Length}.");
        }

        if (font.GlyphCount != FontRom.GlyphCount || font.Glyphs.Count != FontRom.GlyphCount)
        {
            throw new InvalidDataException($"Expected {FontRom.GlyphCount} font glyphs, found {font.Glyphs.Count}.");
        }

        if (font.Widths.Count != FontRom.WidthCount)
        {
            throw new InvalidDataException($"Expected {FontRom.WidthCount} font widths, found {font.Widths.Count}.");
        }

        if (portraits.Count != portraits.Portraits.Count)
        {
            throw new InvalidDataException("Portrait count does not match the stored portraits.");
        }

        if (portraitPixels.Length != portraits.Count * PortraitRom.PixelSize * PortraitRom.PixelSize)
        {
            throw new InvalidDataException("Portrait pixel sheet size does not match the portrait records.");
        }

        if (kindActions.Length != ActionRom.KindCount)
        {
            throw new InvalidDataException($"Expected {ActionRom.KindCount} action lists, found {kindActions.Length}.");
        }

        if (actorPictures.Length != PictureRom.ExpectedPictureCount)
        {
            throw new InvalidDataException(
                $"Expected {PictureRom.ExpectedPictureCount} actor pictures, found {actorPictures.Length}.");
        }

        if (actorParts.Length == 0 || actorParts.Length % SnesObjChr.PartPixels != 0)
        {
            throw new InvalidDataException("Actor part sheet size is not a multiple of 16×16.");
        }

        if (objPalettes.Length != ObjPaletteRom.RowCount)
        {
            throw new InvalidDataException($"Expected {ObjPaletteRom.RowCount} OBJ palette rows, found {objPalettes.Length}.");
        }

        CutscenesAsset cutsceneAsset = AssetJson.Read<CutscenesAsset>(Path.Combine(root, manifest.Files.Cutscenes));
        var streams = new byte[cutsceneAsset.Streams.Count][];
        for (int i = 0; i < cutsceneAsset.Streams.Count; i++)
        {
            streams[i] = File.ReadAllBytes(Path.Combine(root, cutsceneAsset.Streams[i].File));
            if (streams[i].Length != cutsceneAsset.Streams[i].Size)
            {
                throw new InvalidDataException($"Cutscene stream {i} size does not match the catalog.");
            }
        }

        var scenes = cutsceneAsset.Scenes.Select(scene => new CutsceneScene(
            scene.Index,
            scene.Commands.Select(command => new CutsceneCommand(command.Opcode, command.StreamIndex)).ToArray(),
            scene.HoldFrames,
            scene.EndFrames)).ToArray();
        if (scenes.Length != CutsceneCatalog.SceneCount)
        {
            throw new InvalidDataException($"Expected {CutsceneCatalog.SceneCount} cutscenes, found {scenes.Length}.");
        }

        FrontendAsset frontend = AssetJson.Read<FrontendAsset>(Path.Combine(root, manifest.Files.Frontend));
        byte[][] frontendStreams = ReadStreams(root, frontend.Streams, "Frontend");
        PaletteCyclesAsset paletteCycles = AssetJson.Read<PaletteCyclesAsset>(
            Path.Combine(root, manifest.Files.PaletteCycles));
        if (paletteCycles.Count != PaletteCycleRom.Count || paletteCycles.Cycles.Count != PaletteCycleRom.Count)
        {
            throw new InvalidDataException($"Expected {PaletteCycleRom.Count} palette cycles, found {paletteCycles.Cycles.Count}.");
        }

        MatrixSceneAsset matrixScene = AssetJson.Read<MatrixSceneAsset>(Path.Combine(root, manifest.Files.MatrixScene));
        byte[][] matrixSceneStreams = ReadStreams(root, matrixScene.Streams, "Matrix scene");
        if (frontend.IntroLines.Count != FrontendRom.IntroLineCount
            || frontend.CreditsPages.Count != FrontendRom.CreditsPageCount
            || frontend.Lists.Count != FrontendRom.Lists.Length)
        {
            throw new InvalidDataException("Frontend catalog does not match the documented USA counts.");
        }

        return new GameAssets(
            manifest,
            lines.Lines.Select(line => line.Text).ToArray(),
            keywords.Names,
            textNumbers.Texts,
            dialogs.Dialogs,
            magicShop,
            morgueBytes,
            objectPool,
            schema,
            occupancyTiles,
            tilesets,
            palettes,
            drawings,
            locations,
            objectTypes,
            objectGraphics,
            actors,
            kinds,
            waveTable,
            scripts,
            matrix,
            sound,
            font,
            windowStyle,
            portraits,
            portraitPixels,
            kindActions,
            actorPictures,
            actorParts,
            objPalettes,
            pointerPictures,
            new CutsceneCatalog(scenes),
            cutsceneAsset,
            streams,
            frontend,
            frontendStreams,
            paletteCycles,
            matrixSceneStreams);
    }

    private static byte[][] ReadStreams(string root, IReadOnlyList<FrontendStreamAsset> streams, string name)
    {
        var data = new byte[streams.Count][];
        for (int i = 0; i < streams.Count; i++)
        {
            data[i] = File.ReadAllBytes(Path.Combine(root, streams[i].File));
            if (data[i].Length != streams[i].Size)
            {
                throw new InvalidDataException($"{name} stream {i} size does not match the catalog.");
            }
        }

        return data;
    }

    public bool TryGetActorFrame(int kind, int action, int facing, out ActorPictureRecord picture, out byte palette) =>
        TryGetActorFrame(kind, action, facing, 0, out picture, out palette);

    public bool TryGetActorFrame(
        int kind,
        int action,
        int facing,
        int frame,
        out ActorPictureRecord picture,
        out byte palette)
    {
        picture = null!;
        palette = 0;
        if ((uint)kind >= (uint)KindActions.Count || (uint)facing >= ActionRom.DirectionCount)
        {
            return false;
        }

        IReadOnlyList<ActionRecord> actions = KindActions[kind].Actions;
        if (actions.Count == 0)
        {
            return false;
        }

        int actionIndex = (uint)action < (uint)actions.Count ? action : 0;
        ActionRecord record = actions[actionIndex];
        ActionDirection? direction = record.Directions[facing];
        if (direction is null || (uint)frame >= (uint)direction.Frames.Count)
        {
            return false;
        }

        if (!_picturesById.TryGetValue(direction.Frames[frame], out ActorPictureRecord? found))
        {
            return false;
        }

        picture = found;
        palette = record.Palette;
        return true;
    }

    public ActorImage ComposeActor(ActorPictureRecord picture, byte palette)
    {
        if (palette >= ObjPalettes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(palette), palette, "OBJ palette row is outside the table.");
        }

        return ActorSprite.Compose(picture, ActorParts, ObjPalettes[palette]);
    }

    public FloorImage ComposeCutscene(int scene, bool mirrored = false)
    {
        if ((uint)scene >= (uint)CutsceneLists.Scenes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(scene), scene, "Cutscene index is outside the USA list table.");
        }

        return CutsceneComposer.Compose(CutsceneLists.Scenes[scene], CutsceneStreams, mirrored);
    }

    public PortraitAsset GetPortrait(int pointer)
    {
        PortraitAsset? portrait = Portraits.Portraits.FirstOrDefault(entry => entry.Pointer == pointer);
        if (portrait is null)
        {
            throw new ArgumentOutOfRangeException(nameof(pointer), pointer, "Portrait pointer is outside the extracted records.");
        }

        return portrait;
    }

    public ReadOnlySpan<byte> PortraitPixelsFor(int pointer)
    {
        PortraitAsset portrait = GetPortrait(pointer);
        return PortraitPixels.AsSpan(portrait.PixelOffset, PortraitRom.PixelSize * PortraitRom.PixelSize);
    }

    public ScriptRecord GetScript(int index)
    {
        if ((uint)index >= (uint)Scripts.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Script index is outside the script table.");
        }

        return Scripts[index];
    }

    public ConversationDialogAsset GetDialog(int index)
    {
        if ((uint)index >= (uint)Dialogs.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Dialog index is outside the conversation table.");
        }

        return Dialogs[index];
    }

    public FloorImage ComposeMagicShopFloor() =>
        FloorComposer.Compose(MagicShop, Tilesets[MagicShop.Tileset], OccupancyTiles, Palettes);

    public FloorScene ComposeMagicShopScene() =>
        FloorComposer.ComposeScene(
            MagicShop,
            Tilesets[MagicShop.Tileset],
            OccupancyTiles,
            Palettes,
            types: ObjectTypes,
            graphics: ObjectGraphics);

    public FloorImage ComposeMorgueFloor() =>
        FloorComposer.Compose(
            Morgue,
            Tilesets[Morgue.Tileset],
            OccupancyTiles,
            Palettes,
            FloorComposer.MorgueViewX,
            FloorComposer.MorgueViewY);

    public FloorScene ComposeMorgueScene() =>
        FloorComposer.ComposeScene(
            Morgue,
            Tilesets[Morgue.Tileset],
            OccupancyTiles,
            Palettes,
            FloorComposer.MorgueViewX,
            FloorComposer.MorgueViewY,
            ObjectTypes,
            ObjectGraphics);

    public FloorImage ComposeMorgueMap() =>
        FloorComposer.ComposeMap(
            Morgue,
            Tilesets[Morgue.Tileset],
            OccupancyTiles,
            Palettes,
            ObjectTypes,
            ObjectGraphics);

    public LocationHeader GetLocation(int locationId) => LocationRom.HeaderFor(Locations, locationId);

    public DrawingRecord GetDrawing(int drawingIndex)
    {
        if ((uint)drawingIndex >= (uint)Drawings.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(drawingIndex), drawingIndex, "Drawing index is outside the table.");
        }

        return Drawings[drawingIndex];
    }

    public DrawingRecord GetLocationDrawing(int locationId) => GetDrawing(GetLocation(locationId).Drawing);

    public SceneryCycleMap ComposeLocationCycles(int locationId)
    {
        DrawingRecord drawing = GetLocationDrawing(locationId);
        TilesetRecord tileset = Tilesets[drawing.Tileset];
        PaletteCycleAsset[] cycles = SceneryCycleMap.Find(
            drawing,
            tileset,
            ObjectTypes,
            ObjectGraphics,
            PaletteCycles.Cycles,
            ColourCycles.MaxCycles);
        return SceneryCycleMap.Create(
            drawing,
            tileset,
            OccupancyTiles,
            Palettes.Count,
            ObjectTypes,
            ObjectGraphics,
            cycles);
    }

    /// <summary>The scenery of a location that can hide its objects.</summary>
    public SceneryCover ComposeLocationCover(int locationId) =>
        FurniturePainter.Cover(GetLocationDrawing(locationId), ObjectTypes, ObjectGraphics, OccupancyTiles, Palettes);

    public ObjectPicture? PictureOf(PlacedObject obj) =>
        TryGetActorFrame(obj.Kind, obj.Action, obj.Facing, obj.AnimFrame, out ActorPictureRecord picture, out _)
            ? picture.Layout
            : null;

    public FloorImage ComposeLocationMap(int locationId)
    {
        DrawingRecord drawing = GetLocationDrawing(locationId);
        return FloorComposer.ComposeMap(
            drawing,
            Tilesets[drawing.Tileset],
            OccupancyTiles,
            Palettes,
            ObjectTypes,
            ObjectGraphics);
    }
}
