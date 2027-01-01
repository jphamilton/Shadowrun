using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core.Runners;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class ActorGraphicsTests
{
    [Fact]
    public void ActorGraphics_Assets_HaveJakeIdleActionsAndPictures()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(ActionRom.KindCount, assets.KindActions.Count);
        Assert.Equal(PictureRom.ExpectedPictureCount, assets.ActorPictures.Count);
        Assert.Equal(ObjPaletteRom.RowCount, assets.ObjPalettes.Count);
        KindActions jake = assets.KindActions[JakeBody.Kind];
        Assert.Equal(9, jake.Actions.Count);
        ActionRecord idle = jake.Actions[JakeBody.IdleAction];
        Assert.Equal(0, idle.Speed);
        Assert.Equal(1, idle.FrameCount);
        Assert.Equal(2, idle.Palette);
        Assert.Equal(JakeBody.LowX, idle.BoxX0);
        Assert.Equal(JakeBody.HighX, idle.BoxX1);
        Assert.Equal(JakeBody.Height, idle.Height);
        Assert.Equal((ushort)0x1E3B, idle.Directions[0]!.Frames[0]);
        Assert.Equal((ushort)0x1E57, idle.Directions[2]!.Frames[0]);
        ActionRecord walk = jake.Actions[JakeBody.WalkAction];
        Assert.Equal(0x11, walk.Speed);
        Assert.Equal(4, walk.FrameCount);
        Assert.Equal(2, walk.Palette);
    }

    [Fact]
    public void ActorPictures_JakeIdle_UsesSixteenByFortySixLayout()
    {
        GameAssets assets = GameAssets.Load();

        Assert.True(assets.TryGetActorFrame(JakeBody.Kind, JakeBody.IdleAction, 0, out ActorPictureRecord picture, out byte palette));
        Assert.Equal(2, palette);
        Assert.Equal((ushort)0x1E3B, picture.Id);
        Assert.Equal(16, picture.Width);
        Assert.Equal(46, picture.Height);
        Assert.Equal(2, picture.Rows);
        Assert.Equal(1, picture.Columns);
        Assert.Equal([0, 0], picture.Cells);
        Assert.True(assets.TryGetActorFrame(JakeBody.Kind, JakeBody.IdleAction, 2, out ActorPictureRecord flipped, out _));
        Assert.Equal((ushort)0x1E57, flipped.Id);
        Assert.Equal([0x40, 0x40], flipped.Cells);
    }

    [Fact]
    public void ActorSprite_JakeIdle_ComposesOpaquePixelsOnHisFeet()
    {
        GameAssets assets = GameAssets.Load();
        Assert.True(assets.TryGetActorFrame(JakeBody.Kind, JakeBody.IdleAction, 0, out ActorPictureRecord picture, out byte palette));

        ActorImage image = assets.ComposeActor(picture, palette);
        (int left, int top) = ActorSprite.Origin(footX: 100, footY: 80, picture.Width, picture.Height);

        Assert.Equal(16, image.Width);
        Assert.Equal(32, image.Height);
        Assert.Equal(92, left);
        Assert.Equal(57, top);
        Assert.Contains(image.Rgba.Where((_, index) => index % 4 == 3), alpha => alpha == 255);
        Assert.Contains(image.Rgba.Where((_, index) => index % 4 == 3), alpha => alpha == 0);
    }

    [Fact]
    public void ActorGraphics_WoodenDoor_IdlePictureIsFacingFive()
    {
        GameAssets assets = GameAssets.Load();
        int doorKind = assets.Actors.Single(actor => actor.Index == 39).Kind;

        Assert.Equal("Wooden Door", assets.Kinds[doorKind].Name);
        Assert.False(assets.TryGetActorFrame(doorKind, action: 0, facing: 0, out _, out _));
        Assert.True(assets.TryGetActorFrame(doorKind, action: 0, facing: 5, out ActorPictureRecord picture, out byte palette));
        ActorImage image = assets.ComposeActor(picture, palette);
        Assert.Contains(image.Rgba.Where((_, index) => index % 4 == 3), alpha => alpha == 255);
    }

    [Fact]
    public void ActorGraphics_MorgueMortician_HasAnIdlePicture()
    {
        GameAssets assets = GameAssets.Load();
        LocationHeader header = assets.GetLocation(GameStateNewGameLocation);
        int morticianKind = assets.Actors.Single(actor => actor.Index == 290).Kind;

        Assert.Equal("Mortician", assets.Kinds[morticianKind].Name);
        Assert.Contains(header.Actors, actor => actor.Actor == 290);
        Assert.True(assets.TryGetActorFrame(morticianKind, action: 0, facing: 0, out ActorPictureRecord picture, out byte palette));
        ActorImage image = assets.ComposeActor(picture, palette);
        Assert.True(image.Width > 0 && image.Height > 0);
        Assert.Contains(image.Rgba.Where((_, index) => index % 4 == 3), alpha => alpha == 255);
    }

    private const int GameStateNewGameLocation = 3;
}
