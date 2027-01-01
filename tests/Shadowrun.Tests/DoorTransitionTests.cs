using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class DoorTransitionTests
{
    [Fact]
    public void MorgueSpawn_IdleTick_StaysOutsideTheDoor()
    {
        Overworld overworld = Load(GameState.NewGameLocationId);

        Assert.Null(overworld.FindExit());
        Assert.Null(overworld.Tick(WalkInput.None));
        Assert.Equal(GameState.NewGameLocationId, overworld.LocationId);
        Assert.Equal(396, overworld.CoarseX);
        Assert.Equal(476, overworld.CoarseY);
    }

    [Fact]
    public void MorgueDoor_StandingInExitAabb_LoadsLocation31()
    {
        GameAssets assets = GameAssets.Load();
        LocationExit exit = Assert.Single(assets.GetLocation(GameState.NewGameLocationId).Exits);
        Overworld overworld = LoadAt(
            GameState.NewGameLocationId,
            exit.Box.LowX,
            exit.Box.LowY,
            exit.Box.LowZ);

        Assert.Equal(LocationRom.MorgueDoorIndex, overworld.Tick(new WalkInput(true, false, false, false)));
        Assert.Equal(exit.Box.LowX << 2, overworld.FineX);
        Assert.Equal(exit.Box.LowY << 2, overworld.FineY);
    }

    [Fact]
    public void MorgueDoor_InclusiveHighCorner_LoadsLocation31()
    {
        GameAssets assets = GameAssets.Load();
        LocationExit exit = Assert.Single(assets.GetLocation(GameState.NewGameLocationId).Exits);
        Overworld overworld = LoadAt(
            GameState.NewGameLocationId,
            exit.Box.HighX,
            exit.Box.HighY,
            exit.Box.HighZ);

        Assert.Equal(LocationRom.MorgueDoorIndex, overworld.FindExit());
    }

    [Fact]
    public void Location31_Load_PlacesSpawnFacingAndDrawing87()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[LocationRom.MorgueDoorIndex];
        LocationHeader header = assets.GetLocation(LocationRom.MorgueDoorIndex);
        Overworld overworld = Load(LocationRom.MorgueDoorIndex);

        Assert.Equal((byte)DrawingRom.MorgueDoorIndex, header.Drawing);
        Assert.Equal(4, spawn.Facing);
        Assert.Equal(616, spawn.X);
        Assert.Equal(442, spawn.Y);
        Assert.Equal(64, spawn.Z);
        Assert.Null(header.Camera);
        Assert.Equal(LocationRom.MorgueDoorIndex, overworld.LocationId);
        Assert.Equal(4, overworld.Facing);
        Assert.Equal(616, overworld.CoarseX);
        Assert.Equal(442, overworld.CoarseY);
        Assert.Equal(64, overworld.CoarseZ);
        Assert.Null(overworld.FindExit());
        Assert.Contains(header.Exits, exit => exit.Destination == 18);
        Assert.Contains(header.Exits, exit => exit.Destination == 1);
    }

    [Fact]
    public void Location31_ReturnDoor_LoadsLocation18()
    {
        GameAssets assets = GameAssets.Load();
        LocationExit exit = assets.GetLocation(LocationRom.MorgueDoorIndex).Exits.Single(candidate => candidate.Destination == 18);
        Overworld overworld = LoadAt(LocationRom.MorgueDoorIndex, exit.Box.LowX, exit.Box.LowY, exit.Box.LowZ);
        LocationEntry destination = assets.Locations.Entries[18];

        Assert.Equal(18, overworld.Tick(WalkInput.None));
        Assert.Equal((byte)100, assets.GetLocation(18).Drawing);
        Assert.Equal((byte)0, destination.Facing);
        Assert.Equal(563, destination.X);
        Assert.Equal(394, destination.Y);
        Assert.Equal(64, destination.Z);
    }

    [Fact]
    public void Drawings_Assets_IncludeMorgueDoorDrawing87()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(DrawingRom.Count, assets.Drawings.Count);
        Assert.Equal(DrawingRom.MorgueDoorIndex, assets.GetLocationDrawing(LocationRom.MorgueDoorIndex).Index);
        Assert.Equal(assets.Morgue.Index, assets.GetDrawing(DrawingRom.MorgueIndex).Index);
        FloorImage map = assets.ComposeLocationMap(LocationRom.MorgueDoorIndex);
        Assert.Equal(FloorComposer.MapWidth, map.Width);
        Assert.Equal(FloorComposer.MapHeight, map.Height);
    }

    private static Overworld Load(int locationId)
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[locationId];
        return LoadAt(locationId, spawn.X, spawn.Y, spawn.Z);
    }

    private static Overworld LoadAt(int locationId, int x, int y, int z)
    {
        GameAssets assets = GameAssets.Load();
        LocationHeader header = assets.GetLocation(locationId);
        DrawingRecord drawing = assets.GetDrawing(header.Drawing);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        LocationEntry spawn = assets.Locations.Entries[locationId];
        return new Overworld(
            locationId,
            spawn.Facing,
            x,
            y,
            z,
            WalkCollisionTests.Build(assets, locationId, drawing),
            box,
            header.Exits.Select(exit => new RoomExit(
                new CollisionVolume(
                    exit.Box.LowX,
                    exit.Box.LowY,
                    exit.Box.LowZ,
                    exit.Box.HighX,
                    exit.Box.HighY,
                    exit.Box.HighZ),
                exit.Destination)).ToArray());
    }
}
