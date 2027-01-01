namespace Shadowrun.Core.World;

public static class ActorMotion
{
    public const ushort CollideFlag = 0x0040;
    public const ushort FallFlag = 0x0020;
    public const ushort BlockedFlag = 0x0008;
    public const int LowestFineZ = 0x0100;
    public const int ArriveDistance = 16;
    public const int AxisCommit = 12;
    public const int BlockedWait = 30;
    public const int WalkAction = 2;

    private static readonly int[] Speed2X = [0, 2, 2, 2, 0, -2, -2, -2];
    private static readonly int[] Speed2Y = [2, 2, 0, -2, -2, -2, 0, 2];
    private static readonly int[] Speed4X = [0, 3, 4, 3, 0, -3, -4, -3];
    private static readonly int[] Speed4Y = [4, 3, 0, -3, -4, -3, 0, 3];

    public static void StartPoint(PlacedObject obj, int fineX, int fineY, int mode)
    {
        obj.Motion = true;
        obj.MotionWait = 1;
        obj.MotionMode = mode;
        obj.DestIsObject = false;
        obj.DestFineX = fineX;
        obj.DestFineY = fineY;
        obj.DestSlot = 0;
        obj.LastAimFacing = null;
    }

    /// <summary>Follows an object, even one that is gone: its slot keeps the last position.</summary>
    public static void StartObject(PlacedObject obj, ushort target, int mode)
    {
        obj.Motion = true;
        obj.MotionWait = 1;
        obj.MotionMode = mode;
        obj.DestIsObject = true;
        obj.DestFineX = 0;
        obj.DestFineY = 0;
        obj.DestSlot = target;
        obj.LastAimFacing = null;
    }

    public static bool Aim(PlacedObject obj, IReadOnlyList<PlacedObject> objects)
    {
        if (!obj.Motion)
        {
            return false;
        }

        obj.MotionWait--;
        if (obj.MotionWait != 0)
        {
            return false;
        }

        (int goalX, int goalY) = Goal(obj, objects);

        // A goal left of or above the room is stored as a large word, so the difference is signed.
        int dx = (short)(goalX - obj.FineX);
        int dy = (short)(goalY - obj.FineY);
        int absX = Math.Abs(dx);
        int absY = Math.Abs(dy);
        if (absX + absY < ArriveDistance)
        {
            obj.VelX = 0;
            obj.VelY = 0;
            obj.Motion = false;
            obj.MotionWait = 0;
            return true;
        }

        int wait = 2;
        bool oneAxis = (obj.MotionMode & 1) != 0;
        int facing = oneAxis
            ? Mode1Facing(obj, dx, dy, absX, absY, ref wait)
            : Mode0Facing(dx, dy, absX, absY);

        // A straight walk changes course at once, but turns only when two aims in a row agree.
        if (oneAxis || obj.LastAimFacing is null || obj.LastAimFacing == facing)
        {
            ActionPlayback.Turn(obj, facing);
        }

        obj.LastAimFacing = facing;
        bool fast = obj.Action == WalkAction && obj.ActionActive && !obj.AnimationDone;
        obj.VelX = fast ? Speed4X[facing] : Speed2X[facing];
        obj.VelY = fast ? Speed4Y[facing] : Speed2Y[facing];
        obj.MotionWait = wait;
        return false;
    }

    /// <summary>Moves an object one frame: X, then Y, then up or down.</summary>
    public static void Integrate(PlacedObject obj, CollisionWorld collision, IReadOnlyList<SolidObject> solids)
    {
        obj.Blocked = false;
        ApplyAxis(obj, collision, solids, axisX: true);
        ApplyAxis(obj, collision, solids, axisX: false);
        ApplyHeight(obj, collision, solids);
    }

    private static void ApplyHeight(PlacedObject obj, CollisionWorld collision, IReadOnlyList<SolidObject> solids)
    {
        if ((obj.Flags & FallFlag) != 0)
        {
            obj.VelZ--;
        }

        int next = obj.FineZ + obj.VelZ;
        if (next == obj.FineZ && next >= LowestFineZ)
        {
            return;
        }

        bool lands = next < LowestFineZ
            || ((obj.Flags & CollideFlag) != 0
                && !WalkCollision.ProbeStanding(
                    collision,
                    obj.Body.At(obj.FineX >> 2, obj.FineY >> 2, next >> 2),
                    obj,
                    solids).Free);
        if (lands)
        {
            obj.VelZ = 0;
            return;
        }

        obj.FineZ = next;
    }

    private static int Mode0Facing(int dx, int dy, int absX, int absY)
    {
        if ((absY >> 1) >= absX)
        {
            return dy < 0 ? 4 : 0;
        }

        if ((absX >> 1) >= absY)
        {
            return dx < 0 ? 6 : 2;
        }

        if (dx < 0)
        {
            return dy < 0 ? 5 : 7;
        }

        return dy < 0 ? 3 : 1;
    }

    private static int Mode1Facing(PlacedObject obj, int dx, int dy, int absX, int absY, ref int wait)
    {
        bool preferY = (obj.MotionMode & 2) != 0;
        if (obj.Blocked)
        {
            // The preferred axis stays the same, so the next free aim returns to it.
            wait = BlockedWait;
            return preferY ? XFacing(dx) : YFacing(dy);
        }

        if (!preferY)
        {
            if (absX >= AxisCommit)
            {
                return XFacing(dx);
            }

            obj.MotionMode |= 2;
            return YFacing(dy);
        }

        if (absY >= AxisCommit)
        {
            return YFacing(dy);
        }

        obj.MotionMode &= ~2;
        return XFacing(dx);
    }

    private static int XFacing(int dx) => dx < 0 ? 6 : 2;

    private static int YFacing(int dy) => dy < 0 ? 4 : 0;

    private static (int X, int Y) Goal(PlacedObject obj, IReadOnlyList<PlacedObject> objects)
    {
        if (!obj.DestIsObject)
        {
            return (obj.DestFineX, obj.DestFineY);
        }

        // Scripts also follow "no target". That walks toward the corner where X and Y are 0.
        return obj.DestSlot < objects.Count
            ? (objects[obj.DestSlot].FineX, objects[obj.DestSlot].FineY)
            : (0, 0);
    }

    private static void ApplyAxis(
        PlacedObject obj,
        CollisionWorld collision,
        IReadOnlyList<SolidObject> solids,
        bool axisX)
    {
        int delta = axisX ? obj.VelX : obj.VelY;
        if (delta == 0)
        {
            return;
        }

        int nextX = axisX ? obj.FineX + delta : obj.FineX;
        int nextY = axisX ? obj.FineY : obj.FineY + delta;
        if ((obj.Flags & CollideFlag) == 0)
        {
            obj.FineX = nextX;
            obj.FineY = nextY;
            return;
        }

        WalkerBody walker = obj.Body.At(nextX >> 2, nextY >> 2, obj.FineZ >> 2);
        WalkHit hit = axisX
            ? WalkCollision.ProbeX(collision, walker, delta, obj, solids)
            : WalkCollision.ProbeY(collision, walker, delta, obj, solids);
        if (WalkCollision.BlocksAxis(hit))
        {
            obj.Blocked = true;
            return;
        }

        if (WalkCollision.Climbs(hit))
        {
            obj.FineZ += hit.Height << JakeWalk.FineShift;
            obj.VelZ = 0;
        }

        obj.FineX = nextX;
        obj.FineY = nextY;
    }
}
