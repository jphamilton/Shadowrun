namespace Shadowrun.Core.Matrix;

public readonly record struct MatrixInput(
    bool Up,
    bool Down,
    bool Left,
    bool Right,
    bool ReadPressed,
    bool UsePressed,
    bool JackOutPressed)
{
    public static MatrixInput None { get; } = new(false, false, false, false, false, false, false);

    /// <summary>The heading of the one held direction, or -1. Any two held together stop the persona.</summary>
    public int HeldHeading => (Up, Right, Down, Left) switch
    {
        (true, false, false, false) => MatrixEngine.HeadingUp,
        (false, true, false, false) => MatrixEngine.HeadingRight,
        (false, false, true, false) => MatrixEngine.HeadingDown,
        (false, false, false, true) => MatrixEngine.HeadingLeft,
        _ => -1
    };
}

public readonly record struct MatrixRequest(
    byte System,
    int ReturnLocation,
    byte ExtraNodes,
    byte Messages,
    byte ComputerSkill,
    byte Health);

public sealed class MatrixResult
{
    public int ReturnLocation { get; init; }
    public byte Health { get; init; }
    public byte DataBits { get; init; }
    public byte DownloadBits { get; init; }
}
