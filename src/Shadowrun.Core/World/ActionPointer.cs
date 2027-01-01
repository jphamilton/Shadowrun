namespace Shadowrun.Core.World;

public readonly record struct PointerInput(
    bool Moved,
    int ScreenX,
    int ScreenY,
    bool OpenAtPlayer,
    bool Activate = false,
    bool OpenCrosshair = false,
    bool Fire = false,
    bool FireHeld = false,
    bool Close = false,
    bool OpenSpell = false,
    bool Cast = false,
    WalkInput Direction = default,
    GloveButton Button = GloveButton.List)
{
    public static PointerInput None { get; } = new(false, 0, 0, false);
}

/// <summary>The three buttons that act on what the glove points at.</summary>
public enum GloveButton
{
    /// <summary>Opens the action list.</summary>
    List,

    /// <summary>Examines at once.</summary>
    Examine,

    /// <summary>Picks up, opens, or closes at once.</summary>
    Handle
}

public sealed class ActionPointer
{
    public const int MinPixelX = 3;
    public const int MaxPixelX = 239;
    public const int MinPixelY = 3;
    public const int MaxPixelY = 206;
    public const int PlaceYOffset = 0x48;
    public const int PlaceXOffset = 0x10;
    public const int SpeedStep = 0x30;
    public const int MaxSpeed = 0x0300;
    public const int FollowLimit = 0xFF;
    private const int PixelShift = 8;

    // Position and speed are in 1/256 pixels. Speed outlasts closing, as on the cartridge.
    private int _x;
    private int _y;
    private int _speedX;
    private int _speedY;
    private int _holdX;
    private int _holdY;

    public bool IsOpen => Kind != PointerKind.Closed;
    public PointerKind Kind { get; private set; }
    public int PixelX => _x >> PixelShift;
    public int PixelY => _y >> PixelShift;
    public PlacedObject? Target { get; private set; }
    public bool AllowJake { get; set; }

    public void Close()
    {
        Kind = PointerKind.Closed;
        Target = null;
        AllowJake = false;
    }

    public void OpenAtPlayer(PlacedObject jake, int cameraX, int cameraY) =>
        Open(PointerKind.Action, jake, cameraX, cameraY);

    public void OpenCrosshair(PlacedObject jake, int cameraX, int cameraY) =>
        Open(PointerKind.Crosshair, jake, cameraX, cameraY);

    public void OpenSpell(PlacedObject jake, int cameraX, int cameraY) =>
        Open(PointerKind.Spell, jake, cameraX, cameraY);

    /// <summary>Changes the pointer between crosshair and spell glove without moving it.</summary>
    public void Switch(PointerKind kind) => Kind = kind;

    public void SetPixel(int x, int y)
    {
        _x = Math.Clamp(x, MinPixelX, MaxPixelX) << PixelShift;
        _y = Math.Clamp(y, MinPixelY, MaxPixelY) << PixelShift;
    }

    /// <summary>Moves the open pointer one frame with the pad. Moving lets go of whatever it pointed at.</summary>
    public void Steer(WalkInput pad)
    {
        _speedX = Accelerate(_speedX, pad.Right, pad.Left);
        _speedY = Accelerate(_speedY, pad.Down, pad.Up);
        _x = Math.Clamp(_x + _speedX, MinPixelX << PixelShift, MaxPixelX << PixelShift);
        _y = Math.Clamp(_y + _speedY, MinPixelY << PixelShift, MaxPixelY << PixelShift);
        if (pad.AnyHeld)
        {
            Target = null;
        }
    }

    private static int Accelerate(int speed, bool forward, bool back)
    {
        if (forward)
        {
            return Math.Min(Math.Max(speed, 0) + SpeedStep, MaxSpeed);
        }

        return back ? Math.Max(Math.Min(speed, 0) - SpeedStep, -MaxSpeed) : 0;
    }

    public void HitTest(IReadOnlyList<PlacedObject> backToFront, int cameraX, int cameraY)
    {
        PlacedObject? found = IsOpen ? PointerHit.Find(backToFront, PixelX, PixelY, cameraX, cameraY, Kind, AllowJake) : null;
        if (found is null)
        {
            Target = null;
            return;
        }

        (int objectX, int objectY) = PointerHit.Project(found, cameraX, cameraY, Kind);
        if (found != Target)
        {
            Target = found;
            _holdX = objectX - PixelX;
            _holdY = objectY - PixelY;
            return;
        }

        FollowTarget(objectX - _holdX, objectY - _holdY);
    }

    /// <summary>The pointer stays on a moving target until that would take it off the screen.</summary>
    private void FollowTarget(int x, int y)
    {
        if (x is < 0 or >= FollowLimit)
        {
            Target = null;
            return;
        }

        _x = x << PixelShift;
        if (y is < 0 or >= FollowLimit)
        {
            Target = null;
            return;
        }

        _y = y << PixelShift;
    }

    private void Open(PointerKind kind, PlacedObject jake, int cameraX, int cameraY)
    {
        int y = (PointerHit.ActionBaseY - jake.Diagonal - jake.FineZ - cameraY - PlaceYOffset) >> 2;
        int x = (PointerHit.ActionBaseX + jake.FineY - jake.FineX - cameraX - PlaceXOffset) >> 2;
        Kind = kind;
        SetPixel(x, y);
    }
}
