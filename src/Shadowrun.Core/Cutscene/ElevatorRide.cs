namespace Shadowrun.Core.Cutscene;

/// <summary>The elevator scenes: light passes the gap between the doors, and a lamp shows the floor.</summary>
public sealed class ElevatorRide : SceneMotion
{
    public const int UpScene = 3;
    public const int DownScene = 4;

    private const int MovingSteps = 128;

    private readonly int _target;
    private readonly int _direction;
    private int _nextFloor;
    private int _steps = 1;
    private int _farRow;

    public ElevatorRide(CutsceneScene scene, bool mirrored, int floor, int target)
        : base(scene, mirrored, topSpeed: 0, speedUp: 0, slowDown: 0)
    {
        Floor = _nextFloor = floor;
        _target = target;
        _direction = Math.Sign(floor - target);
    }

    /// <summary>The floor whose lamp is lit. It changes when the elevator stops.</summary>
    public int Floor { get; private set; }

    public override (int X, int Y) Jake => (80, 89);
    public override int WindowEdge => 56;
    public override int FarRow => _farRow;
    protected override int SoundVoices => 3;

    public override int FarColumn(int row) => 0;

    private protected override void ShowPrepared() => Floor = _nextFloor;

    private protected override void Advance()
    {
        // The cartridge takes the first step before the first frame.
        _steps++;
        if (_steps > MovingSteps)
        {
            _nextFloor = _target;
            return;
        }

        _farRow = _direction * _steps;
    }
}
