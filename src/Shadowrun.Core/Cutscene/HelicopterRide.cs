namespace Shadowrun.Core.Cutscene;

/// <summary>The helicopter scene: it climbs as it speeds up, and the city turns below the horizon.</summary>
public sealed class HelicopterRide : SceneMotion
{
    public const int Scene = 2;
    public const int RotorEffect = 104;

    private const int RotorLevel = 9;
    private const int GroundRow = 8;
    private const int SkyRowsBelowSpeed = 6;
    private const int TurningRows = 45;

    private ushort _city;
    private int _turnStep;
    private int _skyRows = 1;
    private int _farRow;

    public HelicopterRide(CutsceneScene scene, bool mirrored)
        : base(scene, mirrored, topSpeed: 0x40, speedUp: 1, slowDown: 1)
    {
    }

    public override (int X, int Y) Jake => (76, 89);
    public override int WindowEdge => 40;
    public override int FarRow => _farRow;
    protected override int SoundVoices => 1;

    /// <summary>The sky stands still. The rows below it move fastest at the top, and the lowest rows as one.</summary>
    public override int FarColumn(int row)
    {
        if (row < _skyRows)
        {
            return 0;
        }

        int steps = Math.Max(0, TurningRows - 1 - (row - _skyRows));
        return (ushort)(_city + steps * _turnStep) >> 8;
    }

    private protected override void Advance()
    {
        if (FirstFrame)
        {
            Play(RotorEffect, RotorLevel);
        }

        int city = Distance >> 7;
        int step = Distance >> 4;
        _city = (ushort)((Mirrored ? ~city : city) << 8);
        _turnStep = Mirrored ? -step : step;
        _skyRows = Math.Max(Speed - SkyRowsBelowSpeed, 1);
        _farRow = GroundRow - Speed;
    }
}
