using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.Save;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class EndingTests
{
    private const int LastStep = 13;
    private const int FirstRoom = 160;
    private const int LastRoom = 237;

    [Fact]
    public void WalkOneAxisToPoint_NativeB9_StoresCoarsePointTimesFour()
    {
        GameSession session = ScriptNativeTests.LoadLocation(375);
        ScriptTask task = session.StartScript(0, [], 0);
        PlacedObject jake = session.World.Objects[0];

        session.CallNative(0xB9, [(ushort)jake.Slot, 0x0262, 0x01E0], task);

        Assert.True(jake.Motion);
        Assert.Equal(1, jake.MotionMode);
        Assert.Equal(0x0988, jake.DestFineX);
        Assert.Equal(0x0780, jake.DestFineY);
        Assert.False(jake.DestIsObject);
    }

    [Fact]
    public void Ending_FirstStep_WalksJakeWithoutThePadThenShowsScene3()
    {
        GameSession session = LoadStep(FirstRoom, 1);
        GameSession padHeld = LoadStep(FirstRoom, 1);
        PlacedObject jake = session.World.Objects[0];
        PlacedObject heldJake = padHeld.World.Objects[0];
        var left = new SessionInput(new WalkInput(false, false, true, false), PointerInput.None, false, false, 0);

        // Script 311 waits 350 frames before it walks him.
        for (int frame = 0; frame < 380; frame++)
        {
            session.Tick(Idle());
            padHeld.Tick(left);
            Assert.Equal((jake.FineX, jake.FineY), (heldJake.FineX, heldJake.FineY));
            Assert.Equal(frame >= 350, jake.Motion);
        }

        Assert.False(session.HealthBarShown);
        for (int frame = 0; frame < 3000 && session.Cutscene is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotNull(session.Cutscene);
        Assert.Equal(3, session.Cutscene.Scene);
        Assert.Equal(5, session.Cutscene.Argument);
        Assert.Equal(395, session.Cutscene.ReturnLocation);
        Assert.Equal(2, session.State.Flags.GetScriptWord(GameSession.EndingStepWord));
        Assert.True(jake.Removed);
    }

    [Fact]
    public void Ending_AiComputerBeaten_TurnsTheMusicOnAndEntersTheRoomAgain()
    {
        const int record = 500;
        GameSession session = ScriptNativeTests.LoadLocation(
            FirstRoom,
            prepare: state =>
            {
                ObjectPool.OrFlags(state.ObjectPool, record, 0x01);
                state.MatrixDataBits = 0x80;
                state.BackgroundMusic = BackgroundMusic.Off;
            });
        byte[] options = session.State.Sram[SaveOptions.Offset..];

        int? destination = null;
        for (int frame = 0; frame < 10 && destination is null; frame++)
        {
            destination = session.Tick(session.WaitsForButton ? Idle() with { Confirm = true } : Idle());
        }

        Assert.Equal(FirstRoom, destination);
        Assert.Equal(0x03, session.State.BackgroundMusic);
        Assert.Equal(options, session.State.Sram[SaveOptions.Offset..]);
        Assert.Equal(0x40, ObjectPool.GetFlags(session.State.ObjectPool, record) & 0x40);
        Assert.Equal(5, session.State.Flags.GetScriptWord(16));
        Assert.Equal(0, session.State.Flags.GetScriptWord(18));
    }

    [Fact]
    public void Ending_RoomScript261_StartsItBeforeJakesFirstTurn()
    {
        const int record = 500;
        const byte endingBit = 0x40;
        GameSession session = ScriptNativeTests.LoadLocation(
            FirstRoom,
            prepare: state => ObjectPool.OrFlags(state.ObjectPool, record, endingBit));

        session.Tick(Idle());

        Assert.Equal(1, session.State.Flags.GetScriptWord(GameSession.EndingStepWord));
        Assert.False(session.HealthBarShown);
        Assert.Equal((0, 2), (session.World.Objects[0].Action, session.World.Objects[0].Facing));
    }

    [Fact]
    public void Ending_FromTheFirstStep_VisitsEveryRoomInOrder()
    {
        int location = FirstRoom;
        var rooms = new List<int> { location };
        for (int step = 1; step < LastStep; step++)
        {
            GameSession session = LoadStep(location, step);
            int? destination = null;
            for (int frame = 0; frame < 20000 && destination is null; frame++)
            {
                destination = session.Tick(session.Cutscene is null
                    ? Idle()
                    : Idle() with { SkipScene = true });
            }

            Assert.True(destination is not null, $"Step {step} never leaves room {location}.");
            Assert.Equal(step + 1, session.State.Flags.GetScriptWord(GameSession.EndingStepWord));
            location = destination.Value;
            rooms.Add(location);
        }

        Assert.Equal([FirstRoom, 395, 242, 181, 180, 239, 217, 179, 214, 177, 176, 240, LastRoom], rooms);
    }

    [Fact]
    public void Ending_LastRoom_ReturnsToTheStartMenuAfterItsLastNotice()
    {
        GameSession session = LoadStep(LastRoom, LastStep);
        int lastNotice = 0;
        int frame = 0;
        while (!session.LocationLoopEnded && frame < 3000)
        {
            Assert.Null(session.Tick(Idle()));
            frame++;
            if (lastNotice == 0 && session.Notices.Any(notice => notice.Text.Contains("Developed by BEAM Software.")))
            {
                lastNotice = frame;
            }
        }

        // Script 66 waits 300 frames after the notice, then ends the location loop.
        Assert.True(session.LocationLoopEnded);
        Assert.Equal(300, frame - lastNotice);
        PlacedObject jake = session.World.Objects[0];
        Assert.Equal((0, 7), (jake.Action, jake.Facing));
        Assert.Equal(LastStep, session.State.Flags.GetScriptWord(GameSession.EndingStepWord));
    }

    [Fact]
    public void BombExpired_KillsJakeEvenWithInvincibility()
    {
        GameSession session = ScriptNativeTests.LoadLocation(
            374,
            prepare: state => state.Flags.SetScriptWord(GameSession.PlayerDeathSkipWord, 1));
        CortexBomb bomb = session.State.Bomb;
        bomb.Start();
        while (!bomb.HasExpired)
        {
            Assert.Null(TickOnceWhileRunning(session, bomb));
        }

        int? destination = null;
        for (int frame = 0; frame < 40 && destination is null; frame++)
        {
            destination = session.Tick(Idle());
        }

        Assert.Equal(GameSession.PlayerDeathLocation, destination);
        Assert.Contains(session.World.Objects, obj => obj.Kind == GameSession.PlayerDeathKind);
    }

    private static int? TickOnceWhileRunning(GameSession session, CortexBomb bomb)
    {
        bool wasFirst = bomb.Hours == CortexBomb.StartHours && bomb.Frames == CortexBomb.FramesPerHour;
        bomb.Step();
        return wasFirst ? session.Tick(Idle()) : null;
    }

    private static GameSession LoadStep(int location, int step) =>
        ScriptNativeTests.LoadLocation(
            location,
            prepare: state => state.Flags.SetScriptWord(GameSession.EndingStepWord, (ushort)step));

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
