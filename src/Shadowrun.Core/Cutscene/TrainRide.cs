namespace Shadowrun.Core.Cutscene;

/// <summary>The train scene: the city slides past the window while Jake and the carriage shake.</summary>
public sealed class TrainRide : SceneMotion
{
    public const int Scene = 0;
    public const int RumbleEffect = 70;

    private const int RumbleFrames = 8;
    private const int ScrollShift = 7;
    private const int ScrollMask = 0x1FF;
    private const int BumpShift = 11;
    private static readonly int[] Bumps = [1, 0, 1, 0, 0, 1, 3, 2];

    private int _rumbleWait;

    public TrainRide(CutsceneScene scene, bool mirrored)
        : base(scene, mirrored, topSpeed: 0x200, speedUp: 3, slowDown: 7)
    {
        NextBump = Bumps[0];
    }

    /// <summary>How many pixels the city has moved to the left.</summary>
    public int CityScroll { get; private set; }

    public override (int X, int Y) Jake => (58, 96);
    public override int WindowEdge => 8;
    protected override int SoundVoices => 3;

    public override int FarColumn(int row) => CityScroll;

    private protected override void ShowPrepared()
    {
        int scroll = Distance >> ScrollShift;
        CityScroll = Mirrored ? scroll ^ ScrollMask : scroll;
    }

    private protected override void Advance()
    {
        NextBump = Bumps[Distance >> BumpShift & (Bumps.Length - 1)];
        if (_rumbleWait == 0)
        {
            // The rumble grows louder with the speed.
            Play(RumbleEffect, Speed >> 6);
            _rumbleWait = RumbleFrames;
        }

        _rumbleWait--;
    }
}
