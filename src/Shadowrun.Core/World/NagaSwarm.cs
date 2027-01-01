namespace Shadowrun.Core.World;

public sealed class NagaSwarm
{
    public const int MemberCount = 12;
    public const int UnflaggedKind = 0x4D;
    public const int FlaggedKind = 0xDF;
    public const ushort SpawnCoarseX = 0x00A0;
    public const ushort SpawnCoarseY = 0x017C;
    public const ushort SpawnCoarseZ = 0x0040;
    public const int DistinctScriptCount = 4;
    public const int PlaceCount = 13;
    public const int WaveTableLength = 512;
    public const ushort PhaseMask = 0x01FF;
    public const ushort AimPoint = 1;
    public const ushort GoalStep = 2;
    public const ushort TimerAStep = 0x000A;
    public const ushort TimerBStep = 0xFFF8;
    public const ushort PlaceYStep = 0x0018;
    public const ushort HeightBias = 0x00E8;
    public const ushort PhaseAStep = 0x0FFE;
    public const ushort PhaseBStep = 0x001E;
    public static readonly int[] MemberScripts = [647, 643, 634, 627, 621, 621, 621, 621, 621, 621, 621, 621];

    private readonly int[] _members = new int[MemberCount];

    public int OriginSlot { get; private set; } = -1;
    public int OriginFineX { get; private set; }
    public int OriginFineY { get; private set; }
    public int OriginFineZ { get; private set; }
    public int CopyFineX { get; private set; }
    public int CopyFineY { get; private set; }
    public int CopyFineZ { get; private set; }
    public ushort TimerA { get; private set; }
    public ushort TimerB { get; private set; }
    public ushort TimerC { get; private set; }
    public IReadOnlyList<int> Members => _members;

    public void Begin(int originSlot, int fineX, int fineY, int fineZ)
    {
        OriginSlot = originSlot;
        OriginFineX = fineX;
        OriginFineY = fineY;
        OriginFineZ = fineZ;
        CopyFineX = fineX;
        CopyFineY = fineY;
        CopyFineZ = fineZ;
        TimerA = 0;
        TimerB = 0;
        TimerC = 0;
        Array.Fill(_members, -1);
    }

    public void SetMember(int index, int slot) => _members[index] = slot;

    public void SetGoal(int fineX, int fineY, int fineZ)
    {
        CopyFineX = fineX;
        CopyFineY = fineY;
        CopyFineZ = fineZ;
    }

    public void Step(ReadOnlySpan<byte> wave, IReadOnlyList<PlacedObject> objects)
    {
        if (wave.Length != WaveTableLength)
        {
            throw new InvalidOperationException("Naga swarm wave table is missing.");
        }

        OriginFineX = StepToward(OriginFineX, CopyFineX);
        OriginFineY = StepToward(OriginFineY, CopyFineY);
        TimerA = (ushort)((TimerA + TimerAStep) & PhaseMask);
        bool heightCarry = TimerB + TimerBStep > 0xFFFF;
        TimerB = (ushort)((TimerB + TimerBStep) & PhaseMask);
        ushort phaseA = TimerA;
        ushort phaseB = TimerB;
        int fineY = OriginFineY;
        for (int i = 0; i < PlaceCount; i++)
        {
            int slot = i < MemberCount ? _members[i] : OriginSlot;
            fineY = (fineY - PlaceYStep) & 0xFFFF;
            int fineZ = wave[phaseA] + wave[phaseB] + HeightBias + (heightCarry ? 1 : 0);
            Place(objects, slot, OriginFineX, fineY, fineZ);
            phaseA = (ushort)((phaseA + PhaseAStep) & PhaseMask);
            phaseB = (ushort)((phaseB + PhaseBStep) & PhaseMask);
            heightCarry = false;
        }
    }

    private static int StepToward(int current, int goal)
    {
        ushort value = (ushort)current;
        ushort target = (ushort)goal;
        return value < target
            ? (ushort)(value + GoalStep)
            : (ushort)(value - GoalStep);
    }

    private static void Place(IReadOnlyList<PlacedObject> objects, int slot, int fineX, int fineY, int fineZ)
    {
        if ((uint)slot >= (uint)objects.Count)
        {
            return;
        }

        PlacedObject obj = objects[slot];
        if (obj.Removed)
        {
            return;
        }

        obj.FineX = fineX;
        obj.FineY = fineY;
        obj.FineZ = fineZ;
    }
}
