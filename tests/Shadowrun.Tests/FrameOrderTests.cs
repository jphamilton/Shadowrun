using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class FrameOrderTests
{
    private const int ProbeScript = 936;

    // Keeps Jake's coarse X, waits one frame, and starts over.
    private static readonly byte[] Probe =
        [0x00, 0x00, 0x58, 0x4F, 0x34, 0x00, 0x00, 0x01, 0x00, 0x01, 0x58, 0x9E, 0xBC, 0x48, 0x00, 0x00];

    [Fact]
    public void FrameOrder_ScriptsSeeJakeWhereTheLastFrameLeftHim()
    {
        GameSession session = ScriptNativeTests.LoadLocation(
            GameState.NewGameLocationId,
            extraScripts: new ScriptProgram(ProbeScript, 2, 8, 0, 0, Probe));
        ScriptTask probe = session.StartScript(ProbeScript, [], 0);
        var seen = new List<int>();
        var stood = new List<int>();
        for (int frame = 0; frame < 6; frame++)
        {
            stood.Add(session.World.CoarseX);
            session.Tick(WalkUp);
            seen.Add(probe.Locals[0] | (probe.Locals[1] << 8));
        }

        // Three fine units a frame from 396: the coarse place changes on most frames.
        Assert.Equal([396, 396, 397, 398, 399, 399], stood);
        Assert.Equal(stood, seen);
    }

    [Fact]
    public void Exit_Reached_LeavesBeforeAnyoneMoves()
    {
        GameAssets assets = GameAssets.Load();
        LocationExit exit = Assert.Single(assets.GetLocation(GameState.NewGameLocationId).Exits);
        GameSession session = CutscenePlaybackTests.LoadLocation(GameState.NewGameLocationId, assets, includeTriggers: true);
        session.World.PlaceAt(exit.Box.LowX, exit.Box.LowY, exit.Box.LowZ, 1);

        Assert.Equal(31, session.Tick(WalkUp));
        Assert.Equal(exit.Box.LowX << 2, session.World.FineX);
        Assert.Equal(exit.Box.LowY << 2, session.World.FineY);
    }

    [Fact]
    public void Camera_InsideItsLimits_AimsAtTheExactPlace()
    {
        // Row aim: $0910 - (x + y) / 2 + $0100 - z. Column aim: $0400 + y - x.
        var box = new CameraBox(0, 0x7FFF, 0, 0x7FFF);
        var free = new RoomCamera();
        var limited = new RoomCamera();
        free.PlaceAtSpawn(400, 402, 64, null);
        limited.PlaceAtSpawn(400, 402, 64, box);

        Assert.Equal((0x0100 + 2) << 2, free.X);
        Assert.Equal((free.X, free.Y), (limited.X, limited.Y));
    }

    [Theory]
    [InlineData(15, 0)]
    [InlineData(16, 4)]
    [InlineData(-1, -4)]
    [InlineData(-16, -4)]
    [InlineData(400, 32)]
    [InlineData(-400, -32)]
    public void Camera_Speed_IsAQuarterOfTheDistanceInStepsOfFour(int distance, int expected)
    {
        var camera = new RoomCamera();
        camera.PlaceAtSpawn(400, 400, 64, null);
        int fineX = 400 << 2;

        camera.Follow(fineX, fineX + distance, 64 << 2, null);

        Assert.Equal(expected, camera.SpeedX);
    }

    [Fact]
    public void PartyTrail_Runners_WalkSixteenStepsApart()
    {
        var follow = new PartyFollow();
        for (int step = 0; step < 16; step++)
        {
            follow.Record(step, 0, 256, 1);
        }

        Assert.False(follow.TrySample(1, out _, out _, out _, out _));
        for (int step = 16; step <= 48; step++)
        {
            follow.Record(step, 0, 256, 1);
        }

        Assert.True(follow.TrySample(1, out int first, out _, out _, out _));
        Assert.True(follow.TrySample(2, out int second, out _, out _, out _));
        Assert.True(follow.TrySample(3, out int third, out _, out _, out _));
        Assert.Equal((32, 16, 0), (first, second, third));
    }

    [Fact]
    public void Notice_CountOfOne_ClosesAtTheEndOfItsFrameAndZeroStaysUp()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        var task = new ScriptTask(session.GetScript(0), [], 0);
        session.CallNative(0xC7, [2, 23, 7, 3, 0, 15, 1], task);
        Assert.NotNull(session.Notice);
        session.Tick(Idle);
        Assert.Null(session.Notice);

        session.CallNative(0xC7, [2, 23, 7, 3, 0, 15, 0], task);
        for (int frame = 0; frame < 100; frame++)
        {
            session.Tick(Idle);
        }

        Assert.NotNull(session.Notice);
    }

    private static SessionInput Idle { get; } = new(WalkInput.None, PointerInput.None, false, false, 0);

    private static SessionInput WalkUp { get; } =
        new(new WalkInput(true, false, false, false), PointerInput.None, false, false, 0);
}
