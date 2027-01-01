namespace Shadowrun.Core.World;

public sealed class CircleOrbit
{
    public const ushort StartPhase = 0x0100;
    public const ushort ScriptPhaseSpeed = 8;
    public const ushort SharedFill = 0x0180;
    public const ushort FirstFollowerFrames = 0x64;
    public const ushort LaterFollowerFrames = 8;
    public const ushort FollowersDone = 0xFFFF;
    public const ushort PhaseMask = 0x01FF;
    public const ushort QuarterPhase = 0x80;
    public const ushort HalfPhase = 0x0100;
    public const ushort SpeedCap = 0x0014;
    public const ushort SpeedFloor = 0xFFEC;
    public const ushort BaseX = 0x0680;
    public const ushort BaseY = 0x0AC8;
    public const ushort BaseZ = 0x0160;
    public const ushort FacingBias = 0x20;
    public const ushort BobPhaseStep = 0x20;
    public const ushort OrbitPhaseStep = 8;
    public const ushort OrbitLowLimit = 0x28;
    public const ushort OrbitBaseHeight = 0x0174;
    public const ushort OrbitBaseX = 0x0648;
    public const int BobHeightShift = 3;
    public const int WaveTableLength = 512;
    public const int FollowerCount = 8;
    public const int FollowerKind = 120;
    public const ushort FollowerCoarseX = 0x019B;
    public const ushort FollowerCoarseY = 0x0293;
    public const ushort FollowerCoarseZ = 0x0065;
    public const int LeaderWordIndex = 5;
    public static readonly int[] FollowerScripts = [85, 90, 95, 99, 102, 105, 106, 112];

    private readonly ushort[] _followers = new ushort[FollowerCount];
    private readonly ushort[] _orbitPhases = new ushort[FollowerCount];

    public int LeaderSlot { get; private set; } = -1;
    public ushort CirclePhase { get; private set; }
    public ushort CircleHeightPhase { get; private set; }
    public ushort BobPhase { get; private set; }
    public ushort BobSecondPhase { get; private set; }
    public ushort CircleSpeed { get; private set; }
    public ushort CirclePhaseSpeed { get; private set; }
    public ushort FollowerIndex { get; private set; }
    public ushort FollowerCountdown { get; private set; }
    public ushort LeaderWord => _followers[LeaderWordIndex];
    public IReadOnlyList<ushort> Followers => _followers;
    public IReadOnlyList<ushort> OrbitPhases => _orbitPhases;

    public void Start(int leaderSlot)
    {
        LeaderSlot = leaderSlot;
        CirclePhase = StartPhase;
        CircleHeightPhase = 0;
        BobPhase = 0;
        BobSecondPhase = 0;
        CircleSpeed = 0;
        CirclePhaseSpeed = 0;
        ResetFollowers();
    }

    public void ResetFollowers()
    {
        FollowerIndex = 0;
        FollowerCountdown = FirstFollowerFrames;
        Array.Fill(_followers, SharedFill);
        Array.Fill(_orbitPhases, SharedFill);
    }

    public void StoreLeaderWord(ushort value) => _followers[LeaderWordIndex] = value;

    public void StoreCirclePhaseSpeed(ushort value) => CirclePhaseSpeed = value;

    public void Bob(ReadOnlySpan<byte> wave, PlacedObject obj)
    {
        if (wave.Length != WaveTableLength)
        {
            throw new InvalidOperationException("Circle orbit wave table is missing.");
        }

        BobPhase = (ushort)((BobPhase + BobPhaseStep) & PhaseMask);
        obj.FineZ = (wave[BobPhase] >> BobHeightShift) + BaseZ;
    }

    public void BobSecond(ReadOnlySpan<byte> wave, PlacedObject obj)
    {
        if (wave.Length != WaveTableLength)
        {
            throw new InvalidOperationException("Circle orbit wave table is missing.");
        }

        BobSecondPhase = (ushort)((BobSecondPhase + BobPhaseStep) & PhaseMask);
        ushort samplePhase = (ushort)((BobSecondPhase + HalfPhase) & PhaseMask);
        obj.FineZ = (wave[samplePhase] >> BobHeightShift) + BaseZ;
    }

    public void AdvanceFollower(ReadOnlySpan<byte> wave, PlacedObject obj, int slot)
    {
        if (wave.Length != WaveTableLength)
        {
            throw new InvalidOperationException("Circle orbit wave table is missing.");
        }

        if ((uint)slot >= (uint)_orbitPhases.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        ushort phase = (ushort)((_orbitPhases[slot] + OrbitPhaseStep) & PhaseMask);
        _orbitPhases[slot] = phase;
        int rise = wave[phase] * 2;
        if (rise < OrbitLowLimit)
        {
            rise = ((OrbitLowLimit - rise) >> 1) + OrbitLowLimit;
        }

        obj.FineZ = rise + OrbitBaseHeight;
        obj.FineX = wave[(phase + QuarterPhase) & PhaseMask] + OrbitBaseX;
    }

    public int? Step(ReadOnlySpan<byte> wave, PlacedObject? leader)
    {
        if (wave.Length != WaveTableLength)
        {
            throw new InvalidOperationException("Circle orbit wave table is missing.");
        }

        CircleSpeed = ClampSpeed(CircleSpeed);
        CirclePhase = (ushort)((CirclePhase + CirclePhaseSpeed) & PhaseMask);
        CircleHeightPhase = (ushort)((CircleHeightPhase + CircleSpeed) & PhaseMask);
        if (leader is not null && !leader.Removed)
        {
            leader.FineZ = (wave[CircleHeightPhase] >> 1) + BaseZ;
            leader.FineX = wave[CirclePhase] + BaseX;
            leader.FineY = wave[(CirclePhase + QuarterPhase) & PhaseMask] + BaseY;
            ActionPlayback.Turn(leader, FacingFromPhase(CirclePhase));
        }

        return TakeDueFollowerScript();
    }

    public void StoreFollower(ushort slot)
    {
        int index = (FollowerIndex / 2) - 1;
        if ((uint)index < (uint)_followers.Length)
        {
            _followers[index] = slot;
        }
    }

    private int? TakeDueFollowerScript()
    {
        if ((FollowerCountdown & 0x8000) != 0)
        {
            return null;
        }

        FollowerCountdown = (ushort)(FollowerCountdown - 1);
        if (FollowerCountdown != 0)
        {
            return null;
        }

        int index = FollowerIndex / 2;
        int script = FollowerScripts[index];
        FollowerIndex = (ushort)(FollowerIndex + 2);
        FollowerCountdown = LaterFollowerFrames;
        if (FollowerIndex == FollowerCount * 2)
        {
            FollowerCountdown = FollowersDone;
        }

        return script;
    }

    private static ushort ClampSpeed(ushort speed)
    {
        if (speed >= SpeedCap)
        {
            speed = SpeedCap;
        }

        if (speed < SpeedFloor)
        {
            speed = SpeedFloor;
        }

        return speed;
    }

    private static int FacingFromPhase(ushort phase)
    {
        ushort turned = (ushort)((phase + FacingBias) & PhaseMask);
        return ((turned << 2) >> 8) & 7;
    }
}
