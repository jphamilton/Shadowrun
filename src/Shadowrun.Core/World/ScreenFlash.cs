namespace Shadowrun.Core.World;

/// <summary>
/// The colour a script adds to, or takes from, the room scenery. Objects, windows, and the pointer keep
/// their own colours. Levels are 0-31 per channel.
/// </summary>
public sealed class ScreenFlash
{
    public const int DarkLevel = 5;
    private const ushort DarkBit = 0x0001;
    private const ushort WhiteBit = 0x0002;
    private const ushort RedBit = 0x0004;
    private const ushort ClearBit = 0x8000;
    private const int RestPhase = 0x180;
    private const int PhaseMask = 0x1FF;
    private const int WhiteStep = 0x40;
    private const int RedStep = 0x10;

    private readonly byte[] _wave;
    private int _phase = RestPhase;

    public ScreenFlash(byte[] wave)
    {
        _wave = wave;
    }

    /// <summary>The word scripts read and write to choose an effect.</summary>
    public ushort Word { get; set; }

    public int Red { get; private set; }
    public int Green { get; private set; }
    public int Blue { get; private set; }
    public bool Subtracts { get; private set; }
    public bool Visible => (Red | Green | Blue) != 0;

    /// <summary>Runs one location frame. With no effect chosen, the last colour stays.</summary>
    public void Tick()
    {
        if ((Word & ClearBit) != 0)
        {
            Word &= unchecked((ushort)~(ClearBit | DarkBit | WhiteBit));
            Hide();
        }
        else if ((Word & DarkBit) != 0)
        {
            Word &= unchecked((ushort)~DarkBit);
            Show(DarkLevel, DarkLevel, DarkLevel, subtracts: true);
        }
        else if ((Word & WhiteBit) != 0)
        {
            int level = NextLevel(WhiteStep, divisor: 8);
            Show(level, level, level, subtracts: false);
            if (_phase == RestPhase)
            {
                Word &= unchecked((ushort)~WhiteBit);
            }
        }
        else if ((Word & RedBit) != 0)
        {
            Show(NextLevel(RedStep, divisor: 16), 0, 0, subtracts: false);
        }
    }

    /// <summary>Removes the colour but keeps the chosen effect, as opening a full-screen window does.</summary>
    public void Hide() => Show(0, 0, 0, subtracts: false);

    private int NextLevel(int step, int divisor)
    {
        _phase = (_phase + step) & PhaseMask;
        return Math.Max(_wave[_phase] / divisor - 1, 0);
    }

    private void Show(int red, int green, int blue, bool subtracts)
    {
        Red = red;
        Green = green;
        Blue = blue;
        Subtracts = subtracts;
    }
}
