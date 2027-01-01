namespace Shadowrun.Core.World;

/// <summary>The brightness of the whole picture of a room: scenery, objects, and windows alike.</summary>
public sealed class BrightnessFade
{
    public const int Full = 15;
    private const int FirstStepDelay = 8;

    /// <summary>0 is black and 15 is full brightness.</summary>
    public int Brightness { get; private set; } = Full;

    /// <summary>Frames between two brightness steps. Negative gets darker, and 0 holds the brightness.</summary>
    public int Step { get; private set; }

    /// <summary>Frames left until the next brightness step.</summary>
    public int Timer { get; private set; }

    public static BrightnessFade FromBlack(int step)
    {
        var fade = new BrightnessFade { Brightness = 0 };
        fade.Start(step);
        return fade;
    }

    public void Start(int step)
    {
        Step = step;
        Timer = Math.Abs(step) + FirstStepDelay;
    }

    public void Blacken()
    {
        Step = 0;
        Brightness = 0;
    }

    public void Tick()
    {
        if (Step == 0 || --Timer != 0)
        {
            return;
        }

        Timer = Math.Abs(Step);
        if (Brightness == (Step < 0 ? 0 : Full))
        {
            Step = 0;
            return;
        }

        Brightness += Math.Sign(Step);
    }
}
