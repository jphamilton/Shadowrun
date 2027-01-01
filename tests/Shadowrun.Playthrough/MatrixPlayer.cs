using Shadowrun.Core.Matrix;
using Shadowrun.Host;

namespace Shadowrun.Playthrough;

/// <summary>Plays a run in the Matrix: goes to every node it can reach, attacks IC on the way, and jacks out.</summary>
internal sealed class MatrixPlayer(PlayedGame game)
{
    private const int MapSize = 32;
    private const int TrackLeftRight = 1;
    private const int TrackUpDown = 2;
    private const int FirstIc = 8;
    private const int FirstNode = 0x10;
    private const int LastNode = 0x20;
    private const int FirstDownloadNode = 0x18;
    private const int LastDownloadNode = 0x1F;

    private static readonly (int X, int Y)[] Offsets = [(0, -1), (1, 0), (0, 1), (-1, 0)];
    private static readonly PadButtons[] Pads = [PadButtons.Up, PadButtons.Right, PadButtons.Down, PadButtons.Left];

    private readonly record struct Place(int Column, int Row)
    {
        public Place Next(int heading) => new(Column + Offsets[heading].X, Row + Offsets[heading].Y);
    }

    private MatrixEngine Matrix => game.Session.Matrix ?? throw new StallException("Jake is not in the Matrix");
    private bool Live => game.Session.Matrix is { Finished: false, Phase: MatrixPhase.Grid } && !game.Over;
    private Place Here => new((Matrix.PersonaX + 8) >> 4, (Matrix.PersonaY + 8) >> 4);
    private bool OnTile => ((Matrix.PersonaX | Matrix.PersonaY) & 15) == 0;

    /// <summary>Jacks out when the health is not above <paramref name="lowestHealth"/>.</summary>
    public void Run(int lowestHealth)
    {
        for (int i = 0; i < 4000 && !(Live && Matrix.ShownHealth > 5); i++)
        {
            if (Matrix.Finished)
            {
                return;
            }

            Hold(PadButtons.None);
        }

        game.Log($"  Matrix system {Matrix.Map.System}, health {Matrix.Health}");
        Wait(60);
        var visited = new HashSet<Place>();
        for (int step = 0; step < 900 && Live && Matrix.Health > lowestHealth; step++)
        {
            if (!TakeStep(visited))
            {
                break;
            }
        }

        if (Live)
        {
            Hold(PadButtons.X);
        }

        for (int i = 0; i < 600 && game.Session.Matrix is { Finished: false }; i++)
        {
            Hold(PadButtons.None);
        }

        game.Log($"  out of the Matrix with health {game.Session.JakeHealth}");
    }

    private static bool IsIc(int tile) => tile is >= FirstIc and < FirstNode;
    private static bool IsTrack(int tile) => tile is TrackUpDown or TrackLeftRight;
    private static bool Blocks(int tile) => tile is 0 or 0x58 or (>= FirstNode and < 0x50);

    private int TileAt(Place place) => place.Column is < 0 or >= MapSize || place.Row is < 0 or >= MapSize
        ? 0
        : Matrix.Map[place.Column, place.Row];

    private void Hold(PadButtons pad) => game.Frame(pad);

    private void Wait(int frames)
    {
        for (int i = 0; i < frames && Live; i++)
        {
            Hold(PadButtons.None);
        }
    }

    /// <summary>Takes one step towards the nearest node. Returns false when none is left.</summary>
    private bool TakeStep(HashSet<Place> visited)
    {
        Place start = Here;
        var costs = new Dictionary<Place, int> { [start] = 0 };
        var previous = new Dictionary<Place, (Place From, int Heading)>();
        var open = new PriorityQueue<Place, int>();
        open.Enqueue(start, 0);
        while (open.TryDequeue(out Place at, out _))
        {
            for (int heading = 0; heading < Offsets.Length; heading++)
            {
                Place beside = at.Next(heading);
                if (TileAt(beside) is >= FirstNode and <= LastNode && !visited.Contains(beside))
                {
                    if (at == start)
                    {
                        TakeNode(beside, heading, visited);
                    }
                    else
                    {
                        MoveOrAttack(start, FirstHeading(previous, start, at));
                    }

                    return true;
                }
            }

            for (int heading = 0; heading < Offsets.Length; heading++)
            {
                Place beside = at.Next(heading);
                int tile = TileAt(beside);
                if (Blocks(tile))
                {
                    continue;
                }

                Place end = IsTrack(tile) ? EndOfTrack(at, heading) : beside;
                int cost = costs[at]
                    + 1
                    + (IsIc(tile) ? 6 + ((tile - FirstIc) * 4) : 0)
                    + (IsTrack(tile) && IsIc(TileAt(end)) ? 20 : 0);
                if (!costs.TryGetValue(end, out int known) || cost < known)
                {
                    costs[end] = cost;
                    previous[end] = (at, heading);
                    open.Enqueue(end, cost);
                }
            }
        }

        return false;
    }

    private static int FirstHeading(Dictionary<Place, (Place From, int Heading)> previous, Place start, Place end)
    {
        (Place from, int heading) = previous[end];
        while (from != start)
        {
            (from, heading) = previous[from];
        }

        return heading;
    }

    private void TakeNode(Place node, int heading, HashSet<Place> visited)
    {
        bool download = TileAt(node) is >= FirstDownloadNode and <= LastDownloadNode;
        visited.Add(node);
        if (!Face(heading))
        {
            return;
        }

        Hold(download ? PadButtons.A : PadButtons.B);
        for (int i = 0; i < 20; i++)
        {
            Hold(PadButtons.None);
        }
    }

    private void MoveOrAttack(Place start, int heading)
    {
        bool ic = IsIc(TileAt(start.Next(heading)));
        if (!Face(heading))
        {
            return;
        }

        if (ic)
        {
            Hold(PadButtons.B);
            Wait(24);
        }
        else
        {
            Move(heading);
        }
    }

    private void Move(int heading)
    {
        (int X, int Y) before = (Matrix.PersonaX, Matrix.PersonaY);
        for (int i = 0; i < 40 && Live && before == (Matrix.PersonaX, Matrix.PersonaY); i++)
        {
            Hold(Pads[heading]);
        }

        WaitUntilStill();
    }

    private bool Face(int heading)
    {
        int wanted = heading * 4;
        for (int attempt = 0; attempt < 4 && Live && Matrix.Heading != wanted; attempt++)
        {
            Hold(Pads[heading]);
            for (int i = 0; i < 60 && Live && Matrix.Heading != wanted; i++)
            {
                Hold(PadButtons.None);
            }

            WaitUntilStill();
        }

        return Live && Matrix.Heading == wanted;
    }

    private void WaitUntilStill()
    {
        int still = 0;
        (int X, int Y) last = default;
        for (int i = 0; i < 1500 && Live && still < 4; i++)
        {
            Hold(PadButtons.None);
            if (game.Session.Matrix is not { } matrix)
            {
                return;
            }

            (int X, int Y) now = (matrix.PersonaX, matrix.PersonaY);
            still = now == last && OnTile ? still + 1 : 0;
            last = now;
        }
    }

    /// <summary>Follows a track round its corners, as the persona slides along it.</summary>
    private Place EndOfTrack(Place place, int heading)
    {
        const int longest = 400;
        for (int i = 0; i < longest; i++)
        {
            place = place.Next(heading);
            int tile = TileAt(place);
            bool straight = tile == (heading % 2 == 0 ? TrackUpDown : TrackLeftRight);
            if (straight)
            {
                continue;
            }

            int? turned = (heading, tile) switch
            {
                (0, 3) or (2, 5) => 1,
                (1, 4) or (3, 3) => 2,
                (0, 4) or (2, 6) => 3,
                (1, 6) or (3, 5) => 0,
                _ => null
            };
            if (turned is not int next)
            {
                return place;
            }

            heading = next;
        }

        return place;
    }
}
