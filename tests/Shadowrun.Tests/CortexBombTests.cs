using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class CortexBombTests
{
    private const int HourFrames = 3540;

    [Fact]
    public void Clock_RunsOutAfterThirtyHours()
    {
        var bomb = new CortexBomb();
        bomb.Start();
        int frames = 0;
        int hours = 0;
        while (!bomb.HasExpired)
        {
            hours += bomb.Step() == BombEvent.Hour ? 1 : 0;
            frames++;
        }

        // 29 hours are announced, and each announcement takes a frame of its own.
        Assert.Equal(29, hours);
        Assert.Equal((30 * HourFrames) + 29, frames);
        Assert.Equal(BombEvent.None, bomb.Step());
        Assert.True(bomb.HasExpired);
    }

    [Theory]
    [InlineData(29, 64, 56)]
    [InlineData(0, 32, 111)]
    public void Ticking_DoublesInTheLastHour(int hour, int spacing, int count)
    {
        CortexBomb bomb = AtStartOfHour(hour);
        List<int> ticks = [];
        for (int frame = 1; frame <= HourFrames; frame++)
        {
            if (bomb.Step() == BombEvent.Tick)
            {
                ticks.Add(frame);
            }
        }

        Assert.Equal(count, ticks.Count);
        Assert.Equal(HourFrames, ticks[^1]);
        Assert.All(ticks.Zip(ticks.Skip(1)), pair => Assert.Equal(spacing, pair.Second - pair.First));
    }

    [Theory]
    [InlineData(29, "29", "hours before your Cortex bomb goes off.")]
    [InlineData(2, "2", "hours before your Cortex bomb goes off.")]
    [InlineData(1, "1", "hour before your Cortex bomb goes off.")]
    public void HourNotice_ShowsTheHoursLeftForThreeSeconds(int hour, string number, string line)
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        RunTo(session.State.Bomb, hour, frames: 0);

        session.Tick(Idle());

        NoticeWindow notice = Assert.Single(session.Notices, IsBombNotice);
        Assert.Equal(TextLayout.Join(number, line), notice.Text);
        Assert.Equal((hour - 1, HourFrames), (session.State.Bomb.Hours, session.State.Bomb.Frames));
        for (int frame = 0; frame < 179; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Contains(session.Notices, IsBombNotice);
        session.Tick(Idle());
        Assert.DoesNotContain(session.Notices, IsBombNotice);
    }

    [Fact]
    public void Ticking_PlaysEffect26OnThreeVoices()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        RunTo(session.State.Bomb, hour: 5, frames: 129);
        session.TakeAudioCues();

        session.Tick(Idle());

        AudioCue cue = Assert.Single(session.TakeAudioCues(), cue => cue.Kind == AudioCueKind.Effect && cue.Id == 0x26);
        Assert.Equal(7, cue.Voices);
        Assert.Equal(SoundPan.Pack(0x3E, 0x3F), cue.Volume);
    }

    [Fact]
    public void OpenWindow_HoldsTheClock()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        CortexBomb bomb = session.State.Bomb;
        bomb.Start();
        session.Tick(Idle());
        Assert.Equal(HourFrames - 1, bomb.Frames);

        session.Tick(Idle() with { OpenStatus = true });
        Assert.NotNull(session.StatusView);
        int held = bomb.Frames;
        for (int frame = 0; frame < 100; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotNull(session.StatusView);
        Assert.Equal(held, bomb.Frames);
    }

    private static bool IsBombNotice(NoticeWindow notice) => notice.Window == WindowLayout.CortexBomb;

    private static CortexBomb AtStartOfHour(int hour)
    {
        var bomb = new CortexBomb();
        RunTo(bomb, hour, HourFrames);
        return bomb;
    }

    private static void RunTo(CortexBomb bomb, int hour, int frames)
    {
        bomb.Start();
        while (bomb.Hours != hour || bomb.Frames != frames)
        {
            bomb.Step();
        }
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
