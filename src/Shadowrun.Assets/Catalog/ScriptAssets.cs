using Shadowrun.Assets.Scripts;

namespace Shadowrun.Assets.Catalog;

public sealed record ScriptsAsset(int Count, IReadOnlyList<ScriptAsset> Scripts);

public sealed record ScriptAsset(
    int Index,
    byte ScratchBytes,
    byte StackBytes,
    byte ArgumentBytes,
    byte ReturnBytes,
    string Bytecode);

public static class ScriptAssetMaps
{
    public static ScriptsAsset ToAsset(ScriptRecord[] scripts) =>
        new(
            scripts.Length,
            scripts.Select(script => new ScriptAsset(
                script.Index,
                script.ScratchBytes,
                script.StackBytes,
                script.ArgumentBytes,
                script.ReturnBytes,
                Convert.ToHexString(script.Bytecode).ToLowerInvariant())).ToArray());

    public static ScriptRecord[] FromAsset(ScriptsAsset asset)
    {
        if (asset.Count != asset.Scripts.Count)
        {
            throw new InvalidDataException("Script count does not match the stored records.");
        }

        return asset.Scripts.Select(script => new ScriptRecord(
            script.Index,
            script.ScratchBytes,
            script.StackBytes,
            script.ArgumentBytes,
            script.ReturnBytes,
            Convert.FromHexString(script.Bytecode))).ToArray();
    }
}
