using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;

namespace Shadowrun.Tests;

public class LocationTests
{
    [Fact]
    public void NewGameLocation_IsMorgueDrawing100()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry entry = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);

        Assert.Equal(LocationRom.EntryCount, assets.Locations.Entries.Count);
        Assert.Equal(192, assets.Locations.Headers.Count);
        Assert.Equal(LocationRom.NewGameIndex, entry.Index);
        Assert.Equal((byte)2, entry.Facing);
        Assert.Equal(396, entry.X);
        Assert.Equal(476, entry.Y);
        Assert.Equal(64, entry.Z);
        Assert.Equal((byte)100, header.Drawing);
        Assert.Equal((byte)7, header.Music);
        Assert.Equal(21, header.Actors.Count);
        Assert.Equal(4, header.Collision.Count);
        Assert.Empty(header.Scripts);
        LocationExit exit = Assert.Single(header.Exits);
        Assert.Equal(LocationRom.MorgueDoorIndex, exit.Destination);
        Assert.Equal(new LocationBox(554, 381, 64, 568, 387, 96), exit.Box);
        Assert.False(Contains(exit.Box, entry.X, entry.Y, entry.Z));
        Assert.Equal(new LocationCamera(409, 582, 482, 481), header.Camera);
    }

    [Fact]
    public void MorgueExit_LeadsToLocation31()
    {
        GameAssets assets = GameAssets.Load();
        LocationHeader destination = assets.GetLocation(LocationRom.MorgueDoorIndex);
        LocationEntry entry = assets.Locations.Entries[LocationRom.MorgueDoorIndex];

        Assert.Equal((byte)87, destination.Drawing);
        Assert.Equal((byte)4, entry.Facing);
        Assert.Equal(616, entry.X);
        Assert.Equal(442, entry.Y);
        Assert.Equal(64, entry.Z);
        Assert.Null(destination.Camera);
        Assert.Contains(destination.Exits, exit => exit.Destination == 18);
        Assert.Contains(destination.Exits, exit => exit.Destination == 1);
        LocationExit back = destination.Exits.Single(exit => exit.Destination == 18);
        Assert.Equal(new LocationBox(606, 446, 64, 625, 451, 103), back.Box);
        LocationEntry morgueReturn = assets.Locations.Entries[18];
        Assert.Equal((byte)100, assets.GetLocation(18).Drawing);
        Assert.Equal((byte)0, morgueReturn.Facing);
        Assert.Equal(563, morgueReturn.X);
        Assert.Equal(394, morgueReturn.Y);
        Assert.Equal(64, morgueReturn.Z);
        Assert.False(Contains(back.Box, entry.X, entry.Y, entry.Z));
    }

    [Fact]
    public void MagicShopLocation_ExitsToStreet78()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry shop = assets.Locations.Entries[LocationRom.MagicShopIndex];
        LocationHeader header = assets.GetLocation(LocationRom.MagicShopIndex);
        LocationHeader street = assets.GetLocation(LocationRom.MagicShopStreetIndex);

        Assert.Equal((byte)2, shop.Facing);
        Assert.Equal(602, shop.X);
        Assert.Equal(449, shop.Y);
        Assert.Equal(64, shop.Z);
        Assert.Equal((byte)50, header.Drawing);
        Assert.Equal((byte)0xFF, header.Music);
        LocationExit exit = Assert.Single(header.Exits);
        Assert.Equal(LocationRom.MagicShopStreetIndex, exit.Destination);
        Assert.Equal(new LocationBox(591, 440, 64, 595, 456, 96), exit.Box);
        Assert.False(Contains(exit.Box, shop.X, shop.Y, shop.Z));
        Assert.Equal((byte)53, street.Drawing);
        Assert.Contains(street.Exits, candidate => candidate.Destination == LocationRom.MagicShopIndex);
        Assert.Null(assets.Locations.Entries[472].HeaderIndex);
        Assert.Null(assets.Locations.Entries[478].HeaderIndex);
    }

    private static bool Contains(LocationBox box, int x, int y, int z) =>
        x >= box.LowX && x <= box.HighX &&
        y >= box.LowY && y <= box.HighY &&
        z >= box.LowZ && z <= box.HighZ;
}
