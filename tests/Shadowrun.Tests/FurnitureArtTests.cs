using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;

namespace Shadowrun.Tests;

public class FurnitureArtTests
{
    [Fact]
    public void ObjectTypes_Assets_HaveMorgueWallDefinition()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(ObjectTypeRom.Count, assets.ObjectTypes.Count);
        ObjectTypeRecord wall = assets.ObjectTypes[100];
        Assert.Equal(3, wall.Parts.Count);
        Assert.Equal(414, wall.Parts[0].Graphic);
        Assert.Equal((byte)8, wall.Parts[0].Column);
        Assert.Equal(530, wall.Parts[2].Graphic);
        Assert.True(wall.Parts[2].FlipHorizontal);
        Assert.Equal(unchecked((short)0xFDF0), wall.Hotspot);
    }

    [Fact]
    public void ObjectGraphics_Assets_UseOccupancyTileWords()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(ObjectGraphicRom.Count, assets.ObjectGraphics.Count);
        ObjectGraphicRecord graphic = assets.ObjectGraphics[414];
        Assert.Equal((byte)13, graphic.Palette);
        Assert.True(graphic.DepthPerRow);
        Assert.Equal(4, graphic.Columns);
        Assert.Equal(2, graphic.Rows);
        Assert.Equal((ushort)0x0EB4, graphic.Cells[0].Tile);
        Assert.All(
            assets.ObjectGraphics.SelectMany(item => item.Cells),
            cell => Assert.InRange(cell.Tile & OccupancyChr.TileMask, 0, OccupancyChr.TileCount - 1));
    }

    [Fact]
    public void DrawingFoot_MorgueWall_UsesVerifiedPixelFormula()
    {
        (int x, int y) = FurniturePainter.FootPixels(104, 128, 8);

        Assert.Equal(480, x);
        Assert.Equal(240, y);
        Assert.Equal((112, 152), FurniturePainter.FootPixels(172, 104, 8));
    }

    [Fact]
    public void MorgueRoomArt_DrawsFurnitureOnTheNewGameWindow()
    {
        GameAssets assets = GameAssets.Load();
        FloorImage floor = assets.ComposeMorgueFloor();
        FloorScene room = assets.ComposeMorgueScene();

        Assert.Equal(FloorComposer.ViewWidth, room.Image.Width);
        Assert.Equal(FloorComposer.ViewHeight, room.Image.Height);

        int furniturePixels = 0;
        int changed = 0;
        for (int i = 0; i < room.Image.Rgba.Length; i += 4)
        {
            bool roomPainted = room.Image.Rgba[i] != 0 || room.Image.Rgba[i + 1] != 0 || room.Image.Rgba[i + 2] != 0;
            bool floorPainted = floor.Rgba[i] != 0 || floor.Rgba[i + 1] != 0 || floor.Rgba[i + 2] != 0;
            if (roomPainted && !floorPainted)
            {
                furniturePixels++;
            }

            if (room.Image.Rgba[i] != floor.Rgba[i] ||
                room.Image.Rgba[i + 1] != floor.Rgba[i + 1] ||
                room.Image.Rgba[i + 2] != floor.Rgba[i + 2])
            {
                changed++;
            }
        }

        Assert.True(furniturePixels > 2000, $"Expected furniture over the backdrop, found {furniturePixels} pixels.");
        Assert.True(changed > 4000, $"Expected furniture to cover floor and backdrop, changed {changed} pixels.");

        ColorAt(room.Image, 147, 43, out byte wallR, out byte wallG, out byte wallB);
        Assert.Equal((74, 74, 74), (wallR, wallG, wallB));
    }

    [Fact]
    public void MorgueCabinetTop_NewGameWindow_KeepsTheBlackStripAboveTheCabinets()
    {
        GameAssets assets = GameAssets.Load();
        FloorScene room = assets.ComposeMorgueScene();

        foreach ((int x, int y) in new[] { (163, 35), (164, 35), (163, 36), (171, 35), (180, 48) })
        {
            ColorAt(room.Image, x, y, out byte r, out byte g, out byte b);
            Assert.Equal((0, 0, 0), (r, g, b));
        }

        ColorAt(room.Image, 147, 35, out byte capR, out byte capG, out byte capB);
        Assert.Equal((33, 33, 33), (capR, capG, capB));
        ColorAt(room.Image, 147, 43, out byte cabinetR, out byte cabinetG, out byte cabinetB);
        Assert.Equal((74, 74, 74), (cabinetR, cabinetG, cabinetB));
    }

    [Fact]
    public void MagicShopRoomArt_SharedPainter_DrawsFurnitureOnDrawingFifty()
    {
        GameAssets assets = GameAssets.Load();
        FloorImage floor = assets.ComposeMagicShopFloor();
        FloorScene room = assets.ComposeMagicShopScene();

        Assert.Equal(FloorComposer.ViewWidth, room.Image.Width);
        Assert.Equal(FloorComposer.ViewHeight, room.Image.Height);
        Assert.Equal(50, assets.MagicShop.Index);

        int changed = 0;
        int furniturePixels = 0;
        for (int i = 0; i < room.Image.Rgba.Length; i += 4)
        {
            bool roomPainted = room.Image.Rgba[i] != 0 || room.Image.Rgba[i + 1] != 0 || room.Image.Rgba[i + 2] != 0;
            bool floorPainted = floor.Rgba[i] != 0 || floor.Rgba[i + 1] != 0 || floor.Rgba[i + 2] != 0;
            if (roomPainted && !floorPainted)
            {
                furniturePixels++;
            }

            if (room.Image.Rgba[i] != floor.Rgba[i] ||
                room.Image.Rgba[i + 1] != floor.Rgba[i + 1] ||
                room.Image.Rgba[i + 2] != floor.Rgba[i + 2])
            {
                changed++;
            }
        }

        Assert.True(furniturePixels > 200, $"Expected Magic Shop furniture over the backdrop, found {furniturePixels} pixels.");
        Assert.True(changed > 400, $"Expected the shared painter to cover Magic Shop floor and backdrop, changed {changed} pixels.");
    }

    private static void ColorAt(FloorImage image, int x, int y, out byte r, out byte g, out byte b)
    {
        int i = (y * image.Width + x) * 4;
        r = image.Rgba[i];
        g = image.Rgba[i + 1];
        b = image.Rgba[i + 2];
    }
}
