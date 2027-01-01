using System.Text.Json.Serialization;

namespace Shadowrun.Assets.Catalog;

public sealed record CutscenesAsset(
    int SceneCount,
    IReadOnlyList<CutsceneSceneAsset> Scenes,
    IReadOnlyList<CutsceneStreamAsset> Streams);

public sealed record CutsceneSceneAsset(
    int Index,
    int HoldFrames,
    int EndFrames,
    IReadOnlyList<CutsceneCommandAsset> Commands);

public sealed record CutsceneCommandAsset(
    byte Opcode,
    int StreamIndex,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    int VramWord = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    int PaletteStart = 0,
    IReadOnlyList<ushort>? Palette = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    int Register = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    int Value = 0);

public sealed record CutsceneStreamAsset(string File, int Size);
