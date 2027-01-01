namespace Shadowrun.Core.World;

public readonly record struct ColourCycle(int Speed, int Steps, bool Backward);

/// <summary>
/// Steps the room's colour-cycling scenery. A room runs at most two cycles, and only one of them can
/// step in a frame: when the first steps, the second waits without adding its speed.
/// </summary>
public sealed class ColourCycles
{
    public const int MaxCycles = 2;
    private const int StepBit = 0x80;

    private readonly ColourCycle[] _cycles;
    private readonly int[] _timers;
    private readonly int[] _steps;

    public ColourCycles(IEnumerable<ColourCycle> cycles)
    {
        _cycles = cycles.Take(MaxCycles).ToArray();
        _timers = new int[_cycles.Length];
        _steps = new int[_cycles.Length];
    }

    public int Count => _cycles.Length;

    public int StepOf(int cycle) => _steps[cycle];

    public void Tick()
    {
        for (int i = 0; i < _cycles.Length; i++)
        {
            ColourCycle cycle = _cycles[i];
            int timer = _timers[i] + cycle.Speed;
            _timers[i] = timer & (StepBit - 1);
            if ((timer & StepBit) == 0)
            {
                continue;
            }

            int step = _steps[i] + (cycle.Backward ? -1 : 1);
            _steps[i] = (step + cycle.Steps) % cycle.Steps;
            return;
        }
    }
}
