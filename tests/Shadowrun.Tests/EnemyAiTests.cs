using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class EnemyAiTests
{
    [Fact]
    public void Jake_NewGame_UsesRecordThreeHundredHealthThirty()
    {
        GameSession session = LoadMorgue();
        PlacedObject jake = session.World.Objects[0];

        Assert.Equal(ObjectPlacement.JakeActor, jake.Actor);
        Assert.Equal(ObjectPlacement.JakeRecord, jake.Record);
        Assert.Equal(30, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
    }

    [Fact]
    public void OnScreen_MorgueJake_IsSetByTheFirstDraw()
    {
        GameSession session = LoadMorgue();

        Assert.False(session.World.Objects[0].OnScreen);
        session.Tick(Idle());
        Assert.True(session.World.Objects[0].OnScreen);
    }

    [Theory]
    [InlineData(247, 100, true)]
    [InlineData(248, 100, false)]
    [InlineData(100, 215, true)]
    [InlineData(100, 216, false)]
    [InlineData(-40, 100, true)]
    [InlineData(-41, 100, false)]
    [InlineData(100, -56, true)]
    [InlineData(100, -57, false)]
    public void OnScreen_PictureEdges_DecideNotTheFeet(int left, int top, bool expected)
    {
        // A picture two parts wide and three high, 32 by 48 pixels.
        var picture = new ObjectPicture(Width: 32, Height: 48, Columns: 2, Rows: 3);
        var obj = new PlacedObject(1, 1, 1, null, 0x100, 0x100, 0x100, default, null, 0xFFFF, 0);
        (int x, int y) = picture.Origin(obj);

        Assert.Equal(expected, OnScreen.Contains(obj, picture, (x - left) << 2, (y - top) << 2));
    }

    [Fact]
    public void FightGate_DrawNine_RemovesHeavyDude()
    {
        GameSession session = LoadMorgue(ZerosThen(9));
        PlacedObject dude = PlaceFightingDude(session);

        session.Tick(Idle());
        session.Tick(Idle());

        Assert.True(dude.Removed);
        Assert.DoesNotContain(dude.Slot, session.FightSlots);
    }

    [Fact]
    public void FightLoop_SeenJake_JoinsFightListAndDamagesJake()
    {
        GameSession session = LoadMorgue(Zeros(64));
        PlacedObject dude = PlaceFightingDude(session);

        for (int frame = 0; frame < 220; frame++)
        {
            session.Tick(Idle());
        }

        Assert.False(dude.Removed);
        Assert.Contains(dude.Slot, session.FightSlots);
        Assert.True(ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord) < 30);
        Assert.Equal(10, ObjectPool.GetHealth(session.ObjectPoolBytes, dude.Record!.Value));
    }

    [Fact]
    public void FightScript551_HoldsFireUntilItSeesATarget()
    {
        const int record = 288;
        const byte alreadyTalked = 1;
        const int shotAction = 4;
        const ushort invisible = 0x1000;
        GameSession session = ScriptNativeTests.LoadLocation(
            197,
            prepare: state => ObjectPool.OrFlags(state.ObjectPool, record, alreadyTalked));
        PlacedObject jake = session.World.Objects[0];
        PlacedObject dude = Assert.Single(session.World.Objects, obj => obj.Actor == 564);
        jake.FineX = dude.FineX - 48;
        jake.FineY = dude.FineY - 20;
        jake.FineZ = dude.FineZ;
        jake.Flags |= invisible;

        for (int frame = 0; frame < 100; frame++)
        {
            session.Tick(Idle());
            Assert.NotEqual(shotAction, dude.Action);
        }

        Assert.Contains(dude.Slot, session.FightSlots);
        jake.Flags ^= invisible;
        // He looks again every 6 frames.
        for (int frame = 0; frame < 7 && dude.Action != shotAction; frame++)
        {
            session.Tick(Idle());
        }

        Assert.Equal(shotAction, dude.Action);
    }

    [Fact]
    public void ChoosePartyTarget_OffScreen_ReturnsNoTarget()
    {
        GameSession session = LoadMorgue();
        PlacedObject dude = PlaceFightingDude(session, x: 20, y: 20);
        dude.OnScreen = false;

        ushort target = CombatTargets.ChoosePartyTarget(
            dude,
            [session.World.Objects[0]],
            session.World.Collision,
            encounterLock: 0,
            new GameRandom(() => 0));

        Assert.Equal(CombatTargets.NoTarget, target);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void ChoosePartyTarget_TwoMembers_DrawsUnlessEncounterIsLocked(ushort encounterLock, int expected)
    {
        GameSession session = LoadMorgue();
        PlacedObject dude = PlaceFightingDude(session);
        dude.OnScreen = true;
        PlacedObject jake = session.World.Objects[0];
        PlacedObject runner = PlaceFightingDude(session, x: 392);
        PlacedObject[] party = [jake, runner];

        ushort target = CombatTargets.ChoosePartyTarget(
            dude, party, session.World.Collision, encounterLock, new GameRandom(() => 1));

        Assert.Equal(party[expected].Slot, target);
    }

    [Fact]
    public void FirstFighterToLeave_UsesOneFightOnce()
    {
        GameSession session = LoadMorgue();
        session.State.Party.ResetToJake();
        var runner = new HiredMember(0x1458, 5, fightsLeft: 40);
        session.State.Party.TryHire(runner);
        ScriptTask task = session.StartScript(0, [], 0);
        session.CallNative(0xAB, [1], task);
        session.CallNative(0xAB, [2], task);

        session.CallNative(0xBF, [1], task);
        Assert.Equal(39, runner.FightsLeft);
        session.CallNative(0xBF, [2], task);
        Assert.Equal(39, runner.FightsLeft);
    }

    [Fact]
    public void FightEnd_KarmaGain_PrintsGainAndPlaysItsEffect()
    {
        GameSession session = LoadMorgue();
        ScriptTask task = session.StartScript(0, [], 0);
        session.CallNative(0xAB, [1], task);
        session.State.Inventory.AddKarma(16);
        session.TakeAudioCues();

        session.CallNative(0xBF, [1], task);

        Assert.Equal("2\bKarma", session.Notice);
        Assert.Contains(new AudioCue(AudioCueKind.Effect, 0x32, SoundPan.Pack(0x3E, 0x3F), Voices: 7), session.TakeAudioCues());
    }

    [Fact]
    public void ArmourStopsShot_JakeStillFlinches()
    {
        GameSession session = LoadMorgue(Zeros(8));
        PlacedObject jake = session.World.Objects[0];
        PlacedObject dude = PlaceFightingDude(session);
        jake.Armour = 10;
        ScriptTask task = session.StartScript(0, [], 0);
        session.TakeAudioCues();

        ushort result = session.CallNative(0x10, [(ushort)dude.Slot, (ushort)jake.Slot, 5, 0, 4, 0], task);

        Assert.Equal(0, result);
        Assert.Equal(30, ObjectPool.GetHealth(session.ObjectPoolBytes, ObjectPlacement.JakeRecord));
        Assert.Contains(session.TakeAudioCues(), cue => cue is { Kind: AudioCueKind.Effect, Id: 0x20, Voices: 7 });
    }

    [Fact]
    public void CallerShot_NoTarget_ReturnsZeroAfterADefeat()
    {
        GameSession session = LoadMorgue(Zeros(8));
        PlacedObject jake = session.World.Objects[0];
        PlacedObject dude = PlaceFightingDude(session);
        ObjectPool.SetHealth(session.ObjectPoolBytes, dude.Record!.Value, 1);
        ScriptTask task = session.StartScript(0, [], 0);

        Assert.Equal(0xFFFF, session.CallNative(0x10, [(ushort)jake.Slot, (ushort)dude.Slot, 5, 0, 1, 0], task));
        Assert.Equal(0, session.CallNative(0x10, [(ushort)jake.Slot, 0xFFFF, 5, 0, 1, 0], task));
    }

    [Fact]
    public void HiredRunner_PicksFighterAndShootsWithOwnWeapon()
    {
        GameSession session = LoadMorgue(Zeros(8));
        PlacedObject target = PlaceFightingDude(session);
        target.OnScreen = true;
        PlacedObject runner = session.World.Objects[0];
        runner.OnScreen = true;
        ScriptTask task = session.StartScript(0, [], 0);
        session.State.Inventory.SetWeapon(0, 0x0142, 0, 6, 0);

        Assert.Equal(CombatTargets.NoTarget, session.CallNative(0x4E, [(ushort)runner.Slot], task));
        session.CallNative(0xAB, [(ushort)target.Slot], task);
        Assert.Equal(target.Slot, session.CallNative(0x4E, [(ushort)runner.Slot], task));

        Assert.Equal(0, session.CallNative(0x5A, [(ushort)runner.Slot, (ushort)target.Slot], task));
        Assert.Equal(11, ObjectPool.GetHealth(session.ObjectPoolBytes, target.Record!.Value));
    }

    [Fact]
    public void FightList_AppendThenRemove_ClearsSlots()
    {
        var fight = new FightList();
        fight.Append(4);
        fight.Append(7);

        Assert.True(fight.Remove(4));
        Assert.Equal([7], fight.Slots);
        Assert.True(fight.Remove(7));
        Assert.True(fight.IsEmpty);
    }

    [Fact]
    public void RandomWord_ReturnsQueuedWord()
    {
        var random = new GameRandom(() => 0xA55A);

        Assert.Equal(0xA55A, random.Word());
    }

    [Fact]
    public void CombatFacing_TowardTarget_UsesUsaOctants()
    {
        Assert.Equal(0, CombatFacing.Toward(10, 10, 10, 20));
        Assert.Equal(4, CombatFacing.Toward(10, 10, 10, 0));
        Assert.Equal(2, CombatFacing.Toward(10, 10, 20, 10));
        Assert.Equal(6, CombatFacing.Toward(10, 10, 0, 10));
        Assert.Equal(1, CombatFacing.Toward(10, 10, 20, 20));
        Assert.Equal(5, CombatFacing.Toward(10, 10, 0, 0));
    }

    private static PlacedObject PlaceFightingDude(GameSession session, int x = 400, int y = 476, int z = 64)
    {
        GameAssets assets = GameAssets.Load();
        KindRecord kind = assets.Kinds[0];
        int record = FirstFreeRecord(session.ObjectPoolBytes);
        ObjectPool.SetHealth(session.ObjectPoolBytes, record, 12);
        var dude = new PlacedObject(
            session.World.Objects.Count,
            actor: -1,
            kind.Index,
            kind.Name,
            x << 2,
            y << 2,
            z << 2,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight),
            record,
            script: 360,
            kind.Flags);
        session.World.Objects.Add(dude);
        session.StartObjectScript(dude);
        return dude;
    }

    private static int FirstFreeRecord(byte[] pool)
    {
        for (int record = 0; record < ObjectPool.RecordCount; record++)
        {
            if (record != ObjectPlacement.JakeRecord && ObjectPool.GetHealth(pool, record) == 0)
            {
                return record;
            }
        }

        throw new InvalidOperationException("No free state record.");
    }

    private static GameSession LoadMorgue(GameRandom? random = null)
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
            random,
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings, pictures: assets.PictureOf);
    }

    private static GameRandom Zeros(int count) =>
        new GameRandom(() => 0);

    private static GameRandom ZerosThen(ushort firstFail)
    {
        int draws = 0;
        return new GameRandom(() => draws++ == 0 ? firstFail : (ushort)0);
    }

    private static SessionInput Idle() => new(WalkInput.None, PointerInput.None, false, false, 0);
}
