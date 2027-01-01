namespace Shadowrun.Core.World;

public readonly record struct SightResult(bool Blocked, bool LowWall)
{
    public static SightResult Clear { get; } = new(false, false);
}

public static class LineOfSight
{
    public static SightResult Trace(CollisionWorld world, WalkerBody viewer, WalkerBody target)
    {
        if (world.Sight.Count == 0)
        {
            return SightResult.Clear;
        }

        SightLine line = SightLine.From(viewer, target);
        bool lowWall = false;
        for (int index = 0; index < world.Sight.Count; index++)
        {
            SightWall wall = world.Sight[index];
            if (line.MaxX < wall.X0 || line.MaxY < wall.Y0 || wall.X1 < line.MinX || wall.Y1 < line.MinY)
            {
                continue;
            }

            WallEdges edges = WallEdges.From(wall, line);
            if (!edges.LinePasses(line))
            {
                continue;
            }

            int recordCursor = 1 + (index + 1) * 12;
            if (HeightBlocks(line, wall, edges, recordCursor, ref lowWall))
            {
                return new SightResult(true, lowWall);
            }
        }

        return new SightResult(false, lowWall);
    }

    private static bool HeightBlocks(SightLine line, SightWall wall, WallEdges edges, int recordCursor, ref bool lowWall)
    {
        bool useY = edges.MeetingUsesY(line, recordCursor);
        EdgeDistance near = useY ? edges.NearY : edges.NearX;
        EdgeDistance far = useY ? edges.FarY : edges.FarX;
        int span = (useY ? line.SpanY : line.SpanX) >> 8;
        int rise = (wall.Height & 0xFF) - (line.Eye & 0xFF);
        bool rising = rise >= 0;
        int distance = (rising ? near.Value : far.Value) & 0xFF;
        int quotient = distance == 0 ? 0xFFFF : ((Math.Abs(rise) * span) & 0xFFFF) / distance;
        int height;
        if (rising)
        {
            height = line.Eye + quotient;
            if (height > 0xFFFF)
            {
                return true;
            }
        }
        else
        {
            height = line.Eye - quotient - 1;
            if (height < 0)
            {
                return false;
            }
        }

        if (height < line.TargetBottom)
        {
            return false;
        }

        if (height >= line.TargetTop)
        {
            return true;
        }

        if ((((line.TargetTop - height) << 1) & 0xFFFF) < line.TargetHeight)
        {
            lowWall = true;
        }

        return false;
    }

    private readonly record struct EdgeDistance(int Value, bool Ahead);

    private readonly record struct SightLine(
        int MinX,
        int MaxX,
        int MinY,
        int MaxY,
        int CellX,
        int CellY,
        int SpanX,
        int SpanY,
        int Quadrant,
        int Eye,
        int TargetBottom,
        int TargetTop,
        int TargetHeight)
    {
        public static SightLine From(WalkerBody viewer, WalkerBody target)
        {
            int viewerX = viewer.X;
            int viewerY = viewer.Y;
            int targetX = target.X;
            int targetY = target.Y;
            int cellX = viewerX >> 2;
            int cellY = viewerY >> 2;
            int quadrant = 0;
            int spanX = Span(targetX, cellX, 2, ref quadrant);
            int spanY = Span(targetY, cellY, 1, ref quadrant);
            return new SightLine(
                Math.Min(viewerX, targetX),
                Math.Max(viewerX, targetX),
                Math.Min(viewerY, targetY),
                Math.Max(viewerY, targetY),
                cellX,
                cellY,
                spanX,
                spanY,
                quadrant,
                viewer.EyeHeight,
                target.Z,
                target.Z + target.Height,
                target.Height);
        }

        private static int Span(int target, int cell, int bit, ref int quadrant)
        {
            int difference = (target >> 2) - cell;
            if (difference >= 0)
            {
                return Swap(difference);
            }

            quadrant |= bit;
            return Swap(-difference);
        }

        private static int Swap(int value) => ((value >> 8) | (value << 8)) & 0xFFFF;
    }

    private readonly record struct WallEdges(
        EdgeDistance NearX,
        EdgeDistance FarX,
        EdgeDistance NearY,
        EdgeDistance FarY)
    {
        public static WallEdges From(SightWall wall, SightLine line)
        {
            bool left = (line.Quadrant & 2) != 0;
            bool above = (line.Quadrant & 1) != 0;
            return new WallEdges(
                Distance(left ? wall.X1 : wall.X0, line.CellX, left),
                Distance(left ? wall.X0 : wall.X1, line.CellX, left),
                Distance(above ? wall.Y1 : wall.Y0, line.CellY, above),
                Distance(above ? wall.Y0 : wall.Y1, line.CellY, above));
        }

        public bool LinePasses(SightLine line)
        {
            if (!FarX.Ahead)
            {
                return false;
            }

            if (NearY.Ahead)
            {
                if (Cross(FarX, line.SpanY) < Cross(NearY, line.SpanX))
                {
                    return false;
                }
            }
            else if (!FarY.Ahead)
            {
                return false;
            }

            if (!FarY.Ahead || !NearX.Ahead)
            {
                return true;
            }

            return Cross(FarY, line.SpanX) >= Cross(NearX, line.SpanY);
        }

        public bool MeetingUsesY(SightLine line, int recordCursor)
        {
            if (!NearX.Ahead)
            {
                return true;
            }

            if (!NearY.Ahead)
            {
                return false;
            }

            return recordCursor >= Cross(NearY, line.SpanX);
        }

        private static EdgeDistance Distance(int edge, int cell, bool backwards)
        {
            int difference = backwards ? cell - (edge >> 2) : (edge >> 2) - cell;
            return new EdgeDistance(difference & 0xFFFF, difference >= 0);
        }

        private static int Cross(EdgeDistance distance, int span)
        {
            int factors = (distance.Value | span) & 0xFFFF;
            return (factors & 0xFF) * (factors >> 8);
        }
    }
}
