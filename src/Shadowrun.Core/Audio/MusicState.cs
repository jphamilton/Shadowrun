namespace Shadowrun.Core.Audio;

/// <summary>What a room does to the music as it loads.</summary>
/// <param name="FadesOld">The music that plays now fades while the room loads.</param>
/// <param name="Song">The mode the room starts, or null when the music goes on.</param>
public readonly record struct MusicChange(bool FadesOld, int? Song);

/// <summary>The music that carries over from one room to the next.</summary>
public sealed class MusicState
{
    /// <summary>The current music mode, or <see cref="MusicModes.Keep"/> when it has been faded out.</summary>
    public int Playing { get; set; } = MusicModes.Keep;

    /// <summary>
    /// The music from before the last fight. It outlives the fight, the room, and a return to the start menu.
    /// Null until the first fight.
    /// </summary>
    public int? BeforeFight { get; set; }

    /// <summary>The music from before the last scene or Matrix run.</summary>
    public int BeforeScene { get; private set; } = MusicModes.Stop;

    /// <summary>What plays when there is no music to keep.</summary>
    // Stand-in for a game without a fight: see "Not verified" under Audio in docs/behavior.md.
    public int Fallback => BeforeFight ?? BeforeScene;

    public void EnterScene()
    {
        if (Playing != MusicModes.Keep)
        {
            BeforeScene = Playing;
        }
    }

    /// <summary>Set from a room's first fighter until the last one is gone or another room opens.</summary>
    public bool InFight { get; set; }

    /// <param name="headerMusic">The room's own mode, or <see cref="MusicModes.Keep"/>.</param>
    /// <param name="roomMusicOn">The background music option lets rooms play music.</param>
    public MusicChange ForRoom(int headerMusic, bool roomMusicOn)
    {
        if (!roomMusicOn)
        {
            return new MusicChange(FadesOld: true, MusicModes.Stop);
        }

        bool fades = InFight || (headerMusic != MusicModes.Keep && headerMusic != Playing);
        bool starts = fades || Playing == MusicModes.Keep;
        return new MusicChange(fades, starts ? (headerMusic == MusicModes.Keep ? Fallback : headerMusic) : null);
    }
}
