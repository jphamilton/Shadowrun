using Shadowrun.Assets;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class PointerTests
{
    [Fact]
    public void KindTable_JakeIdleBox_MatchesWalkCollision()
    {
        GameAssets assets = GameAssets.Load();
        KindRecord jake = assets.Kinds[ObjectPlacement.JakeKind];

        Assert.Equal("Me", jake.Name);
        Assert.Equal((-2, 4, -2, 4, 24), (jake.BoxX0, jake.BoxX1, jake.BoxY0, jake.BoxY1, jake.BoxHeight));
        Assert.Equal(ActorRom.Count, assets.Actors.Count);
        Assert.Equal(KindRom.Count, assets.Kinds.Count);
        Assert.Equal(48, assets.Kinds.Count(kind => kind.Name is null));
    }

    [Fact]
    public void MorgueActors_NewGame_PlacesUnheldNamedObjects()
    {
        Overworld overworld = LoadMorgue();

        Assert.Equal(21, overworld.Objects.Count);
        Assert.Equal(ObjectPlacement.JakeKind, overworld.Objects[0].Kind);
        Assert.DoesNotContain(overworld.Objects, actor => actor.Actor == 322);
        Assert.Contains(overworld.Objects, actor => actor.Name == "Wooden Door");
        Assert.Contains(overworld.Objects, actor => actor.Name == "Mortician");
        Assert.Contains(overworld.Objects, actor => actor.Name == "Slap Patch");
        Assert.Equal(20, overworld.Objects.Count(actor => actor.Actor >= 0 && actor.Actor != ObjectPlacement.JakeActor));
        Assert.Equal(ObjectPlacement.JakeActor, overworld.Objects[0].Actor);
    }

    [Fact]
    public void Pointer_PlacedPixel_ClampsToPlayfield()
    {
        var pointer = new ActionPointer();
        pointer.OpenAtPlayer(LoadMorgue().Objects[0], 0, 0);
        pointer.SetPixel(0, 0);
        Assert.Equal(ActionPointer.MinPixelX, pointer.PixelX);
        Assert.Equal(ActionPointer.MinPixelY, pointer.PixelY);

        pointer.SetPixel(400, 400);
        Assert.Equal(ActionPointer.MaxPixelX, pointer.PixelX);
        Assert.Equal(ActionPointer.MaxPixelY, pointer.PixelY);
    }

    [Fact]
    public void Pointer_HitTest_MorgueWoodenDoor()
    {
        Overworld overworld = LoadMorgue();
        PlacedObject door = overworld.Objects.Single(obj => obj.Actor == 35);
        StartIdleAction(door);
        overworld.ObjectOrder.Update(overworld.Objects, _ => null);
        (int pixelX, int pixelY) = FindHitPixel(overworld, 35);

        overworld.Tick(WalkInput.None, new PointerInput(true, pixelX, pixelY, true));

        Assert.True(overworld.Pointer.IsOpen);
        Assert.Equal("Wooden Door", overworld.Pointer.Target?.Name);
        Assert.Equal(35, overworld.Pointer.Target?.Actor);
    }

    [Fact]
    public void Pointer_SlapPatchInTheClosedFridge_FindsTheFridgeDoor()
    {
        GameSession session = ContentCompletionTests.LoadLocation(GameState.NewGameLocationId);
        Hold(session, WalkInput.None, 60);
        Overworld world = session.World;
        PlacedObject patch = world.Objects.Single(obj => obj.Actor == 132);
        PlacedObject door = world.Objects.Single(obj => obj.Actor == 688);

        // Both boxes hold this pixel. The door is drawn in front of the patch.
        Assert.True(PointerHit.Holds(patch, 20, 108, world.Camera.X, world.Camera.Y));
        Assert.True(PointerHit.Holds(door, 20, 108, world.Camera.X, world.Camera.Y));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, 20, 108, true), false, false, 0));

        Assert.Same(door, world.Pointer.Target);
    }

    [Theory]
    [InlineData(35, 57, 72, 54, 93, 412)]
    [InlineData(688, 15, 27, 96, 122, 234)]
    public void Pointer_DoorTarget_CoversTheDoorAsDrawn(int actor, int left, int right, int top, int bottom, int painted)
    {
        GameAssets assets = GameAssets.Load();
        GameSession session = ContentCompletionTests.LoadLocation(GameState.NewGameLocationId);
        Hold(session, WalkInput.None, 60);
        Overworld world = session.World;
        PlacedObject door = world.Objects.Single(obj => obj.Actor == actor);
        Assert.True(assets.TryGetActorFrame(door.Kind, door.Action, door.Facing, door.AnimFrame, out ActorPictureRecord picture, out byte palette));
        ActorImage image = assets.ComposeActor(picture, palette);
        (int pictureX, int pictureY) = picture.Layout.Origin(door);
        (int cropX, int cropY) = world.Camera.CropOrigin(FloorComposer.MapWidth, FloorComposer.MapHeight);

        int covered = 0;
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                Assert.True(PointerHit.Holds(door, x, y, world.Camera.X, world.Camera.Y));
                int column = x + cropX - pictureX;
                int row = y + cropY - pictureY;
                if (column >= 0 && column < image.Width && row >= 0 && row < image.Height
                    && image.Rgba[(row * image.Width + column) * 4 + 3] != 0)
                {
                    covered++;
                }
            }
        }

        Assert.False(PointerHit.Holds(door, left - 1, top, world.Camera.X, world.Camera.Y));
        Assert.False(PointerHit.Holds(door, right + 1, bottom, world.Camera.X, world.Camera.Y));
        // The Wooden Door paints 451 pixels in all and the Fridge Door 236.
        Assert.Equal(painted, covered);
    }

    [Fact]
    public void Pointer_PlacedWhileClosed_StaysClosed()
    {
        Overworld overworld = LoadMorgue();

        overworld.Tick(WalkInput.None, new PointerInput(true, 120, 100, false));

        Assert.Equal(PointerKind.Closed, overworld.Pointer.Kind);
        Assert.Null(overworld.Pointer.Target);
    }

    [Fact]
    public void Pointer_PadWhileOpen_MovesThePointerAndJakeStandsStill()
    {
        GameSession session = ContentCompletionTests.LoadLocation(HallwayId);
        Overworld world = session.World;
        Hold(session, WalkInput.None, 5);
        session.Tick(new SessionInput(Right, new PointerInput(false, 0, 0, true), false, false, 0));
        (int fineX, int fineY) = (world.FineX, world.FineY);
        int startX = world.Pointer.PixelX;
        int startY = world.Pointer.PixelY;

        Hold(session, Right, 10);

        // 48 more each frame: 48 * 55 / 256 = 10 pixels.
        Assert.Equal(startX + 10, world.Pointer.PixelX);
        Assert.Equal(startY, world.Pointer.PixelY);
        Assert.Equal((fineX, fineY), (world.FineX, world.FineY));
        Assert.Equal(
            PointerFacing.Toward(world.Objects[0], world.Pointer, world.Camera.X, world.Camera.Y),
            world.Facing);
    }

    [Fact]
    public void Pointer_Steer_SpeedsUpBy48To768AndStopsAtTheEdges()
    {
        var pointer = new ActionPointer();
        pointer.OpenAtPlayer(LoadMorgue().Objects[0], 0, 0);
        pointer.SetPixel(100, 100);

        for (int frame = 0; frame < 16; frame++)
        {
            pointer.Steer(Right);
        }

        // 48 * (1 + ... + 16) = 6528, which is 25.5 pixels.
        Assert.Equal(125, pointer.PixelX);
        pointer.Steer(Right);
        Assert.Equal(128, pointer.PixelX);

        // Letting go stops it at once, and turning round starts again from rest.
        pointer.Steer(WalkInput.None);
        Assert.Equal(128, pointer.PixelX);
        pointer.Steer(Left);
        Assert.Equal(128, pointer.PixelX);

        for (int frame = 0; frame < 100; frame++)
        {
            pointer.Steer(Right);
        }

        Assert.Equal(239, pointer.PixelX);
        for (int frame = 0; frame < 100; frame++)
        {
            pointer.Steer(Left);
        }

        Assert.Equal(3, pointer.PixelX);
    }

    [Fact]
    public void Pointer_OnATarget_FollowsItUntilThePadMoves()
    {
        Overworld world = LoadMorgue();
        PlacedObject door = world.Objects.Single(obj => obj.Actor == 35);
        StartIdleAction(door);
        world.ObjectOrder.Update(world.Objects, _ => null);
        (int x, int y) = FindHitPixel(world, 35);
        ActionPointer pointer = world.Pointer;
        pointer.OpenAtPlayer(world.Objects[0], world.Camera.X, world.Camera.Y);
        pointer.SetPixel(x, y);
        pointer.HitTest([door], world.Camera.X, world.Camera.Y);
        Assert.Same(door, pointer.Target);

        // Four fine units are one pixel.
        door.FineZ += 8;
        pointer.HitTest([door], world.Camera.X, world.Camera.Y);
        Assert.Equal((x, y - 2), (pointer.PixelX, pointer.PixelY));

        pointer.Steer(Right);
        Assert.Null(pointer.Target);
    }

    [Theory]
    [InlineData(GloveButton.Examine, 0x0692, 0x0080)]
    [InlineData(GloveButton.Examine, 0x0012, 0x0000)]
    [InlineData(GloveButton.Handle, 0x0092, 0x0010)]
    [InlineData(GloveButton.Handle, 0x0200, 0x0200)]
    [InlineData(GloveButton.Handle, 0x0600, 0x0000)]
    [InlineData(GloveButton.Handle, 0x0610, 0x0610)]
    public void QuickButtons_PickTheActionWithoutAList(GloveButton button, int waitMask, int expected) =>
        Assert.Equal(expected, ActionMenu.Quick(button, (ushort)waitMask));

    [Fact]
    public void QuickHandle_OpensADoorWithoutAMenu()
    {
        GameSession session = ContentCompletionTests.LoadLocation(HallwayId);
        Hold(session, WalkInput.None, 5);
        PlacedObject door = session.World.Objects.Single(obj => obj.Actor == HallwayDoorActor);
        session.World.PlaceAt(615, 420, 64, 0);
        Hold(session, WalkInput.None, 40);
        int closedAction = door.Action;
        (int x, int y) = FindHitPixel(session.World, HallwayDoorActor);

        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, x, y, true), false, false, 0));
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(false, 0, 0, false, Activate: true, Button: GloveButton.Handle),
            false,
            false,
            0));

        Assert.Null(session.Menu);
        Assert.False(session.World.Pointer.IsOpen);
        Hold(session, WalkInput.None, 40);
        Assert.NotEqual(closedAction, door.Action);
    }

    [Fact]
    public void PointerPictures_UseJakesColoursFromTheFirstEntry()
    {
        GameAssets assets = GameAssets.Load();
        Assert.Equal(3 * 16 * 16, assets.PointerPictures.Length);

        // Colour index 1 is the first of a row's stored colours; index 0 is clear.
        ushort[] jakeRow = assets.ObjPalettes[2];
        byte[] rgba = ActorSprite.Colour([0, 1, 15], jakeRow);
        ColorRgb first = SnesPalette.ToRgb(jakeRow[0]);
        ColorRgb last = SnesPalette.ToRgb(jakeRow[14]);
        Assert.Equal(0, rgba[3]);
        Assert.Equal((first.R, first.G, first.B, (byte)255), (rgba[4], rgba[5], rgba[6], rgba[7]));
        Assert.Equal((last.R, last.G, last.B, (byte)255), (rgba[8], rgba[9], rgba[10], rgba[11]));
    }

    [RequiresRomFact]
    public void PointerPictures_MatchTheRom() =>
        Assert.Equal(PointerPictureRom.Read(File.ReadAllBytes(UsaRom.FindPath())), GameAssets.Load().PointerPictures);

    private const int HallwayId = 31;
    private const int HallwayDoorActor = 7;
    private static readonly WalkInput Right = new(false, false, false, true);
    private static readonly WalkInput Left = new(false, false, true, false);

    private static void Hold(GameSession session, WalkInput pad, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            session.Tick(new SessionInput(pad, PointerInput.None, false, false, 0));
        }
    }

    private static void StartIdleAction(PlacedObject obj)
    {
        var kind = GameAssets.Load().Kinds[obj.Kind];
        obj.Box = new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight);
        ActionPlayback.Start(obj, new ActionTiming(0, 1, Loops: true));
    }

    private static (int X, int Y) FindHitPixel(Overworld overworld, int actor)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                if (PointerHit.Find(overworld.ObjectOrder.BackToFront, x, y, overworld.Camera.X, overworld.Camera.Y)?.Actor == actor)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException($"No playfield pixel hits actor {actor}.");
    }

    private static Overworld LoadMorgue()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        return new Overworld(
            GameState.NewGameLocationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, GameState.NewGameLocationId, assets.Morgue),
            box,
            objects: ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
                assets.Kinds.Select(kind => new KindDefinition(
                    kind.Index,
                    kind.Name,
                    kind.Flags,
                    new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
                assets.NewGameObjectPool,
                WorldFlags.NewGameProgress,
                spawn.X,
                spawn.Y,
                spawn.Z));
    }
}
