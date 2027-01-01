using System.Security.Cryptography;
using Shadowrun.Assets;
using Shadowrun.Assets.Compression;
using Shadowrun.Assets.Extract;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;

namespace Shadowrun.Tests;

public class OccupancyFloorTests
{
    [RequiresRomFact]
    public void OccupancyChr_FixedUnpack_ReadsOneHundredTwentyEightBytes()
    {
        byte[] rom = UsaRom.LoadLocal();
        byte[] unpacked = OccupancyChr.UnpackStreams(rom);

        Assert.Equal(OccupancyChr.StreamCount * OccupancyChr.StreamBytes, unpacked.Length);
        GolombLzBlock first = GolombLz.DecompressFixed(rom, UsaRom.ToPc(0x82, 0x8000) - 2, OccupancyChr.StreamBytes);
        Assert.Equal(OccupancyChr.StreamBytes, first.Data.Length);
        Assert.Equal(first.Data, unpacked.Take(OccupancyChr.StreamBytes));
    }

    [Fact]
    public void LinearPlanar4bpp_DecodeAndFlip_MatchesKnownTileWord()
    {
        GameAssets assets = GameAssets.Load();
        byte[] unflipped = OccupancyChr.DecodeTileWord(assets.OccupancyTiles, 0x167D);
        byte[] flipped = OccupancyChr.DecodeTileWord(assets.OccupancyTiles, 0xD67D);

        Assert.Equal(LinearPlanar4bpp.TilePixels, unflipped.Length);
        Assert.Contains(unflipped, pixel => pixel != 0);
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                Assert.Equal(unflipped[y * 8 + x], flipped[(7 - y) * 8 + (7 - x)]);
            }
        }
    }

    [Fact]
    public void BackgroundPalettes_Assets_MatchUsaTableRows()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(PaletteRom.RowCount, assets.Palettes.Count);
        Assert.Equal(0x0000, assets.Palettes[0][0]);
        Assert.Equal(0x0844, assets.Palettes[0][1]);
        Assert.Equal(0x42, assets.Tilesets[2].Blocks[0x0A].Palette);
        Assert.Equal(
            new ushort[] { 0x0000, 0x0003, 0x0443, 0x0425, 0x10A6, 0x0848, 0x004A, 0x04CA, 0x1508, 0x092E, 0x2D6B, 0x39CE, 0x09F4, 0x31F3, 0x0A3A, 0x31ED },
            assets.Palettes[0x42]);
        Assert.Equal(new ColorRgb(0x21, 0x10, 0x10), SnesPalette.ToRgb(0x0844));
    }

    [Fact]
    public void MagicShopDrawing_Assets_HaveTilesetTwoAndBorderedFloor()
    {
        GameAssets assets = GameAssets.Load();
        DrawingRecord drawing = assets.MagicShop;

        Assert.Equal(50, drawing.Index);
        Assert.Equal((ushort)0, drawing.Backdrop);
        Assert.Equal((byte)2, drawing.Tileset);
        OccupancyShape shape = Assert.Single(drawing.Shapes);
        Assert.True(shape.Rectangle);
        Assert.True(shape.Alternate);
        Assert.Equal(0x0594, shape.GridOffset);
        Assert.Equal((byte)0x0A, shape.Value);
        Assert.Equal((byte)3, shape.WidthOrLength);
        Assert.Equal((byte)2, shape.Height);
        Assert.Equal(11, drawing.FirstLayer.Count);
        Assert.Equal(15, drawing.SecondLayer.Count);
        Assert.Equal(0x020C, drawing.FirstLayer[0].Type);
        Assert.Equal(172, drawing.FirstLayer[0].X);
        Assert.Equal(104, drawing.FirstLayer[0].Y);
        Assert.Equal(8, drawing.FirstLayer[0].Z);
    }

    [Fact]
    public void MagicShopOccupancy_Paint_UsesInteriorAndRimBlocks()
    {
        GameAssets assets = GameAssets.Load();
        OccupancyGrid grid = OccupancyGrid.Paint(assets.MagicShop.Shapes);
        var painted = grid.PaintedDrawnCells().ToArray();

        Assert.Contains(painted, cell => cell.Block == 0x0A);
        Assert.Contains(painted, cell => cell.Block == 0x0B);
        Assert.Contains(painted, cell => cell.Block == 0x12);
        Assert.All(painted, cell => Assert.InRange(cell.Block, (byte)0x0A, (byte)0x12));
        Assert.Equal(0x0A, grid[10, 11 - OccupancyGrid.HiddenRows]);
        Assert.Equal(16, OccupancyGrid.LayerCellPixelWidth);
        Assert.Equal(32, OccupancyGrid.LayerCellPixelHeight);
        Assert.Equal(32, OccupancyGrid.ScreenCellPixelWidth);
        Assert.Equal(16, OccupancyGrid.ScreenCellPixelHeight);
    }

    [Fact]
    public void MagicShopFloor_Compose_CentresPaintedCellsInTheView()
    {
        GameAssets assets = GameAssets.Load();
        FloorImage floor = assets.ComposeMagicShopFloor();

        Assert.Equal(FloorComposer.ViewWidth, floor.Width);
        Assert.Equal(FloorComposer.ViewHeight, floor.Height);
        Assert.Equal(new ColorRgb(0, 0, 0), floor.Backdrop);
        int painted = 0;
        for (int i = 0; i < floor.Rgba.Length; i += 4)
        {
            if (floor.Rgba[i] != 0 || floor.Rgba[i + 1] != 0 || floor.Rgba[i + 2] != 0)
            {
                painted++;
            }
        }

        Assert.True(painted > 200, $"Expected a visible Magic Shop floor, found {painted} painted pixels.");
        Assert.Equal(
            "9bb58295105e48041aedb5916cc5244127476daf97a368b6c2c51a451da0b14a",
            Convert.ToHexString(SHA256.HashData(assets.OccupancyTiles)).ToLowerInvariant());
        Assert.Equal(AssetExtractor.MagicShopDrawingSha256, assets.Manifest.Blocks.MagicShopDrawing.Sha256);
    }

    [Fact]
    public void MorgueDrawing_Assets_HaveTilesetTwoAndBothCheckerFloors()
    {
        GameAssets assets = GameAssets.Load();
        DrawingRecord drawing = assets.Morgue;

        Assert.Equal(DrawingRom.MorgueIndex, drawing.Index);
        Assert.Equal((ushort)0, drawing.Backdrop);
        Assert.Equal((byte)2, drawing.Tileset);
        Assert.Equal(5, drawing.Shapes.Count);
        Assert.Equal(14, drawing.FirstLayer.Count);
        Assert.Equal(33, drawing.SecondLayer.Count);
        Assert.Equal(100, drawing.FirstLayer[0].Type);
        Assert.Equal(104, drawing.FirstLayer[0].X);
        Assert.Equal(128, drawing.FirstLayer[0].Y);
        Assert.Equal(522, drawing.SecondLayer[0].Type);
        Assert.Equal(116, drawing.SecondLayer[0].X);
        Assert.Equal(104, drawing.SecondLayer[0].Y);
        Assert.Equal(AssetExtractor.MorgueDrawingSize, assets.MorgueDrawing.Length);
        Assert.Equal(AssetExtractor.MorgueDrawingSha256, assets.Manifest.Blocks.MorgueDrawing.Sha256);

        OccupancyShape main = drawing.Shapes[0];
        OccupancyShape back = drawing.Shapes[1];
        Assert.Equal(0x0922, main.GridOffset);
        Assert.Equal((byte)19, main.Value);
        Assert.True(main.Rectangle);
        Assert.True(main.Alternate);
        Assert.Equal(0x071A, back.GridOffset);
        Assert.Equal((byte)55, back.Value);
        Assert.True(back.Rectangle);
        Assert.True(back.Alternate);
    }

    [Fact]
    public void MorgueOccupancy_Paint_UsesBothCheckerValuesAndRimBlocks()
    {
        GameAssets assets = GameAssets.Load();
        OccupancyGrid grid = OccupancyGrid.Paint(assets.Morgue.Shapes);
        var painted = grid.PaintedDrawnCells().ToArray();

        Assert.Contains(painted, cell => cell.Block == 19);
        Assert.Contains(painted, cell => cell.Block == 55);
        Assert.Contains(painted, cell => cell.Block == 21);
        Assert.Contains(painted, cell => cell.Block == 56);
        Assert.Equal(19, grid[17, 10]);
        Assert.Equal(55, grid[13, 6]);
    }

    [Fact]
    public void MorgueFloor_Compose_ShowsWideCheckerInTheNewGameWindow()
    {
        GameAssets assets = GameAssets.Load();
        FloorScene scene = assets.ComposeMorgueScene();
        FloorImage floor = scene.Image;

        Assert.Equal(FloorComposer.ViewWidth, floor.Width);
        Assert.Equal(FloorComposer.ViewHeight, floor.Height);
        Assert.Equal(FloorComposer.MorgueViewX, 317);
        Assert.Equal(FloorComposer.MorgueViewY, 141);

        FloorCellOrigin main = scene.Cells.Single(cell => cell.Column == 17 && cell.DrawnRow == 10 && cell.Block == 19);
        FloorCellOrigin back = scene.Cells.Single(cell => cell.Column == 13 && cell.DrawnRow == 6 && cell.Block == 55);
        Assert.Equal(10 * FloorComposer.ScreenCellWidth - FloorComposer.MorgueViewX, main.ViewX);
        Assert.Equal(17 * FloorComposer.ScreenCellHeight - FloorComposer.MorgueViewY, main.ViewY);
        Assert.Equal(6 * FloorComposer.ScreenCellWidth - FloorComposer.MorgueViewX, back.ViewX);
        Assert.Equal(13 * FloorComposer.ScreenCellHeight - FloorComposer.MorgueViewY, back.ViewY);
        Assert.True(back.ViewX < main.ViewX);

        int minX = ViewWidth;
        int minY = ViewHeight;
        int maxX = -1;
        int maxY = -1;
        int painted = 0;
        for (int y = 0; y < floor.Height; y++)
        {
            for (int x = 0; x < floor.Width; x++)
            {
                int i = (y * floor.Width + x) * 4;
                if (floor.Rgba[i] == 0 && floor.Rgba[i + 1] == 0 && floor.Rgba[i + 2] == 0)
                {
                    continue;
                }

                painted++;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        int floorWidth = maxX - minX + 1;
        int floorHeight = maxY - minY + 1;
        Assert.True(painted > 8000, $"Expected a visible morgue floor, found {painted} painted pixels.");
        Assert.True(floorWidth > floorHeight, $"Morgue floor should be a wide diamond, found {floorWidth}×{floorHeight}.");
        Assert.True(floorWidth > 180);
        Assert.True(floorHeight < 220);
    }

    private const int ViewWidth = FloorComposer.ViewWidth;
    private const int ViewHeight = FloorComposer.ViewHeight;
}
