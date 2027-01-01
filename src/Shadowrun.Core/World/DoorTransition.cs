namespace Shadowrun.Core.World;

public static class DoorTransition
{
    public static int? FindDestination(IReadOnlyList<RoomExit> exits, int x, int y, int z)
    {
        foreach (RoomExit exit in exits)
        {
            if (exit.Box.Contains(x, y, z))
            {
                return exit.Destination;
            }
        }

        return null;
    }
}
