namespace Shadowrun.Core.Frontend;

/// <summary>The four glints on the start menu logo and the random draw that restarts them.</summary>
internal sealed class LogoGlow(Action<int, int> playSound, Action<int, int> playRestartSound)
{
    public const int LastFrame = 23;
    private const int FrameMask = 7;
    private const int StartMask = 0x7FF;
    private const int StartBelow = 0x1E;
    private const int Increment = 0x0ADB;

    private static readonly (int Sound, int Volumes)[] Sounds = [(0, 0x77), (1, 0x68), (2, 0xA4), (3, 0x4A)];

    private readonly int[] _frames = new int[FrontendView.GlowCount];
    private readonly int[] _drawn = new int[FrontendView.GlowCount];
    private int _randomA;
    private int _randomB;
    private int _tick;
    private bool _carry;

    public IReadOnlyList<int> Drawn => _drawn;

    public void Start()
    {
        Array.Clear(_frames);
        Array.Clear(_drawn);
        _tick = 1;
        Play(2);
        Play(3);
    }

    public void Tick()
    {
        // The generator adds the carry left by the code before it.
        _carry = true;
        if ((_tick & FrameMask) == 0)
        {
            _carry = _frames[0] == LastFrame;
            for (int i = 0; i < _frames.Length; i++)
            {
                _frames[i] = Math.Min(_frames[i] + 1, LastFrame);
                _drawn[i] = _frames[i];
            }
        }

        _tick = (_tick + 1) & 0xFFFF;
        int slot = (Next() & 6) / 2;
        _carry = _frames[slot] >= LastFrame;
        if (_frames[slot] == LastFrame && (Next() & StartMask) < StartBelow)
        {
            _frames[slot] = 0;
            playRestartSound(Sounds[slot].Sound, Sounds[slot].Volumes);
        }
    }

    private int Next()
    {
        int sum = (_randomA ^ _randomB ^ _tick) + Increment + (_carry ? 1 : 0);
        _randomA = sum & 0xFFFF;
        _randomB = ((_randomA << 1) | (sum >> 16)) & 0xFFFF;
        return _randomB;
    }

    private void Play(int slot) => playSound(Sounds[slot].Sound, Sounds[slot].Volumes);
}
