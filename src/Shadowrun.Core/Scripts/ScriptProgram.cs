namespace Shadowrun.Core.Scripts;

public sealed record ScriptProgram(
    int Index,
    byte ScratchBytes,
    byte StackBytes,
    byte ArgumentBytes,
    byte ReturnBytes,
    byte[] Bytecode);

public sealed class ScriptCatalog
{
    private readonly ScriptProgram[] _scripts;

    public ScriptCatalog(IReadOnlyList<ScriptProgram> scripts)
    {
        _scripts = [.. scripts];
    }

    public int Count => _scripts.Length;

    public ScriptProgram this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_scripts.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "Script index is outside the catalog.");
            }

            return _scripts[index];
        }
    }
}
