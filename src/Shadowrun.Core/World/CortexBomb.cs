namespace Shadowrun.Core.World;

public enum BombEvent
{
    None,

    /// <summary>The audible tick.</summary>
    Tick,

    /// <summary>An hour is over, and the hours left are shown.</summary>
    Hour
}

public sealed class CortexBomb
{
    public const int StartHours = 29;
    public const int FramesPerHour = 0x0DD4;
    public const ushort StoppedHours = 0xFFFF;
    private const int FramesPerTick = 64;
    private const int LastHourFramesPerTick = 32;

    public ushort Hours { get; private set; } = StoppedHours;
    public ushort Frames { get; private set; }

    public bool IsStopped => Hours == StoppedHours;

    public bool IsRunning => !IsStopped && (Hours != 0 || Frames != 0);

    public bool HasExpired => Hours == 0 && Frames == 0;

    public bool BlocksSave => !IsStopped;

    public void Start()
    {
        Hours = StartHours;
        Frames = FramesPerHour;
    }

    public void Stop()
    {
        Hours = StoppedHours;
    }

    /// <summary>One frame of a room.</summary>
    public BombEvent Step()
    {
        if (!IsRunning)
        {
            return BombEvent.None;
        }

        if (Frames != 0)
        {
            Frames--;
            int framesPerTick = Hours == 0 ? LastHourFramesPerTick : FramesPerTick;
            return Frames % framesPerTick == 0 ? BombEvent.Tick : BombEvent.None;
        }

        Frames = FramesPerHour;
        Hours--;
        return BombEvent.Hour;
    }
}
