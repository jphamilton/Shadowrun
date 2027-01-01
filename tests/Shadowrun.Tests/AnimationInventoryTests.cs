using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class AnimationInventoryTests
{
    [Fact]
    public void ActionFrames_EveryKindActionAndFacing_ShowsEachPictureInOrder()
    {
        GameAssets assets = GameAssets.Load();
        var composed = new HashSet<(ushort Picture, byte Palette)>();
        int multiFrameKinds = 0;

        for (int kind = 0; kind < assets.KindActions.Count; kind++)
        {
            IReadOnlyList<ActionRecord> actions = assets.KindActions[kind].Actions;
            multiFrameKinds += actions.Any(action => action.FrameCount > 1) ? 1 : 0;
            for (int action = 0; action < actions.Count; action++)
            {
                ActionTiming timing = assets.ActionTimings[kind][action];
                int[] shown = PlayOneCycle(timing);
                int expected = timing.Speed == 0 ? 1 : timing.FrameCount;
                Assert.Equal(Enumerable.Range(0, expected), shown);

                for (int facing = 0; facing < 8; facing++)
                {
                    if (actions[action].Directions[facing] is null)
                    {
                        continue;
                    }

                    foreach (int frame in shown)
                    {
                        Assert.True(
                            assets.TryGetActorFrame(kind, action, facing, frame, out ActorPictureRecord picture, out byte palette),
                            $"kind {kind} action {action} facing {facing} frame {frame}");
                        if (composed.Add((picture.Id, palette)))
                        {
                            Assert.NotEmpty(assets.ComposeActor(picture, palette).Rgba);
                        }
                    }
                }
            }
        }

        Assert.Equal(175, multiFrameKinds);
    }

    [Fact]
    public void ActionFrames_EveryRoom_StartedActionsAlwaysHaveAPicture()
    {
        GameAssets assets = GameAssets.Load();
        var headers = new HashSet<int>();
        var moving = new HashSet<(int Room, int Slot)>();

        foreach (LocationEntry entry in assets.Locations.Entries)
        {
            if (entry.HeaderIndex is not int header || !headers.Add(header))
            {
                continue;
            }

            GameSession session = ContentCompletionTests.LoadLocation(entry.Index, null, assets);
            for (int frame = 0; frame < 240; frame++)
            {
                session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
                foreach (PlacedObject obj in session.World.Objects)
                {
                    if (obj.Removed || !obj.ActionActive)
                    {
                        continue;
                    }

                    if (obj.AnimFrame > 0)
                    {
                        moving.Add((entry.Index, obj.Slot));
                    }

                    ActionRecord action = assets.KindActions[obj.Kind].Actions[obj.Action];
                    if (action.Directions[obj.Facing] is not null)
                    {
                        Assert.True(
                            assets.TryGetActorFrame(obj.Kind, obj.Action, obj.Facing, obj.AnimFrame, out _, out _),
                            $"location {entry.Index} {obj.Name} action {obj.Action} frame {obj.AnimFrame}");
                    }
                }
            }
        }

        Assert.Equal(189, headers.Count);
        Assert.True(moving.Count > 200, $"Only {moving.Count} objects animated.");
    }

    [Fact]
    public void HiddenObjects_WithoutAStartedActionAreNotDrawnOrHit()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        for (int frame = 0; frame < 400; frame++)
        {
            session.Tick(new SessionInput(WalkInput.None, PointerInput.None, false, false, 0));
        }

        // Two JAKE objects, Tickets, Torn Paper, Credstick, and a Heavy Dude wait for their scripts.
        int[] hidden = [36, 37, 79, 81, 80, 0];
        foreach (int kind in hidden)
        {
            Assert.All(session.World.Objects.Where(obj => obj.Kind == kind), obj => Assert.False(obj.Visible));
        }

        PlacedObject tickets = session.World.Objects.Single(obj => obj.Kind == 79);
        Assert.False(tickets.Removed);
        Assert.False(HitSomewhere(tickets));
        PlacedObject scalpel = session.World.Objects.Single(obj => obj.Kind == 78);
        Assert.True(scalpel.Visible);
        Assert.True(session.World.Objects[0].Visible);
        Assert.Equal(2, session.World.Objects.Count(obj => obj.Name == "Mortician" && obj.Visible));
    }

    [Fact]
    public void HiddenObjects_FlagStopsDrawingButNotThePointer()
    {
        var obj = new PlacedObject(1, 0, 28, "Coffin Lid", 0, 0, 256, new HitBox(-2, 4, -2, 4, 24));
        Assert.False(obj.Visible);
        ActionPlayback.Start(obj, new ActionTiming(0, 1, Loops: false));
        ActionPlayback.Step(obj);
        Assert.True(obj.Visible);
        Assert.True(HitSomewhere(obj));

        obj.Flags |= 0x0080;
        Assert.False(obj.Visible);
        Assert.True(HitSomewhere(obj));

        obj.Flags = 0;
        ActionPlayback.Stop(obj);
        Assert.False(obj.Visible);
        Assert.False(HitSomewhere(obj));
    }

    [Fact]
    public void HiddenObjects_HaltedObjectWaitsForItsFirstFrame()
    {
        var obj = new PlacedObject(1, 0, 28, "Coffin Lid", 0, 0, 256, new HitBox(-2, 4, -2, 4, 24)) { Halted = true };
        ActionPlayback.Start(obj, new ActionTiming(0, 1, Loops: false));
        Assert.False(obj.Visible);
        ActionPlayback.Step(obj);
        Assert.True(obj.Visible);
    }

    [Fact]
    public void ColourCycles_SpeedFourteenBackward_StepsOnCallsTenNineteenTwentyEight()
    {
        var cycles = new ColourCycles([new ColourCycle(14, 3, Backward: true)]);
        Assert.Equal([(10, 2), (19, 1), (28, 0)], Changes(cycles, 0, 28));
    }

    [Fact]
    public void ColourCycles_SecondCycleWaitsWhenTheFirstSteps()
    {
        var cycles = new ColourCycles([new ColourCycle(64, 4, Backward: false), new ColourCycle(64, 4, Backward: false)]);
        for (int call = 0; call < 2; call++)
        {
            cycles.Tick();
        }

        Assert.Equal((1, 0), (cycles.StepOf(0), cycles.StepOf(1)));
        cycles.Tick();
        Assert.Equal((1, 1), (cycles.StepOf(0), cycles.StepOf(1)));
    }

    [Fact]
    public void ColourCycles_EveryRoomThatUsesOne_RecoloursItsPixels()
    {
        GameAssets assets = GameAssets.Load();
        var drawings = new HashSet<int>();
        var palettes = new HashSet<int>();
        var unseen = new List<(int Location, int Palette)>();
        foreach (LocationEntry entry in assets.Locations.Entries)
        {
            if (entry.HeaderIndex is null || !drawings.Add(assets.GetLocation(entry.Index).Drawing))
            {
                continue;
            }

            SceneryCycleMap map = assets.ComposeLocationCycles(entry.Index);
            if (map.Cycles.Count == 0)
            {
                drawings.Remove(assets.GetLocation(entry.Index).Drawing);
                continue;
            }

            byte[] start = assets.ComposeLocationMap(entry.Index).Rgba;
            for (int cycle = 0; cycle < map.Cycles.Count; cycle++)
            {
                palettes.Add(map.Cycles[cycle].Palette);
                if (map.PixelCount(cycle) == 0)
                {
                    unseen.Add((entry.Index, map.Cycles[cycle].Palette));
                    continue;
                }

                byte[] pixels = [.. start];
                map.Apply(pixels, cycle, 0);
                Assert.True(start.AsSpan().SequenceEqual(pixels), $"location {entry.Index} step 0");
                for (int step = 1; step < map.Cycles[cycle].Steps; step++)
                {
                    map.Apply(pixels, cycle, step);
                    Assert.False(start.AsSpan().SequenceEqual(pixels), $"location {entry.Index} step {step}");
                }
            }
        }

        Assert.Equal(30, drawings.Count);
        // Type 164 carries a cycle palette but none of its pixels use a cycling colour.
        Assert.Equal([(220, 0x3C), (239, 0x25), (310, 0x25), (312, 0x25), (314, 0x25)], unseen);
        Assert.Equal([0x20, 0x21, 0x25, 0x2A, 0x31, 0x3C], palettes.Order());
    }

    [Fact]
    public void ColourCycles_SecondCycleCopiesOnlyAsManyColoursAsTheFirst()
    {
        SceneryCycleMap map = GameAssets.Load().ComposeLocationCycles(113);
        Assert.Equal([0x2A, 0x25], map.Cycles.Select(cycle => (int)cycle.Palette));
        Assert.Equal((4, 4), (map.ColorCount(0), map.ColorCount(1)));
        Assert.Equal(10, map.Cycles[1].Length);
    }

    [Fact]
    public void ColourCycles_FountainStreet_RunsInPlayAndPausesUnderAMenu()
    {
        GameAssets assets = GameAssets.Load();
        SceneryCycleMap map = assets.ComposeLocationCycles(1);
        var cycle = Assert.Single(map.Cycles);
        Assert.Equal((0x31, 14, 3, true), (cycle.Palette, cycle.Speed, cycle.Steps, SceneryCycleMap.IsBackward(cycle)));

        GameSession session = ScriptNativeTests.LoadLocation(1);
        var input = new SessionInput(WalkInput.None, PointerInput.None, false, false, 0);
        for (int frame = 0; frame < 10; frame++)
        {
            session.Tick(input);
        }

        Assert.Equal(2, session.ColourCycles.StepOf(0));
        session.Tick(input with { OpenStatus = true });
        session.WaitForPortraits();
        Assert.NotNull(session.StatusView);
        for (int frame = 0; frame < 40; frame++)
        {
            session.Tick(input);
        }

        Assert.Equal(2, session.ColourCycles.StepOf(0));
    }

    [Fact]
    public void ScreenFlash_BitZero_DarkensByFiveAndStaysUntilCleared()
    {
        var flash = new ScreenFlash(GameAssets.Load().WaveTable) { Word = 1 };
        for (int frame = 0; frame < 40; frame++)
        {
            flash.Tick();
            Assert.Equal((5, 5, 5, true), (flash.Red, flash.Green, flash.Blue, flash.Subtracts));
            Assert.Equal(0, flash.Word);
        }

        flash.Word |= 0x8000;
        flash.Tick();
        Assert.False(flash.Visible);
        Assert.Equal(0, flash.Word);
    }

    [Fact]
    public void ScreenFlash_BitOne_FlashesWhiteForEightFrames()
    {
        var flash = new ScreenFlash(GameAssets.Load().WaveTable) { Word = 2 };
        var levels = new List<int>();
        while (flash.Word != 0 && levels.Count < 100)
        {
            flash.Tick();
            Assert.Equal((flash.Red, flash.Red, false), (flash.Green, flash.Blue, flash.Subtracts));
            levels.Add(flash.Red);
        }

        Assert.Equal([1, 7, 12, 15, 12, 7, 1, 0], levels);
        flash.Tick();
        Assert.False(flash.Visible);
    }

    [Fact]
    public void ScreenFlash_BitTwo_PulsesRedEveryThirtyTwoFramesAndSurvivesAClear()
    {
        var flash = new ScreenFlash(GameAssets.Load().WaveTable) { Word = 4 };
        int[] levels = Enumerable.Range(0, 64).Select(_ =>
        {
            flash.Tick();
            Assert.Equal((0, 0, false), (flash.Green, flash.Blue, flash.Subtracts));
            return flash.Red;
        }).ToArray();

        Assert.Equal(7, levels.Max());
        Assert.Equal(7, levels[15]);
        Assert.Equal(levels[..32], levels[32..]);
        Assert.Equal(4, flash.Word);

        flash.Word |= 0x8000;
        flash.Tick();
        Assert.False(flash.Visible);
        Assert.Equal(4, flash.Word);
    }

    [Fact]
    public void ScreenFlash_EveryScriptThatWritesIt_ShowsTheEffect()
    {
        GameAssets assets = GameAssets.Load();
        GameSession session = ScriptNativeTests.LoadMorgue();
        var writes = new Dictionary<int, HashSet<int>>();
        for (int script = 0; script < 936; script++)
        {
            byte[] code = session.GetScript(script).Bytecode;
            for (int at = 0; at + 2 < code.Length; at++)
            {
                if (code[at] != 0x36 || code[at + 1] != 0xF8 || code[at + 2] != 0x1F)
                {
                    continue;
                }

                // Each write stores a pushed constant, or ORs one into the current word.
                int end = code[at - 1] == 0x80 ? at - 1 : at;
                int value = end >= 3 && code[end - 3] == 0x14
                    ? code[end - 2] | (code[end - 1] << 8)
                    : code[end - 2] == 0x00 ? code[end - 1] : -1;
                if (!writes.TryGetValue(script, out HashSet<int>? values))
                {
                    writes[script] = values = [];
                }

                values.Add(value);
            }
        }

        Assert.Equal([43, 66, 325, 328, 335, 341, 349, 415, 480, 492, 517, 743], writes.Keys.Order());
        Assert.Equal([1, 2, 4, 0x8000], writes.Values.SelectMany(values => values).Distinct().Order());
        foreach ((int script, HashSet<int> values) in writes)
        {
            foreach (int value in values)
            {
                var flash = new ScreenFlash(assets.WaveTable) { Word = (ushort)value };
                int peak = 0;
                for (int frame = 0; frame < 32; frame++)
                {
                    flash.Tick();
                    peak = Math.Max(peak, flash.Red);
                }

                int expected = value switch { 1 => 5, 2 => 15, 4 => 7, _ => 0 };
                Assert.True(expected == peak, $"script {script} word {value:X4} peaked at {peak}");
            }
        }
    }

    [Fact]
    public void ScreenFlash_InPlay_StatusScreenHidesItAndPausesIt()
    {
        GameSession session = ScriptNativeTests.LoadMorgue();
        var input = new SessionInput(WalkInput.None, PointerInput.None, false, false, 0);
        session.StoreState(0x1FF8, 4, word: true);
        for (int frame = 0; frame < 16; frame++)
        {
            session.Tick(input);
        }

        Assert.Equal(7, session.ScreenFlash.Red);
        session.Tick(input with { OpenStatus = true });
        session.WaitForPortraits();
        Assert.NotNull(session.StatusView);
        for (int frame = 0; frame < 20; frame++)
        {
            session.Tick(input);
            Assert.False(session.ScreenFlash.Visible);
        }

        Assert.Equal(4, session.LoadState(0x1FF8, word: true));
    }

    private static List<(int Call, int Step)> Changes(ColourCycles cycles, int cycle, int calls)
    {
        var changes = new List<(int Call, int Step)>();
        int last = cycles.StepOf(cycle);
        for (int call = 1; call <= calls; call++)
        {
            cycles.Tick();
            if (cycles.StepOf(cycle) != last)
            {
                last = cycles.StepOf(cycle);
                changes.Add((call, last));
            }
        }

        return changes;
    }

    private static bool HitSomewhere(PlacedObject obj)
    {
        int cameraX = PointerHit.ActionBaseX + obj.FineY - obj.FineX - 4 * 128;
        int cameraY = PointerHit.ActionBaseY - obj.Diagonal - obj.FineZ - 4 * 112;
        for (int y = 60; y < 160; y++)
        {
            for (int x = 80; x < 180; x++)
            {
                if (PointerHit.Holds(obj, x, y, cameraX, cameraY))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int[] PlayOneCycle(ActionTiming timing)
    {
        var actor = new PlacedObject(0, 0, 0, null, 0, 0, 256, new HitBox(0, 0, 0, 0, 0));
        ActionPlayback.Start(actor, timing);
        var shown = new List<int>();
        for (int step = 0; step < timing.FrameCount * 0x80 + 1; step++)
        {
            int remaining = actor.AnimRemaining;
            bool first = step == 0;
            bool ended = ActionPlayback.Step(actor);
            if (ended || (!first && actor.AnimFrame == 0 && remaining != actor.AnimRemaining))
            {
                break;
            }

            if (first || shown[^1] != actor.AnimFrame)
            {
                shown.Add(actor.AnimFrame);
            }
        }

        return [.. shown];
    }
}
