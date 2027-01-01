using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Combat;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class StreetShooterTests
{
    /// <summary>Location 11 has two snipers and a hitman, each behind a gate of 3 out of 10.</summary>
    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 0)]
    public void Snipers_GateOfThree_AppearOnlyOnADrawBelowThree(int draw, int expected)
    {
        GameState state = GameState.CreateNewGame();
        state.Random = new GameRandom(() => (ushort)draw);

        Assert.Equal(expected, CountShooters(11, state));
    }

    /// <summary>Four pass, four are refused, then the room's reset lets the first listed hitman in.</summary>
    [Fact]
    public void Shooters_CounterReset_LetsOneMoreInAfterFour()
    {
        GameState state = GameState.CreateNewGame();
        state.Random = new GameRandom(() => 0);

        Assert.Equal(5, CountShooters(72, state));
        Assert.Equal(4, CountShooters(72, state));
    }

    [Fact]
    public void Snipers_SameRoomAgain_RollsAnew()
    {
        GameState state = GameState.CreateNewGame();

        int[] visits = [.. Enumerable.Range(0, 20).Select(_ => CountShooters(11, state))];

        Assert.Contains(0, visits);
        Assert.Contains(visits, count => count > 0);
    }

    private static int CountShooters(int locationId, GameState state)
    {
        GameAssets assets = GameAssets.Load();
        GameSession session = ContentCompletionTests.LoadLocation(locationId, state, assets);
        for (int frame = 0; frame < 5; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        return session.World.Objects.Count(placed =>
            !placed.Removed && assets.Kinds[placed.Kind].Name is ("Sniper" or "Hitman" or "Peephole"));
    }
}
