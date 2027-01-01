using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Spells;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Tests;

public class StatusTests
{
    [Fact]
    public void Status_Sheet_FadesMainVolumeToTwoFAndBack()
    {
        GameSession session = LoadMorgue();
        session.TakeAudioCues();

        session.Tick(OpenStatus());
        session.WaitForPortraits();
        Assert.Contains(new AudioCue(AudioCueKind.FadeMainVolume, 0x2F), session.TakeAudioCues());

        session.Tick(Cancel());
        session.WaitForPortraits();
        Assert.Null(session.StatusView);
        Assert.Contains(new AudioCue(AudioCueKind.FadeMainVolume, 0x7F), session.TakeAudioCues());
    }

    [Fact]
    public void Status_Start_ShowsJakeSheetAndMenu()
    {
        GameSession session = LoadMorgue();

        session.Tick(OpenStatus());
        session.WaitForPortraits();

        Assert.NotNull(session.StatusView);
        Assert.Equal(StatusPage.Menu, session.StatusView.Page);
        Assert.Contains(session.StatusView.Sheet, row => row is { Label: "Body", Value: "3" });
        Assert.Contains(session.StatusView.Sheet, row => row.Value == "none");
        Assert.Equal(
            new[] { "Exit", "Items", "Magic", "Weapon", "Armor", "Skills", "Cyber" },
            session.StatusView.Menu);
        Assert.False(session.World.Pointer.IsOpen);
    }

    [Fact]
    public void Status_Magic_Empty_ReturnsToMenu()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 2));

        session.Tick(Confirm());

        Assert.Equal(StatusPage.Menu, session.StatusView?.Page);
        Assert.Equal(0, session.State.SelectedSpellScript);
    }

    [Fact]
    public void Status_Magic_SelectHeal_WritesSelectedSpell()
    {
        GameSession session = LoadMorgue();
        session.State.Jake.HealLevel = 1;
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 2));
        session.Tick(Confirm());

        Assert.Equal(StatusPage.Magic, session.StatusView?.Page);
        Assert.Equal("Heal lv1 (5)", session.StatusView?.Rows[1]);
        Assert.Equal(StatusPage.Magic, session.StatusView?.Page);

        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());

        Assert.Equal(StatusPage.Menu, session.StatusView?.Page);
        Assert.Equal((ushort)SpellId.Heal, session.State.SelectedSpell);
        Assert.Equal(SpellCatalog.JakeScript(SpellId.Heal), session.State.SelectedSpellScript);
        Assert.Equal(1, session.State.SelectedSpellLevel);
        Assert.Contains(session.StatusView!.Sheet, row => row.Value == "Heal");
    }

    [Fact]
    public void SpellGlove_AfterMagicSelect_OpensOverPlayer()
    {
        GameSession session = LoadMorgue();
        session.State.Jake.HealLevel = 1;
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 2));
        session.Tick(Confirm());
        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());
        session.Tick(Cancel());
        session.WaitForPortraits();

        session.Tick(OpenSpell());

        Assert.Equal(PointerKind.Spell, session.World.Pointer.Kind);
    }

    [Fact]
    public void Status_Items_NewGame_ListsMatchbox()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 1));

        session.Tick(Confirm());

        Assert.Equal(StatusPage.Inventory, session.StatusView?.Page);
        Assert.Contains("Matchbox", session.StatusView!.Rows);
    }

    [Fact]
    public void Inventory_ConfirmHeldRow_RunsActorScript()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenItems());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 1));

        session.Tick(Confirm());

        ChoiceMenuUi menu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        Assert.Equal(new[] { "Exit", "Examine" }, menu.Choices);
        Assert.Equal(StatusPage.Inventory, session.StatusView?.Page);

        ChooseAction(session, "Examine");
        Assert.Equal("The matchbox has a \"WASTELANDS club\" logo on the back.", session.Notice);
        FinishHeldItem(session);
        Assert.Equal(StatusPage.Inventory, session.StatusView?.Page);
        Assert.Contains("Matchbox", session.StatusView!.Rows);
    }

    [Fact]
    public void Inventory_ConfirmHeldRow_ExitReturnsToItems()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenItems());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());

        session.Tick(Confirm());

        Assert.Null(session.ChoiceMenu);
        Assert.Equal(StatusPage.Inventory, session.StatusView?.Page);
        Assert.Contains("Matchbox", session.StatusView!.Rows);
    }

    [Fact]
    public void Inventory_ConfirmHeldWeapon_UseEquipsWeapon()
    {
        GameSession session = LoadMorgue();
        HoldActor(session, 926);
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 3));
        session.Tick(Confirm());
        int row = IndexOfRow(session.StatusView!.Rows, "Beretta Pistol");
        session.Tick(Menu(delta: row));
        session.Tick(Confirm());
        ChooseAction(session, "Use");
        FinishHeldItem(session);
        session.Tick(Cancel());
        session.WaitForPortraits();

        Assert.Equal((ushort)(926 * 7), session.State.Inventory.Rows[0].WeaponObject);
        Assert.Equal(6, session.State.Inventory.Rows[0].WeaponKind);
        Assert.Equal(3, session.State.Inventory.Rows[0].WeaponDamage);
        Assert.Equal(1, session.State.Inventory.Rows[0].WeaponRange);
        session.Tick(Aim());
        Assert.Equal(PointerKind.Crosshair, session.World.Pointer.Kind);
    }

    [Fact]
    public void Inventory_ConfirmHeldArmor_UseWearsArmor()
    {
        GameSession session = LoadMorgue();
        HoldActor(session, 407);
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 4));
        session.Tick(Confirm());
        int row = IndexOfRow(session.StatusView!.Rows, "Leather Jacket");
        session.Tick(Menu(delta: row));
        session.Tick(Confirm());
        ChooseAction(session, "Use");
        FinishHeldItem(session);

        Assert.Equal((ushort)(407 * 7), session.State.Inventory.Rows[0].ArmorObject);
        Assert.Equal(1, session.State.Inventory.Rows[0].ArmorRating);
        Assert.Contains(session.StatusView!.Sheet, row => row is { Label: "Armor", Value: "1\bLeather Jacket" });
    }

    [Fact]
    public void Inventory_HeldWeaponActions_AreDrawnOverTheSheet()
    {
        GameSession session = LoadMorgue();
        ConfirmHeld(session, actor: 926, menuRow: 3);
        Assert.Equal(["Exit", "Give", "Use"], session.ChoiceMenu!.Choices);

        // The sheet is at cells (2,2), 30 by 26. Three actions are at (12,3), 11 by 5.
        AssertPaintedLater(session, sheet: (8, 7, 240, 208), above: (96, 23, 88, 40));
    }

    [Fact]
    public void Inventory_TooWeakForWeapon_NoticeStaysOverTheSheetUntilAButton()
    {
        GameSession session = LoadMorgue();
        Assert.Equal(3, session.State.Jake.Strength);
        ConfirmHeld(session, actor: 87, menuRow: 3);
        ChooseAction(session, "Use");

        // The script asks for 240 frames, but the count stands still until the button.
        for (int frame = 0; frame < 300; frame++)
        {
            session.Tick(Menu(delta: 0));
        }

        Assert.Equal("Not strong enough.", session.Notice);
        Assert.Null(session.State.Inventory.Rows[0].WeaponObject);
        WindowCells notice = session.Notices[0].Window;
        AssertPaintedLater(
            session,
            sheet: (8, 7, 240, 208),
            above: (notice.PixelX, notice.PixelY - 1, notice.PixelWidth, notice.PixelHeight));

        session.Tick(Confirm());

        Assert.Null(session.Notice);
        Assert.Null(session.ChoiceMenu);
        Assert.Equal(StatusPage.Inventory, session.StatusView?.Page);
        Assert.Contains("T-250 Shotgun", session.StatusView!.Rows);
    }

    [Fact]
    public void Status_Opening_ClosesEveryNotice()
    {
        GameSession session = ContentCompletionTests.LoadLocation(5);
        session.Tick(Menu(delta: 0));
        Assert.Equal("Grim Reaper Club.", session.Notice);

        session.Tick(OpenStatus());
        session.WaitForPortraits();

        Assert.NotNull(session.StatusView);
        Assert.Empty(session.Notices);
    }

    [Fact]
    public void Status_Weapon_EmptyFromStart_ReturnsToMenu()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 3));

        session.Tick(Confirm());

        Assert.Equal(StatusPage.Menu, session.StatusView?.Page);
    }

    [Fact]
    public void Status_Y_OpensItemsThenClosesOnExit()
    {
        GameSession session = LoadMorgue();

        session.Tick(OpenItems());
        session.WaitForPortraits();

        Assert.Equal(StatusPage.Inventory, session.StatusView?.Page);
        Assert.Equal("Exit", session.StatusView?.Rows[0]);
        Assert.Contains("Matchbox", session.StatusView!.Rows);

        session.Tick(Confirm());

        session.WaitForPortraits();
        Assert.Null(session.StatusView);
    }

    [Fact]
    public void Status_Skills_ListsNonzeroJakeSkills()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 5));
        session.Tick(Confirm());

        Assert.Equal(StatusPage.Skills, session.StatusView?.Page);
        Assert.Equal(["Firearms", "Computer"], session.StatusView!.Rows);
        Assert.Equal([1, 1], session.StatusView.SkillValues);
        Assert.Equal(new WindowCells(13, 12, 15, 4, WindowPalette.Menu), session.StatusView.PageWindow);
    }

    [Fact]
    public void Status_Skills_EveryNameEndsBeforeTheValuesAtColumn11()
    {
        GameAssets assets = GameAssets.Load();
        var runner = new Jake { Firearms = 1, UnarmedCombat = 2, ArmedCombat = 3, Computer = 4, Leadership = 5, Negotiation = 6 };

        IReadOnlyList<SkillRow> skills = StatusScreen.BuildSkills(RunnerCatalog.Record(0, runner), assets.Lines);

        Assert.Equal(11, WindowLayout.SkillValueColumn);
        Assert.Equal([1, 2, 3, 4, 5, 6], skills.Select(skill => skill.Value));
        Assert.All(skills, skill => Assert.InRange(
            skill.Name.Sum(ch => GameFont.WidthOf(ch, false, assets.Font.Widths)),
            1,
            WindowLayout.SkillValueColumn * 8));
    }

    [Theory]
    [InlineData(5, StatusPage.Skills)]
    [InlineData(6, StatusPage.Cyber)]
    public void Status_SkillsAndCyber_WaitForAButtonOtherThanStart(int row, StatusPage page)
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(row));
        Assert.False(session.WaitsForButton);

        session.Tick(Confirm());

        Assert.Equal(page, session.StatusView?.Page);
        Assert.True(session.WaitsForButton);

        session.Tick(Confirm());

        Assert.Equal(StatusPage.Menu, session.StatusView?.Page);
        Assert.Equal(0, session.StatusView?.Selection);
        Assert.False(session.WaitsForButton);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void Status_SelectOnAPage_ClosesStatusFromSkillsOnly(int row, bool staysOpen)
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(row));
        session.Tick(Confirm());

        session.Tick(Cancel());
        session.WaitForPortraits();

        Assert.Equal(staysOpen ? StatusPage.Menu : null, session.StatusView?.Page);
    }

    [Fact]
    public void Status_Cyber_JakeListsHeadComputerThenDatajack()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 6));
        session.Tick(Confirm());

        Assert.Equal(StatusPage.Cyber, session.StatusView?.Page);
        Assert.Equal(["Head computer", "Datajack"], session.StatusView!.Rows);
    }

    [Fact]
    public void Status_Select_ClosesScreen()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();

        session.Tick(Cancel());
        session.WaitForPortraits();

        Assert.Null(session.StatusView);
    }

    [Fact]
    public void InventoryList_HeldScalpel_AppearsUnderItems()
    {
        GameAssets assets = GameAssets.Load();
        byte[] pool = [.. assets.NewGameObjectPool];
        ActorRecord scalpel = assets.Actors[188];
        ObjectPool.SetHolder(pool, scalpel.Record!.Value, InventoryList.JakeObjectNumber);

        IReadOnlyList<InventoryChoice> items = InventoryList.Build(
            InventoryClass.Items,
            assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
            assets.Kinds.Select(kind => new KindDefinition(
                kind.Index,
                kind.Name,
                kind.Flags,
                new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
            pool,
            WorldFlags.NewGameProgress,
            InventoryList.JakeObjectNumber,
            assets.Lines);

        Assert.Contains(items, choice => choice.Actor == 188 && choice.Label == "Scalpel");
    }

    [Fact]
    public void InventoryList_WindowShowsSixRowsBesideTheMenu()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());

        Assert.Equal(new WindowCells(14, 15, 15, 8, WindowPalette.Menu), session.StatusView!.PageWindow);
        // The menu at (21,3), 8 by 9, stays open behind the list.
        AssertPaintedLater(session, sheet: (168, 23, 64, 72), above: (112, 119, 120, 64));
    }

    [Fact]
    public void InventoryList_Cursor_StopsAtBothEnds()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenItems());
        session.WaitForPortraits();
        int last = session.StatusView!.Rows.Count - 1;

        session.Tick(Menu(delta: -1));
        Assert.Equal(0, session.StatusView.Selection);

        for (int press = 0; press <= last + 1; press++)
        {
            session.Tick(Menu(delta: 1));
        }

        Assert.Equal(last, session.StatusView.Selection);
    }

    [Theory]
    [InlineData(0, "Slap Patch")]
    [InlineData(1, "Slap Patch")]
    [InlineData(2, "Slap Patch \b2")]
    public void InventoryList_Count_PrintsOnlyAboveOne(byte count, string label)
    {
        GameSession session = LoadMorgue();
        // The patch also stands in this room. Its script must start before Jake has it.
        session.Tick(Menu(delta: 0));
        HoldActor(session, 131);
        int record = GameAssets.Load().Actors[131].Record!.Value;
        ObjectPool.SetCount(session.ObjectPoolBytes, record, count);

        session.Tick(OpenItems());
        session.WaitForPortraits();

        Assert.Contains(label, session.StatusView!.Rows);
    }

    [Fact]
    public void InventoryList_Order_IsLastActorFirst()
    {
        GameSession session = LoadMorgue();
        session.Tick(Menu(delta: 0));
        HoldActor(session, 131);
        HoldActor(session, 433);

        session.Tick(OpenItems());
        session.WaitForPortraits();

        string[] names = session.StatusView!.Rows.Select(row => row.TrimEnd(' ', '0', '1', '2')).ToArray();
        Assert.Equal(["Exit", "Iced Tea", "Matchbox", "Slap Patch"], names);
    }

    [Fact]
    public void Inventory_ItemThatClosesStatus_GoesOnAsARoomScript()
    {
        GameSession session = LoadMorgue();
        HoldActor(session, 138);
        session.Tick(OpenItems());
        session.WaitForPortraits();
        session.Tick(Menu(delta: IndexOfRow(session.StatusView!.Rows, "Shades")));
        session.Tick(Confirm());
        ChooseAction(session, "Use");
        session.WaitForPortraits();

        // Script 403 closes status, then waits one frame before it puts the shades on.
        Assert.Null(session.StatusView);
        Assert.False(session.State.Jake.AlternatePortrait);

        // The sheet can open during that wait, and its cursor answers at once.
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 1));
        Assert.Equal(1, session.StatusView?.Selection);
    }

    [Fact]
    public void Status_Cyber_SelectReturnsToMenu()
    {
        GameSession session = LoadMorgue();
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(delta: 6));
        session.Tick(Confirm());
        Assert.Equal(new WindowCells(17, 16, 12, 4, WindowPalette.Menu), session.StatusView!.PageWindow);

        session.Tick(Cancel());

        Assert.Equal(StatusPage.Menu, session.StatusView?.Page);
    }

    private static GameSession LoadMorgue()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        var world = new Overworld(
            GameState.NewGameLocationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            WalkCollisionTests.Build(assets, GameState.NewGameLocationId, assets.Morgue),
            box,
            objects: ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
                assets.Kinds.Select(kind => new KindDefinition(
                    kind.Index,
                    kind.Name,
                    kind.Flags,
                    new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
                assets.NewGameObjectPool,
                WorldFlags.NewGameProgress,
                spawn.X,
                spawn.Y,
                spawn.Z));
        return new GameSession(
            GameState.CreateNewGame(),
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
            assets.Actors.Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray(),
            assets.Kinds.Select(kind => new KindDefinition(
                kind.Index,
                kind.Name,
                kind.Flags,
                new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray(),
            assets.Locations.Entries.Select(entry => entry.HeaderIndex ?? 0xFFFF).ToArray(),
            assets.NewGameObjectPool,
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }

    private static SessionInput OpenStatus() =>
        new(WalkInput.None, PointerInput.None, false, false, 0, OpenStatus: true);

    private static SessionInput OpenItems() =>
        new(WalkInput.None, PointerInput.None, false, false, 0, OpenItems: true);

    private static SessionInput OpenSpell() =>
        new(WalkInput.None, new PointerInput(false, 0, 0, false, OpenSpell: true), false, false, 0);

    private static SessionInput Menu(int delta) =>
        new(WalkInput.None, PointerInput.None, false, false, delta);

    private static SessionInput Confirm() =>
        new(WalkInput.None, PointerInput.None, true, false, 0);

    private static SessionInput Cancel() =>
        new(WalkInput.None, PointerInput.None, false, true, 0);

    private static SessionInput Aim() =>
        new(WalkInput.None, new PointerInput(false, 0, 0, false, OpenCrosshair: true), false, false, 0);

    private static void HoldActor(GameSession session, int actor)
    {
        GameAssets assets = GameAssets.Load();
        ActorRecord held = assets.Actors[actor];
        ObjectPool.SetHolder(session.ObjectPoolBytes, held.Record!.Value, InventoryList.JakeObjectNumber);
    }

    private static void ConfirmHeld(GameSession session, int actor, int menuRow)
    {
        HoldActor(session, actor);
        session.Tick(OpenStatus());
        session.WaitForPortraits();
        session.Tick(Menu(menuRow));
        session.Tick(Confirm());
        session.Tick(Menu(delta: 1));
        session.Tick(Confirm());
    }

    private static void AssertPaintedLater(
        GameSession session,
        (int X, int Y, int Width, int Height) sheet,
        (int X, int Y, int Width, int Height) above)
    {
        var fills = new List<(int, int, int, int)>();
        new OverlayPainter(GameAssets.Load(), (x, y, width, height, _) => fills.Add((x, y, width, height))).Draw(session);
        int sheetAt = fills.IndexOf(sheet);
        Assert.True(sheetAt >= 0);
        Assert.True(fills.IndexOf(above) > sheetAt);
    }

    private static int IndexOfRow(IReadOnlyList<string> rows, string label)
    {
        int index = rows.ToList().FindIndex(row => row.StartsWith(label, StringComparison.Ordinal));
        Assert.True(index >= 0);
        return index;
    }

    private static void ChooseAction(GameSession session, string label)
    {
        ChoiceMenuUi menu = Assert.IsType<ChoiceMenuUi>(session.ChoiceMenu);
        int index = menu.Choices.ToList().FindIndex(choice => choice == label);
        Assert.True(index >= 0);
        if (index != 0)
        {
            session.Tick(Menu(delta: index));
        }

        session.Tick(Confirm());
    }

    private static void FinishHeldItem(GameSession session)
    {
        for (int frame = 0; frame < 8 && session.ChoiceMenu is not null; frame++)
        {
            session.Tick(Confirm());
        }

        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
    }
}
