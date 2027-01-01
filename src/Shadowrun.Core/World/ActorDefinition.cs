namespace Shadowrun.Core.World;

public sealed record ActorDefinition(int Index, byte Flags, int? Record, int Kind, int Script);

public sealed record KindDefinition(int Index, string? Name, ushort Flags, HitBox IdleBox)
{
    public bool HasName => Name is not null;
}

public sealed class PlacedObject
{
    public PlacedObject(
        int slot,
        int actor,
        int kind,
        string? name,
        int fineX,
        int fineY,
        int fineZ,
        HitBox box,
        int? record = null,
        int script = 0xFFFF,
        ushort flags = 0)
    {
        Slot = slot;
        Actor = actor;
        Kind = kind;
        Name = name;
        FineX = fineX;
        FineY = fineY;
        FineZ = fineZ;
        Box = box;
        Record = record;
        Script = script;
        Flags = flags;
        OnScreen = (flags & World.OnScreen.Flag) != 0;
        _flags = flags;
        NoTarget = (flags & 0x1000) != 0;
        Halted = (flags & 0x0400) != 0;
    }

    public int Slot { get; }
    public int Actor { get; }
    public int Kind { get; }
    public string? Name { get; }
    public int FineX { get; set; }
    public int FineY { get; set; }
    public int FineZ { get; set; }
    /// <summary>The box of the current action. Empty until an action starts.</summary>
    public HitBox Box { get; set; }
    public int? Record { get; }
    public int Script { get; }
    public int Facing { get; set; }
    public int Action { get; set; }
    public ushort Dialog { get; set; }
    public ushort Flags
    {
        get => _flags;
        set
        {
            _flags = value;
            NoTarget = (value & 0x1000) != 0;
            Halted = (value & 0x0400) != 0;
        }
    }

    public ushort Armour { get; set; }
    /// <summary>0 is compared with each scenery tile, positive is behind them all, negative in front.</summary>
    public ushort DepthMode { get; set; }
    /// <summary>Set each time the object is drawn. An object that is not drawn keeps its last answer.</summary>
    public bool OnScreen { get; set; }
    public bool NoTarget { get; set; }
    public bool Halted { get; set; }
    public bool Removed { get; set; }
    public int VelX { get; set; }
    public int VelY { get; set; }
    public int VelZ { get; set; }
    public bool Motion { get; set; }
    public int MotionMode { get; set; }
    public int MotionWait { get; set; }
    public bool DestIsObject { get; set; }
    public int DestFineX { get; set; }
    public int DestFineY { get; set; }
    public ushort DestSlot { get; set; }
    /// <summary>The facing of the last aim, or null before the first one.</summary>
    public int? LastAimFacing { get; set; }
    public bool Blocked { get; set; }
    public bool ActionActive { get; set; }
    public bool AnimationDone { get; set; }
    public int AnimSpeed { get; set; }
    public int AnimAccumulator { get; set; }
    public int AnimRemaining { get; set; }
    public int AnimLoopWord { get; set; }
    public int AnimFrame { get; set; }
    public bool HasPicture { get; set; }
    public ActionTiming AnimTiming { get; set; }

    private const ushort HiddenFlag = 0x0080;
    private ushort _flags;

    /// <summary>
    /// An object has nothing to draw until a script starts an action. A halted object
    /// also waits for its first frame. The hidden flag stops drawing only.
    /// </summary>
    public bool Visible => !Removed
        && (Flags & HiddenFlag) == 0
        && ActionActive
        && (HasPicture || !Halted);

    public bool Hittable => (Flags & 0x8000) != 0;
    public bool Damageable => (Flags & 0x2000) != 0;

    public WalkerBody Body => new(
        FineX >> 2,
        FineY >> 2,
        FineZ >> 2,
        Box.X0,
        Box.X1,
        Box.Y0,
        Box.Y1,
        Box.Height);

    public int ActorOffset => Actor < 0 ? -1 : Actor * 7;

    public int Diagonal => (FineX + FineY) >> 1;
}
