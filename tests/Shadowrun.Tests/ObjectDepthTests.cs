using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class ObjectDepthTests
{
    private const int DoorOffset = 8;
    private static readonly ObjectPicture Plain = new(16, 46, 1, 2);

    [Theory]
    [InlineData(0x3F, 0x0000)]
    [InlineData(0x80, 0x0001)]
    [InlineData(0x40, 0x8000)]
    [InlineData(0xC1, 0x8001)]
    public void DepthMode_ActorFlags_PickTheRule(byte flags, ushort mode) =>
        Assert.Equal(mode, ObjectDepth.ModeFor(flags));

    [Theory]
    [InlineData(0x0000, 419, true)]
    [InlineData(0x0000, 420, false)]
    [InlineData(0x0000, 421, false)]
    [InlineData(0x0001, 421, true)]
    [InlineData(0x8001, 419, false)]
    public void Scenery_HidesAnObject_OnlyWhenItsDepthIsLower(ushort mode, int tileDepth, bool hidden)
    {
        PlacedObject obj = At(0, 396, 444);
        obj.DepthMode = mode;
        SceneryCover cover = CoverAt(10, 10, new CoverTile(tileDepth, 1));

        Assert.Equal(420, ObjectDepth.Of(obj));
        Assert.Equal(hidden, cover.Hides(obj, 80, 80));
        Assert.False(cover.Hides(obj, 81, 80));
    }

    [Theory]
    [InlineData(0x0000, 500, 0x0A00, 0x0000)]
    [InlineData(0x0000, 100, 0x0000, 0x0001)]
    [InlineData(0x8000, 100, 0x0200, 0x8001)]
    public void FixDepth_UsesHowTheObjectWasLastDrawn(ushort mode, int tileDepth, ushort flags, ushort fixedMode)
    {
        PlacedObject obj = At(0, 396, 444);
        obj.DepthMode = mode;
        (int left, int top) = Plain.Origin(obj);

        ObjectDepth.UpdateFlags(
            obj, Plain, CoverAt(left >> 3, top >> 3, new CoverTile(tileDepth, 1)), (left - 100) * 4, (top - 100) * 4);
        ObjectDepth.Fix(obj);

        Assert.Equal(flags, obj.Flags & 0x0A00);
        Assert.Equal(fixedMode, obj.DepthMode);
    }

    [Theory]
    [InlineData(247, 0x0000)]
    [InlineData(248, 0x0800)]
    [InlineData(-24, 0x0000)]
    [InlineData(-25, 0x0800)]
    public void DepthFlags_PictureOffTheScreen_CountsAsSceneryBehind(int screenX, ushort flags)
    {
        PlacedObject obj = At(0, 396, 444);
        (int left, int top) = Plain.Origin(obj);

        ObjectDepth.UpdateFlags(obj, Plain, SceneryCover.Empty, (left - screenX) * 4, (top - 100) * 4);

        Assert.Equal(flags, obj.Flags & 0x0A00);
    }

    [Fact]
    public void FixDepthNative_NothingAroundTheObject_PutsItBehindScenery()
    {
        GameSession session = ContentCompletionTests.LoadLocation(GameState.NewGameLocationId);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject obj = session.World.Objects[1];
        obj.Flags &= 0xF5FF;
        obj.DepthMode = 0;

        session.CallNative(0x49, [(ushort)obj.Slot], task);

        Assert.Equal(1, session.CallNative(0xA3, [(ushort)obj.Slot], task));
    }

    [Fact]
    public void ObjectOrder_NearerObject_IsDrawnLast()
    {
        PlacedObject near = At(0, 100, 100);
        PlacedObject far = At(1, 100, 101);
        PlacedObject level = At(2, 101, 100);
        var order = new ObjectOrder();

        order.Update([near, far, level], _ => Plain);

        Assert.Equal([far, level, near], order.BackToFront);
    }

    [Fact]
    public void ObjectOrder_FourObjects_SettleOverTwoFrames()
    {
        PlacedObject[] objects = [At(0, 100, 100), At(1, 110, 110), At(2, 120, 120), At(3, 130, 130)];
        var order = new ObjectOrder();

        order.Update(objects, _ => Plain);
        Assert.Equal([3, 1, 2, 0], order.BackToFront.Select(obj => obj.Slot));

        order.Update(objects, _ => Plain);
        Assert.Equal([3, 2, 1, 0], order.BackToFront.Select(obj => obj.Slot));
    }

    [Theory]
    [InlineData(1, 110, 96, true)]
    [InlineData(1, 100, 104, false)]
    [InlineData(2, 96, 110, true)]
    [InlineData(3, 104, 100, true)]
    [InlineData(3, 96, 110, false)]
    [InlineData(4, 100, 104, true)]
    public void ObjectOrder_PictureWithASide_MovesBackForObjectsOnThatSide(int side, int walkerX, int walkerY, bool applies)
    {
        // The walker is always a little deeper than the door, so only the offset can put it in front.
        PlacedObject door = At(0, 100, 100);
        PlacedObject walker = At(1, walkerX, walkerY);
        PlacedObject balance = At(2, 500, 500);
        var picture = new ObjectPicture(16, 46, 1, 2, side, DoorOffset);
        var order = new ObjectOrder();

        for (int frame = 0; frame < 3; frame++)
        {
            order.Update([door, walker, balance], obj => obj == door ? picture : Plain);
        }

        int doorAt = order.BackToFront.ToList().IndexOf(door);
        int walkerAt = order.BackToFront.ToList().IndexOf(walker);
        Assert.Equal(applies, doorAt < walkerAt);
    }

    [Fact]
    public void ActorPictures_OnlyDoorsAndLongObjects_NameASide()
    {
        GameAssets assets = GameAssets.Load();

        ObjectPicture[] sided = assets.ActorPictures.Select(picture => picture.Layout)
            .Where(layout => layout.OrderSide != 0).ToArray();

        Assert.Equal(100, sided.Length);
        Assert.All(sided, layout => Assert.InRange(layout.OrderSide, 1, 4));
        Assert.Equal(26, sided.Count(layout => layout is { OrderSide: 1, OrderOffset: 8 }));
    }

    [Fact]
    public void ActorLayer_NearerObjectBehindScenery_StillCoversTheOneBehindIt()
    {
        PlacedObject near = At(0, 100, 100);
        PlacedObject far = At(1, 100, 100);
        far.DepthMode = ObjectDepth.AlwaysInFront;
        var picture = new ObjectPicture(16, 16, 1, 1);
        (int left, int top) = picture.Origin(near);
        SceneryCover cover = CoverAt(left >> 3, top >> 3, new CoverTile(0, ulong.MaxValue));
        var image = new ActorImage(16, 16, 16, 16, Enumerable.Repeat(byte.MaxValue, 16 * 16 * 4).ToArray());
        var layer = new ActorLayer(32, 32);

        layer.Add(near, picture, image, cover, left, top);
        layer.Add(far, picture, image, cover, left, top);

        Assert.Equal(0, layer.Rgba[3]);
        Assert.Equal(255, layer.Rgba[(15 * 32 + 15) * 4 + 3]);
    }

    [Fact]
    public void MorgueTable_JakeBehindIt_HidesHisLegs()
    {
        GameAssets assets = GameAssets.Load();
        SceneryCover cover = assets.ComposeLocationCover(GameState.NewGameLocationId);
        PlacedObject jake = JakeBody.CreateAlone();
        (jake.FineX, jake.FineY, jake.FineZ) = (396 << 2, 444 << 2, 64 << 2);
        jake.Action = JakeBody.IdleAction;

        Assert.Equal((424, 261), assets.PictureOf(jake)!.Value.Origin(jake));
        Assert.Equal(83, HiddenPixels(assets, cover, jake));

        // The same spot on the near side of the table.
        (jake.FineX, jake.FineY) = (396 - 48 << 2, 444 - 48 << 2);
        Assert.Equal(0, HiddenPixels(assets, cover, jake));
    }

    [Fact]
    public void SceneryCover_ComesFromTheSecondFurnitureList_ThreeTilesDeep()
    {
        GameAssets assets = GameAssets.Load();
        DrawingRecord morgue = assets.Morgue;

        Assert.NotEmpty(Cover(assets, morgue).Cells);
        Assert.Empty(Cover(assets, morgue with { SecondLayer = [] }).Cells);
        Assert.All(assets.Drawings, drawing => Assert.All(
            Cover(assets, drawing).Cells.Values,
            tiles => Assert.InRange(tiles.Length, 1, SceneryCover.MaxTiles)));
    }

    [Fact]
    public void FurnitureDepth_NegativeX_DropsTheCarry()
    {
        GameAssets assets = GameAssets.Load();

        // Drawing 9 has a piece at X -1, Y 101: depth (-4 + 404) / 2 = 200, plus its own bias.
        Assert.All(
            Cover(assets, assets.Drawings[9]).Cells.Values,
            tiles => Assert.All(tiles, tile => Assert.InRange(tile.Depth, 0, 0x7FFF)));
    }

    private static SceneryCover Cover(GameAssets assets, DrawingRecord drawing) =>
        FurniturePainter.Cover(drawing, assets.ObjectTypes, assets.ObjectGraphics, assets.OccupancyTiles, assets.Palettes);

    private static int HiddenPixels(GameAssets assets, SceneryCover cover, PlacedObject obj)
    {
        Assert.True(assets.TryGetActorFrame(obj.Kind, obj.Action, obj.Facing, out ActorPictureRecord picture, out byte palette));
        ActorImage image = assets.ComposeActor(picture, palette);
        (int left, int top) = picture.Layout.Origin(obj);
        int hidden = 0;
        for (int pixel = 0; pixel < image.Width * image.Height; pixel++)
        {
            if (image.Rgba[pixel * 4 + 3] != 0
                && cover.Hides(obj, left + pixel % image.Width, top + pixel / image.Width))
            {
                hidden++;
            }
        }

        return hidden;
    }

    private static SceneryCover CoverAt(int column, int row, params CoverTile[] tiles) =>
        new(new Dictionary<(int Column, int Row), CoverTile[]> { [(column, row)] = tiles });

    private static PlacedObject At(int slot, int x, int y) =>
        new(slot, actor: -1, kind: 0, name: null, x << 2, y << 2, 64 << 2, new HitBox(0, 0, 0, 0, 0));
}
