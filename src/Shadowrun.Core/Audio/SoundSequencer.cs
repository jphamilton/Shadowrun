namespace Shadowrun.Core.Audio;

public sealed class SoundSequencer
{
    public const int SampleRate = SoundMixer.SampleRate;
    public const int SamplesPerFrameNumerator = SampleRate;
    public const int SamplesPerFrameDenominator = 60;
    public const int EffectPeriodClocks = 0x14;
    public const int SongVolume = 0x20;
    public const int MainVolume = 0x7F;
    public const int NoteVolumeLow = 0x0F;
    public const int MenuVolume = 0x2F;
    /// <summary>The voices an effect uses when its request names none.</summary>
    public const int DefaultEffectVoices = 0x03;
    public const int FadeClocks = 640;
    public const int GameFadeStep = 8;
    public const int TitleFadeStep = 10;
    private const int TitleMusicMode = -1;

    private readonly SoundCatalog _catalog;
    private readonly SoundMixer _mixer = new();
    private readonly SoundVoices _voices;
    private readonly TrackState[] _tracks = new TrackState[8];
    private readonly SongPlayer _player = new();
    private SoundSet _set;
    private Song? _song;
    private int _tempo;
    private int _clock;
    private int _stepClock;
    private int _step;
    private int _tempoIndex;
    private int _tempoWait;
    private int _sampleCarry;
    private int _effectClock;
    private int _fadeClock;
    private int _fadeTarget = MainVolume;
    private int _fadeStep = GameFadeStep;
    private bool _loops;
    private int _musicMode = TitleMusicMode;
    private int _lastEffectVoice;
    private int _songVolumeLeft = SongVolume;
    private int _songVolumeRight = SongVolume;
    private readonly Dictionary<int, int> _loadedSlots = [];
    private readonly Dictionary<(int Sample, int LoopBlock), SampleWave> _waves = [];

    public SoundSequencer(SoundCatalog catalog)
    {
        _catalog = catalog;
        _set = catalog.Game;
        for (int i = 0; i < _tracks.Length; i++)
        {
            _tracks[i] = new TrackState();
        }

        _voices = new SoundVoices(_mixer);
        _mixer.Reset(_set.Echo);
        _mixer.SetMainVolume(MainVolume, MainVolume);
    }

    public int MusicMode => _musicMode;

    public int SongSteps { get; private set; }

    public bool SongPlaying => _player.Playing;

    /// <summary>Clear for the monophonic option, which gives both sides the average volume.</summary>
    public bool Stereo { get; set; } = true;

    public int CurrentMainVolume { get; private set; } = MainVolume;

    public SoundCatalog Catalog => _catalog;

    public void Apply(AudioCue cue)
    {
        switch (cue.Kind)
        {
            case AudioCueKind.Music:
                PlayMusic(cue.Id);
                break;
            case AudioCueKind.Effect:
                PlayEffect(cue.Id, cue.Volume, cue.Voices);
                break;
            case AudioCueKind.Sound:
                StartEffect(cue.Id, cue.Volume & 0xFF, cue.Volume >> 8, cue.Voices, cue.Note);
                break;
            case AudioCueKind.StopMusic:
                StopMusic();
                SetSongVolume(SoundPan.Pack(SongVolume, SongVolume));
                break;
            case AudioCueKind.SongVolume:
                SetSongVolume(cue.Id);
                break;
            case AudioCueKind.FadeMainVolume:
                FadeMainVolume(cue.Id);
                break;
            case AudioCueKind.VoicePitch:
                SetVoicePitch(cue.Id, cue.Voices);
                break;
            case AudioCueKind.TitleSounds:
                StopMusic();
                UseTitleSet();
                break;
            case AudioCueKind.TitleSong:
                SetFadeStep(TitleFadeStep);
                SetMainVolume(MainVolume);
                PlayTitleSong(cue.Id);
                break;
            case AudioCueKind.TitleSound:
                PlayTitleSound(cue.Id, cue.Volume, cue.Voices);
                break;
            case AudioCueKind.GameSounds:
                UseGameSounds();
                break;
        }
    }

    public void SetSongVolume(int packed)
    {
        _songVolumeLeft = packed & 0xFF;
        _songVolumeRight = (packed >> 8) & 0xFF;
    }

    /// <summary>Sets the main volume at once and cancels a fade.</summary>
    public void SetMainVolume(int volume)
    {
        _fadeTarget = volume;
        ApplyMainVolume(volume);
    }

    /// <summary>Moves the main volume toward a target, 12.5 times a second.</summary>
    public void FadeMainVolume(int target) => _fadeTarget = target;

    /// <summary>
    /// Leaves the title: stops its song and loads the game set. The title volume goes on falling until the room
    /// starts its own song, which then fades in from there.
    /// </summary>
    public void LoadGameSet()
    {
        UseGameSounds();
        FadeMainVolume(0);
    }

    private void UseGameSounds()
    {
        StopMusic();
        UseGameSet();
        _fadeStep = GameFadeStep;
    }

    public void SetFadeStep(int step) => _fadeStep = step;

    private void ApplyMainVolume(int volume)
    {
        CurrentMainVolume = volume;
        _mixer.SetMainVolume(volume, volume);
    }

    public void PlayMusic(int mode)
    {
        if (mode == MusicModes.Keep || mode == _musicMode)
        {
            return;
        }

        if (mode == MusicModes.Stop)
        {
            StopMusic();
            return;
        }

        LoadMode(mode);
        int songId = 0xFF - mode;
        Song? song = _set.Songs.FirstOrDefault(candidate => candidate.Id == songId);
        if (song is null)
        {
            return;
        }

        StartSong(song, loops: true);
        SetSongVolume(SoundPan.Pack(SongVolume, SongVolume));
        _musicMode = mode;
        _fadeStep = GameFadeStep;
        FadeMainVolume(MainVolume);
    }

    /// <summary>Plays a song of the title set once, at the song volume the last room left.</summary>
    public void PlayTitleSong(int id)
    {
        LoadTitleSet();
        StartSong(_set.Songs.Single(candidate => candidate.Id == id), loops: false);
        _musicMode = TitleMusicMode;
    }

    /// <summary>Plays a title-set sound. The high nibble of the volume byte is left, the low nibble right.</summary>
    public void PlayTitleSound(int sound, int volumes, int voices = DefaultEffectVoices)
    {
        LoadTitleSet();
        int left = (volumes >> 4) * 0x11 >> 1;
        int right = (volumes & 0x0F) * 0x11 >> 1;
        StartEffect(sound, left, right, voices);
    }

    public void Apply(FrontendCue cue)
    {
        switch (cue.Kind)
        {
            case FrontendCueKind.Song:
                PlayTitleSong(cue.Id);
                break;
            case FrontendCueKind.Sound:
                PlayTitleSound(cue.Id, cue.Value, cue.Voices);
                break;
            case FrontendCueKind.MainVolume:
                SetMainVolume(cue.Value);
                break;
            case FrontendCueKind.FadeMainVolume:
                FadeMainVolume(cue.Value);
                break;
            case FrontendCueKind.FadeStep:
                SetFadeStep(cue.Value);
                break;
            case FrontendCueKind.SongVolume:
                SetSongVolume(SoundPan.Pack(cue.Value, cue.Value));
                break;
            case FrontendCueKind.Silence:
                StopMusic();
                UseTitleSet();
                break;
        }
    }

    /// <summary>Plays an effect-table sound at a packed left and right volume, on one of the named voices.</summary>
    public void PlayEffect(int offset, int volume, int voices)
    {
        if ((offset & 1) != 0)
        {
            return;
        }

        int index = offset / 2;
        if ((uint)index >= (uint)_catalog.Effects.Count)
        {
            return;
        }

        SoundEffect effect = _catalog.Effects[index];
        if (effect.SampleSet is byte sampleSet)
        {
            LoadSampleSet(sampleSet);
        }

        if (voices != 0)
        {
            StartEffect(effect.Sound, volume & 0xFF, volume >> 8, voices);
        }
    }

    /// <summary>A sound that still waits for its voice starts at its own pitch all the same.</summary>
    private void SetVoicePitch(int pitch, int voices)
    {
        for (int voice = 0; voice < SoundMixer.VoiceCount; voice++)
        {
            if ((voices & (1 << voice)) != 0)
            {
                _mixer.SetPitch(voice, pitch);
            }
        }
    }

    public void StopMusic()
    {
        StopSong();
        _musicMode = MusicModes.Stop;
    }

    private void StopSong()
    {
        _song = null;
        _player.Stop();
        _voices.StopSong();
        _lastEffectVoice = 0;
        foreach (TrackState track in _tracks)
        {
            track.LastVoice = 0;
        }
    }

    public short[] RenderFrame()
    {
        _sampleCarry += SamplesPerFrameNumerator;
        int samples = _sampleCarry / SamplesPerFrameDenominator;
        _sampleCarry %= SamplesPerFrameDenominator;
        var stereo = new short[samples * 2];
        Render(stereo);
        return stereo;
    }

    public void Render(Span<short> stereo)
    {
        if ((stereo.Length & 1) != 0)
        {
            throw new ArgumentException("Stereo buffer length must be even.", nameof(stereo));
        }

        for (int i = 0; i < stereo.Length; i += 2)
        {
            TickClock();
            _mixer.Mix(stereo.Slice(i, 2));
        }
    }

    private void TickClock()
    {
        _clock++;
        if (_clock < 4)
        {
            return;
        }

        _clock = 0;
        _effectClock++;
        if (_effectClock >= EffectPeriodClocks)
        {
            _effectClock = 0;
            _voices.Tick();
        }

        TickFade();
        if (_song is null)
        {
            return;
        }

        _stepClock++;
        if (_stepClock < Math.Max(1, _tempo))
        {
            return;
        }

        _stepClock = 0;
        AdvanceSong();
    }

    private void TickFade()
    {
        if (++_fadeClock < FadeClocks)
        {
            return;
        }

        _fadeClock = 0;
        if (CurrentMainVolume != _fadeTarget)
        {
            ApplyMainVolume(CurrentMainVolume < _fadeTarget
                ? Math.Min(CurrentMainVolume + _fadeStep, _fadeTarget)
                : Math.Max(CurrentMainVolume - _fadeStep, _fadeTarget));
        }
    }

    private void AdvanceSong()
    {
        if (_song is null)
        {
            return;
        }

        SongSteps++;
        _step = (_step + 1) & 15;
        if ((_step & 3) == 0)
        {
            AdvanceTempoList();
        }

        _player.Step(PlayTrackEvent);
        if (!_player.Playing && _loops)
        {
            RestartSong(_song);
        }
        else if (_step == 0)
        {
            foreach (TrackState track in _tracks)
            {
                track.StepRamps();
            }
        }
    }

    private void AdvanceTempoList()
    {
        if (_song is null)
        {
            return;
        }

        if (_tempoWait > 0)
        {
            _tempoWait--;
        }

        if (_tempoWait > 0)
        {
            return;
        }

        while (_tempoIndex < _song.TempoList.Count)
        {
            SongEvent ev = _song.TempoList[_tempoIndex++];
            switch (ev.Kind)
            {
                case SongEventKind.Wait:
                    _tempoWait = ev.A + 1;
                    return;
                case SongEventKind.Tempo:
                    _tempo = Math.Max(1, (int)ev.A);
                    break;
                case SongEventKind.Volume:
                    if (ev.A < 8)
                    {
                        _tracks[ev.A].SetVolume(ev.B, ev.C);
                    }

                    break;
                case SongEventKind.Ramp:
                    _tracks[ev.A].Ramp((sbyte)ev.B, (sbyte)ev.C);
                    break;
            }
        }

        _tempoWait = 0xFF;
    }

    private void PlayTrackEvent(int track, SongEvent ev)
    {
        switch (ev.Kind)
        {
            case SongEventKind.Note:
                PlayTrackNote(track, ev.A, ev.B, ev.C);
                break;
            case SongEventKind.Release:
                _voices.ReleaseNote(track, ev.B, ev.A);
                break;
        }
    }

    private void PlayTrackNote(int track, byte note, byte instrument, byte volume)
    {
        if (_song is null)
        {
            return;
        }

        SoundPatch patch = _set.Sounds[_song.Instruments[instrument]];
        TrackState state = _tracks[track];
        int level = (volume << 4) | NoteVolumeLow;
        int left = (((level * state.Left) >> 8) * _songVolumeLeft) >> 8;
        int right = (((level * state.Right) >> 8) * _songVolumeRight) >> 8;
        (left, right) = Balance(left, right);
        _voices.StartNote(
            _song.Voices[track], ref state.LastVoice, _set, patch, WaveFor(patch), note, left, right, track, instrument);
    }

    private void StartEffect(int sound, int left, int right, int voices, int note = AudioCue.PatchNote)
    {
        SoundPatch patch = _set.Sounds[sound];
        (left, right) = Balance(left, right);
        _voices.StartEffect(voices, ref _lastEffectVoice, _set, patch, WaveFor(patch), left, right, (byte)note);
    }

    private (int Left, int Right) Balance(int left, int right) =>
        Stereo ? (left, right) : ((left + right) >> 1, (left + right) >> 1);

    private SampleWave WaveFor(SoundPatch patch)
    {
        SoundInstrument instrument = _set.Instruments[patch.Instrument];
        int index = instrument.Slot is int slot && _loadedSlots.TryGetValue(slot, out int loaded)
            ? loaded
            : instrument.Sample;
        if (!_waves.TryGetValue((index, instrument.LoopBlock), out SampleWave? wave))
        {
            SoundSample sample = _catalog.Samples[index];
            wave = sample.Loops && instrument.LoopBlock * BrrDecoder.BlockBytes < sample.Brr.Length
                ? BrrDecoder.DecodeLooping(sample.Brr, instrument.LoopBlock)
                : new SampleWave(sample.Pcm, []);
            _waves[(index, instrument.LoopBlock)] = wave;
        }

        return wave;
    }

    private void StartSong(Song song, bool loops)
    {
        StopSong();
        _loops = loops;
        SongSteps = 0;
        RestartSong(song);
    }

    private void RestartSong(Song song)
    {
        _song = song;
        _player.Start(song);
        _tempo = Math.Max(1, (int)song.Tempo);
        _step = 15;
        _stepClock = 0;
        _tempoIndex = 0;
        _tempoWait = 1;
        for (int i = 0; i < 8; i++)
        {
            _tracks[i].SetVolume(song.Left[i], song.Right[i]);
        }

        _voices.ForgetGlides();
    }

    private void UseGameSet()
    {
        if (!ReferenceEquals(_set, _catalog.Game))
        {
            UseSet(_catalog.Game);
        }
    }

    /// <summary>A new sound set replaces every sample, so all voices stop.</summary>
    private void UseSet(SoundSet set)
    {
        _set = set;
        _loadedSlots.Clear();
        _voices.Reset();
        _mixer.Reset(set.Echo);
    }

    private void LoadMode(int mode)
    {
        UseGameSet();
        foreach (SoundMode item in _set.Modes.Where(entry => entry.Mode == mode))
        {
            LoadSampleSet(item.Item);
        }
    }

    private void LoadTitleSet()
    {
        if (!ReferenceEquals(_set, _catalog.Title))
        {
            UseTitleSet();
        }
    }

    private void UseTitleSet()
    {
        UseSet(_catalog.Title);
        foreach (SoundSampleSet sampleSet in _set.SampleSets)
        {
            _loadedSlots[sampleSet.SlotAddress] = sampleSet.Sample;
        }
    }

    private void LoadSampleSet(byte id)
    {
        SoundSampleSet? sampleSet = _set.SampleSets.FirstOrDefault(item => item.Id == id);
        if (sampleSet is null)
        {
            return;
        }

        _loadedSlots[sampleSet.SlotAddress] = sampleSet.Sample;
    }

    private sealed class TrackState
    {
        public int Left = 0xFF;
        public int Right = 0xFF;
        public int LastVoice;
        private int _leftStep;
        private int _rightStep;

        public void SetVolume(byte left, byte right)
        {
            Left = left;
            Right = right;
            Ramp(0, 0);
        }

        public void Ramp(int leftStep, int rightStep)
        {
            _leftStep = leftStep;
            _rightStep = rightStep;
        }

        public void StepRamps()
        {
            Left = Math.Clamp(Left + _leftStep, 0, 0xFF);
            Right = Math.Clamp(Right + _rightStep, 0, 0xFF);
        }
    }
}
