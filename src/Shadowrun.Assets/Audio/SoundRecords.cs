namespace Shadowrun.Assets.Audio;

public sealed record SoundCatalogRecord(
    IReadOnlyList<SoundSampleRecord> Samples,
    IReadOnlyList<SoundSetRecord> Sets,
    IReadOnlyList<SoundEffectRecord> Effects,
    IReadOnlyList<byte> DialogMusicModes);

public sealed record SoundSampleRecord(
    int Index,
    int LoopBlock,
    bool Loops,
    byte[] Brr);

public sealed record SoundSetRecord(
    int Number,
    IReadOnlyList<SoundInstrumentRecord> Instruments,
    IReadOnlyList<SoundSlotRecord> Slots,
    SoundEchoRecord Echo,
    IReadOnlyList<SoundPatchRecord> Sounds,
    IReadOnlyList<SoundVibratoRecord> Vibratos,
    IReadOnlyList<ushort[]> NoteTables,
    IReadOnlyList<SongRecord> Songs,
    IReadOnlyList<SoundSampleSetRecord> SampleSets,
    IReadOnlyList<SoundModeRecord> Modes);

public sealed record SoundInstrumentRecord(
    int Sample,
    int? Slot,
    int LoopBlock);

public sealed record SoundSlotRecord(
    int Address,
    int Sample);

public sealed record SoundEchoRecord(
    byte Left,
    byte Right,
    byte Feedback,
    byte StartPage,
    byte Delay,
    byte[] Fir,
    byte Flags);

public sealed record SoundPatchRecord(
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
    ushort NoteTable);

public sealed record SoundVibratoRecord(
    ushort Phase,
    ushort Rate,
    byte Depth);

public sealed record SongRecord(
    int Id,
    byte Tempo,
    IReadOnlyList<IReadOnlyList<int>> Tracks,
    IReadOnlyList<IReadOnlyList<SongEvent>> Patterns,
    IReadOnlyList<SongEvent> TempoList,
    byte[] Voices,
    byte[] Left,
    byte[] Right,
    byte[] Instruments);

public readonly record struct SongEvent(
    SongEventKind Kind,
    byte A,
    byte B,
    byte C,
    byte D);

public enum SongEventKind : byte
{
    Wait,
    Note,
    Release,
    Tempo,
    Volume,
    Ramp
}

public sealed record SoundSampleSetRecord(
    byte Id,
    int SlotAddress,
    int Sample);

public sealed record SoundModeRecord(
    byte Mode,
    byte Item);

public sealed record SoundEffectRecord(
    int Index,
    byte Sound,
    byte? SampleSet);
