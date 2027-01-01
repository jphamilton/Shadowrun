using System.Security.Cryptography;
using Shadowrun.Assets.Audio;
using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Compression;
using Shadowrun.Assets.Cutscene;
using Shadowrun.Assets.Frontend;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Matrix;
using Shadowrun.Assets.Scripts;
using Shadowrun.Assets.Text;
using Shadowrun.Assets.World;

namespace Shadowrun.Assets.Extract;

public static class AssetExtractor
{
    public const string Format = "shadowrun-assets-v1";
    public const int MagicShopDrawingOffset = 0x5F163;
    public const int MagicShopDrawingSize = 0x8D;
    public const string MagicShopDrawingSha256 = "05321e8c1d7322b65da8106c23e2114eedbbab4504b67347e61bdca5cd698d7d";
    public const int MorgueDrawingOffset = 0x5DEE2;
    public const int MorgueDrawingSize = 263;
    public const string MorgueDrawingSha256 = "68be13d611358c5b55dc952cc310363a7ba074b9443cf01a6e914489d12591c1";
    public const int NewGameObjectPoolOffset = 0x5FC42;
    public const int NewGameObjectPoolSize = 0x0DBB;
    public const int NewGameObjectPoolEndOffset = 0x5FDD1;
    public const string NewGameObjectPoolSha256 = "20f864c14be5b55c71bdf5d876db6480bc4fa568f50471b6542023e1164feee8";

    public static void WriteAssets(string romPath, string assetsDirectory)
    {
        byte[] rom = UsaRom.Load(romPath);
        Directory.CreateDirectory(assetsDirectory);

        HuffmanSymbolTree tree = HuffmanText.ReadTree(rom);
        IReadOnlyList<HuffmanLine> dumpLines = HuffmanText.ReadDumpLines(rom, tree);
        IReadOnlyList<HuffmanLine> mappedLines = dumpLines
            .Where(line => line.Offset < HuffmanText.MappedTextEndOffset)
            .ToArray();
        if (mappedLines.Count != HuffmanText.MappedLineCount)
        {
            throw new InvalidDataException(
                $"Expected {HuffmanText.MappedLineCount} mapped text lines, found {mappedLines.Count}.");
        }

        IReadOnlyList<string> keywords = HuffmanText.ReadKeywords(rom, tree);
        string[] textNumbers = TextNumberRom.ReadAll(rom, tree);
        ConversationDump conversations = ConversationRom.Read(rom, tree);
        ConversationDialogsAsset dialogs = BuildDialogs(conversations);

        GolombLzBlock magicShop = DecompressVerified(
            rom,
            MagicShopDrawingOffset,
            MagicShopDrawingSize,
            expectedEndOffset: null,
            MagicShopDrawingSha256,
            "Magic Shop drawing");
        int morguePc = DrawingRom.PointerPc(rom, DrawingRom.MorgueIndex);
        if (morguePc != MorgueDrawingOffset)
        {
            throw new InvalidDataException(
                $"Drawing {DrawingRom.MorgueIndex} is at PC 0x{morguePc:X}, expected 0x{MorgueDrawingOffset:X}.");
        }

        GolombLzBlock morgue = DecompressVerified(
            rom,
            MorgueDrawingOffset,
            MorgueDrawingSize,
            expectedEndOffset: null,
            MorgueDrawingSha256,
            "morgue drawing");
        GolombLzBlock objectPool = DecompressVerified(
            rom,
            NewGameObjectPoolOffset,
            NewGameObjectPoolSize,
            NewGameObjectPoolEndOffset,
            NewGameObjectPoolSha256,
            "new-game object pool");

        WriteText(assetsDirectory, mappedLines, keywords, textNumbers);
        AssetJson.Write(Path.Combine(assetsDirectory, AssetPaths.DialogsRelativePath), dialogs);
        WriteBlock(assetsDirectory, AssetPaths.MagicShopDrawingRelativePath, magicShop.Data);
        WriteBlock(assetsDirectory, AssetPaths.MorgueDrawingRelativePath, morgue.Data);
        WriteBlock(assetsDirectory, AssetPaths.NewGameObjectPoolRelativePath, objectPool.Data);
        AssetJson.Write(Path.Combine(assetsDirectory, AssetPaths.SaveSchemaRelativePath), SaveSchema.Create());

        byte[] occupancyChr = OccupancyChr.UnpackStreams(rom);
        byte[] occupancyTiles = OccupancyChr.DecodeTiles(occupancyChr);
        TilesetRecord[] tilesets = TilesetRom.ReadAll(rom);
        ushort[][] palettes = PaletteRom.ReadRows(rom);
        int magicShopPc = DrawingRom.PointerPc(rom, DrawingRom.MagicShopIndex);
        if (magicShopPc != MagicShopDrawingOffset)
        {
            throw new InvalidDataException(
                $"Drawing {DrawingRom.MagicShopIndex} is at PC 0x{magicShopPc:X}, expected 0x{MagicShopDrawingOffset:X}.");
        }

        DrawingRecord[] drawings = DrawingRom.ReadAll(rom);
        WriteBlock(assetsDirectory, AssetPaths.OccupancyTilesRelativePath, occupancyTiles);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.TilesetsRelativePath),
            GraphicsAssetMaps.ToAsset(tilesets));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.PalettesRelativePath),
            GraphicsAssetMaps.ToAsset(palettes));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.DrawingsRelativePath),
            GraphicsAssetMaps.ToAsset(drawings));
        LocationCatalog locations = LocationRom.Read(rom);
        ObjectTypeRecord[] objectTypes = ObjectTypeRom.ReadAll(rom);
        ObjectGraphicRecord[] objectGraphics = ObjectGraphicRom.ReadAll(rom);
        ActorRecord[] actors = ActorRom.ReadAll(rom);
        KindRecord[] kinds = KindRom.ReadAll(rom, tree);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.LocationsRelativePath),
            WorldAssetMaps.ToAsset(locations));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ObjectTypesRelativePath),
            WorldAssetMaps.ToAsset(objectTypes));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ObjectGraphicsRelativePath),
            WorldAssetMaps.ToAsset(objectGraphics));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ActorsRelativePath),
            WorldAssetMaps.ToAsset(actors));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.KindsRelativePath),
            WorldAssetMaps.ToAsset(kinds));
        byte[] waveTable = WaveTableRom.Read(rom);
        string waveSha = Hash(waveTable);
        if (!string.Equals(waveSha, WaveTableRom.Sha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Wave table SHA-256 {waveSha} does not match the documented USA dump.");
        }

        WriteBlock(assetsDirectory, AssetPaths.WaveTableRelativePath, waveTable);
        ScriptRecord[] scripts = ScriptRom.ReadAll(rom);
        if (scripts.Length != ScriptRom.Count)
        {
            throw new InvalidDataException($"Expected {ScriptRom.Count} scripts, found {scripts.Length}.");
        }

        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ScriptsRelativePath),
            ScriptAssetMaps.ToAsset(scripts));
        byte[] matrixMaps = MatrixRom.DecompressMaps(rom);
        string matrixSha = Hash(matrixMaps);
        if (matrixMaps.Length != MatrixRom.MapsSize
            || !string.Equals(matrixSha, MatrixRom.MapsSha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Matrix maps SHA-256 {matrixSha} size {matrixMaps.Length} does not match the documented USA dump.");
        }

        MatrixCatalogRecord matrix = MatrixRom.Read(rom);
        MatrixSceneAsset matrixScene = WriteSceneStreams(
            assetsDirectory,
            AssetPaths.MatrixSceneStreamsRelativeDirectory,
            matrix.Scene,
            matrix.SceneStreams);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.MatrixRelativePath),
            MatrixAssetMaps.ToAsset(matrix, matrixScene));
        AssetJson.Write(Path.Combine(assetsDirectory, AssetPaths.MatrixSceneRelativePath), matrixScene);
        SoundCatalogRecord sound = SoundRom.Read(rom);
        byte[] packedSamples = SoundRom.PackSamples(sound.Samples);
        WriteBlock(assetsDirectory, AssetPaths.SamplesRelativePath, packedSamples);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.SoundRelativePath),
            SoundAssetMaps.ToAsset(sound, packedSamples));
        FontRecord font = FontRom.Read(rom);
        WindowStyleRecord windowStyle = WindowStyleRom.Read(rom, font);
        (PortraitsAsset portraits, byte[] portraitPixels) = BuildPortraits(rom, dialogs);
        AssetJson.Write(Path.Combine(assetsDirectory, AssetPaths.FontRelativePath), ToFontAsset(font));
        AssetJson.Write(Path.Combine(assetsDirectory, AssetPaths.WindowStylesRelativePath), ToWindowStyleAsset(windowStyle));
        AssetJson.Write(Path.Combine(assetsDirectory, AssetPaths.PortraitsRelativePath), portraits);
        WriteBlock(assetsDirectory, AssetPaths.PortraitPixelsRelativePath, portraitPixels);
        ActorGraphicsCatalog actorGraphics = ActorGraphicsRom.Read(rom);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ActionsRelativePath),
            ActorGraphicsAssetMaps.ToAsset(actorGraphics.Kinds));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ActorPicturesRelativePath),
            ActorGraphicsAssetMaps.ToAsset(actorGraphics.Pictures));
        WriteBlock(assetsDirectory, AssetPaths.ActorPartsRelativePath, actorGraphics.Parts);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ObjPalettesRelativePath),
            GraphicsAssetMaps.ToAsset(actorGraphics.Palettes.ToArray()));
        WriteBlock(assetsDirectory, AssetPaths.PointerPicturesRelativePath, PointerPictureRom.Read(rom));
        WriteCutscenes(rom, assetsDirectory);
        WriteFrontend(rom, assetsDirectory);
        PaletteCycleRecord[] cycles = PaletteCycleRom.ReadAll(rom);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.PaletteCyclesRelativePath),
            FrontendAssetMaps.ToAsset(cycles));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.ManifestFileName),
            CreateManifest(
                magicShop.Data,
                morgue.Data,
                objectPool.Data,
                occupancyTiles,
                packedSamples,
                portraitPixels,
                actorGraphics.Parts));
    }

    private static void WriteFrontend(byte[] rom, string assetsDirectory)
    {
        FrontendCatalogRecord catalog = FrontendRom.Read(rom);
        var streams = new FrontendStreamAsset[catalog.Streams.Count];
        for (int i = 0; i < catalog.Streams.Count; i++)
        {
            string relative = $"{AssetPaths.FrontendStreamsRelativeDirectory}/stream-{i:D2}.bin";
            WriteBlock(assetsDirectory, relative, catalog.Streams[i].Data);
            streams[i] = new FrontendStreamAsset(relative, catalog.Streams[i].Data.Length);
        }

        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.FrontendRelativePath),
            FrontendAssetMaps.ToAsset(catalog, streams));
    }

    private static MatrixSceneAsset WriteSceneStreams(
        string assetsDirectory,
        string directory,
        SceneListRecord scene,
        IReadOnlyList<SceneListStreamRecord> streams)
    {
        var files = new FrontendStreamAsset[streams.Count];
        for (int i = 0; i < streams.Count; i++)
        {
            string relative = $"{directory}/stream-{i:D2}.bin";
            WriteBlock(assetsDirectory, relative, streams[i].Data);
            files[i] = new FrontendStreamAsset(relative, streams[i].Data.Length);
        }

        return new MatrixSceneAsset(
            scene.Commands.Select(command => new CutsceneCommandAsset(
                command.Opcode,
                command.StreamIndex,
                command.VramWord,
                command.PaletteStart,
                command.Palette,
                command.Register,
                command.Value)).ToArray(),
            files);
    }

    private static void WriteCutscenes(byte[] rom, string assetsDirectory)
    {
        CutsceneCatalogRecord catalog = CutsceneRom.Read(rom);
        var streams = new CutsceneStreamAsset[catalog.Streams.Count];
        for (int i = 0; i < catalog.Streams.Count; i++)
        {
            string relative = $"{AssetPaths.CutsceneStreamsRelativeDirectory}/stream-{i:D2}.bin";
            WriteBlock(assetsDirectory, relative, catalog.Streams[i].Data);
            streams[i] = new CutsceneStreamAsset(relative, catalog.Streams[i].Data.Length);
        }

        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.CutscenesRelativePath),
            new CutscenesAsset(
                catalog.Scenes.Count,
                catalog.Scenes.Select(scene => new CutsceneSceneAsset(
                    scene.Index,
                    scene.HoldFrames,
                    scene.EndFrames,
                    scene.Commands.Select(command => new CutsceneCommandAsset(
                        command.Opcode,
                        command.StreamIndex,
                        command.VramWord,
                        command.PaletteStart,
                        command.Palette.Count == 0 ? null : command.Palette)).ToArray())).ToArray(),
                streams));
    }

    private static void WriteText(
        string assetsDirectory,
        IReadOnlyList<HuffmanLine> mappedLines,
        IReadOnlyList<string> keywords,
        IReadOnlyList<string> textNumbers)
    {
        var lines = new TextLinesAsset(
            mappedLines.Count,
            mappedLines.Select((line, index) => new TextLineAsset(index, line.Text)).ToArray());
        AssetJson.Write(Path.Combine(assetsDirectory, AssetPaths.LinesRelativePath), lines);
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.KeywordsRelativePath),
            new KeywordsAsset(keywords.Count, keywords));
        AssetJson.Write(
            Path.Combine(assetsDirectory, AssetPaths.TextNumbersRelativePath),
            new TextNumbersAsset(textNumbers.Count, textNumbers));
    }

    private static ConversationDialogsAsset BuildDialogs(ConversationDump dump)
    {
        var recordsByOffset = dump.Records.ToDictionary(record => record.Offset);
        var dialogs = new ConversationDialogAsset[dump.DialogPointers.Count];
        for (int index = 0; index < dump.DialogPointers.Count; index++)
        {
            int offset = ConversationRom.PointerToRomOffset(dump.DialogPointers[index]);
            if (!recordsByOffset.TryGetValue(offset, out ConversationRecord? record))
            {
                throw new InvalidDataException($"Dialog {index} does not point at a conversation record.");
            }

            dialogs[index] = new ConversationDialogAsset(
                index,
                record.PortraitPointer,
                record.MirrorPortrait,
                record.Music,
                record.Entries.Select(entry => new ConversationDialogEntryAsset(
                    entry.Key,
                    entry.LearnedKeywords,
                    entry.ScriptId,
                    entry.Text)).ToArray());
        }

        return new ConversationDialogsAsset(dialogs.Length, dialogs);
    }

    private static GolombLzBlock DecompressVerified(
        byte[] rom,
        int offset,
        int expectedSize,
        int? expectedEndOffset,
        string expectedSha256,
        string name)
    {
        GolombLzBlock block = GolombLz.DecompressBlock(rom, offset);
        if (block.Data.Length != expectedSize)
        {
            throw new InvalidDataException(
                $"{name} decompressed to {block.Data.Length} bytes, expected {expectedSize}.");
        }

        if (expectedEndOffset is int endOffset && block.EndOffset != endOffset)
        {
            throw new InvalidDataException(
                $"{name} packed end is 0x{block.EndOffset:X}, expected 0x{endOffset:X}.");
        }

        string sha256 = Hash(block.Data);
        if (!string.Equals(sha256, expectedSha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"{name} SHA-256 {sha256} does not match the documented USA dump.");
        }

        return block;
    }

    private static void WriteBlock(string assetsDirectory, string relativePath, byte[] data)
    {
        string path = Path.Combine(assetsDirectory, relativePath);
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(path, data);
    }

    private static (PortraitsAsset Asset, byte[] Pixels) BuildPortraits(byte[] rom, ConversationDialogsAsset dialogs)
    {
        var unique = new Dictionary<int, PortraitRecord>();
        foreach (ConversationDialogAsset dialog in dialogs.Dialogs)
        {
            if (!unique.ContainsKey(dialog.PortraitPointer))
            {
                unique[dialog.PortraitPointer] = PortraitRom.Read(rom, dialog.PortraitPointer);
            }
        }

        var portraits = new List<PortraitAsset>(unique.Count);
        byte[] pixels = new byte[unique.Count * PortraitRom.PixelSize * PortraitRom.PixelSize];
        int offset = 0;
        foreach (PortraitRecord portrait in unique.Values)
        {
            portrait.Pixels.CopyTo(pixels, offset);
            portraits.Add(new PortraitAsset(
                portrait.Pointer,
                portrait.Colors.Select(color => color.ToString("X4")).ToArray(),
                offset));
            offset += portrait.Pixels.Length;
        }

        return (new PortraitsAsset(portraits.Count, PortraitRom.PixelSize, portraits), pixels);
    }

    private static FontAsset ToFontAsset(FontRecord font) =>
        new(
            font.Glyphs.Count,
            font.Glyphs,
            font.Widths,
            font.Palette.Select(color => color.ToString("X4")).ToArray());

    private static WindowStyleAsset ToWindowStyleAsset(WindowStyleRecord style) =>
        new(
            style.Tiles,
            style.MenuPalette.Select(color => color.ToString("X4")).ToArray(),
            style.SpeechPalette.Select(color => color.ToString("X4")).ToArray(),
            style.MessagePalette.Select(color => color.ToString("X4")).ToArray(),
            style.StyleColors.Select(color => color.ToString("X4")).ToArray());

    private static AssetManifest CreateManifest(
        byte[] magicShop,
        byte[] morgue,
        byte[] objectPool,
        byte[] occupancyTiles,
        byte[] samples,
        byte[] portraitPixels,
        byte[] actorParts) =>
        new(
            Format,
            UsaRom.FileName,
            UsaRom.ExpectedSize,
            new AssetManifestFiles(
                AssetPaths.LinesRelativePath,
                AssetPaths.KeywordsRelativePath,
                AssetPaths.TextNumbersRelativePath,
                AssetPaths.DialogsRelativePath,
                AssetPaths.MagicShopDrawingRelativePath,
                AssetPaths.MorgueDrawingRelativePath,
                AssetPaths.NewGameObjectPoolRelativePath,
                AssetPaths.SaveSchemaRelativePath,
                AssetPaths.OccupancyTilesRelativePath,
                AssetPaths.TilesetsRelativePath,
                AssetPaths.PalettesRelativePath,
                AssetPaths.DrawingsRelativePath,
                AssetPaths.LocationsRelativePath,
                AssetPaths.ObjectTypesRelativePath,
                AssetPaths.ObjectGraphicsRelativePath,
                AssetPaths.ActorsRelativePath,
                AssetPaths.KindsRelativePath,
                AssetPaths.WaveTableRelativePath,
                AssetPaths.ScriptsRelativePath,
                AssetPaths.MatrixRelativePath,
                AssetPaths.SoundRelativePath,
                AssetPaths.SamplesRelativePath,
                AssetPaths.FontRelativePath,
                AssetPaths.WindowStylesRelativePath,
                AssetPaths.PortraitsRelativePath,
                AssetPaths.PortraitPixelsRelativePath,
                AssetPaths.ActionsRelativePath,
                AssetPaths.ActorPicturesRelativePath,
                AssetPaths.ActorPartsRelativePath,
                AssetPaths.ObjPalettesRelativePath,
                AssetPaths.PointerPicturesRelativePath,
                AssetPaths.CutscenesRelativePath,
                AssetPaths.FrontendRelativePath,
                AssetPaths.PaletteCyclesRelativePath,
                AssetPaths.MatrixSceneRelativePath),
            new AssetManifestBlocks(
                new AssetManifestBlock(
                    AssetPaths.MagicShopDrawingRelativePath,
                    MagicShopDrawingOffset,
                    magicShop.Length,
                    Hash(magicShop)),
                new AssetManifestBlock(
                    AssetPaths.MorgueDrawingRelativePath,
                    MorgueDrawingOffset,
                    morgue.Length,
                    Hash(morgue)),
                new AssetManifestBlock(
                    AssetPaths.NewGameObjectPoolRelativePath,
                    NewGameObjectPoolOffset,
                    objectPool.Length,
                    Hash(objectPool)),
                new AssetManifestBlock(
                    AssetPaths.OccupancyTilesRelativePath,
                    UsaRom.ToPc(OccupancyChr.PointerTableBank, OccupancyChr.PointerTableAddress),
                    occupancyTiles.Length,
                    Hash(occupancyTiles)),
                new AssetManifestBlock(
                    AssetPaths.SamplesRelativePath,
                    UsaRom.ToPc(SoundRom.DirectoryPointerBank, SoundRom.DirectoryPointerAddress),
                    samples.Length,
                    Hash(samples)),
                new AssetManifestBlock(
                    AssetPaths.PortraitPixelsRelativePath,
                    UsaRom.ToPc(FontRom.GlyphBank, FontRom.GlyphAddress),
                    portraitPixels.Length,
                    Hash(portraitPixels)),
                new AssetManifestBlock(
                    AssetPaths.ActorPartsRelativePath,
                    UsaRom.ToPc(SnesObjChr.FirstBank, 0x8000),
                    actorParts.Length,
                    Hash(actorParts))));

    private static string Hash(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
