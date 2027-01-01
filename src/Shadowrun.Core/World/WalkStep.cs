namespace Shadowrun.Core.World;

public readonly record struct WalkStep(int Facing, int DeltaX, int DeltaY)
{
    public static WalkStep Idle { get; } = new(-1, 0, 0);

    public bool IsIdle => Facing < 0;
}

public static class WalkTable
{
    public const int NoDirection = 0x10;

    private static readonly int[] PadDirections =
    [
        0x10, 0x0E, 0x06, 0x10, 0x0A, 0x0C, 0x08, 0x0A,
        0x02, 0x00, 0x04, 0x02, 0x10, 0x0E, 0x06, 0x10
    ];

    private static readonly int[] StepX = [0, 3, 4, 3, 0, -3, -4, -3, 0];
    private static readonly int[] StepY = [4, 3, 0, -3, -4, -3, 0, 3, 0];

    public static WalkStep FromPad(WalkInput input, byte controlType = 0)
    {
        int direction = PadDirections[input.PadNibble];
        if (direction >= NoDirection)
        {
            return WalkStep.Idle;
        }

        if (controlType != 0)
        {
            direction = (direction - controlType - controlType) & 0x0E;
        }

        int index = direction >> 1;
        return new WalkStep(index, StepX[index], StepY[index]);
    }
}
