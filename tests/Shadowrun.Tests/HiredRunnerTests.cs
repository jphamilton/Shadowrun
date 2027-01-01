using Shadowrun.Assets;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Inventory;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Spells;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class HiredRunnerTests
{
    private const ushort Gunman = 0x1458;
    private const ushort Decker = 0x0D2E;
    private const ushort Mage = 0x1B6D;
    private const int MageIndex = 6;
    private const int PowerballRow = 1;
    private const int HealRow = 2;
    private const int InvisibilityRow = 3;
    private const int ArmorRow = 4;
    private const int SpiritRow = 5;
    private const int FreezeRow = 6;
    private const byte HiredFlag = 0x80;
    private const int ObjectNumberTable = 0x1683;
    private const int RecordTable = 0x169D;
    private const int PortraitTable = 0x16D1;
    private const int DatajackTable = 0x16EB;
    private const int RecordBytes = 18;
    private const int UnreadByte = 3;

    [Fact]
    public void ActionStarted_OnlyAnObjectThatNeverActedReportsIt()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject runner = AddRunner(session, Gunman);
        ScriptTask task = Caller(session);

        Assert.Equal(0xFFFF, session.CallNative(0x6E, [(ushort)runner.Slot], task));
        session.CallNative(0xD0, [(ushort)runner.Slot, 0], task);
        Assert.Equal(0, session.CallNative(0x6E, [(ushort)runner.Slot], task));
        runner.AnimationDone = true;
        Assert.Equal(0, session.CallNative(0x6E, [(ushort)runner.Slot], task));
    }

    [Fact]
    public void TargetOrder_ReturnsTheSlotUnderTheGloveOutOfReach()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject dude = SpellCastTests.PlaceFightingDude(session);
        dude.FineX = session.World.FineX - 80;
        dude.FineY = session.World.FineY - 80;
        dude.FineZ = session.World.FineZ;
        ScriptTask task = Caller(session);
        session.CallNative(0xD0, [(ushort)dude.Slot, 0], task);

        session.CallNative(0xA5, [0], task);
        Assert.Equal(PointerKind.Action, session.World.Pointer.Kind);
        session.Tick(PointAt(session, dude, PointerKind.Action));

        Assert.Equal(dude.Slot, task.Result);
        Assert.False(session.ItemUseTargeting);
        Assert.Null(session.Notice);
    }

    [Fact]
    public void UseOn_ObjectWithoutAnActor_GivesTheAnswerForNoTarget()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject dude = PlaceEnemyBesideJake(session);
        ScriptTask task = Caller(session);
        session.CallNative(0xD0, [(ushort)dude.Slot, 0], task);
        Assert.True(dude.ActorOffset < 0);

        session.CallNative(0xD7, [], task);
        session.Tick(PointAt(session, dude, PointerKind.Action));

        Assert.Null(session.Notice);
        Assert.Equal(0xFFFF, task.Result);
    }

    [Fact]
    public void TargetOrder_EmptyGround_ReturnsNoTarget()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        ScriptTask task = Caller(session);

        session.CallNative(0xA5, [0], task);
        session.Tick(Point(EmptyPixel(session, PointerKind.Action)));

        Assert.Equal(0xFFFF, task.Result);
    }

    [Fact]
    public void OrderPrompt_StopsTheWorldUntilThePlayerPoints()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        ScriptTask waiting = session.StartScript(0, [], 0);
        session.CallNative(0x9E, [1, 5], waiting);
        waiting.Waiting = true;
        ScriptTask task = Caller(session);

        session.CallNative(0xA5, [0], task);
        for (int frame = 0; frame < 10; frame++)
        {
            session.Tick(Idle());
        }

        Assert.True(waiting.Waiting);
        Assert.Equal(5, waiting.WaitFrames);
    }

    [Fact]
    public void MoveOrder_WalksToTheSpotUnderTheGlove()
    {
        Assert.Equal((3136, 2080), PointerHit.GroundPoint(120, 100, 64, 0, 0));

        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject runner = AddRunner(session, Gunman);
        ScriptTask task = Caller(session);

        session.CallNative(0xA7, [(ushort)runner.Slot], task);
        session.Tick(Point((140, 90)));

        Assert.False(session.ItemUseTargeting);
        Assert.True(runner.Motion);
        Assert.Equal(0, runner.MotionMode);
        Assert.Equal(
            PointerHit.GroundPoint(140, 90, runner.FineZ, session.World.Camera.X, session.World.Camera.Y),
            (runner.DestFineX, runner.DestFineY));
    }

    [Fact]
    public void RunnersLeavingJake_FanOutByPartyPlace()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        ScriptTask task = Caller(session);
        int room = session.World.Facing;
        PlacedObject[] runners =
        [
            AddRunner(session, Gunman),
            AddRunner(session, Mage),
            AddRunner(session, 0x098B)
        ];

        foreach (PlacedObject runner in runners)
        {
            session.CallNative(0x1A, [(ushort)runner.Slot], task);
        }

        // New game faces 2. Only the second and third members turn off that line.
        Assert.Equal(2, room);
        Assert.Equal([3, 1, 2], runners.Select(runner => runner.Facing));
        Assert.Equal([(4, -4), (4, 4), (4, 0)], runners.Select(runner => (runner.VelX, runner.VelY)));
    }

    [RequiresRomFact]
    public void RunnerRecords_UsaRom_MatchTheCatalog()
    {
        byte[] rom = UsaRom.LoadLocal();
        for (int runner = 1; runner < RunnerCatalog.Count; runner++)
        {
            Assert.Equal(RunnerCatalog.ObjectNumbers[runner], RomWord(rom, ObjectNumberTable, runner));
            Assert.Equal(RunnerCatalog.PortraitDialogs[runner], RomWord(rom, PortraitTable, runner));
            Assert.Equal(RunnerCatalog.HasDatajack[runner], RomWord(rom, DatajackTable, runner) != 0);

            int start = RomWord(rom, RecordTable, runner) & 0x7FFF;
            byte[] stored = rom[start..(start + RecordBytes)];
            RunnerRecord record = RunnerCatalog.Record(runner, Jake.CreateNewGame());
            byte[] read =
            [
                record.Body, record.Magic, record.Strength, stored[UnreadByte], record.Charisma, record.MaxHealth,
                record.Firearms, record.UnarmedCombat, record.ArmedCombat,
                record.Computer, record.Leadership, record.Negotiation,
                .. record.SpellLevels
            ];
            Assert.Equal(stored, read);
        }
    }

    [Fact]
    public void RunnerRecords_NewGame_StartsEveryRunnerAtFullHealthAndMagic()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        int[] maxHealth = [60, 30, 60, 70, 50, 70, 50, 100, 30, 30, 40, 30];
        int[] magicPoints = [80, 0, 0, 0, 0, 200, 170, 0, 40, 0, 0, 50];
        IReadOnlyList<byte> starting = PartyInventory.CreateNewGame().MagicPoints;

        for (int runner = 1; runner < RunnerCatalog.Count; runner++)
        {
            int record = GameAssets.Load().Actors[RunnerCatalog.ObjectNumbers[runner] / 7].Record!.Value;
            Assert.Equal(maxHealth[runner - 1], RunnerCatalog.MaxHealth(runner));
            Assert.Equal(maxHealth[runner - 1], ObjectPool.GetHealth(session.ObjectPoolBytes, record));
            Assert.Equal(magicPoints[runner - 1], RunnerCatalog.MagicPointMaximum(runner, jakeMagic: 0));
            Assert.Equal(magicPoints[runner - 1], starting[runner]);
        }
    }

    [Fact]
    public void RunnerSheet_ShowsTheRunnersOwnRecord()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject runner = AddRunner(session, Mage, health: 41);
        session.State.Inventory.SetMagicPoints(MageIndex, 33);
        ScriptTask task = Caller(session);

        session.CallNative(0xAF, [(ushort)runner.Slot], task);
        session.WaitForPortraits();

        StatusUi sheet = session.StatusView!;
        Assert.Equal(0x64, sheet.PortraitDialog);
        Assert.Equal(["7", "20", "1", "6", "41\b/\b70", "33\b/\b200"], sheet.Sheet.Take(6).Select(row => row.Value));
        Assert.Equal(8, sheet.Sheet.Count);
        Assert.DoesNotContain(sheet.Sheet, row => row.Label == "Karma");
        Assert.Equal(["Exit", "Items", "Magic", "Weapon", "Armor", "Skills", "Cyber"], sheet.Menu);
        Assert.Equal(runner.Slot, session.LoadState(0x1F78, word: true));
        Assert.Equal(1, session.CallNative(0x0F, [(ushort)runner.Slot], task));
    }

    [Fact]
    public void RunnerSheet_MagicListDoesNotArmJakesSpell()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject runner = AddRunner(session, Mage);
        session.CallNative(0xAF, [(ushort)runner.Slot], Caller(session));
        session.WaitForPortraits();

        session.Tick(MenuMove(2));
        session.Tick(Confirm());
        Assert.Equal(7, session.StatusView!.Rows.Count);
        session.Tick(MenuMove(1));
        session.Tick(Confirm());

        Assert.Equal(StatusPage.Menu, session.StatusView!.Page);
        Assert.Null(session.State.SelectedSpell);
    }

    [Theory]
    [InlineData(Decker, true)]
    [InlineData(Mage, false)]
    public void RunnerSheet_CyberListsOnlyADatajack(ushort objectNumber, bool datajack)
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject runner = AddRunner(session, objectNumber);
        session.CallNative(0xAF, [(ushort)runner.Slot], Caller(session));
        session.WaitForPortraits();

        session.Tick(MenuMove(6));
        session.Tick(Confirm());

        Assert.Equal(datajack ? StatusPage.Cyber : StatusPage.Menu, session.StatusView!.Page);
        if (datajack)
        {
            Assert.Equal(["Datajack"], session.StatusView.Rows);
        }
    }

    [Fact]
    public void RunnerSheet_ObjectOutsideTheParty_OpensJakes()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject dude = SpellCastTests.PlaceFightingDude(session);

        session.CallNative(0xAF, [(ushort)dude.Slot], Caller(session));
        session.WaitForPortraits();

        Assert.Equal(StatusScreen.JakeSheetRows, session.StatusView!.Sheet.Count);
        Assert.Equal(0x4B, session.StatusView.PortraitDialog);
    }

    [Fact]
    public void CastOrder_HealOnJake_SpendsTheRunnersMagicPoints()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        session.State.Jake.MaxHealth = 100;
        ObjectPool.SetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord, 10);
        ScriptTask task = OrderSpell(session, HealRow);
        PlacedObject jake = session.World.Objects[0];

        Assert.Equal(PointerKind.Spell, session.World.Pointer.Kind);
        Assert.True(task.Waiting);
        Assert.Equal(192, session.State.Inventory.MagicPoints[MageIndex]);
        session.Tick(PointAt(session, jake, PointerKind.Spell));

        Assert.False(session.ItemUseTargeting);
        Assert.Equal(jake.Slot, session.LoadState(0x1FEE, word: true));
        Assert.Equal(192, session.State.Inventory.MagicPoints[MageIndex]);
        Assert.Equal(70, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void CastOrder_EmptyGround_GivesTheMagicPointsBack(int row)
    {
        GameSession session = SpellCastTests.LoadMorgue();
        OrderSpell(session, row);
        Assert.True(session.State.Inventory.MagicPoints[MageIndex] < 200);

        session.Tick(Point(EmptyPixel(session, PointerKind.Spell)));

        Assert.Equal(0xFFFF, session.LoadState(0x1FEE, word: true));
        Assert.Equal(200, session.State.Inventory.MagicPoints[MageIndex]);
        Assert.False(session.ItemUseTargeting);
    }

    [Fact]
    public void CastOrder_SummonSpirit_NeedsNoTarget()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        StartFight(session, PlaceEnemyBesideJake(session));
        ScriptTask task = OrderSpell(session, 5);

        Assert.False(session.ItemUseTargeting);
        Assert.False(task.Waiting);
        Assert.Equal(184, session.State.Inventory.MagicPoints[MageIndex]);
    }

    [Fact]
    public void CastOrder_ObjectThatCannotBeHit_KeepsTheGloveOpen()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        OrderSpell(session, HealRow);
        PlacedObject jake = session.World.Objects[0];
        jake.Flags = (ushort)(jake.Flags & ~CombatMath.HittableFlag);

        session.Tick(PointAt(session, jake, PointerKind.Spell));

        Assert.True(session.ItemUseTargeting);
    }

    [Fact]
    public void CastOrder_RunnerWithoutSpells_ReturnsAtOnce()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject runner = AddRunner(session, Gunman);
        ScriptTask task = Caller(session);

        session.CallNative(0x01, [(ushort)runner.Slot], task);

        Assert.Null(session.ChoiceMenu);
        Assert.False(task.Waiting);
    }

    [Theory]
    [InlineData(0x0A4F)]
    [InlineData(0x0D2E)]
    [InlineData(0x1458)]
    [InlineData(0x079A)]
    [InlineData(0x089D)]
    [InlineData(0x1B6D)]
    [InlineData(0x0B52)]
    [InlineData(0x15D2)]
    [InlineData(0x0BA6)]
    [InlineData(0x078C)]
    [InlineData(0x0B3D)]
    [InlineData(0x098B)]
    public void HiredRunner_FightsWithoutOrdersUntilTheEnemyFalls(int objectNumber)
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 0));
        PlacedObject dude = PlaceEnemyBesideJake(session);
        StartFight(session, dude);
        PlacedObject runner = AddRunner(session, (ushort)objectNumber);
        session.State.Inventory.SetWeapon(RunnerCatalog.IndexOf((ushort)objectNumber), 0x0142, 6, 6, 1);
        session.StartObjectScript(runner);

        for (int frame = 0; frame < 1500 && ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value) > 0; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal(0, ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value));
    }

    [Theory]
    [InlineData(ActionId.MoveTo)]
    [InlineData(ActionId.Target)]
    [InlineData(ActionId.Examine)]
    [InlineData(ActionId.CastSpell)]
    public void HiredRunner_TakesEveryOrderDuringAFight(ActionId order)
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 0));
        PlacedObject dude = PlaceEnemyBesideJake(session);
        StartFight(session, dude);
        PlacedObject runner = AddRunner(session, Mage);
        session.State.Inventory.SetMagicPoints(MageIndex, 200);
        session.StartObjectScript(runner);

        Assert.True(GiveOrder(session, runner, order));
        int magic = session.State.Inventory.MagicPoints[MageIndex];
        (int destX, int destY) = (0, 0);
        switch (order)
        {
            case ActionId.Examine:
                Assert.Equal(MageIndex, session.StatusView!.Runner);
                session.WaitForPortraits();
                session.Tick(Confirm());
                break;
            case ActionId.CastSpell:
                session.Tick(MenuMove(HealRow));
                session.Tick(Confirm());
                session.Tick(PointAt(session, session.World.Objects[0], PointerKind.Spell));
                Assert.Equal(magic - 8, session.State.Inventory.MagicPoints[MageIndex]);
                break;
            case ActionId.MoveTo:
                session.Tick(Point((session.World.Pointer.PixelX + 12, session.World.Pointer.PixelY)));
                (destX, destY) = (runner.DestFineX, runner.DestFineY);
                Assert.True(Math.Abs(destX - runner.FineX) + Math.Abs(destY - runner.FineY) > 2 * ActorMotion.ArriveDistance);
                break;
            default:
                session.Tick(PointAt(session, dude, PointerKind.Action));
                break;
        }

        for (int frame = 0; frame < 90; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Null(session.StatusView);
        Assert.False(session.ItemUseTargeting);
        Assert.False(runner.Removed);
        if (order == ActionId.MoveTo)
        {
            Assert.InRange(Math.Abs(destX - runner.FineX), 0, ActorMotion.ArriveDistance);
            Assert.InRange(Math.Abs(destY - runner.FineY), 0, ActorMotion.ArriveDistance);
        }
    }

    /// <summary>Opens the runner's action menu, picks an order, and waits until the order asks for its answer.</summary>
    private static bool GiveOrder(GameSession session, PlacedObject runner, ActionId order)
    {
        bool given = false;
        bool seen = false;
        for (int frame = 0; frame < 600 && !seen; frame++)
        {
            if (session.Menu is ActionMenuUi menu)
            {
                int row = menu.Choices.ToList().FindIndex(choice => choice.Action == order);
                Assert.True(row > 0);
                session.Tick(MenuMove(row));
                session.Tick(Confirm());
                given = true;
            }
            else if (given || !runner.ActionActive)
            {
                session.Tick(Idle());
            }
            else if (!session.World.Pointer.IsOpen)
            {
                session.Tick(new SessionInput(WalkInput.None, new PointerInput(false, 0, 0, true), false, false, 0));
            }
            else
            {
                session.Tick(PointAt(session, runner, PointerKind.Action));
            }

            seen = order switch
            {
                ActionId.Examine => session.StatusView is not null,
                ActionId.CastSpell => session.ChoiceMenu is not null,
                _ => session.ItemUseTargeting
            };
        }

        return seen;
    }

    [Fact]
    public void MoveOrder_EndsWhenTheRunnerIsBlocked()
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 0));
        StartFight(session, PlaceEnemyBesideJake(session));
        PlacedObject runner = AddRunner(session, Mage);
        session.StartObjectScript(runner);
        Assert.True(GiveOrder(session, runner, ActionId.MoveTo));

        // A spot far outside the room, so a wall is always in the way.
        session.Tick(Point((session.World.Pointer.PixelX + 12, session.World.Pointer.PixelY)));
        runner.DestFineX = 1;
        runner.DestFineY = 1;
        int blockedFrames = 0;
        for (int frame = 0; frame < 600 && runner.Motion; frame++)
        {
            session.Tick(Idle());
            blockedFrames += runner.Blocked ? 1 : 0;
        }

        // The script looks every 15 frames.
        Assert.False(runner.Motion);
        Assert.InRange(blockedFrames, 1, 16);
        Assert.True(runner.FineX + runner.FineY > ActorMotion.ArriveDistance);
    }

    [Fact]
    public void CastOrder_Armor_AddsThirtyArmourForThreeHundredFramesALevel()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject jake = session.World.Objects[0];
        int armour = jake.Armour;
        int level = CastAt(session, ArmorRow, jake);

        Assert.Equal(armour + 30, jake.Armour);
        Assert.Equal(1, session.LoadState(0x1D8B, word: false));
        int frames = FramesUntil(session, () => jake.Armour == armour, level * 300 + 120);

        Assert.InRange(frames, level * 300, level * 300 + 60);
        Assert.Equal(0, session.LoadState(0x1D8B, word: false));
    }

    [Fact]
    public void CastOrder_Invisibility_HidesTheTargetForThreeHundredFramesALevel()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject jake = session.World.Objects[0];
        int level = CastAt(session, InvisibilityRow, jake);

        Assert.Equal(0x1000, jake.Flags & 0x1000);
        int frames = FramesUntil(session, () => (jake.Flags & 0x1000) == 0, level * 300 + 60);

        Assert.InRange(frames, level * 300 - 2, level * 300 + 2);
    }

    [Fact]
    public void CastOrder_Freeze_HaltsAFighterForThreeHundredFramesALevel()
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 0));
        PlacedObject dude = PlaceEnemyBesideJake(session);
        StartFight(session, dude);
        int level = CastAt(session, FreezeRow, dude);

        Assert.True(dude.Halted);
        int frames = FramesUntil(session, () => !dude.Halted, level * 300 + 60);

        Assert.InRange(frames, level * 300 - 4, level * 300 + 4);
        Assert.Equal(0, session.LoadState(0x1D8C, word: false));
    }

    [Fact]
    public void CastOrder_Powerball_BlastsTheTarget()
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 0));
        PlacedObject dude = PlaceEnemyBesideJake(session);
        StartFight(session, dude);
        int health = ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value);
        CastAt(session, PowerballRow, dude);

        FramesUntil(session, () => ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value) < health, 60);

        // The draw is 0, so the blast takes one point.
        Assert.Equal(health - 1, ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value));
    }

    [Fact]
    public void CastOrder_SummonSpirit_ShootsTheFighterAndLeaves()
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 0));
        PlacedObject dude = PlaceEnemyBesideJake(session);
        StartFight(session, dude);
        int health = ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value);
        OrderSpell(session, SpiritRow);
        Assert.Equal(1, session.LoadState(0x1D8D, word: false));
        PlacedObject spirit = session.World.Objects.Single(obj => obj.Kind == 0xC4 && !obj.Removed);

        FramesUntil(session, () => session.LoadState(0x1D8D, word: false) == 0, 400);

        Assert.True(spirit.Removed);
        Assert.Equal(health - 1, ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value));
    }

    [Theory]
    [InlineData(0xFF, 4)]
    [InlineData(1, 12)]
    public void SpiritShot_BonusTwoFiftyFive_HitsOnTheWorstDraw(int bonus, int remaining)
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 7));
        PlacedObject dude = PlaceEnemyBesideJake(session);
        ScriptTask task = Caller(session);

        session.CallNative(0x10, [0, (ushort)dude.Slot, (ushort)bonus, 0, 8, 0], task);

        Assert.Equal(remaining, ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value));
    }

    /// <summary>Orders a spell with a cost of 4 plus its level, points at the target, and returns the level.</summary>
    private static int CastAt(GameSession session, int row, PlacedObject target)
    {
        OrderSpell(session, row);
        int level = 200 - session.State.Inventory.MagicPoints[MageIndex] - 4;
        session.Tick(PointAt(session, target, PointerKind.Spell));
        session.Tick(Idle());
        return level;
    }

    private static int FramesUntil(GameSession session, Func<bool> done, int limit)
    {
        for (int frame = 1; frame <= limit; frame++)
        {
            session.Tick(Idle());
            if (done())
            {
                return frame;
            }
        }

        throw new InvalidOperationException($"Nothing happened in {limit} frames.");
    }

    private static ScriptTask OrderSpell(GameSession session, int row)
    {
        PlacedObject runner = AddRunner(session, Mage);
        session.State.Inventory.SetMagicPoints(MageIndex, 200);
        ScriptTask task = Caller(session);
        session.CallNative(0x01, [(ushort)runner.Slot], task);
        Assert.Equal(7, session.ChoiceMenu!.Choices.Count);
        session.Tick(MenuMove(row));
        session.Tick(Confirm());
        return task;
    }

    /// <summary>A script that only waits for an answer. It never runs its own bytecode.</summary>
    private static ScriptTask Caller(GameSession session)
    {
        ScriptTask task = session.StartScript(0, [], 0);
        task.Ended = true;
        return task;
    }

    private static PlacedObject PlaceEnemyBesideJake(GameSession session)
    {
        PlacedObject dude = SpellCastTests.PlaceFightingDude(session);
        dude.FineX = session.World.FineX;
        // The Slab stands on the other side and would cover the enemy from the pointer.
        dude.FineY = session.World.FineY - 120;
        dude.FineZ = session.World.FineZ;
        return dude;
    }

    /// <summary>The morgue locks encounters on its first frames, and hired runners leave a locked room.</summary>
    private static void StartFight(GameSession session, PlacedObject dude)
    {
        for (int frame = 0; frame < 3; frame++)
        {
            session.Tick(Idle());
        }

        session.StoreState(0x1D87, 0, word: true);
        ScriptTask task = Caller(session);
        session.CallNative(0xD0, [(ushort)dude.Slot, 0], task);
        session.CallNative(0xAB, [(ushort)dude.Slot], task);
    }

    [Fact]
    public void PartySheet_ListsHealthAndMagicPointsOfEveryMember()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        AddRunner(session, Mage, health: 45);
        AddRunner(session, Gunman, health: 60);
        session.State.Inventory.SetMagicPoints(MageIndex, 150);
        session.StoreState(0x1D87, 0, word: true);

        PartyUi sheet = OpenPartySheet(session);

        Assert.Equal("PARTY STATUS\b\bSTAMINA\b\b\b\bSPELL PTS", sheet.Heading);
        Assert.Equal(new WindowCells(1, 1, 30, 7, WindowPalette.Menu), sheet.Window);
        Assert.Equal(["Jake", "Akimi", "Norbert"], sheet.Rows.Select(row => row.Name));
        Assert.Equal(session.State.Jake.MaxHealth, sheet.Rows[0].HealthMaximum);
        Assert.Equal(new PartySheetRow("Akimi", 45, 70, 150, 200), sheet.Rows[1]);
        Assert.Equal(60, sheet.Rows[2].HealthMaximum);
        Assert.Equal(0, sheet.Rows[2].MagicPointMaximum);
    }

    [Fact]
    public void PartySheet_ListsOnlyJakeWhileEncountersAreLocked()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        AddRunner(session, Mage);
        session.StoreState(0x1D87, 0xFFFF, word: true);

        PartyUi sheet = OpenPartySheet(session);

        Assert.Equal("Jake", Assert.Single(sheet.Rows).Name);
        Assert.Equal(5, sheet.Window.Rows);
    }

    [Fact]
    public void NameTag_ShowsThePersonalNameOfAPartyMemberOnly()
    {
        GameSession session = SpellCastTests.LoadMorgue();
        PlacedObject runner = AddRunner(session, Gunman);
        Assert.Equal("Norbert", session.NameTag(runner));

        runner.Flags = (ushort)(runner.Flags & ~1);
        Assert.Equal("Dwarf", session.NameTag(runner));
    }

    private static PartyUi OpenPartySheet(GameSession session)
    {
        session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, OpenParty: true));
        return session.PartyView!;
    }

    [Fact]
    public void FightTarget_NeedsAFighterOnScreen()
    {
        GameSession session = SpellCastTests.LoadMorgue(new GameRandom(() => 0));
        PlacedObject dude = PlaceEnemyBesideJake(session);
        ScriptTask task = Caller(session);
        Assert.Equal(0, session.CallNative(0x59, [], task));

        StartFight(session, dude);
        Assert.Equal(0xFFFF, session.CallNative(0x59, [], task));
        Assert.Equal(4, session.CallNative(0x92, [(ushort)dude.Slot], task) & 4);
        dude.OnScreen = false;
        Assert.Equal(0, session.CallNative(0x59, [], task));
    }

    private static PlacedObject AddRunner(GameSession session, ushort objectNumber, byte health = 30)
    {
        GameAssets assets = GameAssets.Load();
        int actorIndex = objectNumber / 7;
        var actor = assets.Actors[actorIndex];
        KindRecord kind = assets.Kinds[actor.Kind];
        if (session.State.Party.Members.Count == 0)
        {
            session.State.Party.ResetToJake();
        }

        var member = new HiredMember(objectNumber, actor.Kind, fightsLeft: 40);
        Assert.True(session.State.Party.TryHire(member));
        var runner = new PlacedObject(
            session.World.Objects.Count,
            actorIndex,
            kind.Index,
            kind.Name,
            session.World.FineX,
            session.World.FineY,
            session.World.FineZ,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight),
            actor.Record,
            actor.Script,
            (ushort)(kind.Flags | SolidObject.RunnerClass))
        {
            OnScreen = true
        };
        member.Slot = runner.Slot;
        ObjectPool.SetHealth(session.ObjectPoolBytes, actor.Record!.Value, health);
        session.World.Objects.Add(runner);
        ObjectPool.SetFlags(session.ObjectPoolBytes, actor.Record!.Value, (byte)(ObjectPool.GetFlags(session.ObjectPoolBytes, actor.Record!.Value) | HiredFlag));
        return runner;
    }

    private static int RomWord(byte[] rom, int table, int index) =>
        rom[table + index * 2] | (rom[table + index * 2 + 1] << 8);

    private static SessionInput PointAt(GameSession session, PlacedObject target, PointerKind kind) =>
        Point(SpellCastTests.FindHitPixel(session.World, target, kind));

    private static SessionInput Point((int X, int Y) pixel) =>
        new(WalkInput.None, new PointerInput(true, pixel.X, pixel.Y, false, Activate: true), false, false, 0);

    private static (int X, int Y) EmptyPixel(GameSession session, PointerKind kind)
    {
        for (int y = ActionPointer.MinPixelY; y <= ActionPointer.MaxPixelY; y++)
        {
            if (PointerHit.Find(session.World.ObjectOrder.BackToFront, 5, y, session.World.Camera.X, session.World.Camera.Y, kind) is null)
            {
                return (5, y);
            }
        }

        throw new InvalidOperationException("No empty pixel.");
    }

    private static SessionInput MenuMove(int delta) => new(WalkInput.None, PointerInput.None, false, false, delta);
    private static SessionInput Confirm() => new(WalkInput.None, PointerInput.None, true, false, 0);
    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
