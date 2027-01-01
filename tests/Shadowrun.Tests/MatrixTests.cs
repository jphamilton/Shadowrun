using Shadowrun.Assets;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.Matrix;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Matrix;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class MatrixTests
{
    private const ushort Spatter = 0x0A4F;
    private const ushort Norbert = 0x1458;
    private const ushort Jetboy = 0x0D2E;
    private const ushort Steelflight = 0x15D2;

    [Fact]
    public void Matrix_Assets_HaveSeventeenSystemsAndLoginTexts()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(17, assets.Matrix.Systems.Count);
        Assert.Equal(MatrixRom.TextCount, assets.Matrix.Texts.Count);
        Assert.Equal(10, assets.Matrix.Systems[0].StartColumn);
        Assert.Equal(13, assets.Matrix.Systems[0].StartRow);
        Assert.Equal(0x59, assets.Matrix.Systems[0].Tiles[13 * 32 + 10]);
        Assert.Equal("\u0002\u0004ATTACKED BY IC\u0004", assets.Matrix.Texts[1]);
        Assert.Equal("\u0003\u0004\u0004JACKED OUT..\u0004\u0004", assets.Matrix.Texts[6]);
        Assert.Equal([0, 17, 18, 20, 19, 21], assets.Matrix.LoginTexts);
        Assert.Equal(AssetPaths.MatrixRelativePath, assets.Manifest.Files.Matrix);
    }

    [Fact]
    public void Matrix_AiComputer_RunsSystemSixteenAndItsLastNodeGivesDataBit80()
    {
        // Every draw is 0, so each fight is won.
        var engine = new MatrixEngine(LoadCatalog(), new GameRandom(() => 0));
        engine.Start(new MatrixRequest(16, 160, 0, 3, ComputerSkill: 5, Health: 140));
        RunToGrid(engine);

        Assert.Equal((15, 28), (engine.PersonaX >> 4, engine.PersonaY >> 4));
        Assert.Equal(0x17, engine.Map[15, 6]);

        for (int row = 10; row > 7; row--)
        {
            engine.StandAt(15, row, MatrixEngine.HeadingUp);
            engine.Tick(Use());
            Assert.Equal(0, engine.DataBits);
        }

        engine.StandAt(15, 7, MatrixEngine.HeadingUp);
        engine.Tick(Use());

        Assert.Equal(0x80, engine.DataBits);
        Assert.Equal(140, engine.Health);
    }

    [Fact]
    public void Matrix_Enter_PlacesPersonaAndCopiesCyberdeckStats()
    {
        MatrixEngine engine = StartSystem(0, messages: 1, computer: 1, health: 30);
        RunToGrid(engine);

        Assert.Equal(MatrixPhase.Grid, engine.Phase);
        Assert.Equal(10 * MatrixEngine.TilePixels, engine.PersonaX);
        Assert.Equal(13 * MatrixEngine.TilePixels, engine.PersonaY);
        Assert.Equal(1, engine.ComputerSkill);
        Assert.Equal(30, engine.Health);
        Assert.Equal(MatrixEngine.DeckMemory, engine.MemoryLimit);
        AssertTypes(engine, "CONDITION: OK");
    }

    [Fact]
    public void Matrix_DatajackMalfunction_SkipsGrid()
    {
        MatrixEngine engine = StartSystem(0, messages: 0, computer: 1, health: 30);

        while (!engine.Finished)
        {
            engine.Tick(MatrixInput.None);
            Assert.False(engine.ShowGrid);
        }

        Assert.Contains("- DATAJACK MALFUNCTION", Page(engine));
    }

    [Fact]
    public void Matrix_Path_RunsUntilBlockedNode()
    {
        MatrixEngine engine = EnterGrid(0);
        int startX = engine.PersonaX;

        for (int frame = 0; frame < 80; frame++)
        {
            engine.Tick(HoldRight());
        }

        Assert.True(engine.PersonaX > startX);
        Assert.Equal(0, engine.PersonaX % MatrixEngine.TilePixels);
    }

    [Fact]
    public void Matrix_JackOut_WritesHealthAndBits()
    {
        GameSession session = LoadMorgue();
        session.CallNative(0x7D, [0, 3, 0, 1, HiredParty.JakeObjectNumber], session.StartScript(594, [], 0));
        session.Tick(Empty());
        RunToGrid(session);
        session.Tick(JackOut());
        int? destination = null;
        for (int frame = 0; frame < JackOutAndFadeFrames; frame++)
        {
            destination = session.Tick(Empty()) ?? destination;
        }

        Assert.Equal(3, destination);
        Assert.Equal(30, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
        Assert.True(session.Matrix?.Finished);
    }

    [Fact]
    public void Matrix_HiredDecker_BringsAndKeepsTheirOwnHealth()
    {
        const ushort decker = 0x0D2E;
        GameSession session = LoadMorgue();
        PlacedObject runner = session.World.Objects.First(obj =>
            obj.Slot != ObjectPlacement.JakeSlot && !obj.Removed && obj.Record is not null);
        var member = new HiredMember(decker, runner.Kind, 40);
        session.State.Party.TryHire(member);
        member.Slot = runner.Slot;
        ObjectPool.SetHealth(session.ObjectPoolBytes, runner.Record!.Value, 17);
        byte jakeHealth = session.JakeHealth;

        session.CallNative(0x7D, [0, 3, 0, 1, decker], session.StartScript(594, [], 0));
        session.Tick(Empty());
        RunToGrid(session);

        Assert.Equal(3, session.Matrix!.ComputerSkill);
        Assert.Equal(17, session.Matrix.Health);

        ObjectPool.SetHealth(session.ObjectPoolBytes, runner.Record.Value, 1);
        session.Tick(JackOut());
        for (int frame = 0; frame < JackOutAndFadeFrames; frame++)
        {
            session.Tick(Empty());
        }

        Assert.Equal(17, ObjectPool.GetHealth(session.ObjectPoolBytes, runner.Record.Value));
        Assert.Equal(jakeHealth, session.JakeHealth);
    }

    [Fact]
    public void Matrix_JetboyInTheFourthPartySlot_IsMissedAndKeepsTheLastHealth()
    {
        GameSession session = LoadMorgue();
        session.State.Party.TryHire(new HiredMember(Spatter, 0, 40));
        session.State.Party.TryHire(new HiredMember(Norbert, 0, 40));
        session.State.Party.TryHire(new HiredMember(Jetboy, 12, 40));
        session.State.MatrixHealth = 12;
        session.State.MatrixRecord = ObjectPlacement.JakeRecord;

        session.CallNative(0x7D, [0, 3, 0, 1, Jetboy], session.StartScript(594, [], 0));
        session.Tick(Empty());
        RunToGrid(session);
        Assert.Equal(3, session.Matrix!.ComputerSkill);
        Assert.Equal(12, session.Matrix.Health);

        session.Tick(JackOut());
        for (int frame = 0; frame < JackOutAndFadeFrames; frame++)
        {
            session.Tick(Empty());
        }

        // The result goes to the record of the run before, here Jake's.
        Assert.Equal(12, session.JakeHealth);
    }

    [Fact]
    public void Matrix_DeckerSearch_StopsAtALeftoverThatStandsForSomeoneElse()
    {
        var party = new HiredParty();
        party.ResetToJake();
        party.TryHire(new HiredMember(Spatter, 0, 40));
        party.TryHire(new HiredMember(Norbert, 0, 40));
        party.TryHire(new HiredMember(Steelflight, 13, 40));
        party.Arrive();
        Assert.Equal(Steelflight, party.FindMatrixBody(Steelflight, runner: 8));

        // The fourth word still names Steelflight, and its object is the first one placed in a room.
        party.Remove(Spatter);
        party.Remove(Norbert);
        party.Arrive();
        Assert.Equal(Steelflight, party.FindMatrixBody(Steelflight, runner: 8));

        party.TryHire(new HiredMember(Spatter, 0, 40));
        Assert.Equal(Steelflight, party.FindMatrixBody(Steelflight, runner: 8));
        party.Arrive();
        Assert.Equal(Spatter, party.FindMatrixBody(Steelflight, runner: 8));
    }

    [Theory]
    [InlineData(0, 521)]
    [InlineData(1, 604)]
    [InlineData(2, 613)]
    [InlineData(3, 521)]
    [InlineData(4, 587)]
    [InlineData(5, 220)]
    public void Matrix_Login_LoadsFor46BlackFramesThenTypesAsLongAsTheCartridge(byte messages, int frames)
    {
        MatrixEngine engine = StartSystem(2, messages, computer: 1, health: 30);
        Run(engine, 46);
        Assert.Equal((MatrixPhase.FadeIn, 0), (engine.Phase, engine.Brightness));
        Run(engine, 16);
        Assert.Equal((MatrixPhase.Login, MatrixEngine.FullBrightness), (engine.Phase, engine.Brightness));

        Run(engine, frames - 1);
        Assert.Equal(MatrixPhase.Login, engine.Phase);
        Run(engine, 1);
        Assert.NotEqual(MatrixPhase.Login, engine.Phase);
    }

    [Fact]
    public void Matrix_IceCombat_UsesComputerSkill()
    {
        MatrixEngine win = PlaceFacingIce(computer: 7);
        win.Tick(Use());
        AssertTypes(win, "COMBAT SUCCESSFUL");

        MatrixEngine lose = PlaceFacingIce(computer: 0);
        int health = lose.Health;
        lose.Tick(Use());
        Assert.True(lose.Health < health);
        AssertTypes(lose, "COMBAT FAILED!");
    }

    [Fact]
    public void Matrix_Download_SpendsMemory()
    {
        MatrixEngine engine = PlaceFacingDownload();
        engine.Tick(Read());

        Assert.True(engine.Memory > 0);
        Assert.NotEqual(0, engine.DownloadBits);
        AssertTypes(engine, "DATA RECEIVED.");
    }

    [Fact]
    public void Matrix_Turn_StepsEveryFiveFramesAndWalksOnTheSeventeenth()
    {
        MatrixEngine engine = EnterGrid(0);
        var up = MatrixInput.None with { Up = true };
        int[] headings = new int[17];
        for (int frame = 0; frame < headings.Length; frame++)
        {
            Assert.Equal(208, engine.PersonaY);
            engine.Tick(up);
            headings[frame] = engine.Heading;
        }

        Assert.Equal([4, 2, 2, 2, 2, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], headings);
        Assert.Equal(207, engine.PersonaY);
    }

    [Fact]
    public void Matrix_TurningAround_GoesDownThroughTheHeadings()
    {
        MatrixEngine engine = EnterGrid(0);
        var seen = new List<int>();
        for (int frame = 0; frame < 20; frame++)
        {
            engine.Tick(MatrixInput.None with { Left = true });
            seen.Add(engine.Heading);
        }

        Assert.Equal([4, 2, 0, 14, 12], seen.Distinct());
    }

    [Fact]
    public void Matrix_Path_RunsFourPixelsAFrameAfterTheButtonIsReleased()
    {
        MatrixEngine engine = EnterGrid(0);
        Assert.Equal(160, engine.PersonaX);
        engine.Tick(HoldRight());
        Run(engine, 9);
        Assert.Equal(160 + 10 * 4, engine.PersonaX);
    }

    [Fact]
    public void Matrix_TwoDirectionsHeld_StopThePersona()
    {
        MatrixEngine engine = EnterGrid(0);
        for (int frame = 0; frame < 20; frame++)
        {
            engine.Tick(new MatrixInput(Up: true, Down: false, Left: true, Right: true, false, false, false));
        }

        Assert.Equal((160, 208, MatrixEngine.HeadingRight), (engine.PersonaX, engine.PersonaY, engine.Heading));
    }

    [Theory]
    [InlineData(5, 24)]
    [InlineData(6, 30)]
    public void Matrix_Combat_WinsOnlyWhenTheDrawIsBelowComputer(byte computer, int health)
    {
        // Every draw is 5: of 7 for the fight, and of 6 for the damage of the weakest IC, plus 1.
        for (int system = 0; system < MatrixCatalog.SystemCount; system++)
        {
            var engine = new MatrixEngine(LoadCatalog(), new GameRandom(() => 5));
            engine.Start(new MatrixRequest((byte)system, 3, 0, 1, computer, 30));
            RunToGrid(engine);
            if (!TryStandFacing(engine, tile => tile == 8))
            {
                continue;
            }

            engine.Tick(Use());
            Assert.Equal(health, engine.Health);
            return;
        }

        Assert.Fail("No Matrix system has the weakest IC.");
    }

    [Fact]
    public void Matrix_DataNode_GivesItsBitThenDropsTheIcOfItsRoomOnly()
    {
        MatrixEngine engine = EnterGrid(12);
        engine.StandAt(28, 8, MatrixEngine.HeadingUp);
        Assert.Equal(0x17, engine.Map[28, 7]);

        engine.Tick(Read());
        Assert.Equal((0x40, 0x80, 8), (engine.Map[28, 7], engine.DataBits, engine.Memory));
        Assert.Equal(0x0C, engine.Map[27, 8]);

        // The emptied node has word $0605 for a mask, and the low byte is kept.
        engine.Tick(Use());
        Assert.Equal((0x41, 0x85), (engine.Map[28, 7], engine.DataBits));
        for (int row = 7; row < 15; row++)
        {
            for (int column = 26; column < 30; column++)
            {
                Assert.NotEqual(0x0C, engine.Map[column, row]);
            }
        }

        Assert.Equal(0x0C, engine.Map[2, 2]);
        AssertTypes(engine, "GUARD IC DESTROYED...");
    }

    [Fact]
    public void Matrix_Storage_TakesSixPhonebooksAndRefusesTheSeventh()
    {
        MatrixEngine engine = EnterGrid(12);
        engine.StandAt(10, 25, MatrixEngine.HeadingDown);
        for (int i = 1; i <= 6; i++)
        {
            engine.Tick(Read());
            Assert.Equal(i * 10, engine.Memory);
        }

        engine.Tick(Read());
        Assert.Equal(60, engine.Memory);
        AssertTypes(engine, "ERROR : OUT OF STORAGE");
    }

    [Fact]
    public void Matrix_GateOpenedFromTheStart_IsNotOpenedAgainByItsDownload()
    {
        MatrixEngine engine = StartSystem(9, messages: 4, computer: 1, health: 30, extraNodes: 2);
        RunToGrid(engine);
        Assert.Equal(2, engine.CpuBits);
        Run(engine, 1);
        Assert.Equal(1, engine.Map[15, 12]);
        engine.StandAt(26, 11, MatrixEngine.HeadingLeft);
        Assert.Equal(0x19, engine.Map[25, 11]);

        engine.Tick(Read());

        Assert.Equal((2, 2), (engine.DownloadBits, engine.Memory));
        Assert.DoesNotContain(engine.Sounds, cue => cue.Id == MatrixEngine.VanishSound);
        AssertTypes(engine, "DATA RECEIVED.");
        Assert.DoesNotContain("LINES OPENED..", Page(engine));
    }

    [Fact]
    public void Matrix_LoginPage_TypesSixteenLettersAFrameAndWaits()
    {
        MatrixEngine engine = StartSystem(0, messages: 1, computer: 1, health: 30);
        RunTo(engine, MatrixPhase.FadeIn);
        Run(engine, 16);
        Assert.Equal(MatrixEngine.FullBrightness, engine.Brightness);
        Assert.Equal(MatrixPhase.Login, engine.Phase);

        // Two new lines of three frames each come first. The next one follows the letters at once.
        Run(engine, 7);
        Assert.Equal("NAUCAS-SEA-2309", engine.Console.Row(2));
        Assert.Equal((byte)1, engine.Console[2 * MatrixConsole.Columns + MatrixConsole.FirstColumn].Colour);
        Assert.Equal(3 * MatrixConsole.Columns + MatrixConsole.FirstColumn, engine.Console.Cursor);
    }

    [Fact]
    public void Matrix_Messages_ScrollByEightPixelsPastNineLines()
    {
        MatrixEngine engine = EnterGrid(0);
        for (int i = 0; i < 6; i++)
        {
            engine.Console.Queue(MatrixEngine.TextAttacked);
        }

        Run(engine, 200);

        // Seven texts hold fifteen new lines.
        Assert.Equal((15 - 8) * 8, engine.Console.Scroll);
    }

    [Fact]
    public void Matrix_Entry_FlashesWhiteFor32FramesEachWay()
    {
        MatrixEngine engine = StartSystem(0, messages: 1, computer: 1, health: 30);
        RunTo(engine, MatrixPhase.FlashUp);
        Run(engine, 32);
        Assert.Equal(MatrixEngine.FullFlash, engine.Flash);
        Assert.False(engine.ShowGrid);

        Run(engine, 1);
        Assert.True(engine.ShowGrid);
        Assert.Equal(MatrixPhase.FlashDown, engine.Phase);

        Run(engine, 32);
        Assert.Equal(0, engine.Flash);
        Assert.Equal(MatrixPhase.Grid, engine.Phase);
    }

    [Fact]
    public void Matrix_Camera_KeepsPersonaBetween96And145()
    {
        MatrixEngine engine = EnterGrid(0);
        Assert.Equal((15, 63), (engine.CameraX, engine.CameraY));

        // One frame late, as the camera moves before the persona.
        for (int frame = 0; frame < 30; frame++)
        {
            int x = engine.PersonaX;
            engine.Tick(HoldRight());
            Assert.InRange(x - engine.CameraX, 96, 145);
        }

        Assert.True(engine.CameraX > 15);
    }

    [Fact]
    public void Matrix_OpenedGate_BecomesAPathAfterEightPictures()
    {
        const int column = 12;
        const int row = 13;
        MatrixEngine engine = EnterGrid(7);
        engine.StandAt(column, row, MatrixEngine.HeadingLeft);
        Assert.Equal(0x3F, engine.Map[column, row - 1]);
        Assert.Equal(0x3E, engine.Map[column + 1, row]);

        engine.Tick(Use());

        Assert.Equal(2, engine.Map[column, row - 1]);
        Assert.Equal(1, engine.Map[column + 1, row]);
        Assert.Equal(0x3E, engine.Picture[column + 1, row]);
        Assert.Equal(
            Enumerable.Repeat(new AudioCue(AudioCueKind.Sound, 5, 0x7F7F, 0x0F), 2),
            engine.Sounds);
        Assert.Equal([32 + 6, 48, 48], engine.Sprites.Select(sprite => sprite.Picture));

        Run(engine, 47);
        Assert.Equal(55, engine.Sprites[1].Picture);
        Run(engine, 2);
        Assert.Single(engine.Sprites);
        Assert.Equal(1, engine.Picture[column + 1, row]);
        AssertTypes(engine, "LINES OPENED..");
    }

    [Fact]
    public void Matrix_Hit_BlinksEverySecondFrame()
    {
        MatrixEngine engine = EnterGrid(0);
        (int column, int row) = Find(engine, tile => tile is >= 8 and < 16);
        engine.StandAt(column, row, MatrixEngine.HeadingRight);
        engine.Tick(MatrixInput.None);
        Assert.Equal((column - 1) * 16, engine.PersonaX);
        Assert.Contains(new AudioCue(AudioCueKind.Sound, 19, 0x7F7F, 0x0F), engine.Sounds);

        int hidden = 0;
        for (int frame = 0; frame < 34; frame++)
        {
            engine.Tick(MatrixInput.None);
            hidden += engine.Sprites.Any(sprite => sprite.IsPersona) ? 0 : 1;
        }

        // 15 turns of two frames, and the last one hides the persona.
        Assert.Equal(16, hidden);
    }

    [Fact]
    public void Matrix_FoundIc_PlaysAHigherNoteForMoreIc()
    {
        MatrixEngine engine = EnterGrid(0);
        StandFacing(engine, tile => tile is >= 8 and < 16);
        engine.Tick(MatrixInput.None);

        int count = engine.Console.IcCount;
        Assert.InRange(count, 1, 8);
        Assert.Contains(new AudioCue(AudioCueKind.Sound, 23, 0x7F7F, 0x0F, 0x50 + 2 * count), engine.Sounds);
        AssertTypes(engine, $"FOUND {count} IC!");
    }

    [Fact]
    public void Matrix_Picture_LaysTextAndMetersOverTheGrid()
    {
        GameAssets assets = GameAssets.Load();
        var composer = new MatrixComposer(assets.Matrix, assets.MatrixSceneStreams);
        MatrixEngine engine = EnterGrid(0);
        Run(engine, 100);

        byte[] view = composer.Compose(engine);

        // The health meter is added to the far grid: a red frame, and 15 of 96 pixels filled.
        Assert.Equal((0xAD, 0, 0x29), Pixel(view, 100, 175));
        Assert.Equal((0xEF, 0xBD, 0x29), Pixel(view, 17, 179));

        // The green floor by the start tile.
        Assert.Equal((0x21, 0x5A, 0x21), Pixel(view, 120, 150));
    }

    private const int JackOutAndFadeFrames = MatrixEngine.JackOutFrames + 17;

    private static (int Red, int Green, int Blue) Pixel(byte[] view, int x, int y)
    {
        int at = (y * MatrixComposer.ViewWidth + x) * 4;
        return (view[at], view[at + 1], view[at + 2]);
    }

    private static (int Column, int Row) Find(MatrixEngine engine, Func<ushort, bool> match)
    {
        int index = Array.FindIndex(engine.Map.Tiles, tile => match(tile));
        return (index % MatrixSystemMap.Size, index / MatrixSystemMap.Size);
    }

    private static void Run(MatrixEngine engine, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            engine.Tick(MatrixInput.None);
        }
    }

    private static void RunTo(MatrixEngine engine, MatrixPhase phase)
    {
        while (engine.Phase != phase)
        {
            Assert.False(engine.Finished);
            engine.Tick(MatrixInput.None);
        }
    }

    private static void RunToGrid(MatrixEngine engine) => RunTo(engine, MatrixPhase.Grid);

    private static void RunToGrid(GameSession session)
    {
        while (session.Matrix!.Phase != MatrixPhase.Grid)
        {
            Assert.False(session.Matrix.Finished);
            session.Tick(Empty());
        }
    }

    private static string[] Page(MatrixEngine engine) =>
        [.. Enumerable.Range(0, MatrixConsole.Rows).Select(engine.Console.Row)];

    private static void AssertTypes(MatrixEngine engine, string line)
    {
        Run(engine, 120);
        Assert.Contains(line, Page(engine));
    }

    private static MatrixEngine EnterGrid(int system)
    {
        MatrixEngine engine = StartSystem(system, messages: 1, computer: 1, health: 30);
        RunToGrid(engine);
        return engine;
    }

    private static MatrixEngine StartSystem(int system, byte messages, byte computer, byte health, byte extraNodes = 0)
    {
        var engine = new MatrixEngine(LoadCatalog(), GameRandom.FromSeed(1));
        engine.Start(new MatrixRequest((byte)system, 3, extraNodes, messages, computer, health));
        return engine;
    }

    private static MatrixEngine PlaceFacingIce(byte computer)
    {
        MatrixEngine engine = EnterGrid(0);
        StandFacing(engine, tile => tile is >= 8 and < 16);
        return RestartFacing(engine, computer, tile => tile is >= 8 and < 16);
    }

    private static MatrixEngine PlaceFacingDownload()
    {
        for (int system = 0; system < MatrixCatalog.SystemCount; system++)
        {
            MatrixEngine engine = EnterGrid(system);
            if (TryStandFacing(engine, tile => tile is >= 0x18 and < 0x20))
            {
                return engine;
            }
        }

        throw new InvalidOperationException("No Matrix download tile was reachable.");
    }

    private static MatrixEngine RestartFacing(MatrixEngine found, byte computer, Func<ushort, bool> match)
    {
        int column = (found.PersonaX + 8) >> 4;
        int row = (found.PersonaY + 8) >> 4;
        int heading = found.Heading;
        MatrixEngine engine = StartSystem(found.Map.System, 1, computer, 30);
        RunToGrid(engine);
        engine.StandAt(column, row, heading);
        Assert.True(match(Ahead(engine)));
        return engine;
    }

    private static void StandFacing(MatrixEngine engine, Func<ushort, bool> match)
    {
        Assert.True(TryStandFacing(engine, match));
    }

    private static bool TryStandFacing(MatrixEngine engine, Func<ushort, bool> match)
    {
        for (int row = 0; row < MatrixSystemMap.Size; row++)
        {
            for (int column = 0; column < MatrixSystemMap.Size; column++)
            {
                ushort tile = engine.Map[column, row];
                if (Blocks(tile) || tile is >= 8 and < 16)
                {
                    continue;
                }

                foreach ((int heading, int dx, int dy) in new[]
                         {
                             (MatrixEngine.HeadingRight, 1, 0),
                             (MatrixEngine.HeadingLeft, -1, 0),
                             (MatrixEngine.HeadingUp, 0, -1),
                             (MatrixEngine.HeadingDown, 0, 1)
                         })
                {
                    if (!match(engine.Map[column + dx, row + dy]))
                    {
                        continue;
                    }

                    engine.StandAt(column, row, heading);
                    return true;
                }
            }
        }

        return false;
    }

    private static ushort Ahead(MatrixEngine engine)
    {
        int column = (engine.PersonaX + 8) >> 4;
        int row = (engine.PersonaY + 8) >> 4;
        return engine.Heading switch
        {
            MatrixEngine.HeadingRight => engine.Map[column + 1, row],
            MatrixEngine.HeadingLeft => engine.Map[column - 1, row],
            MatrixEngine.HeadingUp => engine.Map[column, row - 1],
            _ => engine.Map[column, row + 1]
        };
    }

    private static bool Blocks(ushort tile) =>
        tile == 0 || tile == 0x58 || tile is >= 0x10 and < 0x50;

    private static MatrixCatalog LoadCatalog()
    {
        GameAssets assets = GameAssets.Load();
        return assets.Matrix.ToCatalog();
    }

    private static GameSession LoadMorgue()
    {
        GameAssets assets = GameAssets.Load();
        LocationEntry spawn = assets.Locations.Entries[GameState.NewGameLocationId];
        LocationHeader header = assets.GetLocation(GameState.NewGameLocationId);
        DrawingRecord drawing = assets.GetDrawing(header.Drawing);
        CameraBox? box = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        var world = new Overworld(
            GameState.NewGameLocationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            CollisionWorld.Build(
                header.Collision.Select(item => new CollisionVolume(item.LowX, item.LowY, item.LowZ, item.HighX, item.HighY, item.HighZ)),
                header.Scripts.Select(script => new CollisionVolume(
                        script.Box.LowX,
                        script.Box.LowY,
                        script.Box.LowZ,
                        script.Box.HighX,
                        script.Box.HighY,
                        script.Box.HighZ))
                    .Concat(header.Exits.Select(exit => new CollisionVolume(
                        exit.Box.LowX,
                        exit.Box.LowY,
                        exit.Box.LowZ,
                        exit.Box.HighX,
                        exit.Box.HighY,
                        exit.Box.HighZ))),
                drawing.FirstLayer.Concat(drawing.SecondLayer).Select(obj => new FurniturePlacement(
                    obj.X,
                    obj.Y,
                    obj.Z,
                    obj.FlipHorizontal,
                    assets.ObjectTypes[obj.Type].Boxes
                        .Select(item => new FurnitureBox(item.X, item.XSize, item.Y, item.YSize, item.Z, item.ZSize))
                        .ToArray())),
                header.Sight.Select(wall => new SightWall(wall.X0, wall.Y0, wall.X1, wall.Y1, wall.Height))),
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
            matrixCatalog: LoadCatalog(),
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }

    private static SessionInput Empty() =>
        new(WalkInput.None, default, false, false, 0);

    private static SessionInput JackOut() =>
        new(WalkInput.None, default, false, false, 0, Matrix: new MatrixInput(false, false, false, false, false, false, true));

    private static MatrixInput HoldRight() => new(false, false, false, true, false, false, false);

    private static MatrixInput Use() => new(false, false, false, false, false, true, false);

    private static MatrixInput Read() => new(false, false, false, false, true, false, false);
}
