using Shadowrun.Assets.Catalog;

namespace Shadowrun.Assets.Graphics;

/// <summary>The pictures and colours one scene list loads.</summary>
internal sealed class ScenePictures
{
    private const int OpcodeStream = 3;
    private const int OpcodePalette = 4;
    private const int OpcodeRegister = 5;

    private readonly Dictionary<int, byte[]> _streams = [];
    private readonly IReadOnlyList<CutsceneCommandAsset> _commands;

    public ScenePictures(IReadOnlyList<CutsceneCommandAsset> commands, IReadOnlyList<byte[]> streams)
    {
        _commands = commands;
        foreach (CutsceneCommandAsset command in commands)
        {
            if (command.Opcode == OpcodeStream)
            {
                _streams[command.VramWord] = streams[command.StreamIndex];
            }
            else if (command.Opcode == OpcodePalette)
            {
                command.Palette!.ToArray().CopyTo(Palette, command.PaletteStart);
            }
        }
    }

    public ushort[] Palette { get; } = new ushort[256];

    public byte[] At(int address) => _streams[address];

    public IEnumerable<int> Registers(int register) =>
        _commands.Where(command => command.Opcode == OpcodeRegister && command.Register == register)
            .Select(command => command.Value);
}
