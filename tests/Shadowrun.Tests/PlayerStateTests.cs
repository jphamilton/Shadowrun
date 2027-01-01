using Shadowrun.Core;
using Shadowrun.Core.Inventory;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class PlayerStateTests
{
    [Theory]
    [InlineData(347, 1061)]
    [InlineData(171, null)]
    [InlineData(321, null)]
    [InlineData(346, null)]
    public void Player_RoomThatHidesTheBarFirst_PlaysWithoutJake(int location, int? sleeper)
    {
        GameSession session = ScriptNativeTests.LoadLocation(location);
        PlacedObject jake = session.World.Objects[ObjectPlacement.JakeSlot];
        (int x, int y) = (jake.FineX, jake.FineY);

        for (int frame = 0; frame < 30; frame++)
        {
            session.Tick(new SessionInput(new WalkInput(true, false, false, false), PointerInput.None, false, false, 0));
            Assert.False(jake.HasPicture);
        }

        Assert.Equal((x, y), (jake.FineX, jake.FineY));
        if (sleeper is int actor)
        {
            Assert.True(session.World.Objects.Single(obj => obj.Actor == actor).HasPicture);
        }
    }

    [Fact]
    public void Player_BarHiddenAfterJakeStarted_KeepsJake()
    {
        GameSession session = ScriptNativeTests.LoadLocation(1);
        PlacedObject jake = session.World.Objects[ObjectPlacement.JakeSlot];
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));

        session.CallNative(0x45, [], new ScriptTask(new ScriptProgram(0, 0, 0, 0, 0, []), [], 0));
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));

        Assert.False(session.HealthBarShown);
        Assert.True(jake.HasPicture);
    }

    [Fact]
    public void NewGame_StartsAtLocationThreeWithEmptyKeywords()
    {
        GameState game = GameState.CreateNewGame();

        Assert.Equal(GameState.NewGameLocationId, game.LocationId);
        Assert.Empty(game.Keywords.Known);
        Assert.Equal(WorldFlags.NewGameProgress, game.Flags.Progress);
        Assert.All(game.Flags.ScriptWords, word => Assert.Equal(0, word));
        Assert.Equal(0u, game.Inventory.Nuyen);
        Assert.Equal(0, game.Inventory.Karma);
        Assert.Empty(game.PhoneNumbers);
        Assert.Null(game.SelectedSpell);
        Assert.True(game.Bomb.IsStopped);
        Assert.False(game.Bomb.BlocksSave);
    }

    [Fact]
    public void Jake_NewGame_HasDocumentedStats()
    {
        GameState game = GameState.CreateNewGame();

        Assert.Equal(3, game.Jake.Body);
        Assert.Equal(0, game.Jake.Magic);
        Assert.Equal(3, game.Jake.Strength);
        Assert.Equal(3, game.Jake.Charisma);
        Assert.Equal(30, game.Jake.MaxHealth);
        Assert.Equal(1, game.Jake.Firearms);
        Assert.Equal(0, game.Jake.UnarmedCombat);
        Assert.Equal(0, game.Jake.ArmedCombat);
        Assert.Equal(1, game.Jake.Computer);
        Assert.Equal(0, game.Jake.Leadership);
        Assert.Equal(0, game.Jake.Negotiation);
        Assert.Equal(0, game.Jake.PowerballLevel);
        Assert.Equal(0, game.Jake.HealLevel);
        Assert.Equal(0, game.Jake.InvisibilityLevel);
        Assert.Equal(0, game.Jake.ArmorLevel);
        Assert.Equal(0, game.Jake.SummonSpiritLevel);
        Assert.Equal(0, game.Jake.FreezeLevel);
        Assert.False(game.Jake.DermalArmor);
        Assert.False(game.Jake.WiredReflexes);
        Assert.False(game.Jake.AlternatePortrait);
        Assert.False(game.Jake.HasSkillsoft);
    }

    [Fact]
    public void Inventory_NewGame_MatchesUsaLoadouts()
    {
        PartyInventory inventory = PartyInventory.CreateNewGame();

        Assert.Equal(PartyInventory.RunnerCount, inventory.Rows.Count);
        Assert.Equal(
            EquipmentRow.FromSaved(0xFFFF, 0, 0xFFFF, 5, 1, 0),
            inventory.Rows[0]);
        Assert.Equal(
            EquipmentRow.FromSaved(0x0888, 1, 0x0142, 0, 6, 2),
            inventory.Rows[1]);
        Assert.Equal(
            EquipmentRow.FromSaved(0xFFFF, 0, 0xFFFF, 5, 2, 1),
            inventory.Rows[12]);
        Assert.Equal(
            new byte[] { 0x00, 0x50, 0x00, 0x00, 0x00, 0x00, 0xC8, 0xAA, 0x00, 0x28, 0x00, 0x00, 0x32 },
            inventory.MagicPoints);
        Assert.Null(inventory.Rows[0].ArmorObject);
        Assert.Null(inventory.Rows[0].WeaponObject);
    }

    [Fact]
    public void Keywords_Learn_InsertsSortedAndSkipsDuplicates()
    {
        var keywords = new KeywordList();

        Assert.True(keywords.Learn(KeywordId.Volcano));
        Assert.True(keywords.Learn(KeywordId.Akimi));
        Assert.True(keywords.Learn(KeywordId.Nuyen));
        Assert.False(keywords.Learn(KeywordId.Nuyen));

        Assert.Equal(
            new[] { KeywordId.Akimi, KeywordId.Nuyen, KeywordId.Volcano },
            keywords.Known);
        Assert.True(keywords.Knows(KeywordId.Nuyen));
        Assert.False(keywords.Knows(KeywordId.Drake));
    }

    [Fact]
    public void Progress_Raise_NeverLowers()
    {
        var flags = new WorldFlags();

        flags.RaiseProgress(3);
        Assert.Equal(4, flags.Progress);

        flags.RaiseProgress(2);
        Assert.Equal(4, flags.Progress);

        flags.RaiseProgress(5);
        Assert.Equal(16, flags.Progress);
    }

    [Fact]
    public void ScriptWords_SetOrAnd_UpdateSavedFlags()
    {
        var flags = new WorldFlags();

        flags.SetScriptWord(2, 0x00F0);
        flags.OrScriptWord(2, 0x000F);
        flags.AndScriptWord(2, 0x00FF);

        Assert.Equal(0x00FF, flags.GetScriptWord(2));
        Assert.Equal(0, flags.GetScriptWord(0));
    }

    [Fact]
    public void CortexBomb_Start_SetsTwentyNineHours()
    {
        var bomb = new CortexBomb();

        bomb.Start();

        Assert.Equal(CortexBomb.StartHours, bomb.Hours);
        Assert.Equal(CortexBomb.FramesPerHour, bomb.Frames);
        Assert.True(bomb.IsRunning);
        Assert.True(bomb.BlocksSave);
    }

    [Fact]
    public void CortexBomb_Active_BlocksSave()
    {
        GameState game = GameState.CreateNewGame();
        Assert.False(game.Bomb.BlocksSave);

        game.Bomb.Start();
        Assert.True(game.Bomb.BlocksSave);

        game.Bomb.Stop();
        Assert.False(game.Bomb.BlocksSave);
        Assert.False(game.Bomb.IsRunning);
    }

    [Fact]
    public void Nuyen_Add_SaturatesAtMax()
    {
        PartyInventory inventory = PartyInventory.CreateNewGame();

        inventory.AddNuyen(20);
        inventory.AddNuyen(PartyInventory.MaxNuyen);

        Assert.Equal(PartyInventory.MaxNuyen, inventory.Nuyen);
    }

    [Fact]
    public void Nuyen_Spend_FailsWhenPartyCannotPay()
    {
        PartyInventory inventory = PartyInventory.CreateNewGame();
        inventory.AddNuyen(15);

        Assert.False(inventory.TrySpendNuyen(20));
        Assert.Equal(15u, inventory.Nuyen);
        Assert.True(inventory.TrySpendNuyen(10));
        Assert.Equal(5u, inventory.Nuyen);

        inventory.ClampSpendNuyen(20);
        Assert.Equal(0u, inventory.Nuyen);
    }

    [Fact]
    public void Karma_Subtract_ClampsAtZero()
    {
        PartyInventory inventory = PartyInventory.CreateNewGame();

        inventory.AddKarma(7);
        inventory.SpendKarma(10);
        Assert.Equal(0, inventory.Karma);

        inventory.AddKarma(0xFFFF);
        inventory.AddKarma(2);
        Assert.Equal(1, inventory.Karma);
    }

    [Fact]
    public void PhoneNumbers_Append_SkipsDuplicates()
    {
        GameState game = GameState.CreateNewGame();

        Assert.True(game.AddPhoneNumber(1));
        Assert.True(game.AddPhoneNumber(2));
        Assert.False(game.AddPhoneNumber(1));
        Assert.Equal(new ushort[] { 1, 2 }, game.PhoneNumbers);
    }
}
