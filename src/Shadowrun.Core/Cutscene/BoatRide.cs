namespace Shadowrun.Core.Cutscene;

/// <summary>The boat scene: the boat rolls on the swell, and near water passes faster than the far shore.</summary>
public sealed class BoatRide : SceneMotion
{
    public const int Scene = 1;
    public const int MotorEffect = 68;

    private const int MotorLevel = 4;
    private const int MotorPitch = 0x264;
    private const int PitchPerBump = 16;
    private const int ShoreRows = 103;
    private const int WaterStart = 0x3F00;
    private static readonly int[] Swell = [0, 1, 2, 3, 4, 5, 5, 6, 6, 6, 5, 4, 3, 1, 0, 0];

    private ushort _shore;
    private int _waterStep;

    public BoatRide(CutsceneScene scene, bool mirrored)
        : base(scene, mirrored, topSpeed: 0x20, speedUp: 3, slowDown: 3)
    {
    }

    public override (int X, int Y) Jake => (68, 96);
    public override int WindowEdge => 40;
    public override int FarRow => 80;
    protected override int SoundVoices => 1;

    /// <summary>The shore moves as one. Below it, every row of water is a step further than the row above.</summary>
    public override int FarColumn(int row) =>
        (ushort)(_shore + Math.Max(0, row - ShoreRows + 1) * _waterStep) >> 8;

    private protected override void Advance()
    {
        int shore = Distance >> 7;
        int step = (Distance + WaterStart) >> 4;
        _shore = (ushort)((Mirrored ? ~shore : shore) << 8);
        _waterStep = Mirrored ? -step : step;
        NextBump = Swell[Distance >> 8 & (Swell.Length - 1)];

        // The motor sound starts again on every frame. The pitch only reaches the tail of the last one.
        Play(MotorEffect, MotorLevel);
        SetPitch(MotorPitch + NextBump * PitchPerBump);
    }
}
