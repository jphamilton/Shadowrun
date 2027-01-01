using Shadowrun.Assets.Audio;

namespace Shadowrun.Assets.Catalog;

public sealed record SoundAsset(
    int SampleCount,
    int SetCount,
    int EffectCount,
    IReadOnlyList<SoundSampleAsset> Samples,
    IReadOnlyList<SoundSetAsset> Sets,
    IReadOnlyList<SoundEffectAsset> Effects,
    IReadOnlyList<int> DialogMusicModes);

public sealed record SoundSampleAsset(
    int Index,
    int Offset,
    int Length,
    bool Loops);

public sealed record SoundSetAsset(
    int Number,
    IReadOnlyList<SoundInstrumentAsset> Instruments,
    IReadOnlyList<SoundSlotAsset> Slots,
    SoundEchoAsset Echo,
    IReadOnlyList<SoundPatchAsset> Sounds,
    IReadOnlyList<SoundVibratoAsset> Vibratos,
    IReadOnlyList<IReadOnlyList<int>> NoteTables,
    IReadOnlyList<SongAsset> Songs,
    IReadOnlyList<SoundSampleSetAsset> SampleSets,
    IReadOnlyList<SoundModeAsset> Modes);

public sealed record SoundInstrumentAsset(int Sample, int? Slot, int LoopBlock);

public sealed record SoundSlotAsset(int Address, int Sample);

public sealed record SoundEchoAsset(
    int Left,
    int Right,
    int Feedback,
    int StartPage,
    int Delay,
    IReadOnlyList<int> Fir,
    int Flags);

public sealed record SoundPatchAsset(
    int Vibrato,
    int Volume,
    int Pitch,
    int Instrument,
    int Adsr1,
    int Adsr2,
    int Gain,
    int Release,
    int Duration,
    int Flags,
    int Rank,
    int NoteTable);

public sealed record SoundVibratoAsset(int Phase, int Rate, int Depth);

public sealed record SongAsset(
    int Id,
    int Tempo,
    IReadOnlyList<IReadOnlyList<int>> Tracks,
    IReadOnlyList<IReadOnlyList<SongEventAsset>> Patterns,
    IReadOnlyList<SongEventAsset> TempoList,
    IReadOnlyList<int> Voices,
    IReadOnlyList<int> Left,
    IReadOnlyList<int> Right,
    IReadOnlyList<int> Instruments);

public sealed record SongEventAsset(string Kind, int A, int B, int C, int D);

public sealed record SoundSampleSetAsset(int Id, int SlotAddress, int Sample);

public sealed record SoundModeAsset(int Mode, int Item);

public sealed record SoundEffectAsset(int Index, int Sound, int? SampleSet);

public static class SoundAssetMaps
{
    public static SoundAsset ToAsset(SoundCatalogRecord catalog, byte[] packedSamples)
    {
        int offset = 0;
        var samples = new SoundSampleAsset[catalog.Samples.Count];
        for (int i = 0; i < catalog.Samples.Count; i++)
        {
            SoundSampleRecord sample = catalog.Samples[i];
            samples[i] = new SoundSampleAsset(sample.Index, offset, sample.Brr.Length, sample.Loops);
            offset += sample.Brr.Length;
        }

        if (offset != packedSamples.Length)
        {
            throw new InvalidDataException("Packed sample length does not match the sample records.");
        }

        return new SoundAsset(
            catalog.Samples.Count,
            catalog.Sets.Count,
            catalog.Effects.Count,
            samples,
            catalog.Sets.Select(ToAsset).ToArray(),
            catalog.Effects.Select(effect => new SoundEffectAsset(effect.Index, effect.Sound, effect.SampleSet)).ToArray(),
            catalog.DialogMusicModes.Select(mode => (int)mode).ToArray());
    }

    public static SoundCatalogRecord FromAsset(SoundAsset asset, byte[] packedSamples)
    {
        if (asset.SampleCount != asset.Samples.Count || asset.SetCount != asset.Sets.Count || asset.EffectCount != asset.Effects.Count)
        {
            throw new InvalidDataException("Sound asset counts do not match the stored records.");
        }

        SoundSampleRecord[] samples = asset.Samples.Select(sample =>
        {
            if (sample.Offset < 0 || sample.Length <= 0 || sample.Offset + sample.Length > packedSamples.Length)
            {
                throw new InvalidDataException($"Sample {sample.Index} is outside samples.bin.");
            }

            var brr = new byte[sample.Length];
            Buffer.BlockCopy(packedSamples, sample.Offset, brr, 0, sample.Length);
            return new SoundSampleRecord(sample.Index, 0, sample.Loops, brr);
        }).ToArray();

        return new SoundCatalogRecord(
            samples,
            asset.Sets.Select(FromAsset).ToArray(),
            asset.Effects.Select(effect => new SoundEffectRecord(
                effect.Index,
                (byte)effect.Sound,
                effect.SampleSet is int sampleSet ? (byte)sampleSet : null)).ToArray(),
            asset.DialogMusicModes.Select(mode => (byte)mode).ToArray());
    }

    private static SoundSetAsset ToAsset(SoundSetRecord set) =>
        new(
            set.Number,
            set.Instruments.Select(instrument => new SoundInstrumentAsset(instrument.Sample, instrument.Slot, instrument.LoopBlock)).ToArray(),
            set.Slots.Select(slot => new SoundSlotAsset(slot.Address, slot.Sample)).ToArray(),
            new SoundEchoAsset(set.Echo.Left, set.Echo.Right, set.Echo.Feedback, set.Echo.StartPage, set.Echo.Delay, set.Echo.Fir.Select(value => (int)value).ToArray(), set.Echo.Flags),
            set.Sounds.Select(sound => new SoundPatchAsset(sound.Vibrato, sound.Volume, sound.Pitch, sound.Instrument, sound.Adsr1, sound.Adsr2, sound.Gain, sound.Release, sound.Duration, sound.Flags, sound.Rank, sound.NoteTable)).ToArray(),
            set.Vibratos.Select(vibrato => new SoundVibratoAsset(vibrato.Phase, vibrato.Rate, vibrato.Depth)).ToArray(),
            set.NoteTables.Select(table => table.Select(word => (int)word).ToArray()).ToArray(),
            set.Songs.Select(ToAsset).ToArray(),
            set.SampleSets.Select(item => new SoundSampleSetAsset(item.Id, item.SlotAddress, item.Sample)).ToArray(),
            set.Modes.Select(mode => new SoundModeAsset(mode.Mode, mode.Item)).ToArray());

    private static SongAsset ToAsset(SongRecord song) =>
        new(
            song.Id,
            song.Tempo,
            song.Tracks,
            song.Patterns.Select(pattern => pattern.Select(ToAsset).ToArray()).ToArray(),
            song.TempoList.Select(ToAsset).ToArray(),
            song.Voices.Select(value => (int)value).ToArray(),
            song.Left.Select(value => (int)value).ToArray(),
            song.Right.Select(value => (int)value).ToArray(),
            song.Instruments.Select(value => (int)value).ToArray());

    private static SongEventAsset ToAsset(SongEvent songEvent) =>
        new(songEvent.Kind.ToString(), songEvent.A, songEvent.B, songEvent.C, songEvent.D);

    private static SoundSetRecord FromAsset(SoundSetAsset set) =>
        new(
            set.Number,
            set.Instruments.Select(instrument => new SoundInstrumentRecord(instrument.Sample, instrument.Slot, instrument.LoopBlock)).ToArray(),
            set.Slots.Select(slot => new SoundSlotRecord(slot.Address, slot.Sample)).ToArray(),
            new SoundEchoRecord((byte)set.Echo.Left, (byte)set.Echo.Right, (byte)set.Echo.Feedback, (byte)set.Echo.StartPage, (byte)set.Echo.Delay, set.Echo.Fir.Select(value => (byte)value).ToArray(), (byte)set.Echo.Flags),
            set.Sounds.Select(sound => new SoundPatchRecord((byte)sound.Vibrato, (byte)sound.Volume, (ushort)sound.Pitch, (byte)sound.Instrument, (byte)sound.Adsr1, (byte)sound.Adsr2, (byte)sound.Gain, (byte)sound.Release, (ushort)sound.Duration, (byte)sound.Flags, (byte)sound.Rank, (ushort)sound.NoteTable)).ToArray(),
            set.Vibratos.Select(vibrato => new SoundVibratoRecord((ushort)vibrato.Phase, (ushort)vibrato.Rate, (byte)vibrato.Depth)).ToArray(),
            set.NoteTables.Select(table => table.Select(word => (ushort)word).ToArray()).ToArray(),
            set.Songs.Select(FromAsset).ToArray(),
            set.SampleSets.Select(item => new SoundSampleSetRecord((byte)item.Id, item.SlotAddress, item.Sample)).ToArray(),
            set.Modes.Select(mode => new SoundModeRecord((byte)mode.Mode, (byte)mode.Item)).ToArray());

    private static SongRecord FromAsset(SongAsset song) =>
        new(
            song.Id,
            (byte)song.Tempo,
            song.Tracks,
            song.Patterns.Select(pattern => pattern.Select(FromAsset).ToArray()).ToArray(),
            song.TempoList.Select(FromAsset).ToArray(),
            song.Voices.Select(value => (byte)value).ToArray(),
            song.Left.Select(value => (byte)value).ToArray(),
            song.Right.Select(value => (byte)value).ToArray(),
            song.Instruments.Select(value => (byte)value).ToArray());

    private static SongEvent FromAsset(SongEventAsset songEvent) =>
        new(Enum.Parse<SongEventKind>(songEvent.Kind), (byte)songEvent.A, (byte)songEvent.B, (byte)songEvent.C, (byte)songEvent.D);
}
