namespace Shadowrun.Core.Audio;

public sealed record SoundCatalog(
    IReadOnlyList<SoundSample> Samples,
    IReadOnlyList<SoundSet> Sets,
    IReadOnlyList<SoundEffect> Effects,
    IReadOnlyList<byte> DialogMusicModes)
{
    public SoundSet Game => Sets.Single(set => set.Number == 0);
    public SoundSet Title => Sets.Single(set => set.Number == 3);
}

public sealed record SoundSample(int Index, bool Loops, byte[] Brr)
{
    public short[] Pcm { get; } = BrrDecoder.Decode(Brr);
}

public sealed record SoundSet(
    int Number,
    IReadOnlyList<SoundInstrument> Instruments,
    IReadOnlyList<SoundSlot> Slots,
    SoundEcho Echo,
    IReadOnlyList<SoundPatch> Sounds,
    IReadOnlyList<SoundVibrato> Vibratos,
    IReadOnlyList<ushort[]> NoteTables,
    IReadOnlyList<Song> Songs,
    IReadOnlyList<SoundSampleSet> SampleSets,
    IReadOnlyList<SoundMode> Modes);

public sealed record SoundInstrument(int Sample, int? Slot, int LoopBlock);

public sealed record SoundSlot(int Address, int Sample);

public sealed record SoundEcho(byte Left, byte Right, byte Feedback, byte StartPage, byte Delay, byte[] Fir, byte Flags);

public sealed record SoundPatch(
    byte Vibrato,
    byte Volume,
    ushort Pitch,
    byte Instrument,
    byte Adsr1,
    byte Adsr2,
    byte Gain,
    byte Release,
    ushort Duration,
    byte Flags,
    byte Rank,
    ushort NoteTable)
{
    public const int EchoFlag = 0x02;

    /// <summary>A held sound keeps its voice until its note is released.</summary>
    public bool IsHeld => (Flags & 0x04) != 0;

    public bool YieldsToEqualRank => (Flags & 0x08) != 0;

    public bool HasFixedPitch => (Flags & 0x10) != 0;

    /// <summary>0 for no glide, else 1 to 3 from fast to slow.</summary>
    public int GlideRate => Flags >> 6;
}

public sealed record SoundVibrato(ushort Phase, ushort Rate, byte Depth);

public sealed record Song(
    int Id,
    byte Tempo,
    IReadOnlyList<IReadOnlyList<int>> Tracks,
    IReadOnlyList<IReadOnlyList<SongEvent>> Patterns,
    IReadOnlyList<SongEvent> TempoList,
    byte[] Voices,
    byte[] Left,
    byte[] Right,
    byte[] Instruments);

public readonly record struct SongEvent(SongEventKind Kind, byte A, byte B, byte C, byte D);

public enum SongEventKind : byte
{
    Wait,
    Note,
    Release,
    Tempo,
    Volume,
    Ramp
}

public sealed record SoundSampleSet(byte Id, int SlotAddress, int Sample);

public sealed record SoundMode(byte Mode, byte Item);

public sealed record SoundEffect(int Index, byte Sound, byte? SampleSet);

public enum AudioCueKind
{
    Music,
    Effect,

    /// <summary>A sound by its own number, past the effect table.</summary>
    Sound,
    StopMusic,
    SongVolume,
    FadeMainVolume,

    /// <summary>Changes the pitch of what the named voices play right now.</summary>
    VoicePitch,

    /// <summary>Silences everything and loads the title's sounds.</summary>
    TitleSounds,
    TitleSong,

    /// <summary>A sound of the title. Its volume byte holds the left and right volume nibbles.</summary>
    TitleSound,

    /// <summary>Silences everything and loads the game's sounds.</summary>
    GameSounds
}

/// <summary>A sound request. An effect also names its packed left and right volume and the voices it may use.</summary>
public readonly record struct AudioCue(AudioCueKind Kind, int Id, int Volume = 0, int Voices = 0, int Note = AudioCue.PatchNote)
{
    /// <summary>Plays the sound at its own pitch.</summary>
    public const int PatchNote = 0xFF;
}

public static class MusicModes
{
    public const int Stop = 0;
    public const int Keep = 0xFF;
    public const int Fight = 6;
    public const int Morgue = 7;
    public const int Matrix = 8;
}

public static class TitleSongs
{
    public const int Theme = 0;
    public const int Menu = 1;
    public const int Ending = 2;
}

public enum FrontendCueKind
{
    Song,
    Sound,
    MainVolume,
    FadeMainVolume,
    FadeStep,
    SongVolume,
    Silence
}

public readonly record struct FrontendCue(
    FrontendCueKind Kind,
    int Id = 0,
    int Value = 0,
    int Voices = SoundSequencer.DefaultEffectVoices);

public static class SoundEffectOffsets
{
    public const int LightShot = 0x0C;
    public const int LauncherShot = 0x0E;
    public const int PlayerHit = 0x20;
    public const int BombTick = 0x26;
    public const int KarmaGain = 0x32;
    public const int SaveGame = 0x36;
    public const int AutomaticShot = 0x40;
    public const int MenuConfirm = 0x4C;
}

public static class BackgroundMusic
{
    public const byte Off = 0x00;
    public const byte Event = 0x01;
    public const byte Full = 0x03;
    public const byte EventBit = 0x01;
    public const byte RoomBit = 0x02;
}
