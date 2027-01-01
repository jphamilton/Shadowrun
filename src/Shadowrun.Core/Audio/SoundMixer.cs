namespace Shadowrun.Core.Audio;

/// <summary>What a voice plays from its next start.</summary>
internal readonly record struct VoiceStart(SampleWave Wave, int Pitch, int Left, int Right, SoundPatch Patch);

/// <summary>Decoded sample data. A looping wave plays <see cref="Loop"/> again and again after <see cref="Start"/>.</summary>
internal sealed record SampleWave(short[] Start, short[] Loop);

internal sealed class SoundMixer
{
    public const int SampleRate = 32000;
    public const int VoiceCount = 8;
    /// <summary>A busy voice is released first, and starts its new sound once its level is below this.</summary>
    public const int RestartLevel = 0x1C0;
    private const int EchoTaps = 8;

    private readonly Voice[] _voices = new Voice[VoiceCount];
    private readonly EchoLine _echoLeft = new();
    private readonly EchoLine _echoRight = new();
    private SoundEcho _echo = new(0, 0, 0, 0, 0, new byte[EchoTaps], 0);
    private int _echoCursor;
    private int _echoLength;
    private int _mainLeft = 0x7F;
    private int _mainRight = 0x7F;
    private int _clock;

    public SoundMixer()
    {
        for (int i = 0; i < VoiceCount; i++)
        {
            _voices[i] = new Voice();
        }
    }

    /// <summary>Silences every voice and clears the echo, as loading a sound set does.</summary>
    public void Reset(SoundEcho echo)
    {
        _echo = echo;
        _echoLength = Math.Max(1, echo.Delay * 512);
        _echoCursor = 0;
        _echoLeft.Clear(_echoLength);
        _echoRight.Clear(_echoLength);
        foreach (Voice voice in _voices)
        {
            voice.Silence();
        }
    }

    public void SetMainVolume(int left, int right)
    {
        _mainLeft = left;
        _mainRight = right;
    }

    public void KeyOn(int voice, VoiceStart start) => _voices[voice].Start(start);

    public void KeyOff(int voice) => _voices[voice].Release();

    /// <summary>Lets a voice fade at the rate and level in the sound's release byte.</summary>
    public void FadeOut(int voice, byte release) => _voices[voice].FadeOut(release);

    public void SetPitch(int voice, int pitch) => _voices[voice].Pitch = pitch & 0x3FFF;

    public bool IsWaiting(int voice) => _voices[voice].Waiting;

    public int Level(int voice) => _voices[voice].Level;

    public void Mix(Span<short> stereo)
    {
        for (int i = 0; i < stereo.Length; i += 2)
        {
            _clock++;
            int left = 0;
            int right = 0;
            int echoSendLeft = 0;
            int echoSendRight = 0;
            foreach (Voice voice in _voices)
            {
                int sample = voice.Next(_clock);
                int voiceLeft = (sample * voice.Left) >> 7;
                int voiceRight = (sample * voice.Right) >> 7;
                left += voiceLeft;
                right += voiceRight;
                if (voice.Echo)
                {
                    echoSendLeft += voiceLeft;
                    echoSendRight += voiceRight;
                }
            }

            left = (Clamp(left) * _mainLeft) >> 7;
            right = (Clamp(right) * _mainRight) >> 7;
            if (_echoLength > 0 && (_echo.Flags & 0x20) == 0)
            {
                int echoLeft = _echoLeft.Read(_echoCursor, _echo.Fir);
                int echoRight = _echoRight.Read(_echoCursor, _echo.Fir);
                left += (echoLeft * ((_mainLeft * _echo.Left) >> 8)) >> 7;
                right += (echoRight * ((_mainRight * _echo.Right) >> 8)) >> 7;
                int feedback = (sbyte)_echo.Feedback;
                _echoLeft.Write(_echoCursor, Clamp(Clamp(echoSendLeft) + ((echoLeft * feedback) >> 7)));
                _echoRight.Write(_echoCursor, Clamp(Clamp(echoSendRight) + ((echoRight * feedback) >> 7)));
                _echoCursor = (_echoCursor + 1) % _echoLength;
            }

            stereo[i] = Clamp(left);
            stereo[i + 1] = Clamp(right);
        }
    }

    private static short Clamp(int value) => (short)Math.Clamp(value, short.MinValue, short.MaxValue);

    /// <summary>One side of the delayed echo, filtered over its last eight samples.</summary>
    private sealed class EchoLine
    {
        private readonly short[] _recent = new short[EchoTaps];
        private short[] _delay = [];
        private int _oldest;

        public void Clear(int length)
        {
            _delay = new short[length];
            Array.Clear(_recent);
            _oldest = 0;
        }

        public short Read(int cursor, byte[] taps)
        {
            _recent[_oldest] = _delay[cursor];
            _oldest = (_oldest + 1) % EchoTaps;
            int sum = 0;
            for (int tap = 0; tap < EchoTaps; tap++)
            {
                sum += (_recent[(_oldest + tap) % EchoTaps] * (sbyte)taps[tap]) >> 7;
            }

            return Clamp(sum);
        }

        public void Write(int cursor, short sample) => _delay[cursor] = sample;
    }

    private sealed class Voice
    {
        private static readonly SampleWave Nothing = new([], []);

        private SampleWave _wave = Nothing;
        private short[] _pcm = [];
        private int _position;
        private VoiceEnvelope _envelope;
        private VoiceStart _next;

        public bool Waiting { get; private set; }
        public int Pitch { get; set; }
        public int Left { get; private set; }
        public int Right { get; private set; }
        public bool Echo { get; private set; }
        public int Level => _envelope.Level;

        public void Start(VoiceStart start)
        {
            _next = start;
            _envelope.Release();
            Echo = (start.Patch.Flags & SoundPatch.EchoFlag) != 0;
            Waiting = true;
        }

        public void Release()
        {
            Waiting = false;
            _envelope.Release();
        }

        public void FadeOut(byte release)
        {
            Waiting = false;
            _envelope.SetSustain(release);
        }

        public void Silence()
        {
            Waiting = false;
            _envelope.Silence();
        }

        public int Next(int clock)
        {
            if (Waiting && _envelope.Level < RestartLevel)
            {
                Begin();
            }

            if (_envelope.Finished)
            {
                return 0;
            }

            int index = _position >> 12;
            if (index >= _pcm.Length)
            {
                if (_wave.Loop.Length == 0)
                {
                    _envelope.Silence();
                    return 0;
                }

                _position -= _pcm.Length << 12;
                _pcm = _wave.Loop;
                _position %= _pcm.Length << 12;
                index = _position >> 12;
            }

            int current = _pcm[index];
            int following = index + 1 < _pcm.Length ? _pcm[index + 1] : _wave.Loop.Length > 0 ? _wave.Loop[0] : 0;
            int sample = current + (((following - current) * (_position & 0xFFF)) >> 12);
            _envelope.Step(clock);
            _position += Pitch;
            return (sample * _envelope.Level) >> 11;
        }

        private void Begin()
        {
            Waiting = false;
            _wave = _next.Wave;
            _pcm = _wave.Start;
            _position = 0;
            Pitch = _next.Pitch & 0x3FFF;
            Left = _next.Left;
            Right = _next.Right;
            _envelope.Start(_next.Patch.Adsr1, _next.Patch.Adsr2, _next.Patch.Gain);
        }
    }
}
