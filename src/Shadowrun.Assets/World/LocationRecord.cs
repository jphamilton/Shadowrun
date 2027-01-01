namespace Shadowrun.Assets.World;

public sealed record LocationCatalog(
    IReadOnlyList<LocationEntry> Entries,
    IReadOnlyList<LocationHeader> Headers);

public sealed record LocationEntry(
    int Index,
    int? HeaderIndex,
    byte Facing,
    int X,
    int Y,
    int Z);

public sealed record LocationHeader(
    int Index,
    byte Drawing,
    byte Music,
    IReadOnlyList<LocationActor> Actors,
    IReadOnlyList<LocationBox> Collision,
    IReadOnlyList<LocationScript> Scripts,
    IReadOnlyList<LocationExit> Exits,
    IReadOnlyList<LocationPoint> Points,
    IReadOnlyList<LocationSight> Sight,
    LocationCamera? Camera);

public sealed record LocationActor(int X, int Y, int Flags, int Actor);

public sealed record LocationBox(int LowX, int LowY, int LowZ, int HighX, int HighY, int HighZ);

public sealed record LocationScript(LocationBox Box, int Script);

public sealed record LocationExit(LocationBox Box, int Destination);

public sealed record LocationPoint(int X, int Y, int Z);

public sealed record LocationSight(int X0, int Y0, int Unused, int X1, int Y1, int Height);

public sealed record LocationCamera(int Min0, int Max0, int Min1, int Max1);
