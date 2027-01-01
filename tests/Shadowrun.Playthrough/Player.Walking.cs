using Shadowrun.Core.Runners;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Playthrough;

/// <summary>Finds a way through a room and walks it.</summary>
internal sealed partial class Player
{
    private const int FramesPerStep = 4;
    private const int LongestSearch = 40000;
    private const int FineUnits = 4;
    private const int RoomSize = 4096;
    private const int LiftWaitFrames = 300;

    /// <summary>Object flag of a person, who may step aside.</summary>
    private const int PersonFlag = 0x0040;
    private const int ExaminableFlag = 0x0100;

    /// <summary>Returns true for a position, in fine units, that a walk may end at.</summary>
    private delegate bool Goal(int x, int y, int z);

    /// <summary>Returns how far a position, in fine units, is from the goal, in coarse units.</summary>
    private delegate int Estimate(int x, int y, int z);

    private readonly record struct Step(PadButtons Pad, int X, int Y);

    private readonly record struct Node(int X, int Y, int Z, int VelZ, int Previous, int Depth, PadButtons Pad);

    private readonly record struct Bounds(int LowX, int LowY, int HighX, int HighY)
    {
        public static readonly Bounds Room = new(0, 0, RoomSize - 1, RoomSize - 1);

        public bool Contains(int x, int y) => x >= LowX && x <= HighX && y >= LowY && y <= HighY;
    }

    private readonly Dictionary<(int, int), CollisionWorld> _nearWalls = [];
    private CollisionWorld? _roomWalls;
    private int _searched;
    private (int X, int Y, int Z) _nearest;
    private int _doorRoom = -1;
    private bool _clearingTheWay;

    private void Exit(int destination) => ThroughDoors(() => WalkOut(destination));

    private void WalkOut(int destination)
    {
        RoomExit[] exits = World.Exits.Where(exit => exit.Destination == destination).ToArray();
        if (exits.Length == 0)
        {
            throw new StallException($"room {World.LocationId} has no exit to {destination}");
        }

        int room = game.Rooms;
        Walk(
            (x, y, z) => ExitAt(x, y, z) == destination,
            $"exit {destination}",
            (x, y, _) => exits.Min(exit =>
                Math.Abs((x >> 2) - ((exit.Box.LowX + exit.Box.HighX) / 2))
                + Math.Abs((y >> 2) - ((exit.Box.LowY + exit.Box.HighY) / 2))),
            destination);
        for (int i = 0; i < 10 && game.Rooms == room; i++)
        {
            Wait(1);
        }

        if (game.Rooms == room)
        {
            throw new StallException($"stood in exit {destination} but stayed in {World.LocationId}");
        }

        Settle();
    }

    private void StepOnTrigger(int script)
    {
        CollisionVolume[] boxes = World.Scripts.Where(trigger => trigger.Script == script).Select(trigger => trigger.Box).ToArray();
        if (boxes.Length == 0)
        {
            throw new StallException($"no trigger {script}");
        }

        int room = game.Rooms;
        bool avoided = _avoidedTriggers.Remove(script);
        ThroughDoors(() => Walk(
            (x, y, z) => boxes.Any(box => box.Contains(x >> 2, y >> 2, z >> 2)),
            $"trigger {script}",
            (x, y, _) => boxes.Min(box => Gap(x >> 2, box.LowX, box.HighX) + Gap(y >> 2, box.LowY, box.HighY))));
        for (int i = 0; i < 30 && game.Rooms == room; i++)
        {
            Wait(1);
        }

        _avoidedTriggers.Add(MorgueTrigger);
        if (avoided)
        {
            _avoidedTriggers.Add(script);
        }

        Settle();
    }

    private void GoTo(int coarseX, int coarseY, int tolerance) => Walk(
        (x, y, _) => Math.Abs((x >> 2) - coarseX) + Math.Abs((y >> 2) - coarseY) <= tolerance,
        $"{coarseX},{coarseY}",
        (x, y, _) => Math.Abs((x >> 2) - coarseX) + Math.Abs((y >> 2) - coarseY));

    private void GoNear(PlacedObject item, int margin = 24) => Walk(
        (x, y, z) => InReach(item, x, y, z, margin),
        $"{item.Name} ({item.Actor})",
        (x, y, _) => Distance(item, x, y) / FineUnits);

    private static bool InReach(PlacedObject item, int x, int y, int z, int margin) =>
        Distance(item, x, y) < ActionMenu.ReachXy - margin && Math.Abs(z - item.FineZ) < ActionMenu.ReachZ;

    private static int Gap(int value, int low, int high) => value < low ? low - value : value > high ? value - high : 0;

    /// <summary>Repeats a walk after it opens the door nearest to where the search ended.</summary>
    private void ThroughDoors(Action walk)
    {
        const int attempts = 4;
        for (int attempt = 1; ; attempt++)
        {
            int room = game.Rooms;
            bool last = attempt == attempts;
            _doorRoom = last ? -1 : room;
            try
            {
                walk();
                _doorRoom = -1;
                return;
            }
            catch (StallException stall) when (!last
                && game.Rooms == room
                && stall.Message.StartsWith("no way", StringComparison.Ordinal))
            {
                _doorRoom = -1;
                (int x, int y, _) = _nearest;
                if (NextDoor(room) is not { } door)
                {
                    // Lift doors and automatic doors open by themselves while Jake waits beside them.
                    if (attempt > 2 || _nearest == default)
                    {
                        throw;
                    }

                    game.Log($"  (waits at {x >> 2},{y >> 2})");
                    WaitAt(x, y, LiftWaitFrames);
                    if (game.Rooms != room)
                    {
                        throw;
                    }

                    continue;
                }

                _openedDoors.Add((room, door.Slot));
                game.Log($"  (opens {door.Name} {door.Actor})");
                if (IsAutomatic(door))
                {
                    WaitAt(x, y, 90);
                }
                else
                {
                    Do($"{door.Actor}", "Open");
                    Wait(40);
                    Settle(4);
                }
            }
        }
    }

    private void WaitAt(int x, int y, int frames)
    {
        GoTo(x >> 2, y >> 2, 6);
        Wait(frames);
        Settle(4);
    }

    private static bool IsAutomatic(PlacedObject door) => door.Name == "Automatic Door";

    private PlacedObject? NextDoor(int room) => World.Objects
        .Where(item => !item.Removed
            && item.Name is { } name
            && (name.Contains("Door") || name.Contains("doors") || name.Contains("Gate"))
            && (item.Flags & ExaminableFlag) != 0
            && !name.Contains("Fridge")
            && !name.Contains("Elevator")
            && !_openedDoors.Contains((room, item.Slot))
            && (IsAutomatic(item) || Offers(item, "Open")))
        .OrderBy(item => Distance(item, _nearest.X, _nearest.Y))
        .FirstOrDefault();

    private bool Offers(PlacedObject item, string verb) =>
        Session.ObjectTask(item.Slot)?.Innermost.WaitMask is ushort mask and not 0xFFFF
        && ActionMenu.Build(mask, []).Any(choice => choice.Label == verb);

    /// <summary>Walks with the pad until the goal holds, a window opens, or the room changes.</summary>
    private void Walk(Goal goal, string what, Estimate estimate, int? through = null, int attempts = 300)
    {
        int room = game.Rooms;
        int blocked = 0;
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            if (game.Rooms != room || game.Over)
            {
                return;
            }

            if (Session.WaitsForButton || InScene)
            {
                Settle(1);
                if (game.Rooms != room)
                {
                    return;
                }
            }

            if (Session.Conversation is not null && through is not null)
            {
                EndTalk();
                continue;
            }

            if (WindowOpen || InMatrix)
            {
                return;
            }

            if (World.Pointer.IsOpen)
            {
                ClosePointer();
                Wait(5);
                continue;
            }

            if (goal(World.FineX, World.FineY, World.FineZ))
            {
                return;
            }

            (IReadOnlyList<Step>? path, bool crowded) = FindWay(goal, what, estimate, through, room);
            if (path is not null)
            {
                if (!Follow(path, goal, room))
                {
                    return;
                }
            }
            else if (crowded)
            {
                blocked++;
                if (!MakeWay(what, blocked, attempt))
                {
                    return;
                }
            }
            else if (attempt < 3 || (attempt < 20 && _searched < 40))
            {
                Wait(30);
            }
            else
            {
                throw new StallException(
                    $"no way to {what} in room {World.LocationId} from {World.CoarseX},{World.CoarseY},{World.CoarseZ}; "
                    + $"nearest {_nearest.X >> 2},{_nearest.Y >> 2},{_nearest.Z >> 2}");
            }
        }

        throw new StallException(
            $"could not reach {what} in room {World.LocationId}, stuck at {World.CoarseX},{World.CoarseY},{World.CoarseZ}");
    }

    /// <summary>Returns the path, or whether only people stand in the way.</summary>
    private (IReadOnlyList<Step>? Path, bool Crowded) FindWay(Goal goal, string what, Estimate estimate, int? through, int room)
    {
        Bounds bounds = UsedPart();
        IReadOnlyList<Step>? path = Search(goal, estimate, through, bounds);
        if (path is null && _doorRoom == room && NextDoor(room) is not null)
        {
            throw new StallException($"no way to {what} in room {World.LocationId}: a door is closed");
        }

        if (path is null && _searched < 8000)
        {
            path = Search(goal, estimate, through, bounds, gridShift: 2);
        }

        if (path is not null)
        {
            return (path, false);
        }

        if (Search(goal, estimate, through, bounds, ignorePeople: true) is not null)
        {
            return (null, true);
        }

        return (_searched > 20000 ? Search(goal, estimate, through, Bounds.Room) : null, false);
    }

    /// <summary>Returns false when the room changed.</summary>
    private bool Follow(IReadOnlyList<Step> path, Goal goal, int room)
    {
        const int longest = 61;
        int off = 0;
        foreach (Step step in path.Take(longest))
        {
            for (int frame = 0; frame < FramesPerStep; frame++)
            {
                Hold(step.Pad, 1);
                if (game.Rooms != room || game.Over)
                {
                    return false;
                }

                if (WalkIsInterrupted() || InMatrix || goal(World.FineX, World.FineY, World.FineZ))
                {
                    break;
                }
            }

            if (WalkIsInterrupted() || goal(World.FineX, World.FineY, World.FineZ))
            {
                break;
            }

            bool strayed = Math.Abs(World.FineX - step.X) + Math.Abs(World.FineY - step.Y) > 12;
            if (strayed && ++off > 1)
            {
                break;
            }
        }

        return true;
    }

    private bool WalkIsInterrupted() => WindowOpen || Session.WaitsForButton || Session.Cutscene is not null;

    /// <summary>Fights an enemy who stands in the way, or waits for others to move. Returns false when the room changed.</summary>
    private bool MakeWay(string what, int blocked, int attempt)
    {
        if (!_clearingTheWay && Foes(null).OrderBy(DistanceToJake).FirstOrDefault() is { } foe)
        {
            game.Log($"  ({foe.Name} {foe.Actor} stands in the way)");
            _clearingTheWay = true;
            try
            {
                Fight($"{foe.Actor}", 1500);
            }
            catch (StallException stall) when (!game.Died)
            {
                game.Log($"  {stall.Message}");
            }
            finally
            {
                _clearingTheWay = false;
            }

            return blocked <= 6
                ? true
                : throw new StallException($"{foe.Name} blocks the way to {what} in room {World.LocationId}");
        }

        if (blocked > 24)
        {
            throw new StallException($"somebody stands in the way to {what} in room {World.LocationId}");
        }

        int room = game.Rooms;
        if (attempt % 2 == 0)
        {
            Wait(30);
        }
        else
        {
            for (int i = 0; i < 4; i++)
            {
                Wander(10);
            }
        }

        return game.Rooms == room;
    }

    /// <summary>Steps in a random direction, but never into an exit or a trigger.</summary>
    private void Wander(int frames)
    {
        PadButtons pad = RandomDirection();
        WalkStep step = WalkTable.FromPad(WalkOf(pad), World.ControlType);
        for (int frame = 0; frame < frames; frame++)
        {
            for (int ahead = 1; ahead <= 4; ahead++)
            {
                int x = World.FineX + (step.DeltaX * ahead);
                int y = World.FineY + (step.DeltaY * ahead);
                int z = World.FineZ;
                if (ExitAt(x, y, z) is not null
                    || World.Scripts.Any(trigger => trigger.Box.Contains(x >> 2, y >> 2, z >> 2)))
                {
                    return;
                }
            }

            Hold(pad, 1);
        }
    }

    private static WalkInput WalkOf(PadButtons pad) => new(
        (pad & PadButtons.Up) != 0,
        (pad & PadButtons.Down) != 0,
        (pad & PadButtons.Left) != 0,
        (pad & PadButtons.Right) != 0);

    private int? ExitAt(int x, int y, int z) => DoorTransition.FindDestination(World.Exits, x >> 2, y >> 2, z >> 2);

    /// <summary>The part of the room around its exits, triggers, and objects. Searches stay inside it.</summary>
    private Bounds UsedPart()
    {
        const int margin = 220;
        IEnumerable<(int LowX, int LowY, int HighX, int HighY)> boxes = World.Exits.Select(exit => exit.Box)
            .Concat(World.Scripts.Select(trigger => trigger.Box))
            .Select(box => (box.LowX, box.LowY, box.HighX, box.HighY));
        IEnumerable<(int LowX, int LowY, int HighX, int HighY)> points = World.Objects
            .Where(item => !item.Removed && item.Name is not null)
            .Select(item => (item.FineX >> 2, item.FineY >> 2, item.FineX >> 2, item.FineY >> 2));
        (int LowX, int LowY, int HighX, int HighY)[] used = [.. boxes, .. points];
        return new Bounds(
            Math.Max(0, (used.Min(box => box.LowX) - margin) * FineUnits),
            Math.Max(0, (used.Min(box => box.LowY) - margin) * FineUnits),
            Math.Min(RoomSize - 1, (used.Max(box => box.HighX) + margin) * FineUnits),
            Math.Min(RoomSize - 1, (used.Max(box => box.HighY) + margin) * FineUnits));
    }

    /// <summary>
    /// Searches from where Jake stands, the most promising position first. Each step holds one direction for
    /// <see cref="FramesPerStep"/> frames and moves a body like Jake's with the game's own motion rules.
    /// </summary>
    private List<Step>? Search(
        Goal goal,
        Estimate estimate,
        int? through,
        Bounds bounds,
        int gridShift = 4,
        bool ignorePeople = false)
    {
        IReadOnlyList<SolidObject> solids = SolidObject.Snapshot(World.Objects);
        if (ignorePeople)
        {
            solids = solids.Where(solid => (World.Objects[solid.Slot].Flags & PersonFlag) == 0).ToList();
        }

        (PadButtons Pad, WalkStep Walk)[] moves = Directions
            .Select(pad => (pad, WalkTable.FromPad(WalkOf(pad), World.ControlType)))
            .ToArray();
        CollisionVolume[] avoided = World.Scripts
            .Where(trigger => _avoidedTriggers.Contains(trigger.Script))
            .Select(trigger => trigger.Box)
            .ToArray();
        PlacedObject body = JakeBody.CreateAlone();
        var nodes = new List<Node>
        {
            new(World.FineX, World.FineY, World.FineZ, World.Objects[0].VelZ, -1, 0, PadButtons.None)
        };
        var seen = new HashSet<(int, int, int)> { Cell(World.FineX, World.FineY, World.FineZ) };
        var open = new PriorityQueue<int, (int Cost, int Order)>();
        open.Enqueue(0, (0, 0));
        int best = int.MaxValue;
        for (int searched = 0; searched < LongestSearch && open.TryDequeue(out int index, out _); searched++)
        {
            Node node = nodes[index];
            int left = estimate(node.X, node.Y, node.Z);
            if (left < best)
            {
                best = left;
                _nearest = (node.X, node.Y, node.Z);
            }

            if (goal(node.X, node.Y, node.Z))
            {
                _searched = nodes.Count;
                return PathTo(nodes, index);
            }

            foreach ((PadButtons pad, WalkStep walk) in moves)
            {
                (body.FineX, body.FineY, body.FineZ) = (node.X, node.Y, node.Z);
                body.VelZ = (short)node.VelZ;
                if (!TryStep(walk, out bool arrived)
                    || !bounds.Contains(body.FineX, body.FineY)
                    || (!seen.Add(Cell(body.FineX, body.FineY, body.FineZ)) && !arrived))
                {
                    continue;
                }

                int depth = node.Depth + 1;
                nodes.Add(new Node(body.FineX, body.FineY, body.FineZ, body.VelZ, index, depth, pad));
                int cost = arrived ? 0 : depth + (estimate(body.FineX, body.FineY, body.FineZ) / 4);
                open.Enqueue(nodes.Count - 1, (cost, nodes.Count));
            }
        }

        _searched = nodes.Count;
        return null;

        (int, int, int) Cell(int x, int y, int z) => (x >> gridShift, y >> gridShift, z >> gridShift);

        bool TryStep(WalkStep walk, out bool arrived)
        {
            arrived = false;
            for (int frame = 0; frame < FramesPerStep && !arrived; frame++)
            {
                body.VelX = walk.DeltaX;
                body.VelY = walk.DeltaY;
                ActorMotion.Integrate(body, WallsNear(body.FineX, body.FineY), solids);
                if ((ExitAt(body.FineX, body.FineY, body.FineZ) is int exit && exit != through)
                    || avoided.Any(box => box.Contains(body.FineX >> 2, body.FineY >> 2, body.FineZ >> 2)))
                {
                    return false;
                }

                arrived = goal(body.FineX, body.FineY, body.FineZ);
            }

            return true;
        }
    }

    private static List<Step> PathTo(List<Node> nodes, int index)
    {
        var path = new List<Step>();
        for (Node node = nodes[index]; node.Previous >= 0; node = nodes[node.Previous])
        {
            path.Add(new Step(node.Pad, node.X, node.Y));
        }

        path.Reverse();
        return path;
    }

    /// <summary>Only walls near the body can touch it, so a step looks at the walls of its own square.</summary>
    private CollisionWorld WallsNear(int x, int y)
    {
        const int squareShift = 5;
        const int margin = 24;
        CollisionWorld walls = World.Collision;
        if (_roomWalls != walls)
        {
            _roomWalls = walls;
            _nearWalls.Clear();
        }

        (int column, int row) = (x >> (squareShift + 2), y >> (squareShift + 2));
        if (_nearWalls.TryGetValue((column, row), out CollisionWorld? near))
        {
            return near;
        }

        (int lowX, int lowY) = ((column << squareShift) - margin, (row << squareShift) - margin);
        (int highX, int highY) = (lowX + (1 << squareShift) + (2 * margin), lowY + (1 << squareShift) + (2 * margin));
        return _nearWalls[(column, row)] = new CollisionWorld(
            walls.Blocking
                .Where(box => box.HighX >= lowX && box.LowX <= highX && box.HighY >= lowY && box.LowY <= highY)
                .ToArray(),
            walls.Zones,
            walls.Sight);
    }
}
