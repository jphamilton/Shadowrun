namespace Shadowrun.Core.Cutscene;

public readonly record struct CutsceneCommand(byte Opcode, int StreamIndex = -1);

public sealed record CutsceneScene(
    int Index,
    IReadOnlyList<CutsceneCommand> Commands,
    int HoldFrames = 0,
    int EndFrames = 0)
{
    public int PlayFrames => HoldFrames + 1 + EndFrames + 1;
}

public sealed class CutsceneCatalog
{
    public const ushort None = 0xFFFF;
    public const ushort Matrix = 0xFFFE;
    public const ushort Ending = 0x14;
    public const int Credits = 5;
    public const ushort ReloadRoom = 0x7FFF;
    public const int SceneCount = 6;

    /// <summary>Set in a scene request to play the scene with its near layer flipped left to right.</summary>
    public const ushort MirrorFlag = 0x8000;

    public CutsceneCatalog(IReadOnlyList<CutsceneScene> scenes)
    {
        Scenes = scenes;
    }

    public IReadOnlyList<CutsceneScene> Scenes { get; }

    public CutsceneScene this[int scene] =>
        (uint)scene < (uint)Scenes.Count
            ? Scenes[scene]
            : throw new ArgumentOutOfRangeException(nameof(scene), scene, "Cutscene index is outside the USA list table.");

    public static CutsceneCatalog Empty { get; } = new([]);
}
