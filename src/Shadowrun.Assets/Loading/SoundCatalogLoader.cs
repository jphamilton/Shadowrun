using Shadowrun.Assets.Audio;
using Shadowrun.Core.Audio;

namespace Shadowrun.Assets.Loading;

public static class SoundCatalogLoader
{
    public static SoundCatalog Load(SoundCatalogRecord record)
    {
        SoundSample[] samples = record.Samples.Select(sample => new SoundSample(
            sample.Index,
            sample.Loops,
            sample.Brr)).ToArray();
        return new SoundCatalog(
            samples,
            record.Sets.Select(ToSet).ToArray(),
            record.Effects.Select(effect => new SoundEffect(effect.Index, effect.Sound, effect.SampleSet)).ToArray(),
            record.DialogMusicModes);
    }

    private static SoundSet ToSet(SoundSetRecord set) =>
        new(
            set.Number,
            set.Instruments.Select(instrument => new SoundInstrument(
                instrument.Sample,
                instrument.Slot,
                instrument.LoopBlock)).ToArray(),
            set.Slots.Select(slot => new SoundSlot(slot.Address, slot.Sample)).ToArray(),
            new SoundEcho(
                set.Echo.Left,
                set.Echo.Right,
                set.Echo.Feedback,
                set.Echo.StartPage,
                set.Echo.Delay,
                set.Echo.Fir,
                set.Echo.Flags),
            set.Sounds.Select(sound => new SoundPatch(
                sound.Vibrato,
                sound.Volume,
                sound.Pitch,
                sound.Instrument,
                sound.Adsr1,
                sound.Adsr2,
                sound.Gain,
                sound.Release,
                sound.Duration,
                sound.Flags,
                sound.Rank,
                sound.NoteTable)).ToArray(),
            set.Vibratos.Select(vibrato => new SoundVibrato(vibrato.Phase, vibrato.Rate, vibrato.Depth)).ToArray(),
            set.NoteTables,
            set.Songs.Select(ToSong).ToArray(),
            set.SampleSets.Select(item => new SoundSampleSet(item.Id, item.SlotAddress, item.Sample)).ToArray(),
            set.Modes.Select(mode => new SoundMode(mode.Mode, mode.Item)).ToArray());

    private static Song ToSong(SongRecord song) =>
        new(
            song.Id,
            song.Tempo,
            song.Tracks,
            song.Patterns.Select(pattern => pattern.Select(ToEvent).ToArray()).ToArray(),
            song.TempoList.Select(ToEvent).ToArray(),
            song.Voices,
            song.Left,
            song.Right,
            song.Instruments);

    private static Shadowrun.Core.Audio.SongEvent ToEvent(Shadowrun.Assets.Audio.SongEvent songEvent) =>
        new(
            Enum.Parse<Shadowrun.Core.Audio.SongEventKind>(songEvent.Kind.ToString()),
            songEvent.A,
            songEvent.B,
            songEvent.C,
            songEvent.D);
}
