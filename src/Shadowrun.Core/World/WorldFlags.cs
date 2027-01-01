namespace Shadowrun.Core.World;

public sealed class WorldFlags
{
    public const int ScriptWordCount = 32;
    public const ushort NewGameProgress = 1;
    public const int MinStage = 1;
    public const int MaxStage = 16;

    private readonly ushort[] _scriptWords = new ushort[ScriptWordCount];

    public ushort Progress { get; private set; } = NewGameProgress;

    public IReadOnlyList<ushort> ScriptWords => _scriptWords;

    public void RestoreProgress(ushort progress) => Progress = progress;

    public void RaiseProgress(int stage)
    {
        if (stage is < MinStage or > MaxStage)
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "Progress stage must be 1 through 16.");
        }

        ushort mask = (ushort)(1 << (stage - 1));
        if (mask >= Progress)
        {
            Progress = mask;
        }
    }

    public ushort GetScriptWord(int index) => _scriptWords[CheckIndex(index)];

    public void SetScriptWord(int index, ushort value) => _scriptWords[CheckIndex(index)] = value;

    public void OrScriptWord(int index, ushort bits) => _scriptWords[CheckIndex(index)] |= bits;

    public void AndScriptWord(int index, ushort bits) => _scriptWords[CheckIndex(index)] &= bits;

    private static int CheckIndex(int index)
    {
        if ((uint)index >= ScriptWordCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Script word index must be 0 through 31.");
        }

        return index;
    }
}
