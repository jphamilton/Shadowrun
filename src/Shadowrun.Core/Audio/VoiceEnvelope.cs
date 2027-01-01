namespace Shadowrun.Core.Audio;

/// <summary>
/// A voice's level, 0 to $7FF. It rises at the attack rate, falls to the sustain level, then keeps
/// falling at the sustain rate. A patch with no envelope holds a constant level.
/// </summary>
internal struct VoiceEnvelope
{
    public const int FullLevel = 0x7FF;
    private const int AttackStep = 0x20;
    private const int FastAttackStep = 0x400;
    private const int ReleaseStep = 8;

    // Samples between steps for each rate. Rate 0 never steps.
    private static readonly int[] StepSamples =
    [
        0, 2048, 1536, 1280, 1024, 768, 640, 512, 384, 320, 256, 192, 160, 128, 96, 80,
        64, 48, 40, 32, 24, 20, 16, 12, 10, 8, 6, 5, 4, 3, 2, 1
    ];

    private Stage _stage;
    private byte _attackDecay;
    private byte _sustain;
    private byte _constant;

    public int Level { get; private set; }

    public readonly bool Finished => _stage == Stage.Release && Level == 0;

    public void Start(byte attackDecay, byte sustain, byte constant)
    {
        _attackDecay = attackDecay;
        _sustain = sustain;
        _constant = constant;
        _stage = Stage.Attack;
        Level = 0;
    }

    /// <summary>Replaces the sustain byte. The sound's release byte ends a note this way.</summary>
    public void SetSustain(byte sustain) => _sustain = sustain;

    public void Release() => _stage = Stage.Release;

    public void Silence()
    {
        _stage = Stage.Release;
        Level = 0;
    }

    public void Step(int clock)
    {
        if (_stage == Stage.Release)
        {
            Level = Math.Max(0, Level - ReleaseStep);
            return;
        }

        if ((_attackDecay & 0x80) == 0)
        {
            Level = (_constant & 0x7F) << 4;
            return;
        }

        int rate;
        int next;
        if (_stage == Stage.Attack)
        {
            rate = ((_attackDecay & 0x0F) * 2) + 1;
            next = Level + (rate == 31 ? FastAttackStep : AttackStep);
        }
        else
        {
            rate = _stage == Stage.Decay ? ((_attackDecay >> 3) & 0x0E) + 16 : _sustain & 0x1F;
            next = Level - 1;
            next -= next >> 8;
        }

        if (_stage == Stage.Decay && next >> 8 == _sustain >> 5)
        {
            _stage = Stage.Sustain;
        }

        if (next > FullLevel && _stage == Stage.Attack)
        {
            _stage = Stage.Decay;
        }

        if (rate != 0 && clock % StepSamples[rate] == 0)
        {
            Level = Math.Clamp(next, 0, FullLevel);
        }
    }

    private enum Stage : byte
    {
        Release,
        Attack,
        Decay,
        Sustain
    }
}
