namespace Shadowrun.Core.World;

public static class PointerHit
{
    public const int JakeKind = 11;
    public const int ActionBaseX = 0x0600;
    public const int ActionBaseY = 0x0C00;
    public const int CrosshairBaseX = 0x05E4;
    public const int CrosshairBaseY = 0x0BE8;

    /// <summary>The object nearest the front under the pointer. The list is in drawing order, back to front.</summary>
    public static PlacedObject? Find(
        IReadOnlyList<PlacedObject> backToFront,
        int pixelX,
        int pixelY,
        int cameraX,
        int cameraY,
        PointerKind kind = PointerKind.Action,
        bool allowJake = false)
    {
        for (int i = backToFront.Count - 1; i >= 0; i--)
        {
            PlacedObject candidate = backToFront[i];
            if (!candidate.Removed && Holds(candidate, pixelX, pixelY, cameraX, cameraY, kind, allowJake))
            {
                return candidate;
            }
        }

        return null;
    }

    public static bool Holds(
        PlacedObject candidate,
        int pixelX,
        int pixelY,
        int cameraX,
        int cameraY,
        PointerKind kind = PointerKind.Action,
        bool allowJake = false)
    {
        if (!candidate.ActionActive || candidate.Name is null || (candidate.Kind == JakeKind && kind != PointerKind.Spell && !allowJake))
        {
            return false;
        }

        (int baseX, int baseY) = Bases(kind);
        int rise = baseY - candidate.Diagonal - candidate.FineZ - cameraY;
        if (rise < 0)
        {
            return false;
        }

        int objectY = rise >> 2;
        int top = (objectY << 1) - candidate.Box.X0 - candidate.Box.Y0;
        if (top < 0 || (top >> 1) < pixelY)
        {
            return false;
        }

        int bottom = ((objectY - candidate.Box.Height) << 1) - candidate.Box.X1 - candidate.Box.Y1;
        if (bottom >= 0 && (bottom >> 1) >= pixelY)
        {
            return false;
        }

        int across = baseX + candidate.FineY - candidate.FineX - cameraX;
        int objectX = across >> 2;

        int left = objectX - candidate.Box.X0 + candidate.Box.Y1;
        if (left < 0 || left < pixelX)
        {
            return false;
        }

        int right = objectX + candidate.Box.Y0 - candidate.Box.X1;
        return right < 0 || right < pixelX;
    }

    public static (int PixelX, int PixelY) Project(
        PlacedObject candidate,
        int cameraX,
        int cameraY,
        PointerKind kind = PointerKind.Action)
    {
        (int baseX, int baseY) = Bases(kind);
        int rise = baseY - candidate.Diagonal - candidate.FineZ - cameraY;
        int across = baseX + candidate.FineY - candidate.FineX - cameraX;
        return (across >> 2, rise >> 2);
    }

    /// <summary>The spot under a pointer pixel, on the level of an object at that height.</summary>
    public static (int FineX, int FineY) GroundPoint(int pixelX, int pixelY, int fineZ, int cameraX, int cameraY)
    {
        int middle = (ActionBaseY - ActionBaseX / 2) + (2 * pixelX) - cameraY - (4 * pixelY) - fineZ;
        int fineY = ((2 * middle) + cameraX) >> 1;
        int fineX = fineY + ActionBaseX - (4 * pixelX) - cameraX;
        return (fineX, fineY);
    }

    public static (int BaseX, int BaseY) Bases(PointerKind kind) =>
        kind == PointerKind.Crosshair
            ? (CrosshairBaseX, CrosshairBaseY)
            : (ActionBaseX, ActionBaseY);
}
