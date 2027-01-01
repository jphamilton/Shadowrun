using System.Security.Cryptography;
using Shadowrun.Assets;
using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Extract;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.Text;
using Shadowrun.Assets.World;

namespace Shadowrun.Tests;

public class ExtractedAssetsTests
{
    [Fact]
    public void TextLines_Assets_HaveSixteenHundredSixMappedLines()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(HuffmanText.MappedLineCount, assets.Lines.Count);
        Assert.Equal("Akimi", assets.Lines[0]);
        Assert.Equal("Volcano", assets.Lines[63]);
        Assert.Equal(string.Empty, assets.Lines[65]);
        Assert.Equal("Lone Star Agent Number 8492BT", assets.Lines[1158]);
        Assert.Equal(assets.Keywords, assets.Lines.Take(HuffmanText.KeywordCount));
    }

    [Fact]
    public void TextNumbers_Assets_HaveSixHundredTwelveNoticeLines()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(TextNumberRom.Count, assets.TextNumbers.Count);
        Assert.Equal("Too far away.", assets.TextNumbers[0]);
        Assert.Equal("Go To Work Area?", assets.TextNumbers[5]);
        Assert.Equal("Calls", assets.Lines[5]);
        Assert.Equal(AssetPaths.TextNumbersRelativePath, assets.Manifest.Files.TextNumbers);
    }

    [Fact]
    public void Keywords_Assets_AreSixtyFourNamedLines()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(HuffmanText.KeywordCount, assets.Keywords.Count);
        Assert.Equal("Akimi", assets.Keywords[0]);
        Assert.Equal("Volcano", assets.Keywords[63]);
        Assert.Equal("Cortex Bomb", assets.Keywords[7]);
    }

    [Fact]
    public void ConversationGraphs_Assets_HaveOneHundredThirtyNineDialogs()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(ConversationRom.RecordCount, assets.Dialogs.Count);
        Assert.Equal(731, assets.Dialogs.Sum(dialog => dialog.Entries.Count));
        Assert.Equal(76, assets.Dialogs.Sum(dialog => dialog.Entries.Count(entry => entry.ScriptId is not null)));
        Assert.Equal(2, assets.Dialogs.Count(dialog => dialog.Entries.Count == 0));
        Assert.Equal(
            "Hey you! Yeah you! You gots meat? You gots brains? You low on creds, eh? Why not you wanna try fighting here for the money, eh?",
            assets.GetDialog(0).Entries.Single(entry => entry.Key == (byte)ConversationKey.Greeting).Text);
        Assert.All(assets.Dialogs, dialog => Assert.InRange(dialog.Music, (byte)0, (byte)2));
    }

    [Fact]
    public void MagicShopDrawing_Assets_MatchDocumentedDump()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(AssetExtractor.MagicShopDrawingSize, assets.MagicShopDrawing.Length);
        Assert.Equal(AssetExtractor.MagicShopDrawingSha256, Hash(assets.MagicShopDrawing));
        Assert.Equal(AssetExtractor.MagicShopDrawingSize, assets.Manifest.Blocks.MagicShopDrawing.Size);
        Assert.Equal(AssetExtractor.MagicShopDrawingSha256, assets.Manifest.Blocks.MagicShopDrawing.Sha256);
    }

    [Fact]
    public void MorgueDrawing_Assets_MatchDocumentedDump()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(AssetExtractor.MorgueDrawingSize, assets.MorgueDrawing.Length);
        Assert.Equal(AssetExtractor.MorgueDrawingSha256, Hash(assets.MorgueDrawing));
        Assert.Equal(AssetExtractor.MorgueDrawingSize, assets.Manifest.Blocks.MorgueDrawing.Size);
        Assert.Equal(AssetExtractor.MorgueDrawingSha256, assets.Manifest.Blocks.MorgueDrawing.Sha256);
    }

    [Fact]
    public void NewGameObjectPool_Assets_MatchDocumentedDump()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(AssetExtractor.NewGameObjectPoolSize, assets.NewGameObjectPool.Length);
        Assert.Equal(AssetExtractor.NewGameObjectPoolSha256, Hash(assets.NewGameObjectPool));
        Assert.Equal(SaveSchema.ObjectPoolSize, assets.NewGameObjectPool.Length);
        Assert.Equal(AssetExtractor.NewGameObjectPoolSha256, assets.Manifest.Blocks.NewGameObjectPool.Sha256);
    }

    [Fact]
    public void ActorsAndKinds_Assets_MatchUsaTables()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(ActorRom.Count, assets.Actors.Count);
        Assert.Equal(KindRom.Count, assets.Kinds.Count);
        Assert.Equal("Me", assets.Kinds[11].Name);
        Assert.Equal("Wooden Door", assets.Kinds[24].Name);
        Assert.Equal(24, assets.Actors[35].Kind);
        Assert.Null(assets.Actors[39].Record);
        Assert.Equal(AssetPaths.ActorsRelativePath, assets.Manifest.Files.Actors);
        Assert.Equal(AssetPaths.KindsRelativePath, assets.Manifest.Files.Kinds);
    }

    [Fact]
    public void SaveSchema_Assets_MatchUsaSlotLayout()
    {
        GameAssets assets = GameAssets.Load();
        SaveSchemaAsset schema = assets.SaveSchema;

        Assert.Equal(SaveSchema.SramSize, schema.SramSize);
        Assert.Equal(SaveSchema.SlotCount, schema.SlotCount);
        Assert.Equal(SaveSchema.SlotSize, schema.SlotSize);
        Assert.Equal(SaveSchema.SlotPayloadSize, schema.SlotPayloadSize);
        Assert.Equal(SaveSchema.SlotStride, schema.SlotStride);
        Assert.Equal([SaveSchema.Slot0Offset, SaveSchema.Slot1Offset], schema.SlotOffsets);
        Assert.Equal(SaveSchema.SlotSum2Seed, schema.SlotChecksum.Sum2Seed);
        Assert.Equal(SaveSchema.SlotChecksumXor, schema.SlotChecksum.XorMask);
        Assert.Equal(SaveSchema.OptionsOffset, schema.Options.Offset);
        Assert.Equal(SaveSchema.StereoDefault, schema.Options.StereoDefault);
        Assert.Equal(SaveSchema.MusicDefault, schema.Options.MusicDefault);
        Assert.Equal(SaveSchema.KeywordTerminator, schema.KeywordTerminator);
        Assert.Equal(SaveSchema.ObjectPoolSize, schema.ObjectPoolSize);

        SaveFieldAsset keywords = schema.SlotFields.Single(field => field.Name == "keywords");
        Assert.Equal(0x0EC3, keywords.Offset);
        Assert.Equal(SaveSchema.KeywordListSize, keywords.Size);
        Assert.Equal(SaveSchema.SlotSize, keywords.Offset + keywords.Size);

        SaveFieldAsset location = schema.SlotFields.Single(field => field.Name == "location");
        Assert.Equal(2, location.Offset);
        Assert.Equal("body", schema.JakeRecordFields[0].Name);
        Assert.Equal(8, schema.EquipmentRow.Size);
        Assert.Equal(SaveSchema.EmptyEquipmentObject, schema.EquipmentRow.EmptyObject);
    }

    [Fact]
    public void Font_Assets_HaveUsaGlyphsAndWidths()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(FontRom.GlyphCount, assets.Font.Glyphs.Count);
        Assert.Equal(new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x00, 0x00 }, assets.Font.Glyphs['A']);
        Assert.Equal(new byte[] { 0x00, 0x0E, 0x01, 0x0F, 0x11, 0x0F, 0x00, 0x00 }, assets.Font.Glyphs['a']);
        Assert.Equal(6, assets.Font.Widths[' ']);
        Assert.Equal(6, assets.Font.Widths['A']);
        Assert.Equal(0, assets.Font.Widths['|']);
        Assert.Equal(AssetPaths.FontRelativePath, assets.Manifest.Files.Font);
    }

    [Fact]
    public void WindowStyle_Assets_HaveBorderTilesAndPalettes()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(WindowStyleRom.TileCount, assets.WindowStyle.Tiles.Count);
        Assert.All(assets.WindowStyle.Tiles[0], pixel => Assert.Equal(0, pixel));
        Assert.Equal("3333333331111111312222223121111131213333", string.Concat(assets.WindowStyle.Tiles[1].Take(40)));
        Assert.Equal("3333333311111111222222221111111133333333", string.Concat(assets.WindowStyle.Tiles[2].Take(40)));
        Assert.Equal("31213333", string.Concat(assets.WindowStyle.Tiles[3].Take(8)));
        Assert.Equal(["00A0", "7D4A", "7FFF", "1800"], assets.WindowStyle.MenuPalette);
        Assert.Equal(["00A0", "1CFA", "7FFF", "0005"], assets.WindowStyle.SpeechPalette);
        Assert.Equal(["00A0", "1665", "7FFF", "0080"], assets.WindowStyle.MessagePalette);
        Assert.Equal(["00D6", "4210", "0000"], assets.WindowStyle.StyleColors);
        Assert.Equal(AssetPaths.WindowStylesRelativePath, assets.Manifest.Files.WindowStyles);
    }

    [Fact]
    public void Portraits_Assets_HaveDialogRecordsAndPixels()
    {
        GameAssets assets = GameAssets.Load();
        ConversationDialogAsset mortician = assets.GetDialog(78);
        PortraitAsset portrait = assets.GetPortrait(mortician.PortraitPointer);

        Assert.Equal(assets.Dialogs.Count, assets.Portraits.Count);
        Assert.Equal(PortraitRom.PixelSize, assets.Portraits.PixelSize);
        Assert.Equal(15, portrait.Colors.Count);
        Assert.Equal(PortraitRom.PixelSize * PortraitRom.PixelSize, assets.PortraitPixelsFor(mortician.PortraitPointer).Length);
        Assert.Contains(assets.PortraitPixelsFor(mortician.PortraitPointer).ToArray(), pixel => pixel != 0);
        Assert.Equal(
            "6,7,7,7,6,8,9,8,5,5,5,6,7,7,5,4",
            string.Join(',', assets.PortraitPixelsFor(mortician.PortraitPointer).Slice(32 * 64 + 24, 16).ToArray()));
        Assert.Equal(AssetPaths.PortraitsRelativePath, assets.Manifest.Files.Portraits);
        Assert.Equal(assets.PortraitPixels.Length, assets.Manifest.Blocks.PortraitPixels.Size);
    }

    [Fact]
    public void WaveTable_Assets_MatchDocumentedDump()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(WaveTableRom.Length, assets.WaveTable.Length);
        Assert.Equal(WaveTableRom.Sha256, Hash(assets.WaveTable));
        Assert.Equal(AssetPaths.WaveTableRelativePath, assets.Manifest.Files.WaveTable);
        Assert.Equal(0x40, assets.WaveTable[0]);
        Assert.Equal(0x80, assets.WaveTable[0x80]);
    }

    [RequiresRomFact]
    public void WaveTable_UsaRom_MatchesCommittedAsset()
    {
        byte[] rom = UsaRom.LoadLocal();
        byte[] table = WaveTableRom.Read(rom);

        Assert.Equal(WaveTableRom.Sha256, Hash(table));
        Assert.Equal(GameAssets.Load().WaveTable, table);
    }

    [RequiresRomFact]
    public void UsaRom_LocalImage_IsUnheaderedOneMegabyte()
    {
        byte[] rom = UsaRom.LoadLocal();

        Assert.Equal(UsaRom.ExpectedSize, rom.Length);
    }

    private static string Hash(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
