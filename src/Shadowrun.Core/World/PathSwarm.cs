namespace Shadowrun.Core.World;

public sealed class PathSwarm
{
    public const int MemberCount = 4;
    public const int FlaggedKind = 0x106;
    public const int UnflaggedKind = 0x8C;
    public const int MemberScript = 814;
    public const ushort KindFlag = 0x80;
    public const ushort SlotMask = 0xFF7F;
    public const ushort InitialGoal = 0x100;
    public const ushort WaveIndexMask = 0x01FE;
    public const int WaveTableLength = 512;
    public const int PathSlots = 5;
    public const ushort PhaseMask = 0x01FF;
    public const ushort QuarterPhase = 0x80;
    public const ushort WaveCentre = 0x40;
    public const ushort XyPhaseBias = 0x10;
    public const ushort HeightPhaseBias = 0x20;
    public const ushort GoalStep = 2;

    private readonly int[] _members = new int[MemberCount];

    public int OriginSlot { get; private set; } = -1;
    public int OriginFineX { get; private set; }
    public int OriginFineY { get; private set; }
    public int OriginFineZ { get; private set; }
    public IReadOnlyList<int> Members => _members;
    public ushort PathSpeedXy { get; set; }
    public ushort PathSpeedHeight { get; set; }
    public ushort PathStartXy { get; set; }
    public ushort PathStartHeight { get; set; }
    public ushort PathStartXyGoal { get; set; }
    public ushort PathSpeedXyGoal { get; set; }
    public ushort PathStartHeightGoal { get; set; }
    public ushort PathSpeedHeightGoal { get; set; }

    public void Begin(int originSlot, int fineX, int fineY, int fineZ)
    {
        OriginSlot = originSlot;
        OriginFineX = fineX;
        OriginFineY = fineY;
        OriginFineZ = fineZ;
        PathSpeedXy = 0;
        PathSpeedHeight = 0;
        PathStartXy = 0;
        PathStartHeight = 0;
        PathStartHeightGoal = 0;
        PathSpeedHeightGoal = 0;
        PathStartXyGoal = InitialGoal;
        PathSpeedXyGoal = InitialGoal;
    }

    public void SetMember(int index, int slot) => _members[index] = slot;

    public void SetPathStartXyGoal(ushort value) =>
        PathStartXyGoal = MaskWaveIndex(value);

    public void SetPathSpeedXyGoal(ushort value) =>
        PathSpeedXyGoal = MaskWaveIndex(value);

    public void SetPathStartHeightGoal(ushort value) =>
        PathStartHeightGoal = MaskWaveIndex(value);

    public void SetPathSpeedHeightGoal(ushort value) =>
        PathSpeedHeightGoal = MaskWaveIndex(value);

    public void MoveAlongPath(ReadOnlySpan<byte> wave, IReadOnlyList<PlacedObject> objects)
    {
        if (wave.Length != WaveTableLength)
        {
            throw new InvalidOperationException("Path swarm wave table is missing.");
        }

        ushort swarmX = (ushort)(OriginFineX << 1);
        ushort swarmY = (ushort)(OriginFineY << 1);
        ushort swarmZ = (ushort)(OriginFineZ << 2);
        ushort phaseXy = PathStartXy;
        ushort phaseHeight = PathStartHeight;
        for (int i = 0; i < PathSlots; i++)
        {
            int slot = i < MemberCount ? _members[i] : OriginSlot;
            swarmX = Swing(wave, phaseXy, swarmX);
            swarmY = Swing(wave, (ushort)(phaseXy + QuarterPhase), swarmY);
            swarmZ = Swing(wave, phaseHeight, swarmZ);
            Place(objects, slot, swarmX >> 1, swarmY >> 1, swarmZ >> 2);
            phaseXy = Advance(wave, PathSpeedXy, phaseXy, height: false);
            phaseHeight = Advance(wave, PathSpeedHeight, phaseHeight, height: true);
        }

        PathSpeedXy = Toward(PathSpeedXy, PathSpeedXyGoal);
        PathSpeedHeight = Toward(PathSpeedHeight, PathSpeedHeightGoal);
        PathStartHeight = Toward(PathStartHeight, PathStartHeightGoal);
        PathStartXy = Toward(PathStartXy, PathStartXyGoal);
    }

    private static ushort MaskWaveIndex(ushort value) => (ushort)(value & WaveIndexMask);

    private static ushort Swing(ReadOnlySpan<byte> wave, ushort phase, ushort sum) =>
        (ushort)(sum + wave[phase & PhaseMask] - WaveCentre);

    private static ushort Advance(ReadOnlySpan<byte> wave, ushort speed, ushort phase, bool height)
    {
        int index = speed & PhaseMask;
        if (index == QuarterPhase)
        {
            index++;
        }

        int sample = wave[index];
        int delta = height ? (sample >> 1) - HeightPhaseBias : (sample >> 2) - XyPhaseBias;
        return (ushort)(phase + delta);
    }

    private static ushort Toward(ushort value, ushort goal)
    {
        if (value == goal)
        {
            return value;
        }

        return value > goal ? (ushort)(value - GoalStep) : (ushort)(value + GoalStep);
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
