using Shadowrun.Core.Audio;

namespace Shadowrun.Core.Cutscene;

/// <summary>
/// A scene in motion: Jake in front of a near layer, with a far layer that slides past behind it.
/// Every scene gets light, holds, and gets dark in the same way.
/// </summary>
public abstract class SceneMotion
{
    public const int FullBrightness = 15;

    /// <summary>A silent sound that ends the scene's own sound.</summary>
    public const int EndEffect = 84;

    private readonly List<AudioCue> _sounds = [];
    private readonly int _topSpeed;
    private readonly int _speedUp;
    private readonly int _slowDown;
    private readonly int _holdFrames;
    private readonly int _playFrames;
    private int _nextBrightness;
    private int _frame;
    private bool _leaving;

    private protected SceneMotion(CutsceneScene scene, bool mirrored, int topSpeed, int speedUp, int slowDown)
    {
        Mirrored = mirrored;
        _topSpeed = topSpeed;
        _speedUp = speedUp;
        _slowDown = slowDown;
        _holdFrames = scene.HoldFrames + 1;
        _playFrames = scene.PlayFrames;
    }

    public bool Mirrored { get; }

    public int Speed { get; private set; }

    /// <summary>How many pixels the near layer and Jake are lifted.</summary>
    public int Bump { get; private set; }

    /// <summary>0 is black and 15 is full brightness.</summary>
    public int Brightness { get; private set; }

    /// <summary>The sounds this frame starts, in order.</summary>
    public IReadOnlyList<AudioCue> Sounds => _sounds;

    /// <summary>Where Jake's head is in a scene that is not mirrored.</summary>
    public abstract (int X, int Y) Jake { get; }

    /// <summary>Columns hidden on each side of the picture.</summary>
    public abstract int WindowEdge { get; }

    /// <summary>The far layer's row at the top of the picture.</summary>
    public virtual int FarRow => 0;

    protected ushort Distance { get; private set; }

    protected int NextBump { get; set; }

    /// <summary>The voices the scene's sounds play on.</summary>
    protected abstract int SoundVoices { get; }

    protected bool FirstFrame => _frame == 0;

    /// <summary>Whether B or Start ends the scene early.</summary>
    protected virtual bool CanSkip => true;

    public static SceneMotion For(CutsceneScene scene, bool mirrored, int argument) => scene.Index switch
    {
        TrainRide.Scene => new TrainRide(scene, mirrored),
        BoatRide.Scene => new BoatRide(scene, mirrored),
        HelicopterRide.Scene => new HelicopterRide(scene, mirrored),
        ElevatorRide.UpScene => new ElevatorRide(scene, mirrored, argument, argument + 1),
        ElevatorRide.DownScene => new ElevatorRide(scene, mirrored, argument, argument - 1),
        CutsceneCatalog.Credits => new CreditsRide(scene, mirrored),
        _ => throw new ArgumentOutOfRangeException(nameof(scene), scene.Index, "The scene has no motion.")
    };

    /// <summary>The far layer's column at the left side of a picture row.</summary>
    public abstract int FarColumn(int row);

    /// <summary>Moves to the next frame. Returns false after the last one.</summary>
    public bool Tick(bool skip)
    {
        ShowPrepared();
        Bump = NextBump;
        Brightness = _nextBrightness;
        _sounds.Clear();
        Speed = _frame < _holdFrames
            ? Math.Min(Speed + _speedUp, _topSpeed)
            : Math.Max(Speed - _slowDown, 0);
        Distance = (ushort)(Distance + Speed);
        if (_leaving)
        {
            _nextBrightness = Math.Max(Brightness - 1, 0);
            return Brightness > 0;
        }

        _nextBrightness = Math.Min(Brightness + 1, FullBrightness);
        Advance();
        _frame++;
        if ((skip && CanSkip) || _frame == _playFrames)
        {
            _leaving = true;
            Close();
        }

        return true;
    }

    /// <summary>Shows what the last frame prepared. This goes on while the scene gets dark.</summary>
    private protected virtual void ShowPrepared()
    {
    }

    /// <summary>Moves the scene. It stands still once it starts to get dark.</summary>
    private protected abstract void Advance();

    /// <summary>Ends the scene's sound as it starts to get dark.</summary>
    private protected virtual void Close() => Play(EndEffect, 0);

    private protected void StopSong() => _sounds.Add(new AudioCue(AudioCueKind.StopMusic, 0));

    /// <param name="level">0 to 15, the same on both sides.</param>
    private protected void Play(int effect, int level)
    {
        int side = level * 0x11 >> 1;
        _sounds.Add(new AudioCue(AudioCueKind.Effect, effect, side | side << 8, SoundVoices));
    }

    private protected void SetPitch(int pitch) =>
        _sounds.Add(new AudioCue(AudioCueKind.VoicePitch, pitch, Voices: SoundVoices));
}
