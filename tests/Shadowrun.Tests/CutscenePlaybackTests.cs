using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class CutscenePlaybackTests
{
    [Fact]
    public void Cutscene_ScenePicture_PlaysThenEntersReturnLocation()
    {
        GameAssets assets = GameAssets.Load();
        FloorImage picture = assets.ComposeCutscene(3);
        Assert.Equal(CutsceneComposer.ViewWidth, picture.Width);
        Assert.Equal(CutsceneComposer.ViewHeight, picture.Height);
        Assert.Equal((239, 173, 0), Pixel(picture, 128, 40));
        Assert.Equal((74, 66, 74), Pixel(picture, 100, 110));

        GameSession session = LoadLocation(395, assets, includeTriggers: false);
        session.State.Keywords.Learn(KeywordId.Volcano);
        PlacedObject pilot = session.World.Objects.Single(obj => obj.Actor == 467);
        WaitForTalk(session, 467);
        StandNear(session, pilot);
        OpenActionMenu(session, pilot);
        ChooseAction(session, ActionId.Talk);
        DriveConversation(session, KeywordId.Volcano);
        for (int frame = 0; frame < 40 && session.Cutscene is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotNull(session.Cutscene);
        Assert.Equal(2, session.Cutscene.Scene);
        int playFrames = assets.Cutscenes[2].PlayFrames + 16;
        for (int frame = 0; frame < playFrames - 1; frame++)
        {
            Assert.Null(session.Tick(Idle()));
            Assert.NotNull(session.Cutscene);
        }

        Assert.Equal(243, session.Tick(Idle()));
        Assert.Null(session.Cutscene);
    }

    [Theory]
    [InlineData(336, 0x1D11, 0, 149, 596)]
    [InlineData(344, 0x1F48, 0, 32, 596)]
    [InlineData(369, 0, 1, 122, 502)]
    [InlineData(922, 0, 2, 139, 548)]
    public void Cutscene_MirrorFlag_PlaysTheSceneInTheLowBits(int script, int gateActor, int scene, int returnLocation, int frames)
    {
        GameAssets assets = GameAssets.Load();
        GameSession session = LoadLocation(138, assets, includeTriggers: false);
        ScriptTask task = session.StartScript(script, [], 0);
        if (gateActor != 0)
        {
            session.CallNative(0x0D, [(ushort)gateActor, 1], task);
        }

        for (int frame = 0; frame < 10 && session.Cutscene is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotNull(session.Cutscene);
        Assert.Equal(scene, session.Cutscene.Scene);
        Assert.True(session.Cutscene.Mirrored);
        for (int frame = 1; frame < frames; frame++)
        {
            Assert.Null(session.Tick(Idle()));
        }

        Assert.Equal(returnLocation, session.Tick(Idle()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Cutscene_MirrorFlag_FlipsOnlyTheNearLayer(int scene)
    {
        GameAssets assets = GameAssets.Load();
        CutsceneSceneAsset list = assets.CutsceneLists.Scenes[scene];
        CutsceneSceneAsset farOnly = list with
        {
            Commands = list.Commands.Where(command => command.Opcode != 3 || command.VramWord != CutsceneComposer.NearTileWord).ToArray()
        };
        FloorImage far = CutsceneComposer.Compose(farOnly, assets.CutsceneStreams);
        FloorImage plain = assets.ComposeCutscene(scene);
        FloorImage mirrored = assets.ComposeCutscene(scene, mirrored: true);
        int flipped = 0;
        for (int y = 0; y < plain.Height; y++)
        {
            for (int x = 0; x < plain.Width; x++)
            {
                int across = plain.Width - 1 - x;
                if (Pixel(plain, x, y) != Pixel(far, x, y))
                {
                    Assert.Equal(Pixel(plain, x, y), Pixel(mirrored, across, y));
                    flipped++;
                }
                else if (Pixel(mirrored, across, y) != Pixel(far, across, y))
                {
                    // A near pixel the same colour as the far pixel behind it.
                    Assert.Equal(Pixel(plain, x, y), Pixel(mirrored, across, y));
                }
            }
        }

        Assert.True(flipped > 1000);
        Assert.NotEqual(plain.Rgba, mirrored.Rgba);
    }

    [Theory]
    [InlineData(false, 0x105)]
    [InlineData(true, 0x0FA)]
    public void Train_CityScroll_SpeedsUpByThreeAndSlowsDownBySeven(bool mirrored, int scrollAt150)
    {
        var ride = new TrainRide(GameAssets.Load().Cutscenes[TrainRide.Scene], mirrored);
        Ride(ride, 1);
        Assert.Equal((3, 0, 1), (ride.Speed, ride.Brightness, ride.Bump));
        Ride(ride, 15);
        Assert.Equal(15, ride.Brightness);
        Ride(ride, 133);
        Assert.Equal(0x1BF, ride.Speed);
        Ride(ride, 1);
        Assert.Equal(scrollAt150, ride.CityScroll);
        Ride(ride, 331);
        Assert.Equal(0x200, ride.Speed);
        Ride(ride, 1);
        Assert.Equal(0x200 - 7, ride.Speed);
        Ride(ride, 98);
        Assert.Equal((0, 15), (ride.Speed, ride.Brightness));
        Ride(ride, 15);
        Assert.Equal(1, ride.Brightness);
        Assert.False(ride.Tick(skip: false));
        Assert.Equal(0, ride.Brightness);
    }

    [Fact]
    public void Train_Rumble_PlaysEveryEightFramesLouderWithSpeed()
    {
        var ride = new TrainRide(GameAssets.Load().Cutscenes[TrainRide.Scene], mirrored: false);
        var sounds = new List<(int Frame, AudioCue Cue)>();
        int frame = 0;
        bool running = true;
        while (running)
        {
            running = ride.Tick(skip: false);
            sounds.AddRange(ride.Sounds.Select(cue => (frame, cue)));

            frame++;
        }

        Assert.Equal(596, frame);
        Assert.Equal(0, sounds[0].Cue.Volume);
        Assert.Contains((400, new AudioCue(AudioCueKind.Effect, 70, 0x4444, 3)), sounds);
        Assert.All(sounds.SkipLast(1), sound => Assert.Equal(0, sound.Frame % 8));
        Assert.Equal((579, new AudioCue(AudioCueKind.Effect, 84, 0, 3)), sounds[^1]);
    }

    [Fact]
    public void Train_Skip_FadesOutThenEnds()
    {
        var ride = new TrainRide(GameAssets.Load().Cutscenes[TrainRide.Scene], mirrored: false);
        Ride(ride, 100);
        Assert.True(ride.Tick(skip: true));
        Ride(ride, 15);
        Assert.Equal(1, ride.Brightness);
        Assert.False(ride.Tick(skip: false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Train_Picture_ShowsJakeInTheWindowAndMovesTheCity(bool mirrored)
    {
        GameAssets assets = GameAssets.Load();
        var ride = new TrainRide(assets.Cutscenes[TrainRide.Scene], mirrored);
        var composer = new SceneComposer(assets.CutsceneLists.Scenes[TrainRide.Scene], assets.CutsceneStreams);
        Ride(ride, 300);
        byte[] first = composer.Compose(ride).ToArray();
        FloorImage still = assets.ComposeCutscene(TrainRide.Scene, mirrored);
        int faceX = mirrored ? 165 : 90;
        var view = new FloorImage(SceneComposer.ViewWidth, SceneComposer.ViewHeight, first, still.Backdrop);
        Assert.Equal((74, 24, 0), Pixel(view, faceX, mirrored ? 111 : 110));
        for (int x = 0; x < view.Width; x++)
        {
            Assert.Equal((0, 0, 0), Pixel(view, x, 57));
            Assert.Equal((0, 0, 0), Pixel(view, x, 156));
        }

        Ride(ride, 1);
        Assert.NotEqual(first, composer.Compose(ride));
    }

    [Theory]
    [InlineData(1, 502)]
    [InlineData(2, 548)]
    [InlineData(3, 242)]
    [InlineData(4, 242)]
    public void Scene_Motion_LastsItsHoldAndEndAndFade(int scene, int frames)
    {
        SceneMotion motion = Motion(scene, mirrored: false, argument: 4);
        int played = 1;
        while (motion.Tick(skip: false))
        {
            played++;
        }

        Assert.Equal(frames, played);
        Assert.Equal(0, motion.Brightness);
    }

    [Theory]
    [InlineData(false, 48, 53, 81)]
    [InlineData(true, 207, 201, 173)]
    public void Boat_Water_MovesFurtherOnEveryRowBelowTheShore(bool mirrored, int shore, int firstWater, int lastWater)
    {
        // The recorded distance on this frame is 6245.
        SceneMotion boat = Motion(BoatRide.Scene, mirrored);
        Ride(boat, 200);
        Assert.Equal((0x20, 80, 6), (boat.Speed, boat.FarRow, boat.Bump));
        Assert.Equal(shore, boat.FarColumn(58));
        Assert.Equal(shore, boat.FarColumn(102));
        Assert.Equal(firstWater, boat.FarColumn(103));
        Assert.Equal(lastWater, boat.FarColumn(155));
    }

    [Fact]
    public void Boat_Motor_StartsAgainEveryFrameWithTheSwellInItsPitch()
    {
        SceneMotion boat = Motion(BoatRide.Scene, mirrored: false);
        Ride(boat, 1);
        Assert.Equal(
            [new AudioCue(AudioCueKind.Effect, 68, 0x2222, 1), new AudioCue(AudioCueKind.VoicePitch, 0x264, Voices: 1)],
            boat.Sounds);
        Ride(boat, 199);
        Assert.Equal(new AudioCue(AudioCueKind.VoicePitch, 0x264 + 6 * 16, Voices: 1), boat.Sounds[1]);
    }

    [Theory]
    [InlineData(false, 199, 84)]
    [InlineData(true, 55, 171)]
    public void Helicopter_City_TurnsBelowTheSkyAndSinksWithSpeed(bool mirrored, int fastest, int slowest)
    {
        SceneMotion helicopter = Motion(HelicopterRide.Scene, mirrored);
        Ride(helicopter, 1);
        Assert.Equal((1, 7), (helicopter.Speed, helicopter.FarRow));
        Assert.Equal([new AudioCue(AudioCueKind.Effect, 104, 0x4C4C, 1)], helicopter.Sounds);
        Ride(helicopter, 1);
        Assert.Empty(helicopter.Sounds);

        // The recorded distance on this frame is 10784.
        Ride(helicopter, 198);
        Assert.Equal((0x40, -56), (helicopter.Speed, helicopter.FarRow));
        Assert.Equal(0, helicopter.FarColumn(57));
        Assert.Equal(fastest, helicopter.FarColumn(58));
        Assert.Equal(slowest, helicopter.FarColumn(102));
        Assert.Equal(slowest, helicopter.FarColumn(155));
    }

    [Theory]
    [InlineData(ElevatorRide.UpScene, -1, 6)]
    [InlineData(ElevatorRide.DownScene, 1, 4)]
    public void Elevator_Light_Moves128StepsThenTheLampChangesFloor(int scene, int direction, int target)
    {
        var elevator = (ElevatorRide)Motion(scene, mirrored: false, argument: 5);
        Ride(elevator, 1);
        Assert.Equal(2 * direction, elevator.FarRow);
        Ride(elevator, 127);
        Assert.Equal((128 * direction, 5), (elevator.FarRow, elevator.Floor));
        Ride(elevator, 1);
        Assert.Equal((128 * direction, target), (elevator.FarRow, elevator.Floor));
        Assert.Empty(elevator.Sounds);
    }

    [Theory]
    [InlineData(1, 187, 150, 70, 16, 8, 8)]
    [InlineData(1, 187, 150, 130, 0, 33, 66)]
    [InlineData(1, 187, 104, 118, 24, 24, 24)]
    [InlineData(2, 111, 60, 70, 66, 57, 66)]
    [InlineData(2, 111, 112, 112, 140, 74, 8)]
    [InlineData(2, 111, 190, 125, 33, 33, 33)]
    [InlineData(3, 65, 128, 110, 132, 66, 24)]
    [InlineData(3, 65, 176, 122, 74, 66, 74)]
    [InlineData(3, 129, 175, 120, 99, 82, 90)]
    [InlineData(3, 129, 176, 122, 74, 66, 74)]
    public void Scene_Picture_MatchesTheCartridge(int scene, int frame, int x, int y, int red, int green, int blue)
    {
        GameAssets assets = GameAssets.Load();
        SceneMotion motion = SceneMotion.For(assets.Cutscenes[scene], mirrored: false, argument: 5)!;
        Ride(motion, frame);
        byte[] rgba = new SceneComposer(assets.CutsceneLists.Scenes[scene], assets.CutsceneStreams).Compose(motion);
        int pixel = (y * SceneComposer.ViewWidth + x) * 4;
        Assert.Equal((red, green, blue), (rgba[pixel], rgba[pixel + 1], rgba[pixel + 2]));
    }

    private static SceneMotion Motion(int scene, bool mirrored, int argument = 0) =>
        SceneMotion.For(GameAssets.Load().Cutscenes[scene], mirrored, argument)!;

    private static void Ride(SceneMotion ride, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            Assert.True(ride.Tick(skip: false));
        }
    }

    private static (byte R, byte G, byte B) Pixel(FloorImage picture, int x, int y)
    {
        int offset = (y * picture.Width + x) * 4;
        return (picture.Rgba[offset], picture.Rgba[offset + 1], picture.Rgba[offset + 2]);
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static SessionInput Confirm() => new(WalkInput.None, PointerInput.None, true, false, 0);

    private static SessionInput Menu(int delta) => new(WalkInput.None, PointerInput.None, false, false, delta);

    internal static GameSession LoadLocation(int locationId, GameAssets assets, bool includeTriggers)
    {
        GameState state = GameState.CreateNewGame();
        state.EnsurePool(assets.NewGameObjectPool);
        state.LocationId = locationId;
        LocationEntry spawn = assets.Locations.Entries[locationId];
        LocationHeader header = assets.GetLocation(locationId);
        DrawingRecord drawing = assets.GetLocationDrawing(locationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        ActorDefinition[] actors = assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray();
        KindDefinition[] kinds = assets.Kinds.Select(kind => new KindDefinition(
            kind.Index,
            kind.Name,
            kind.Flags,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray();
        List<PlacedObject> placed =
        [
            .. ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                actors,
                kinds,
                state.ObjectPool,
                state.Flags.Progress,
                spawn.X,
                spawn.Y,
                spawn.Z)
        ];
        ObjectPlacement.PlaceHired(placed, state.Party, actors, kinds, spawn.X, spawn.Y, spawn.Z, spawn.Facing);
        var world = new Overworld(
            locationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, locationId, drawing),
            box,
            objects: placed,
            exits: includeTriggers
                ? header.Exits.Select(exit => new RoomExit(
                    new CollisionVolume(
                        exit.Box.LowX,
                        exit.Box.LowY,
                        exit.Box.LowZ,
                        exit.Box.HighX,
                        exit.Box.HighY,
                        exit.Box.HighZ),
                    exit.Destination)).ToArray()
                : null,
            scripts: includeTriggers
                ? header.Scripts.Select(trigger => new RoomScript(
                    new CollisionVolume(
                        trigger.Box.LowX,
                        trigger.Box.LowY,
                        trigger.Box.LowZ,
                        trigger.Box.HighX,
                        trigger.Box.HighY,
                        trigger.Box.HighZ),
                    trigger.Script)).ToArray()
                : null);
        return new GameSession(
            state,
            world,
            new ScriptCatalog(assets.Scripts.Select(script => new ScriptProgram(
                script.Index,
                script.ScratchBytes,
                script.StackBytes,
                script.ArgumentBytes,
                script.ReturnBytes,
                script.Bytecode)).ToArray()),
            new ConversationBook(assets.Dialogs.Select(dialog => new ConversationDialog(
                dialog.Index,
                dialog.Entries.Select(entry => new ConversationEntry(
                    entry.Key,
                    entry.LearnedKeywords,
                    entry.ScriptId,
                    entry.Text)).ToArray(),
                dialog.Music,
                dialog.MirrorPortrait)).ToArray()),
            assets.Lines,
            assets.Keywords,
            assets.TextNumbers,
            header.Points.Select(point => (point.X, point.Y, point.Z)).ToArray(),
            actors,
            kinds,
            assets.Locations.Entries.Select(entry => entry.HeaderIndex ?? 0xFFFF).ToArray(),
            state.ObjectPool,
            cutscenes: assets.Cutscenes,
            actionBoxes: assets.KindActions.Select(kind =>
                (IReadOnlyList<HitBox>)kind.Actions.Select(action =>
                    new HitBox(action.BoxX0, action.BoxX1, action.BoxY0, action.BoxY1, action.Height)).ToArray()).ToArray(),
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }

    private static void WaitForTalk(GameSession session, int actor)
    {
        for (int frame = 0; frame < 80; frame++)
        {
            if ((session.ActorWaitMask(actor) & (ushort)ActionId.Talk) != 0)
            {
                return;
            }

            session.Tick(Idle());
        }

        throw new InvalidOperationException($"Actor {actor} did not wait for Talk.");
    }

    private static void StandNear(GameSession session, PlacedObject target)
    {
        session.World.StandNear(target);
        for (int frame = 0; frame < 80; frame++)
        {
            session.Tick(Idle());
        }
    }

    private static void OpenActionMenu(GameSession session, PlacedObject target)
    {
        (int pixelX, int pixelY) = FindHitPixel(session.World, target.Actor);
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(true, pixelX, pixelY, true),
            false,
            false,
            0));
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(false, pixelX, pixelY, false, true),
            false,
            false,
            0));
        Assert.NotNull(session.Menu);
        Assert.Equal(target.Actor, session.Menu.Target.Actor);
    }

    private static void ChooseAction(GameSession session, ActionId action)
    {
        ActionMenuUi menu = session.Menu ?? throw new InvalidOperationException("Action menu is closed.");
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == action);
        Assert.True(index >= 0);
        int delta = index - menu.Selection;
        if (delta != 0)
        {
            session.Tick(Menu(delta: delta > 0 ? 1 : -1));
            ChooseAction(session, action);
            return;
        }

        session.Tick(Confirm());
    }

    private static (int X, int Y) FindHitPixel(Overworld overworld, int actor)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                PlacedObject? hit = PointerHit.Find(
                    overworld.ObjectOrder.BackToFront,
                    x,
                    y,
                    overworld.Camera.X,
                    overworld.Camera.Y);
                if (hit?.Actor == actor)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException($"No pointer pixel hits actor {actor}.");
    }

    private static void DriveConversation(GameSession session, KeywordId keyword)
    {
        bool asked = false;
        for (int frame = 0; frame < 400; frame++)
        {
            if (session.ChoiceMenu is not null)
            {
                session.Tick(Confirm());
                continue;
            }

            if (session.Conversation is null)
            {
                if (asked)
                {
                    return;
                }

                session.Tick(Idle());
                continue;
            }

            if (session.Conversation.Phase == ConversationPhase.Greeting)
            {
                session.Tick(Idle());
                continue;
            }

            if (session.Conversation.Phase == ConversationPhase.Ask)
            {
                int index = session.Conversation.AskKeys.ToList().FindIndex(key => key == (byte)keyword);
                Assert.True(index >= 0);
                int delta = index - session.Conversation.Selection;
                session.Tick(delta == 0 ? Confirm() : Menu(delta > 0 ? 1 : -1));
                asked = true;
                continue;
            }

            if (!asked)
            {
                int ask = session.Conversation.Choices.ToList().FindIndex(choice => choice.StartsWith("Ask", StringComparison.Ordinal));
                Assert.True(ask >= 0);
                int delta = ask - session.Conversation.Selection;
                session.Tick(delta == 0 ? Confirm() : Menu(delta > 0 ? 1 : -1));
                continue;
            }

            session.Tick(Confirm());
        }

        throw new InvalidOperationException($"Conversation keyword {keyword} did not finish.");
    }
}
