namespace Shadowrun.Core.World;

public readonly record struct RoomExit(CollisionVolume Box, int Destination);
