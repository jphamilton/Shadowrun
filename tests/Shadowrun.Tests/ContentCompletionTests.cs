using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.Inventory;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Save;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Spells;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class ContentCompletionTests
{
    private const ushort Jetboy = 0x0D2E;
    private const int DeckerKind = 12;

    [Fact]
    public void Pickup_MorgueScalpel_HoldsAndRemoves()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        PlacedObject scalpel = session.World.Objects.Single(obj => obj.Actor == 188);
        WalkIntoReach(session, scalpel);
        OpenActionMenu(session, scalpel);

        Assert.Contains(session.Menu?.Choices ?? [], choice => choice.Action == ActionId.Pickup);
        ChooseAction(session, ActionId.Pickup);
        TickUntilIdle(session);

        Assert.True(scalpel.Removed);
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 25));
        IReadOnlyList<InventoryChoice> items = InventoryList.Build(
            InventoryClass.Items,
            sessionActors(),
            sessionKinds(),
            session.ObjectPoolBytes,
            session.State.Flags.Progress,
            InventoryList.JakeObjectNumber,
            GameAssets.Load().Lines);
        Assert.Contains(items, item => item.Label.Contains("Scalpel", StringComparison.Ordinal));
    }

    [Fact]
    public void ItemUseTarget_NativeD7_ReturnsActorOffsetOrCancel()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        PlacedObject scalpel = session.World.Objects.Single(obj => obj.Actor == 188);
        WalkIntoReach(session, scalpel);
        OpenActionMenu(session, scalpel);
        ChooseAction(session, ActionId.Pickup);
        TickUntilIdle(session);

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Scalpel");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine", "Use" }, heldMenu.Choices);
        int use = heldMenu.Choices.ToList().FindIndex(choice => choice == "Use");
        session.Tick(Menu(use));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        Assert.Equal("Use on:", session.Notice);
        Assert.Null(session.StatusView);
        Assert.Null(session.ChoiceMenu);
        Assert.True(session.World.Pointer.IsOpen);

        (int emptyX, int emptyY) = FindEmptyPixel(session.World);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, emptyX, emptyY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, emptyX, emptyY, false, true), false, false, 0));
        TickUntilIdle(session);

        Assert.False(session.ItemUseTargeting);
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 25));
    }

    [Fact]
    public void ItemUseRefusal_Native5C_PrintsNotUsingItOnThat()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        PlacedObject scalpel = session.World.Objects.Single(obj => obj.Actor == 188);
        WalkIntoReach(session, scalpel);
        OpenActionMenu(session, scalpel);
        ChooseAction(session, ActionId.Pickup);
        TickUntilIdle(session);

        PlacedObject fridge = session.World.Objects.Single(obj => obj.Actor == 688);
        session.World.StandNear(fridge);
        for (int frame = 0; frame < 16; frame++)
        {
            session.Tick(Idle());
        }

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Scalpel");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        int use = heldMenu.Choices.ToList().FindIndex(choice => choice == "Use");
        session.Tick(Menu(use));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        for (int frame = 0; frame < 8; frame++)
        {
            session.Tick(Idle());
        }

        (int hitX, int hitY) = FindHitPixel(session.World, 688);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));
        TickUntilIdle(session);

        Assert.False(session.ItemUseTargeting);
        Assert.Contains(session.Notices, notice => notice.Text == "I'm not using it on THAT!");
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 25));
    }

    [Fact]
    public void ItemUseTarget_NativeC0_ReturnsSlotAndCanHitJake()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        PlacedObject patch = session.World.Objects.Single(obj => obj.Actor == 132);
        session.World.StandNear(patch);
        for (int frame = 0; frame < 16; frame++)
        {
            session.Tick(Idle());
        }

        OpenActionMenu(session, patch);
        ChooseAction(session, ActionId.Pickup);
        TickUntilIdle(session);

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Slap Patch");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine", "Use" }, heldMenu.Choices);
        int use = heldMenu.Choices.ToList().FindIndex(choice => choice == "Use");
        session.Tick(Menu(use));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        Assert.Equal("Use on:", session.Notice);
        Assert.True(session.World.Pointer.AllowJake);
        Assert.Equal(1, ObjectPool.GetCount(session.ObjectPoolBytes, 32));
        ObjectPool.SetHealth(session.ObjectPoolBytes, 300, 20);
        for (int frame = 0; frame < 8; frame++)
        {
            session.Tick(Idle());
        }

        (int hitX, int hitY) = FindHitPixel(session.World, 318, allowJake: true);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        Assert.Equal(318, session.World.Pointer.Target?.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));
        TickUntilIdle(session);

        Assert.False(session.ItemUseTargeting);
        Assert.DoesNotContain(session.Notices, notice => notice.Text.Contains("not using it", StringComparison.Ordinal));
        Assert.Equal(30, ObjectPool.GetHealth(session.ObjectPoolBytes, 300));
        Assert.Equal(0, ObjectPool.GetCount(session.ObjectPoolBytes, 32));
        Assert.Equal(GameSession.ShopHolder, ObjectPool.GetHolder(session.ObjectPoolBytes, 32));
    }

    [Fact]
    public void ItemGiveTarget_Native8E_ReturnsActorOffsetOrCancel()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        ObjectPool.SetHolder(session.ObjectPoolBytes, 60, GameSession.JakeObjectNumber);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenStatus: true));
        session.WaitForPortraits();
        session.Tick(Menu(3));
        session.Tick(Confirm());
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Beretta Pistol");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Give", "Use" }, heldMenu.Choices);
        int give = heldMenu.Choices.ToList().FindIndex(choice => choice == "Give");
        session.Tick(Menu(give));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        Assert.Equal("Give to:", session.Notice);
        Assert.True(session.World.Pointer.AllowJake);
        Assert.Null(session.StatusView);
        Assert.Null(session.ChoiceMenu);

        (int emptyX, int emptyY) = FindEmptyPixel(session.World);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, emptyX, emptyY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, emptyX, emptyY, false, true), false, false, 0));
        TickUntilIdle(session);

        Assert.False(session.ItemUseTargeting);
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 60));
    }

    [Fact]
    public void ItemGive_Native75_WritesRecipientHolder()
    {
        GameSession session = LoadLocation(5);
        ObjectPool.OrFlags(session.ObjectPoolBytes, 56, 0x80);
        PlacedObject tea = session.World.Objects.Single(obj => obj.Actor == 433);
        for (int frame = 0; frame < 80 && (session.ActorWaitMask(433) & (ushort)ActionId.Pickup) == 0; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotEqual(0, session.ActorWaitMask(433) & (ushort)ActionId.Pickup);
        StandNear(session, tea);
        OpenActionMenu(session, tea);
        ChooseAction(session, ActionId.Pickup);
        TickUntilIdle(session);

        PlacedObject bartender = session.World.Objects.Single(obj => obj.Actor == 891);
        StandNear(session, bartender);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Iced Tea");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine", "Give" }, heldMenu.Choices);
        int give = heldMenu.Choices.ToList().FindIndex(choice => choice == "Give");
        session.Tick(Menu(give));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        Assert.Equal("Give to:", session.Notice);
        (int hitX, int hitY) = FindHitPixel(session.World, 891);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        Assert.Equal(891, session.World.Pointer.Target?.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));
        TickUntilIdle(session);

        Assert.False(session.ItemUseTargeting);
        Assert.Equal((ushort)(891 * 7), ObjectPool.GetHolder(session.ObjectPoolBytes, 56));
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        Assert.DoesNotContain(session.StatusView!.Rows, label => label == "Iced Tea");
    }

    [Fact]
    public void ItemUse_Native1F_ReadsTargetKind()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        ObjectPool.OrFlags(session.ObjectPoolBytes, 29, 0x80);
        PlacedObject stick = session.World.Objects.Single(obj => obj.Actor == 825);
        for (int frame = 0; frame < 80 && (session.ActorWaitMask(825) & (ushort)ActionId.Pickup) == 0; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotEqual(0, session.ActorWaitMask(825) & (ushort)ActionId.Pickup);
        StandNear(session, stick);
        OpenActionMenu(session, stick);
        ChooseAction(session, ActionId.Pickup);
        TickUntilIdle(session);

        PlacedObject fridge = session.World.Objects.Single(obj => obj.Actor == 688);
        StandNear(session, fridge);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Credstick");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine", "Use" }, heldMenu.Choices);
        int use = heldMenu.Choices.ToList().FindIndex(choice => choice == "Use");
        session.Tick(Menu(use));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        Assert.Equal("Use on:", session.Notice);
        (int hitX, int hitY) = FindHitPixel(session.World, 688);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        Assert.Equal(688, session.World.Pointer.Target?.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));
        TickUntilIdle(session);

        Assert.False(session.ItemUseTargeting);
        Assert.Contains(session.Notices, notice => notice.Text == "I'm not using it on THAT!");
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 29));
    }

    [Fact]
    public void ItemGive_Native42_ChecksRecipientHolder()
    {
        GameSession session = LoadLocation(8);
        ObjectPool.SetHolder(session.ObjectPoolBytes, 26, GameSession.JakeObjectNumber);
        for (int frame = 0; frame < 8; frame++)
        {
            session.Tick(Idle());
        }

        PlacedObject bouncer = session.World.Objects.Single(obj => obj.Actor == 578);
        StandNear(session, bouncer);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Tickets");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine", "Give" }, heldMenu.Choices);
        int give = heldMenu.Choices.ToList().FindIndex(choice => choice == "Give");
        session.Tick(Menu(give));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        Assert.Equal("Give to:", session.Notice);
        (int hitX, int hitY) = FindHitPixel(session.World, 578);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        Assert.Equal(578, session.World.Pointer.Target?.Actor);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));

        for (int frame = 0; frame < 90; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal((ushort)(578 * 7), ObjectPool.GetHolder(session.ObjectPoolBytes, 26));
        Assert.Equal(1, ObjectPool.GetFlags(session.ObjectPoolBytes, 47) & 1);
        Assert.Contains(session.Notices, notice => notice.Text == "Ok, buddy. Go on in...");
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        Assert.DoesNotContain(session.StatusView!.Rows, label => label == "Tickets");
    }

    [Fact]
    public void ItemUse_NativeA2_WaitsForPhoneButton()
    {
        GameSession session = LoadLocation(8);
        ObjectPool.SetHolder(session.ObjectPoolBytes, 29, GameSession.JakeObjectNumber);
        PlacedObject phone = session.World.Objects.Single(obj => obj.Actor == 51);
        StandNear(session, phone);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Credstick");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine", "Use" }, heldMenu.Choices);
        int use = heldMenu.Choices.ToList().FindIndex(choice => choice == "Use");
        session.Tick(Menu(use));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        (int hitX, int hitY) = FindHitPixel(session.World, 51);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));

        for (int frame = 0; frame < 30 && session.Notices.All(notice => notice.Text != "You don't have any numbers to call."); frame++)
        {
            session.Tick(Idle());
        }

        Assert.Contains(session.Notices, notice => notice.Text == "You don't have any numbers to call.");
        session.Tick(Idle());
        Assert.Contains(session.Notices, notice => notice.Text == "You don't have any numbers to call.");
        session.Tick(Confirm());
        TickUntilIdle(session);
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 29));
    }

    [Fact]
    public void ItemExamine_Native6D_AppendsPhoneNumber()
    {
        GameSession session = LoadLocation(68);
        PlacedObject note = session.World.Objects.Single(obj => obj.Actor == 229);
        StandNear(session, note);
        OpenActionMenu(session, note);
        Assert.Equal(new[] { "Exit", "Examine", "Pickup" }, session.Menu!.Choices.Select(choice => choice.Label));
        ChooseAction(session, ActionId.Examine);

        for (int frame = 0; frame < 40 && session.Notices.All(notice => notice.Text != "Sassie 702-826."); frame++)
        {
            session.Tick(Idle());
        }

        Assert.Contains(session.Notices, notice => notice.Text == "Sassie 702-826.");
        Assert.Equal(new ushort[] { 0x4F }, session.State.PhoneNumbers);
        Assert.Equal(1, session.State.Flags.GetScriptWord(0));
    }

    [Fact]
    public void ItemUse_Native89_ListsPhoneNumbers()
    {
        GameSession session = LoadLocation(8);
        session.State.AddPhoneNumber(0x4F);
        session.State.Flags.SetScriptWord(0, 1);
        ObjectPool.SetHolder(session.ObjectPoolBytes, 29, GameSession.JakeObjectNumber);
        PlacedObject phone = session.World.Objects.Single(obj => obj.Actor == 51);
        StandNear(session, phone);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Credstick");
        Assert.True(row >= 0);
        session.Tick(Menu(row));
        session.Tick(Confirm());
        ChoiceMenuUi heldMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine", "Use" }, heldMenu.Choices);
        int use = heldMenu.Choices.ToList().FindIndex(choice => choice == "Use");
        session.Tick(Menu(use));
        session.Tick(Confirm());

        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(session.ItemUseTargeting);
        (int hitX, int hitY) = FindHitPixel(session.World, 51);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));

        for (int frame = 0; frame < 40 && session.ChoiceMenu?.Kind != "phone"; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Contains(session.Notices, notice => notice.Text == "Please dial number.");
        ChoiceMenuUi phoneMenu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal("phone", phoneMenu.Kind);
        Assert.Equal(new[] { "Exit", "Sassie 702-826" }, phoneMenu.Choices);

        session.Tick(Menu(1));
        session.Tick(Confirm());
        Assert.Null(session.ChoiceMenu);

        for (int frame = 0; frame < 180 && session.Conversation is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotNull(session.Conversation);
        Assert.Equal(71, session.Conversation.Dialog);
    }

    [Fact]
    public void Conversation_Native9A_OrsScriptWordAfterSassieCalls()
    {
        GameSession noteRoom = LoadLocation(68);
        PlacedObject note = noteRoom.World.Objects.Single(obj => obj.Actor == 229);
        StandNear(noteRoom, note);
        OpenActionMenu(noteRoom, note);
        ChooseAction(noteRoom, ActionId.Examine);
        for (int frame = 0; frame < 40 && noteRoom.Notices.All(notice => notice.Text != "Sassie 702-826."); frame++)
        {
            noteRoom.Tick(Idle());
        }

        GameSession session = LoadLocation(8, noteRoom.State);
        ObjectPool.SetHolder(session.ObjectPoolBytes, 29, GameSession.JakeObjectNumber);
        PlacedObject phone = session.World.Objects.Single(obj => obj.Actor == 51);
        StandNear(session, phone);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true));
        session.WaitForPortraits();
        int row = session.StatusView!.Rows.ToList().FindIndex(label => label == "Credstick");
        session.Tick(Menu(row));
        session.Tick(Confirm());
        int use = session.ChoiceMenu!.Choices.ToList().FindIndex(choice => choice == "Use");
        session.Tick(Menu(use));
        session.Tick(Confirm());
        for (int frame = 0; frame < 16 + PortraitWipe.CloseFrames && !session.ItemUseTargeting; frame++)
        {
            session.Tick(Idle());
        }

        (int hitX, int hitY) = FindHitPixel(session.World, 51);
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(true, hitX, hitY, true), false, false, 0));
        session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, hitX, hitY, false, true), false, false, 0));
        TickUntilChoice(session, "phone");
        session.Tick(Menu(1));
        session.Tick(Confirm());
        for (int frame = 0; frame < 180 && session.Conversation is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal(71, session.Conversation!.Dialog);
        DriveSassieTalkThenAskCalls(session);

        Assert.Contains(session.State.PhoneNumbers, id => id == 0x50);
        Assert.False(session.State.Keywords.Knows(KeywordId.Calls));
        Assert.Equal(1, session.State.Flags.GetScriptWord(1) & 1);
    }

    [Fact]
    public void Conversation_NativeD6_AppendsKingPriceText()
    {
        GameSession session = LoadLocation(70);
        PlacedObject king = session.World.Objects.Single(obj => obj.Actor == 82);
        WaitForTalk(session, 82);
        StandNear(session, king);
        OpenActionMenu(session, king);
        ChooseAction(session, ActionId.Talk);

        for (int frame = 0; frame < 180 && session.Conversation is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal(92, session.Conversation!.Dialog);
        session.WaitForPortraits();
        Assert.Equal("I'm the King!", session.Conversation.Line);

        for (int frame = 0; frame < 80 && session.Conversation.Phase == ConversationPhase.Greeting; frame++)
        {
            session.Tick(Idle());
        }

        int talk = session.Conversation!.Choices.ToList().FindIndex(choice => choice.Contains("Talk", StringComparison.Ordinal));
        int delta = talk < 0 ? 0 : talk - session.Conversation.Selection;
        if (delta != 0)
        {
            session.Tick(Menu(delta > 0 ? 1 : -1));
        }

        session.Tick(Confirm());
        TickUntilChoice(session, "yesno");

        Assert.Equal(
            "I don't care who got you in here. You're on my property now! If you want out, it'll cost ya. Let's just say the...4,000 nuyen will buy us insurance. You got the cash?",
            session.Conversation?.Line);
        Assert.Equal(new[] { "Yes", "No" }, session.ChoiceMenu!.Choices);
    }

    [Theory]
    [InlineData(1000, 0, 1, "Okay! Here's how it goes.... Always act cool, never attract attention, and never tell them the bad part...")]
    [InlineData(1500, 500, 1, "Okay! Here's how it goes.... Always act cool, never attract attention, and never tell them the bad part...")]
    [InlineData(999, 999, 0, "Looks like ya gonna need more cash than that, bucko!")]
    public void ArenaManager_NegotiationLesson_CostsOneThousandNuyen(int nuyen, int left, int negotiation, string answer)
    {
        GameSession session = AskArenaManagerAboutNegotiation((uint)nuyen, negotiation: 0);
        TickUntilChoice(session, "yesno");
        Assert.EndsWith("So 1,000 nuyen and you learn!", session.Conversation!.Line);

        session.Tick(Confirm());
        TickUntilIdle(session);

        Assert.Equal((uint)left, session.State.Inventory.Nuyen);
        Assert.Equal(negotiation, session.State.Jake.Negotiation);
        Assert.Equal(answer, session.Conversation!.Line);
    }

    [Fact]
    public void ArenaManager_NegotiationLesson_NoKeepsTheCash()
    {
        GameSession session = AskArenaManagerAboutNegotiation(1000, negotiation: 0);
        TickUntilChoice(session, "yesno");

        session.Tick(Menu(1));
        session.Tick(Confirm());
        TickUntilIdle(session);

        Assert.Equal(1000u, session.State.Inventory.Nuyen);
        Assert.Equal(0, session.State.Jake.Negotiation);
        Assert.Equal("Ha! And you think you'll make it out there in the REAL world...", session.Conversation!.Line);
    }

    [Fact]
    public void ArenaManager_NegotiationLesson_IsNotOfferedTwice()
    {
        GameSession session = AskArenaManagerAboutNegotiation(1000, negotiation: 1);
        TickUntilIdle(session);

        Assert.Null(session.ChoiceMenu);
        Assert.Equal(1000u, session.State.Inventory.Nuyen);
        Assert.Equal("I can negotiate with the president, my boy!", session.Conversation!.Line);
    }

    private static GameSession AskArenaManagerAboutNegotiation(uint nuyen, byte negotiation)
    {
        const int arenaLocation = 173;
        const ushort managerDialog = 7;
        GameSession session = LoadLocation(arenaLocation);
        session.State.Inventory.AddNuyen(nuyen);
        session.State.Jake.Negotiation = negotiation;
        session.State.Keywords.Learn(KeywordId.Negotiation);
        PlacedObject manager = session.World.Objects.Single(obj => obj.Actor == 1002);
        ScriptTask task = session.StartScript(0, [], manager.Slot);
        session.CallNative(0x94, [(ushort)manager.Slot, managerDialog], task);
        session.WaitForPortraits();
        task.Ended = true;

        for (int frame = 0; frame < 400; frame++)
        {
            ConversationUi conversation = session.Conversation!;
            if (conversation.Phase == ConversationPhase.Greeting)
            {
                session.Tick(Idle());
                continue;
            }

            bool asking = conversation.Phase == ConversationPhase.Ask;
            int row = asking
                ? conversation.AskKeys.ToList().FindIndex(key => key == (byte)KeywordId.Negotiation)
                : conversation.Choices.ToList().FindIndex(choice => choice.StartsWith("Ask", StringComparison.Ordinal));
            Assert.True(row >= 0);
            int delta = row - conversation.Selection;
            session.Tick(delta == 0 ? Confirm() : Menu(Math.Sign(delta)));
            if (asking && delta == 0)
            {
                return session;
            }
        }

        throw new InvalidOperationException("The arena manager was not asked about Negotiation.");
    }

    [Fact]
    public void Shop_YesSpendsOneHundredFiftyNuyenAndGivesBadge()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        session.State.Inventory.AddNuyen(150);
        session.StartScript(77, [], 0);
        TickUntilChoice(session, "yesno");

        session.Tick(Confirm());
        TickUntilIdle(session);

        Assert.Equal(0u, session.State.Inventory.Nuyen);
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.ObjectPoolBytes, 91));
    }

    [Fact]
    public void Shop_ShortfallLeavesNuyenUnchanged()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        session.StartScript(77, [], 0);
        TickUntilChoice(session, "yesno");

        session.Tick(Confirm());
        TickUntilIdle(session);

        Assert.Equal(0u, session.State.Inventory.Nuyen);
        Assert.Equal(ObjectPool.Unheld, ObjectPool.GetHolder(session.ObjectPoolBytes, 91));
    }

    [Fact]
    public void MorgueOpening_WakeNative78_KeepsPartyJakeAlone()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        for (int frame = 0; frame < 2200; frame++)
        {
            session.Tick(Idle());
        }

        HiredMember jake = Assert.Single(session.State.Party.Members);
        Assert.Equal(HiredParty.JakeObjectNumber, jake.ObjectNumber);
        Assert.Single(session.World.Objects, obj => obj.Actor == ObjectPlacement.JakeActor && !obj.Removed);
        Assert.Equal(358, session.World.CoarseX);
        Assert.Equal(501, session.World.CoarseY);
        Assert.Equal(64, session.World.CoarseZ);
        Assert.DoesNotContain(session.World.Objects, obj => obj.Actor == 429 && !obj.Removed);
    }

    [Fact]
    public void MorgueOpening_HasNoPlayerUntilWakeNative78()
    {
        GameSession session = ScriptNativeTests.LoadNewGame();
        var walk = Idle() with { Walk = new WalkInput(false, true, false, false), OpenStatus = true, OpenParty = true };
        (int x, int y) = (session.World.CoarseX, session.World.CoarseY);
        int frames = 0;
        while (session.State.Party.Members.Count == 0)
        {
            Assert.True(frames++ < 2200, "Jake was never placed.");
            Assert.Equal(0xFFFE, session.State.Party.Tail);
            Assert.DoesNotContain(session.World.Objects, obj => obj.Kind == ObjectPlacement.JakeKind && !obj.Removed);
            Assert.Equal((x, y), (session.World.CoarseX, session.World.CoarseY));
            Assert.Null(session.StatusView);
            Assert.Null(session.PartyView);
            session.Tick(walk);
        }

        Assert.True(frames > 420);
        Assert.Equal(0, session.State.Party.Tail);
        Assert.Equal(50, Assert.Single(session.State.Party.Members).FightsLeft);
        PlacedObject jake = Assert.Single(session.World.Objects, obj => obj.Kind == ObjectPlacement.JakeKind && !obj.Removed);
        Assert.Equal((0, 6), (jake.Slot, jake.Facing));
        Assert.Equal((358, 501, 64), (session.World.CoarseX, session.World.CoarseY, session.World.CoarseZ));
        for (int frame = 0; frame < 5; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(jake.Visible);
        Assert.DoesNotContain(session.World.Objects, obj => obj.Actor == 429 && !obj.Removed);
        session.Tick(Idle() with { OpenStatus = true });
        session.WaitForPortraits();
        Assert.NotNull(session.StatusView);
    }

    [Fact]
    public void Hire_AddsRunnerAndFollowsJakeTrail()
    {
        Assert.Equal(40, HiredParty.HireFights(40, 0));
        Assert.Equal(45, HiredParty.HireFights(40, 1));

        GameSession session = LoadLocation(220);
        session.State.Keywords.Learn(KeywordId.Hiring);
        session.State.Inventory.AddNuyen(2000);
        PlacedObject dwarf = session.World.Objects.Single(obj => obj.Actor == 746);

        // Nobody offers to talk while a fighter is on screen.
        session.Tick(Idle());
        Assert.Throws<InvalidOperationException>(() => WaitForTalk(session, 746));
        PlacedObject orc = session.World.Objects.Single(obj => obj.Actor == 697);
        ScriptTask caller = session.StartScript(0, [], 0);
        caller.Ended = true;
        session.CallNative(0xBF, [(ushort)orc.Slot], caller);
        session.CallNative(0xB8, [(ushort)orc.Slot], caller);

        WaitForTalk(session, 746);
        StandNear(session, dwarf);
        OpenActionMenu(session, dwarf);
        ChooseAction(session, ActionId.Talk);
        DriveConversation(session, KeywordId.Hiring);
        DriveHire(session);

        Assert.Equal(2, session.State.Party.Members.Count);
        Assert.Equal((ushort)0x1458, session.State.Party.Members[1].ObjectNumber);
        Assert.Equal(40, session.State.Party.Members[1].FightsLeft);
        Assert.Equal(0u, session.State.Inventory.Nuyen);

        PlacedObject hired = session.World.Objects.Single(obj => obj.Actor == 744 && !obj.Removed);
        int startX = hired.FineX;
        for (int frame = 0; frame < 24; frame++)
        {
            session.Tick(new SessionInput(new WalkInput(true, false, false, false), PointerInput.None, false, false, 0));
        }

        PlacedObject follower = session.World.Objects.Single(obj => obj.Actor == 744 && !obj.Removed);
        Assert.NotEqual(startX, follower.FineX);
    }

    [Fact]
    public void Select_OpensPartyStatus()
    {
        GameSession session = LoadLocation(GameState.NewGameLocationId);
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenParty: true));

        Assert.NotNull(session.PartyView);
        Assert.Contains(session.PartyView.Rows, row => row.Name == "Jake");
    }

    [Fact]
    public void Bed_SaveLoad_RestoresLocationNuyenAndHeldItem()
    {
        GameSession session = LoadLocation(120);
        session.State.Inventory.AddNuyen(75);
        ObjectPool.SetHolder(session.State.ObjectPool, 25, GameSession.JakeObjectNumber);
        PlacedObject bed = session.World.Objects.Single(obj => obj.Actor == 927);
        StandNear(session, bed);
        OpenActionMenu(session, bed);
        // The script goes on in the frame that closes the list, so the room can change at once.
        int? bedroom = ChooseAction(session, ActionId.Use);
        session = LoadLocation(bedroom!.Value, session.State);
        TickUntilChoice(session, "sleep");

        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());
        TickUntilChoice(session, "saveslot");
        Assert.Equal(["Exit", "Save game 1", "Save game 2"], session.ChoiceMenu!.Choices);
        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());

        Assert.True(SaveChecksum.SlotMatches(session.State.Sram.AsSpan(0, SaveChecksum.SlotSize)));

        session.State.Inventory.RestoreTotals(0, 0);
        ObjectPool.SetHolder(session.State.ObjectPool, 25, ObjectPool.Unheld);
        int location = session.LoadSlot(0);

        Assert.Equal(344, location);
        Assert.Equal(75u, session.State.Inventory.Nuyen);
        Assert.Equal(GameSession.JakeObjectNumber, ObjectPool.GetHolder(session.State.ObjectPool, 25));
    }

    [Fact]
    public void Bed_Save_RefusedWhileBombActive()
    {
        GameSession session = LoadLocation(120);
        session.State.Bomb.Start();
        PlacedObject bed = session.World.Objects.Single(obj => obj.Actor == 927);
        StandNear(session, bed);
        OpenActionMenu(session, bed);
        // The script goes on in the frame that closes the list, so the room can change at once.
        int? bedroom = ChooseAction(session, ActionId.Use);
        session = LoadLocation(bedroom!.Value, session.State);
        TickUntilChoice(session, "sleep");

        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());

        Assert.Equal("You cannot save the game with the Cortex bomb active!", session.Notice);
        Assert.False(SaveChecksum.SlotMatches(session.State.Sram.AsSpan(0, SaveChecksum.SlotSize)));
        Assert.Null(session.ChoiceMenu);
        Assert.Equal(new WindowCells(10, 10, 14, 6, WindowPalette.Menu), session.Notices[^1].Window);
        for (int frame = 0; frame < 200; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotNull(session.Notice);

        session.Tick(Confirm());

        Assert.Null(session.Notice);
        Assert.Equal("sleep", session.ChoiceMenu?.Kind);
    }

    [Fact]
    public void Cutscene_Skip_EntersReturnLocation()
    {
        GameAssets assets = GameAssets.Load();
        Assert.Equal(CutsceneCatalog.SceneCount, assets.Cutscenes.Scenes.Count);
        Assert.Contains(assets.Cutscenes[2].Commands, command => command.Opcode == 3);

        GameSession session = LoadLocation(395, assets: assets);
        session.State.Keywords.Learn(KeywordId.Volcano);
        PlacedObject pilot = session.World.Objects.Single(obj => obj.Actor == 467);
        WaitForTalk(session, 467);
        StandNear(session, pilot);
        OpenActionMenu(session, pilot);
        ChooseAction(session, ActionId.Talk);
        DriveConversation(session, KeywordId.Volcano);
        for (int frame = 0; frame < 40 && session.Cutscene is null; frame++)
        {
            session.Tick(Idle());
        }

        Assert.NotNull(session.Cutscene);
        Assert.Equal(2, session.Cutscene.Scene);
        int? destination = null;
        for (int frame = 0; frame < 20 && destination is null; frame++)
        {
            destination = session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, SkipScene: true));
        }

        Assert.Equal(243, destination);
    }

    [Fact]
    public void SaveSerializer_RoundTrip_KeepsChecksumAndKeywords()
    {
        GameState state = GameState.CreateNewGame();
        GameAssets assets = GameAssets.Load();
        state.EnsurePool(assets.NewGameObjectPool);
        state.Inventory.AddNuyen(42);
        state.Keywords.Learn(Shadowrun.Core.Keywords.KeywordId.Dog);
        byte[] slot = SaveGameSerializer.WriteSlot(state);

        Assert.True(SaveChecksum.SlotMatches(slot));

        GameState loaded = GameState.CreateNewGame();
        loaded.EnsurePool(assets.NewGameObjectPool);
        SaveGameSerializer.ReadSlot(loaded, slot);

        Assert.Equal(42u, loaded.Inventory.Nuyen);
        Assert.True(loaded.Keywords.Knows(Shadowrun.Core.Keywords.KeywordId.Dog));
        Assert.Equal(state.ObjectPool, loaded.ObjectPool);
    }

    [Fact]
    public void SaveSlot_GroupWords_HoldTheKindEachRunnerWasHiredAs()
    {
        GameState state = GameState.CreateNewGame();
        state.Party.TryHire(new HiredMember(Jetboy, DeckerKind, 40));

        byte[] slot = SaveGameSerializer.WriteSlot(state);
        Assert.Equal(new byte[] { 11, 0, 12, 0 }, slot[8..12]);
        Assert.Equal(new byte[] { 0xB2, 0x08, 0x2E, 0x0D }, slot[16..20]);
        Assert.Equal(40, slot[26]);

        GameState loaded = GameState.CreateNewGame();
        SaveGameSerializer.ReadSlot(loaded, slot);
        GameSession session = LoadLocation(344, loaded);
        PlacedObject runner = session.World.Objects[loaded.Party.Members[1].Slot];
        Assert.Equal((DeckerKind, "Decker"), (runner.Kind, runner.Name));
        Assert.Equal(session.World.Facing, runner.Facing);

        session.Tick(Idle() with { OpenParty = true });
        Assert.Equal(["Jake", "Jetboy"], session.PartyView!.Rows.Select(row => row.Name));
    }

    [Theory]
    [InlineData(Jetboy, DeckerKind)]
    [InlineData(0x15D2, 13)]
    public void Hire_UsesTheKindOfTheHireScript(ushort objectNumber, int kind)
    {
        GameSession session = LoadLocation(344);

        session.CallNative(0x78, [(ushort)kind, 0, 0, 0, 0, objectNumber, 40], session.StartScript(0, [], 0));

        HiredMember member = session.State.Party.Members[1];
        Assert.NotEqual(kind, GameAssets.Load().Actors[member.Actor].Kind);
        Assert.Equal(kind, member.Kind);
        Assert.Equal(kind, session.World.Objects[member.Slot].Kind);
    }

    [Theory]
    [InlineData(SpellId.Powerball, 0x3C07, 0x7415)]
    [InlineData(SpellId.Heal, 0x3C08, 0x741E)]
    [InlineData(SpellId.Invisibility, 0x3C09, 0x742F)]
    [InlineData(SpellId.Armor, 0x3C0A, 0x7426)]
    [InlineData(SpellId.SummonSpirit, 0x3C0B, 0x743B)]
    [InlineData(SpellId.Freeze, 0x3C0C, 0x7444)]
    public void SaveSlot_SelectedSpell_ComesBackWithItsLevel(SpellId spell, int level, int name)
    {
        GameState state = GameState.CreateNewGame();
        state.SelectSpell(spell, 3);
        byte[] slot = SaveGameSerializer.WriteSlot(state);
        Assert.Equal(SpellCatalog.JakeScript(spell), BitConverter.ToUInt16(slot, 0x0E33));
        Assert.Equal(name, BitConverter.ToUInt16(slot, 0x0E35));
        Assert.Equal(level, BitConverter.ToUInt16(slot, 0x0E3A));

        GameState loaded = GameState.CreateNewGame();
        SaveGameSerializer.ReadSlot(loaded, slot);

        Assert.Equal((ushort)spell, loaded.SelectedSpell);
        Assert.Equal(3, loaded.SelectedSpellLevel);
    }

    private static IReadOnlyList<ActorDefinition> sessionActors() =>
        GameAssets.Load().Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray();

    private static IReadOnlyList<KindDefinition> sessionKinds() =>
        GameAssets.Load().Kinds.Select(kind => new KindDefinition(
            kind.Index,
            kind.Name,
            kind.Flags,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray();

    private static void DriveHire(GameSession session)
    {
        for (int frame = 0; frame < 800 && session.State.Party.Members.Count < 2; frame++)
        {
            if (session.Conversation is not null)
            {
                if (session.Conversation.Phase == ConversationPhase.Greeting)
                {
                    session.Tick(Idle());
                    continue;
                }

                session.Tick(Confirm());
                continue;
            }

            if (session.ChoiceMenu is not null || session.Menu is not null)
            {
                session.Tick(Confirm());
                continue;
            }

            session.Tick(Idle());
        }
    }

    private static void DriveConversation(GameSession session, KeywordId keyword)
    {
        bool asked = false;
        for (int frame = 0; frame < 400; frame++)
        {
            if (session.ChoiceMenu is not null)
            {
                session.Tick(Confirm());
                continue;
            }

            if (session.Conversation is null)
            {
                if (asked)
                {
                    return;
                }

                session.Tick(Idle());
                continue;
            }

            if (session.Conversation.Phase == ConversationPhase.Greeting)
            {
                session.Tick(Idle());
                continue;
            }

            if (session.Conversation.Phase == ConversationPhase.Ask)
            {
                int index = session.Conversation.AskKeys.ToList().FindIndex(key => key == (byte)keyword);
                Assert.True(index >= 0);
                int delta = index - session.Conversation.Selection;
                session.Tick(delta == 0 ? Confirm() : Menu(delta > 0 ? 1 : -1));
                asked = true;
                continue;
            }

            if (!asked)
            {
                int ask = session.Conversation.Choices.ToList().FindIndex(choice => choice.StartsWith("Ask", StringComparison.Ordinal));
                Assert.True(ask >= 0);
                int delta = ask - session.Conversation.Selection;
                session.Tick(delta == 0 ? Confirm() : Menu(delta > 0 ? 1 : -1));
                continue;
            }

            session.Tick(Confirm());
        }

        throw new InvalidOperationException($"Conversation keyword {keyword} did not finish.");
    }

    private static void StandNear(GameSession session, PlacedObject target)
    {
        session.World.StandNear(target);
        for (int frame = 0; frame < 80; frame++)
        {
            session.Tick(Idle());
        }
    }

    private static void WaitForTalk(GameSession session, int actor)
    {
        for (int frame = 0; frame < 80; frame++)
        {
            if ((session.ActorWaitMask(actor) & (ushort)ActionId.Talk) != 0)
            {
                return;
            }

            session.Tick(Idle());
        }

        throw new InvalidOperationException($"Actor {actor} did not wait for Talk.");
    }

    private static int WaitForRoomChange(GameSession session)
    {
        for (int frame = 0; frame < 40; frame++)
        {
            if (session.Tick(Idle()) is int destination)
            {
                return destination;
            }
        }

        throw new InvalidOperationException("Room change did not start.");
    }

    private static void DriveSassieTalkThenAskCalls(GameSession session)
    {
        bool talked = false;
        bool asked = false;
        for (int frame = 0; frame < 400; frame++)
        {
            if (session.Conversation is null)
            {
                if (asked)
                {
                    return;
                }

                session.Tick(Idle());
                continue;
            }

            if (session.Conversation.Phase == ConversationPhase.Greeting)
            {
                session.Tick(Idle());
                continue;
            }

            if (session.Conversation.Phase == ConversationPhase.Ask)
            {
                int index = session.Conversation.AskKeys.ToList().FindIndex(key => key == (byte)KeywordId.Calls);
                Assert.True(index >= 0);
                int delta = index - session.Conversation.Selection;
                session.Tick(delta == 0 ? Confirm() : Menu(delta > 0 ? 1 : -1));
                asked = true;
                continue;
            }

            if (!talked)
            {
                int talk = session.Conversation.Choices.ToList().FindIndex(choice => choice.Contains("Talk", StringComparison.Ordinal));
                int delta = talk < 0 ? 0 : talk - session.Conversation.Selection;
                session.Tick(delta == 0 ? Confirm() : Menu(delta > 0 ? 1 : -1));
                if (session.State.Keywords.Knows(KeywordId.Calls))
                {
                    talked = true;
                }

                continue;
            }

            if (!asked)
            {
                int ask = session.Conversation.Choices.ToList().FindIndex(choice => choice.StartsWith("Ask", StringComparison.Ordinal));
                int delta = ask - session.Conversation.Selection;
                session.Tick(delta == 0 ? Confirm() : Menu(delta > 0 ? 1 : -1));
                continue;
            }

            Assert.Contains("Glutman", session.Conversation.Line, StringComparison.Ordinal);
            session.Tick(Confirm());
        }

        throw new InvalidOperationException("Sassie Calls ask did not finish.");
    }

    private static void TickUntilChoice(GameSession session, string kind)
    {
        for (int frame = 0; frame < 400; frame++)
        {
            if (session.ChoiceMenu?.Kind == kind)
            {
                return;
            }

            session.Tick(Idle());
        }

        throw new InvalidOperationException($"Choice menu '{kind}' did not open.");
    }

    private static void TickUntilIdle(GameSession session)
    {
        for (int frame = 0; frame < 30; frame++)
        {
            session.Tick(Idle());
        }
    }

    private static readonly WalkInput[] WalkPads =
    [
        new(true, false, false, false),
        new(false, true, false, false),
        new(false, false, true, false),
        new(false, false, false, true),
        new(true, false, true, false),
        new(true, false, false, true),
        new(false, true, true, false),
        new(false, true, false, true)
    ];

    internal static void WalkIntoReach(GameSession session, PlacedObject target)
    {
        foreach (WalkInput pad in FindWalkPath(session.World, target))
        {
            session.Tick(new SessionInput(pad, PointerInput.None, false, false, 0));
        }

        session.Tick(Idle());
        if (!ActionMenu.InReach(
            session.World.FineX,
            session.World.FineY,
            session.World.FineZ,
            target.FineX,
            target.FineY,
            target.FineZ))
        {
            throw new InvalidOperationException($"Jake did not reach actor {target.Actor}.");
        }
    }

    private static List<WalkInput> FindWalkPath(Overworld start, PlacedObject target)
    {
        if (ActionMenu.InReach(start.FineX, start.FineY, start.FineZ, target.FineX, target.FineY, target.FineZ))
        {
            return [];
        }

        IReadOnlyList<SolidObject> solids = SolidObject.Snapshot(start.Objects);
        var queue = new Queue<(int FineX, int FineY, int FineZ)>();
        var previous = new Dictionary<(int FineX, int FineY, int FineZ), (int FineX, int FineY, int FineZ, WalkInput Pad)>();
        var origin = (start.FineX, start.FineY, start.FineZ);
        int minX = Math.Min(start.FineX, target.FineX) - 480;
        int maxX = Math.Max(start.FineX, target.FineX) + 480;
        int minY = Math.Min(start.FineY, target.FineY) - 480;
        int maxY = Math.Max(start.FineY, target.FineY) + 480;
        queue.Enqueue(origin);
        previous[origin] = (start.FineX, start.FineY, start.FineZ, WalkInput.None);

        while (queue.Count > 0)
        {
            (int fineX, int fineY, int fineZ) = queue.Dequeue();
            foreach (WalkInput pad in WalkPads)
            {
                WalkStep step = WalkTable.FromPad(pad);
                (int nextX, int nextY, int nextZ) = WalkPreview.Step(start, solids, fineX, fineY, fineZ, step);
                if (nextX < minX || nextX > maxX || nextY < minY || nextY > maxY)
                {
                    continue;
                }

                var key = (nextX, nextY, nextZ);
                if (!previous.TryAdd(key, (fineX, fineY, fineZ, pad)))
                {
                    continue;
                }

                if (ActionMenu.InReach(nextX, nextY, nextZ, target.FineX, target.FineY, target.FineZ))
                {
                    return Reconstruct(previous, origin, key);
                }

                queue.Enqueue(key);
            }
        }

        throw new InvalidOperationException($"No walk path reaches actor {target.Actor}.");
    }

    private static List<WalkInput> Reconstruct(
        Dictionary<(int FineX, int FineY, int FineZ), (int FineX, int FineY, int FineZ, WalkInput Pad)> previous,
        (int FineX, int FineY, int FineZ) origin,
        (int FineX, int FineY, int FineZ) goal)
    {
        var path = new List<WalkInput>();
        (int FineX, int FineY, int FineZ) cursor = goal;
        while (cursor != origin)
        {
            (int prevX, int prevY, int prevZ, WalkInput pad) = previous[cursor];
            path.Add(pad);
            cursor = (prevX, prevY, prevZ);
        }

        path.Reverse();
        return path;
    }

    internal static void OpenActionMenu(GameSession session, PlacedObject target)
    {
        (int pixelX, int pixelY) = FindHitPixel(session.World, target.Actor);
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(true, pixelX, pixelY, true),
            false,
            false,
            0));
        session.Tick(new SessionInput(
            WalkInput.None,
            new PointerInput(false, pixelX, pixelY, false, true),
            false,
            false,
            0));
        Assert.NotNull(session.Menu);
        Assert.Equal(target.Actor, session.Menu.Target.Actor);
    }

    internal static int? ChooseAction(GameSession session, ActionId action)
    {
        ActionMenuUi menu = session.Menu ?? throw new InvalidOperationException("Action menu is closed.");
        int index = menu.Choices.ToList().FindIndex(choice => choice.Action == action);
        Assert.True(index >= 0);
        int delta = index - menu.Selection;
        if (delta != 0)
        {
            session.Tick(Menu(delta: delta > 0 ? 1 : -1));
            return ChooseAction(session, action);
        }

        return session.Tick(Confirm());
    }

    private static (int X, int Y) FindHitPixel(Overworld overworld, int actor, bool allowJake = false)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                PlacedObject? hit = PointerHit.Find(
                    overworld.ObjectOrder.BackToFront,
                    x,
                    y,
                    overworld.Camera.X,
                    overworld.Camera.Y,
                    allowJake: allowJake);
                if (hit?.Actor == actor)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException($"No pointer pixel hits actor {actor}.");
    }

    private static (int X, int Y) FindEmptyPixel(Overworld overworld)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            for (int x = ActionPointer.MinPixelX; x <= ActionPointer.MaxPixelX; x++)
            {
                if (PointerHit.Find(overworld.ObjectOrder.BackToFront, x, y, overworld.Camera.X, overworld.Camera.Y) is null)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No empty pointer pixel.");
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);

    private static SessionInput Confirm() => new(WalkInput.None, PointerInput.None, true, false, 0);

    private static SessionInput Menu(int delta) => new(WalkInput.None, PointerInput.None, false, false, delta);

    internal static GameSession LoadLocation(int locationId, GameState? state = null, GameAssets? assets = null)
    {
        assets ??= GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[locationId];
        LocationHeader header = assets.GetLocation(locationId);
        DrawingRecord drawing = assets.GetLocationDrawing(locationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        state ??= GameState.CreateNewGame();
        state.EnsurePool(assets.NewGameObjectPool);
        state.LocationId = locationId;
        ActorDefinition[] actors = assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray();
        KindDefinition[] kinds = assets.Kinds.Select(kind => new KindDefinition(
            kind.Index,
            kind.Name,
            kind.Flags,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray();
        List<PlacedObject> placed =
        [
            .. ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                actors,
                kinds,
                state.ObjectPool,
                state.Flags.Progress,
                spawn.X,
                spawn.Y,
                spawn.Z)
        ];
        ObjectPlacement.PlaceHired(placed, state.Party, actors, kinds, spawn.X, spawn.Y, spawn.Z, spawn.Facing);
        var world = new Overworld(
            locationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, locationId, drawing),
            box,
            objects: placed);
        return new GameSession(
            state,
            world,
            new ScriptCatalog(assets.Scripts.Select(script => new ScriptProgram(
                script.Index,
                script.ScratchBytes,
                script.StackBytes,
                script.ArgumentBytes,
                script.ReturnBytes,
                script.Bytecode)).ToArray()),
            new ConversationBook(assets.Dialogs.Select(dialog => new ConversationDialog(
                dialog.Index,
                dialog.Entries.Select(entry => new ConversationEntry(
                    entry.Key,
                    entry.LearnedKeywords,
                    entry.ScriptId,
                    entry.Text)).ToArray())).ToArray()),
            assets.Lines,
            assets.Keywords,
            assets.TextNumbers,
            header.Points.Select(point => (point.X, point.Y, point.Z)).ToArray(),
            actors,
            kinds,
            assets.Locations.Entries.Select(entry => entry.HeaderIndex ?? 0xFFFF).ToArray(),
            state.ObjectPool,
            cutscenes: assets.Cutscenes,
            actionBoxes: assets.KindActions.Select(kind =>
                (IReadOnlyList<HitBox>)kind.Actions.Select(action =>
                    new HitBox(action.BoxX0, action.BoxX1, action.BoxY0, action.BoxY1, action.Height)).ToArray()).ToArray(),
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings,
            pictures: assets.PictureOf,
            cover: assets.ComposeLocationCover(locationId));
    }
}
