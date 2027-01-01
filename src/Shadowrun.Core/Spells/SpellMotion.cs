using Shadowrun.Core.World;

namespace Shadowrun.Core.Spells;

public static class SpellMotion
{
    private const int FlightShift = 5;
    private const int LeapShift = 4;

    /// <summary>Straight flight to an object. Returns the frames it takes.</summary>
    public static int StepToward(PlacedObject mover, PlacedObject target) =>
        Aim(mover, target.FineX, target.FineY, target.FineZ, FlightShift);

    /// <summary>A thrown object: half the speed of a straight flight, with an upward push.</summary>
    public static int LeapToward(PlacedObject mover, PlacedObject target) =>
        JumpToward(mover, target.FineX, target.FineY, target.FineZ);

    public static int JumpToward(PlacedObject mover, int targetX, int targetY, int targetZ)
    {
        int steps = Aim(mover, targetX, targetY, targetZ, LeapShift);
        mover.VelZ += steps >> 1;
        return steps;
    }

    private static int Aim(PlacedObject mover, int targetX, int targetY, int targetZ, int shift)
    {
        int dx = targetX - mover.FineX;
        int dy = targetY - mover.FineY;
        int dz = targetZ - mover.FineZ;
        int steps = Math.Max(1, (Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz)) >> shift);
        int divisor = steps & 0xFF;
        mover.VelX = DivideAxis(dx, divisor);
        mover.VelY = DivideAxis(dy, divisor);
        mover.VelZ = DivideAxis(dz, divisor);
        return steps;
    }

    private static int DivideAxis(int delta, int divisor)
    {
        // A step count of 256 leaves a divisor of 0, and that stops the axis.
        return divisor == 0 ? 0 : delta / divisor;
    }

    public static void Integrate(IEnumerable<PlacedObject> objects)
    {
        foreach (PlacedObject obj in objects)
        {
            if (obj.Removed || obj.Halted)
            {
                continue;
            }

            obj.FineX += obj.VelX;
            obj.FineY += obj.VelY;
            obj.FineZ += obj.VelZ;
        }
    }
}
