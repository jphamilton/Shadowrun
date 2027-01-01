using Shadowrun.Core.Audio;

namespace Shadowrun.Core.World;

/// <summary>
/// The time between two rooms. The old room stands still and gets darker, then the picture is black until
/// the new room is ready. The new room fades in by itself.
/// </summary>
public sealed class RoomChange
{
    /// <summary>A room goes dark, and the next one gets light, by one step every two frames.</summary>
    public const int FadeStep = 2;

    /// <summary>Black frames between the start menu and the first room, while the game's sounds load.</summary>
    public const int GameSoundFrames = 108;

    private readonly BrightnessFade _fade;
    private readonly List<AudioCue> _cues = [];
    private readonly int _darkAt;
    private readonly int _silentAt;
    private readonly int _readyAt;
    private readonly bool _startsSong;
    private int _frame;

    /// <param name="fade">The brightness of the picture that is left behind.</param>
    public RoomChange(int destination, RoomLoadTime time, BrightnessFade fade, MusicChange music, int waitFrames = 0)
    {
        Destination = destination;
        _fade = fade;
        _startsSong = music.Song is not null;
        _darkAt = waitFrames + time.DarkAfter;
        _silentAt = _darkAt + time.SongAfter;
        _readyAt = _darkAt + time.ReadyAfter + RoomLoadTimes.SongFrames(music.Song);
        fade.Start(-FadeStep);
        if (music.FadesOld)
        {
            _cues.Add(new AudioCue(AudioCueKind.FadeMainVolume, 0));
        }
    }

    public int Destination { get; }
    public int Brightness => _frame > _darkAt ? 0 : _fade.Brightness;

    /// <summary>True for one frame: the old room is no longer seen.</summary>
    public bool LeavesRoom => _frame == _darkAt + 1;

    /// <summary>The new room runs its first frame next.</summary>
    public bool Finished => _frame >= _readyAt;

    public void Tick()
    {
        _frame++;
        _fade.Tick();
        if (_startsSong && _frame == _silentAt)
        {
            _cues.Add(new AudioCue(AudioCueKind.StopMusic, 0));
        }
    }

    public IReadOnlyList<AudioCue> TakeAudioCues()
    {
        AudioCue[] cues = [.. _cues];
        _cues.Clear();
        return cues;
    }
}
