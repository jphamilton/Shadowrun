namespace Shadowrun.Core.Audio;

/// <summary>
/// Shares the eight voices between the song and the effects. A sound takes the voice with the lowest rank
/// among those it may use, and keeps it until its duration ends or its note is released.
/// </summary>
internal sealed class SoundVoices(SoundMixer mixer)
{
    public const int AllVoices = 0xFF;
    /// <summary>A note with this semitone, or no note at all, plays the patch pitch.</summary>
    public const int PatchPitchNote = 0x0F;
    private const int FixedPitchNote = 0xFF;
    private const int NoteTableOctave = 5;
    private const int Semitones = 12;

    private readonly State[] _voices = [.. Enumerable.Range(0, SoundMixer.VoiceCount).Select(_ => new State())];
    private int _turn;

    public int Rank(int voice) => _voices[voice].Rank;

    /// <summary>Plays an effect, at its patch pitch unless a note is named. Returns the voice, or -1 when every allowed voice outranks it.</summary>
    public int StartEffect(int allowed, ref int last, SoundSet set, SoundPatch patch, SampleWave wave, int left, int right, byte note = FixedPitchNote) =>
        Start(allowed, ref last, set, patch, wave, note, left, right);

    /// <summary>Plays a song note. Only a held sound answers the note's release.</summary>
    public int StartNote(
        int allowed, ref int last, SoundSet set, SoundPatch patch, SampleWave wave,
        byte note, int left, int right, int track, int instrument)
    {
        int voice = Start(allowed, ref last, set, patch, wave, note, left, right);
        if (voice >= 0)
        {
            State state = _voices[voice];
            state.FromSong = true;
            state.Held = patch.IsHeld ? new HeldNote(track, instrument, note) : null;
        }

        return voice;
    }

    public void ReleaseNote(int track, int instrument, byte note)
    {
        var released = new HeldNote(track, instrument, note);
        int voice = Array.FindLastIndex(_voices, state => state.Held == released);
        if (voice >= 0)
        {
            _voices[voice].Held = null;
            End(voice);
        }
    }

    /// <summary>Stops the song's voices. Effects play on.</summary>
    public void StopSong()
    {
        for (int voice = 0; voice < _voices.Length; voice++)
        {
            State state = _voices[voice];
            state.Held = null;
            if (state.FromSong)
            {
                state.Rank = 0;
                state.VibratoRate = 0;
                mixer.KeyOff(voice);
            }
        }
    }

    public void ForgetGlides()
    {
        foreach (State state in _voices)
        {
            state.GlideTarget = 0;
            state.GlideRate = 0;
        }
    }

    public void Reset()
    {
        for (int voice = 0; voice < _voices.Length; voice++)
        {
            _voices[voice] = new State();
        }
    }

    /// <summary>Runs 400 times a second and updates one voice, so each voice is updated 50 times a second.</summary>
    public void Tick()
    {
        _turn = (_turn + 1) % _voices.Length;
        if (mixer.IsWaiting(_turn))
        {
            return;
        }

        State state = _voices[_turn];
        if (state.Duration > 0 && --state.Duration == 0)
        {
            End(_turn);
        }

        if (state.VibratoRate != 0)
        {
            state.VibratoPhase = (state.VibratoPhase + state.VibratoRate) & 0xFFFF;
            mixer.SetPitch(_turn, state.Pitch + VibratoOffset(state.VibratoPhase, state.VibratoDepth));
        }

        StepGlide(_turn);
    }

    /// <summary>A sine wave of 64 positions, scaled by the depth.</summary>
    public static int VibratoOffset(int phase, int depth)
    {
        int wave = (int)(0x7F * Math.Sin(((phase >> 8) & 0x3F) * Math.PI / 32));
        return Math.Sign(wave) * ((Math.Abs(wave) * depth) >> 7);
    }

    private int Start(
        int allowed, ref int last, SoundSet set, SoundPatch patch, SampleWave wave, byte note, int left, int right)
    {
        int voice = FindVoice(allowed, last);
        if (voice < 0)
        {
            return -1;
        }

        last = voice;
        State state = _voices[voice];
        if (state.Rank > patch.Rank || (state.Rank == patch.Rank && patch.YieldsToEqualRank))
        {
            return -1;
        }

        state.Pitch = StartPitch(state, set, patch, note);
        SoundVibrato? vibrato = patch.Vibrato == 0 ? null : set.Vibratos[patch.Vibrato - 1];
        state.VibratoPhase = vibrato?.Phase ?? 0;
        state.VibratoRate = vibrato?.Rate ?? 0;
        state.VibratoDepth = vibrato?.Depth ?? 0;
        state.Duration = patch.Duration;
        state.Release = patch.Release;
        state.Rank = patch.IsHeld || patch.Duration != 0 ? patch.Rank : 0;
        state.Held = null;
        state.FromSong = false;
        mixer.KeyOn(voice, new VoiceStart(
            wave, state.Pitch, (patch.Volume * left) >> 8, (patch.Volume * right) >> 8, patch));
        return voice;
    }

    /// <summary>Looks from the voice after the last one used. The first free voice wins, then the lowest rank.</summary>
    private int FindVoice(int allowed, int last)
    {
        int best = -1;
        int bestRank = 0xFF;
        for (int i = 1; i <= _voices.Length && bestRank != 0; i++)
        {
            int voice = (last + i) % _voices.Length;
            if ((allowed & (1 << voice)) != 0 && _voices[voice].Rank < bestRank)
            {
                best = voice;
                bestRank = _voices[voice].Rank;
            }
        }

        return best;
    }

    private void End(int voice)
    {
        State state = _voices[voice];
        state.Rank = 0;
        if (state.Release == 0)
        {
            mixer.KeyOff(voice);
        }
        else
        {
            mixer.FadeOut(voice, state.Release);
        }
    }

    private static int StartPitch(State state, SoundSet set, SoundPatch patch, byte note)
    {
        if (patch.HasFixedPitch || (note & 0x0F) == PatchPitchNote)
        {
            return patch.Pitch;
        }

        state.NoteTable = set.NoteTables[patch.NoteTable];
        int from = patch.GlideRate == 0 ? 0 : state.GlideTarget;
        state.GlideTarget = patch.GlideRate == 0 ? 0 : note;
        state.GlideRate = from == 0 ? 0 : patch.GlideRate;
        state.GlideWait = 0;
        state.GlideNote = from == 0 ? note : from;
        return NotePitch(state.NoteTable, state.GlideNote);
    }

    /// <summary>Moves a gliding voice one semitone toward its note, on every update, every second, or every fourth.</summary>
    private void StepGlide(int voice)
    {
        State state = _voices[voice];
        if (state.GlideRate == 0 || ++state.GlideWait < 1 << (state.GlideRate - 1))
        {
            return;
        }

        state.GlideWait = 0;
        int octave = state.GlideNote >> 4;
        int semitone = state.GlideNote & 0x0F;
        int key = (octave * Semitones) + semitone + Math.Sign(state.GlideTarget - state.GlideNote);
        state.GlideNote = (key / Semitones << 4) | (key % Semitones);
        mixer.SetPitch(voice, NotePitch(state.NoteTable, state.GlideNote));
        if (state.GlideNote == state.GlideTarget)
        {
            state.GlideRate = 0;
        }
    }

    private static int NotePitch(ushort[] table, int note)
    {
        int pitch = table[note & 0x0F];
        int octave = note >> 4;
        return octave >= NoteTableOctave
            ? pitch << (octave - NoteTableOctave)
            : pitch >> (NoteTableOctave - octave);
    }

    private readonly record struct HeldNote(int Track, int Instrument, byte Note);

    private sealed class State
    {
        public int Rank;
        public int Duration;
        public byte Release;
        public bool FromSong;
        public HeldNote? Held;
        public int Pitch;
        public int VibratoPhase;
        public int VibratoRate;
        public int VibratoDepth;
        public ushort[] NoteTable = [];
        public int GlideTarget;
        public int GlideNote;
        public int GlideRate;
        public int GlideWait;
    }
}
