using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Spells;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class DebugRoomTests
{
    private const int Street = 1;
    private const int MorgueHall = 31;
    private const int OtherRoom = 90;
    private const int DebugRoom = 210;
    private const int LightX = 614;
    private const int LightY = 469;
    private const int FloorZ = 64;
    private const int MatchboxWord = 12;
    private const int ReturnWord = 13;
    private const int DogFood = 777;
    private const ushort Unlocked = 0xFFFF;

    [Fact]
    public void DebugRoom_StreetLight_ArmsTheMatchboxOnlyWhileItFlickers()
    {
        GameSession session = ScriptNativeTests.LoadLocation(Street);
        WaitForWord(session, 1);
        int lit = 0;
        while (Word(session) == 1)
        {
            session.Tick(Idle());
            lit++;
            Assert.True(lit <= 16);
        }

        Assert.Equal(0, Word(session));
        Assert.Equal(16, lit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DebugRoom_Matchbox_FourSidesOfTheLightThenTheHall(bool sameSpot)
    {
        GameSession session = ScriptNativeTests.LoadLocation(Street);
        (int X, int Y)[] sides = sameSpot
            ? [(1, 1), (1, 1), (1, 1), (1, 1)]
            : [(1, 1), (-1, 1), (1, -1), (-1, -1)];
        WaitForWord(session, 1);
        for (int side = 0; side < sides.Length; side++)
        {
            session.World.PlaceAt(LightX + sides[side].X, LightY + sides[side].Y, FloorZ, 0);
            Examine(session);
            Assert.Equal(side + 2, Word(session));
        }

        GameSession hall = ScriptNativeTests.LoadLocation(MorgueHall);
        hall.State.Flags.SetScriptWord(MatchboxWord, 5);
        Examine(hall);

        Assert.Equal(Unlocked, Word(hall));
    }

    [Fact]
    public void DebugRoom_Matchbox_WrongPlaceStartsOver()
    {
        GameSession session = ScriptNativeTests.LoadLocation(Street);
        session.State.Flags.SetScriptWord(MatchboxWord, 5);

        Examine(session);

        Assert.Equal(0, Word(session));
    }

    [Fact]
    public void DebugRoom_Matchbox_KeepsItsCountInOtherRooms()
    {
        GameSession session = ScriptNativeTests.LoadLocation(OtherRoom);
        session.State.Flags.SetScriptWord(MatchboxWord, 5);

        Examine(session);

        Assert.Equal(5, Word(session));
    }

    [Fact]
    public void DebugRoom_UnlockedMatchbox_OpensRoomAndKeepsTheWayBack()
    {
        GameSession session = ScriptNativeTests.LoadLocation(MorgueHall);
        session.State.Flags.SetScriptWord(MatchboxWord, Unlocked);
        OpenMatchbox(session);
        Assert.Equal(["Exit", "Open"], session.ChoiceMenu!.Choices);

        session.Tick(Menu(1));
        int? destination = session.Tick(Confirm());
        for (int frame = 0; frame < 10 + PortraitWipe.CloseFrames && destination is null; frame++)
        {
            destination = session.Tick(Idle());
        }

        Assert.Equal(DebugRoom, destination);
        Assert.Null(session.StatusView);
        Assert.Equal(MorgueHall, session.State.Flags.GetScriptWord(ReturnWord));
    }

    [Fact]
    public void DebugRoom_Phone_ReturnsToTheSavedRoom()
    {
        GameSession session = ScriptNativeTests.LoadLocation(DebugRoom);
        session.State.Flags.SetScriptWord(ReturnWord, MorgueHall);
        session.World.PlaceAt(372, 420, FloorZ, 0);

        int? destination = null;
        for (int frame = 0; frame < 10 + PortraitWipe.CloseFrames && destination is null; frame++)
        {
            destination = session.Tick(Idle());
        }

        Assert.Equal("ADIOS!", session.Notice);
        Assert.Equal(MorgueHall, destination);
    }

    [Theory]
    [InlineData(1010, 5000, 20)]
    [InlineData(1011, 10000, 42)]
    [InlineData(1008, 19000, 70)]
    [InlineData(1007, 26000, 100)]
    [InlineData(1006, 34000, 125)]
    [InlineData(1012, 60000, 145)]
    public void DebugRoom_Waitress_GivesNuyenAndKarma(int actor, int nuyen, int karma)
    {
        GameSession session = ScriptNativeTests.LoadLocation(DebugRoom);

        Choose(session, actor, ActionId.Examine);

        Assert.Equal(nuyen, (int)session.State.Inventory.Nuyen);
        Assert.Equal(karma * 8, session.State.Inventory.Karma);
    }

    [Fact]
    public void DebugRoom_FirstWaitress_TeachesMagicAndFiveSpells()
    {
        GameSession session = ScriptNativeTests.LoadLocation(DebugRoom);

        Choose(session, 1010, ActionId.Examine);

        Jake jake = session.State.Jake;
        Assert.Equal(10, jake.Magic);
        Assert.Equal(100, session.State.Inventory.MagicPoints[0]);
        Assert.Equal(1, jake.PowerballLevel);
        Assert.Equal(1, jake.InvisibilityLevel);
        Assert.Equal(1, jake.ArmorLevel);
        Assert.Equal(1, jake.SummonSpiritLevel);
        Assert.Equal(1, jake.FreezeLevel);
        Assert.Equal(0, jake.SpellLevel(SpellId.Heal));
    }

    [Fact]
    public void DebugRoom_DogFood_KeepsJakeAliveAtZeroHealth()
    {
        GameSession session = ScriptNativeTests.LoadLocation(DebugRoom);

        Choose(session, DogFood, ActionId.Pickup);

        Assert.Equal("INVINCIBILITY CHEAT FOR JAKE", session.Notice);
        Assert.Equal(0xFFFF, session.State.Flags.GetScriptWord(GameSession.PlayerDeathSkipWord));
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 0);
        for (int frame = 0; frame < 600; frame++)
        {
            Assert.Null(session.Tick(Idle()));
        }
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(0xFFFF, 30, 100)]
    public void DebugRoom_Invincible_RefillsHealthAndMagicOnRoomEntry(ushort invincible, byte health, byte magic)
    {
        GameSession session = ScriptNativeTests.LoadLocation(OtherRoom, prepare: state =>
        {
            state.Jake.Magic = 10;
            state.Flags.SetScriptWord(GameSession.PlayerDeathSkipWord, invincible);
            ObjectPool.SetHealth(state.ObjectPool, ObjectPlacement.JakeRecord, 1);
        });

        Assert.Equal(health, session.JakeHealth);
        Assert.Equal(magic, session.State.Inventory.MagicPoints[0]);
    }

    private static ushort Word(GameSession session) => session.State.Flags.GetScriptWord(MatchboxWord);

    private static void WaitForWord(GameSession session, ushort value)
    {
        for (int frame = 0; frame < 1200 && Word(session) != value; frame++)
        {
            // A passer-by stops Jake to talk, which holds up the light.
            session.Tick(session.Conversation is null ? Idle() : Cancel());
        }

        Assert.Equal(value, Word(session));
    }

    private static void OpenMatchbox(GameSession session)
    {
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().IndexOf("Matchbox");
        session.Tick(Menu(row));
        session.Tick(Confirm());
    }

    private static void Examine(GameSession session)
    {
        OpenMatchbox(session);
        Assert.Equal(["Exit", "Examine"], session.ChoiceMenu!.Choices);
        session.Tick(Menu(1));
        session.Tick(Confirm());
        for (int frame = 0; frame < 20 && session.StatusView is not null; frame++)
        {
            session.Tick(Cancel());
        }

        Assert.Null(session.StatusView);
    }

    private static void Choose(GameSession session, int actor, ActionId action)
    {
        for (int frame = 0; frame < 5; frame++)
        {
            session.Tick(Idle());
        }

        PlacedObject target = session.World.Objects.Single(obj => obj.Actor == actor);
        session.World.PlaceAt(target.FineX >> 2, (target.FineY >> 2) - 20, FloorZ, 0);
        for (int frame = 0; frame < 60; frame++)
        {
            session.Tick(Idle());
        }

        ContentCompletionTests.OpenActionMenu(session, target);
        ContentCompletionTests.ChooseAction(session, action);
        for (int frame = 0; frame < 30; frame++)
        {
            session.Tick(Idle());
        }
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static SessionInput Menu(int delta) => new(WalkInput.None, PointerInput.None, false, false, delta);

    private static SessionInput Confirm() => new(WalkInput.None, PointerInput.None, true, false, 0);

    private static SessionInput Cancel() => new(WalkInput.None, PointerInput.None, false, true, 0);
}
