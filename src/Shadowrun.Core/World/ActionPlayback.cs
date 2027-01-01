namespace Shadowrun.Core.World;

public static class ActionPlayback
{
    public static void Start(PlacedObject obj, ActionTiming timing)
    {
        obj.ActionActive = true;
        obj.AnimationDone = false;
        obj.AnimSpeed = timing.Speed;
        obj.AnimAccumulator = 0x80;
        obj.AnimRemaining = 1;
        obj.AnimLoopWord = timing.Loops ? timing.FrameCount : timing.FrameCount | 0x80;
        obj.AnimFrame = 0;
        obj.AnimTiming = timing;
    }

    /// <summary>
    /// Turns an object. A looping action keeps its place in the cycle and advances on the next step.
    /// A one-shot action, finished or not, starts again in the new facing.
    /// </summary>
    public static void Turn(PlacedObject obj, int facing)
    {
        if (obj.Facing == facing)
        {
            return;
        }

        obj.Facing = facing;
        if (!obj.ActionActive)
        {
            return;
        }

        if (obj.AnimLoopWord is > 0 and < 0x80)
        {
            obj.AnimAccumulator = 0x80;
            return;
        }

        Start(obj, obj.AnimTiming);
    }

    public static void Stop(PlacedObject obj)
    {
        obj.ActionActive = false;
        obj.AnimationDone = false;
        obj.AnimSpeed = 0;
        obj.AnimAccumulator = 0;
        obj.AnimRemaining = 0;
        obj.AnimLoopWord = 0;
        obj.AnimFrame = 0;
        obj.HasPicture = false;
    }

    public static bool Step(PlacedObject obj)
    {
        if (!obj.ActionActive || obj.AnimationDone)
        {
            return false;
        }

        int sum = obj.AnimAccumulator + obj.AnimSpeed;
        obj.AnimAccumulator = sum & 0x7F;
        if (sum < 0x80)
        {
            return false;
        }

        obj.HasPicture = true;
        obj.AnimRemaining--;
        if (obj.AnimRemaining != 0)
        {
            obj.AnimFrame++;
            return false;
        }

        if (obj.AnimLoopWord == 0)
        {
            obj.AnimationDone = true;
            obj.AnimSpeed = 0;
            return true;
        }

        obj.AnimFrame = 0;
        if (obj.AnimLoopWord < 0x80)
        {
            obj.AnimRemaining = obj.AnimLoopWord;
            return false;
        }

        obj.AnimRemaining = obj.AnimLoopWord & 0x7F;
        obj.AnimLoopWord = 0;
        return false;
    }
}
