namespace Shadowrun.Core.World;

/// <summary>The space a solid object fills, such as a closed door, a person or a parked car.</summary>
public readonly record struct SolidObject(int Slot, CollisionVolume Volume)
{
    public const ushort SolidFlag = 0x0100;
    public const ushort RunnerClass = 0x0003;

    /// <summary>
    /// Takes every solid object where it stands now. An object with no started action, or with
    /// an action of no height, fills no space.
    /// </summary>
    public static IReadOnlyList<SolidObject> Snapshot(IReadOnlyList<PlacedObject> objects)
    {
        var solids = new List<SolidObject>();
        foreach (PlacedObject obj in objects)
        {
            if (!obj.Removed && obj.ActionActive && (obj.Flags & SolidFlag) != 0 && obj.Box.Height != 0)
            {
                solids.Add(new SolidObject(obj.Slot, obj.Body.Volume));
            }
        }

        return solids;
    }

    /// <summary>An object never blocks itself, and Jake never blocks a hired runner.</summary>
    public bool Ignores(PlacedObject mover) =>
        Slot == mover.Slot || (Slot == ObjectPlacement.JakeSlot && IsRunner(mover));

    public static bool IsRunner(PlacedObject mover) => (mover.Flags & RunnerClass) == RunnerClass;
}
