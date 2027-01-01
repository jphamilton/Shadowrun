using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Matrix;
using Shadowrun.Core.Save;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Playthrough;

/// <summary>
/// A game without a window. It takes the buttons of the pad for each frame and uses them, and loads rooms, as
/// <c>ShadowrunGame</c> in the Host does. A change there needs the same change here.
/// </summary>
internal sealed class PlayedGame
{
    private sealed record Checkpoint(
        GameState State,
        Overworld World,
        GameSession Session,
        uint Luck,
        long Frames,
        int Rooms,
        PadButtons Held,
        object Memory);

    private readonly GameAssets _assets = GameAssets.Load();
    private readonly GameRandom _random;
    private readonly ScriptCatalog _scripts;
    private readonly ConversationBook _dialogs;
    private readonly ActorDefinition[] _actors;
    private readonly KindDefinition[] _kinds;
    private readonly IReadOnlyList<IReadOnlyList<HitBox>> _actionBoxes;
    private readonly int[] _headers;
    private readonly MatrixCatalog _matrix;
    private readonly ObjectPictureSource _pictures;
    private readonly ObjectSnapshot _snapshot = new();
    private readonly HashSet<object> _loggedNotices = new(ReferenceEqualityComparer.Instance);
    private GameState? _state;
    private Overworld? _world;
    private GameSession? _session;
    private string _loggedLine = "";
    private PadButtons _held;
    private uint _luck;

    public PlayedGame(uint seed, Action<string> log)
    {
        Log = log;
        _luck = seed;
        _random = new GameRandom(NextRandom);
        _scripts = new ScriptCatalog(_assets.Scripts.Select(script => new ScriptProgram(
            script.Index,
            script.ScratchBytes,
            script.StackBytes,
            script.ArgumentBytes,
            script.ReturnBytes,
            script.Bytecode)).ToArray());
        _dialogs = new ConversationBook(_assets.Dialogs.Select(dialog => new ConversationDialog(
            dialog.Index,
            dialog.Entries.Select(entry => new ConversationEntry(
                entry.Key,
                entry.LearnedKeywords,
                entry.ScriptId,
                entry.Text)).ToArray(),
            dialog.Music,
            dialog.MirrorPortrait)).ToArray());
        _actors = _assets.Actors
            .Select(actor => new ActorDefinition(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script))
            .ToArray();
        _kinds = _assets.Kinds.Select(kind => new KindDefinition(
            kind.Index,
            kind.Name,
            kind.Flags,
            new HitBox(kind.BoxX0, kind.BoxX1, kind.BoxY0, kind.BoxY1, kind.BoxHeight))).ToArray();
        _actionBoxes = _assets.KindActions.Select(kind =>
            (IReadOnlyList<HitBox>)kind.Actions.Select(action =>
                new HitBox(action.BoxX0, action.BoxX1, action.BoxY0, action.BoxY1, action.Height)).ToArray()).ToArray();
        _headers = _assets.Locations.Entries.Select(entry => entry.HeaderIndex ?? 0xFFFF).ToArray();
        _matrix = _assets.Matrix.ToCatalog();
        _pictures = _assets.PictureOf;
        object[] gameData =
        [
            _random, _pictures, _scripts, _dialogs, _actors, _kinds, _actionBoxes, _headers, _matrix, _assets.Lines,
            _assets.Keywords, _assets.TextNumbers, _assets.Sound.DialogMusicModes, _assets.Font.Widths,
            _assets.Cutscenes, _assets.WaveTable, _assets.ActionTimings
        ];
        foreach (object data in gameData)
        {
            _snapshot.Share(data);
        }
    }

    public Action<string> Log { get; }
    public GameState State => _state ?? throw new StallException("no game has started");
    public Overworld World => _world ?? throw new StallException("no game has started");
    public GameSession Session => _session ?? throw new StallException("no game has started");
    public long Frames { get; private set; }

    /// <summary>How many rooms were entered. A new number means a new room, even when the location is the same.</summary>
    public int Rooms { get; private set; }

    /// <summary>The room loop ended and the start menu would open.</summary>
    public bool Over { get; private set; }
    public bool Died { get; private set; }
    public bool LackedMoney { get; set; }

    public void NewGame()
    {
        Begin(null);
        State.Bomb.Stop();
        State.Party.Clear();
        Enter(GameState.NewGameLocationId);
    }

    public void Resume(int slot)
    {
        Begin(State.Sram);
        SaveGameSerializer.ReadSlot(State, State.Sram.AsSpan(slot * SaveChecksum.SlotStride, SaveChecksum.SlotSize));
        State.Bomb.Stop();
        Enter(State.LocationId);
    }

    public byte[] Save(object memory) =>
        _snapshot.Save(new Checkpoint(State, World, Session, _luck, Frames, Rooms, _held, memory));

    public object Load(byte[] bytes)
    {
        var checkpoint = (Checkpoint)_snapshot.Load(bytes);
        _state = checkpoint.State;
        _world = checkpoint.World;
        _session = checkpoint.Session;
        _luck = checkpoint.Luck;
        Frames = checkpoint.Frames;
        Rooms = checkpoint.Rooms;
        _held = checkpoint.Held;
        Over = false;
        Died = false;
        return checkpoint.Memory;
    }

    public void ChangeLuck(int amount) => _luck += (uint)amount;

    public void Frame(PadButtons pad)
    {
        if (Over)
        {
            return;
        }

        PadButtons pressed = pad & ~_held;
        _held = pad;
        Frames++;
        int? destination = Session.Tick(ReadInput(pad, pressed));
        Session.TakeAudioCues();
        LogTalk();
        if (Session.LocationLoopEnded)
        {
            Log("  The start menu opens.");
            Over = true;
            return;
        }

        if (destination == GameSession.PlayerDeathLocation)
        {
            Died = true;
            throw new StallException($"Jake died in room {World.LocationId}");
        }

        if (destination is int room)
        {
            Enter(room);
        }
    }

    private static CollisionVolume Volume(LocationBox box) =>
        new(box.LowX, box.LowY, box.LowZ, box.HighX, box.HighY, box.HighZ);

    private static ushort PackHeldPad(PadButtons pad)
    {
        ReadOnlySpan<PadButtons> fromTopBit =
        [
            PadButtons.B, PadButtons.Y, PadButtons.Select, PadButtons.Start, PadButtons.Up, PadButtons.Down,
            PadButtons.Left, PadButtons.Right, PadButtons.A, PadButtons.X, PadButtons.L, PadButtons.R
        ];
        int word = 0;
        for (int i = 0; i < fromTopBit.Length; i++)
        {
            if ((pad & fromTopBit[i]) != 0)
            {
                word |= 0x8000 >> i;
            }
        }

        return (ushort)word;
    }

    private ushort NextRandom()
    {
        _luck = (_luck * 1664525) + 1013904223;
        return (ushort)(_luck >> 16);
    }

    private void Begin(byte[]? sram)
    {
        GameState state = GameState.CreateNewGame();
        if (sram is not null)
        {
            state.Sram = sram;
        }

        state.ApplyOptions();
        state.EnsurePool(_assets.NewGameObjectPool);
        _state = state;
    }

    private SessionInput ReadInput(PadButtons pad, PadButtons pressed)
    {
        bool Held(PadButtons buttons) => (pad & buttons) != 0;
        bool Pressed(PadButtons buttons) => (pressed & buttons) != 0;

        bool targeting = Session.ItemUseTargeting;
        bool partyOpen = Session.PartyView is not null;
        bool matrixOpen = Session.Matrix is { Finished: false };
        bool sceneOpen = Session.Cutscene is { Finished: false };
        bool menuOpen = matrixOpen
            || sceneOpen
            || Session.Conversation is not null
            || Session.Menu is not null
            || Session.StatusView is not null
            || Session.ChoiceMenu is not null
            || Session.KarmaView is not null
            || partyOpen;
        bool free = !menuOpen && !targeting;
        bool confirm = Pressed(targeting || Session.WaitsForButton || partyOpen
            ? KeyboardMap.TargetConfirm
            : KeyboardMap.MenuConfirm);
        WalkInput walk = matrixOpen || sceneOpen
            ? WalkInput.None
            : new WalkInput(
                Held(PadButtons.Up),
                Held(PadButtons.Down),
                Held(PadButtons.Left),
                Held(PadButtons.Right));
        MatrixInput matrix = matrixOpen
            ? new MatrixInput(
                Held(PadButtons.Up),
                Held(PadButtons.Down),
                Held(PadButtons.Left),
                Held(PadButtons.Right),
                Pressed(PadButtons.A),
                Pressed(PadButtons.B),
                Pressed(PadButtons.X))
            : MatrixInput.None;
        return new SessionInput(
            walk,
            ReadPointer(pad, pressed, menuOpen, targeting),
            confirm,
            Pressed(PadButtons.Select),
            Pressed(PadButtons.Down) ? 1 : Pressed(PadButtons.Up) ? -1 : 0,
            free && Pressed(PadButtons.Start),
            free && Pressed(PadButtons.Y),
            matrix,
            free && Pressed(PadButtons.Select),
            sceneOpen && Pressed(PadButtons.B | PadButtons.Start),
            PackHeldPad(pad),
            Pressed(PadButtons.L) ? -1 : Pressed(PadButtons.R) ? 1 : 0);
    }

    private PointerInput ReadPointer(PadButtons pad, PadButtons pressed, bool menuOpen, bool targeting)
    {
        bool glove = (pressed & KeyboardMap.ActionGlove) != 0;
        bool a = (pressed & PadButtons.A) != 0;
        bool x = (pressed & PadButtons.X) != 0;
        PointerKind kind = World.Pointer.Kind;
        bool open = kind != PointerKind.Closed;
        bool free = !menuOpen && !targeting;
        bool close = free
            && ((glove && kind is PointerKind.Crosshair or PointerKind.Spell)
                || ((a || x) && kind == PointerKind.Action));
        return new PointerInput(
            false,
            0,
            0,
            glove && !open && free,
            !menuOpen && (targeting
                ? (pressed & KeyboardMap.TargetConfirm) != 0
                : kind == PointerKind.Action && glove),
            a && kind != PointerKind.Crosshair && free && !close,
            kind == PointerKind.Crosshair && !menuOpen && a,
            kind == PointerKind.Crosshair && !menuOpen && (pad & PadButtons.A) != 0,
            close,
            x && (!open || kind == PointerKind.Crosshair) && free && !close,
            kind == PointerKind.Spell && free && x,
            Button: (pressed & PadButtons.B) != 0
                ? GloveButton.List
                : (pressed & PadButtons.L) != 0 ? GloveButton.Examine : GloveButton.Handle);
    }

    private void Enter(int location)
    {
        if (_assets.Locations.Entries[location].HeaderIndex is null)
        {
            return;
        }

        LocationEntry spawn = _assets.Locations.Entries[location];
        LocationHeader header = _assets.GetLocation(location);
        DrawingRecord drawing = _assets.GetDrawing(header.Drawing);
        State.Music.ForRoom(header.Music, (State.BackgroundMusic & BackgroundMusic.RoomBit) != 0);
        State.EnsurePool(_assets.NewGameObjectPool);
        List<PlacedObject> objects =
        [
            .. ObjectPlacement.Place(
                header.Actors.Select(actor => new HeaderActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
                _actors,
                _kinds,
                State.ObjectPool,
                State.Flags.Progress,
                spawn.X,
                spawn.Y,
                spawn.Z)
        ];
        ObjectPlacement.PlaceHired(objects, State.Party, _actors, _kinds, spawn.X, spawn.Y, spawn.Z, spawn.Facing);
        _world = new Overworld(
            location,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            BuildCollision(header, drawing),
            header.Camera is LocationCamera camera
                ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
                : null,
            header.Exits.Select(exit => new RoomExit(Volume(exit.Box), exit.Destination)).ToArray(),
            objects,
            header.Scripts.Select(trigger => new RoomScript(Volume(trigger.Box), trigger.Script)).ToArray());
        State.LocationId = location;
        State.Random = _random;
        _world.ControlType = State.ControlType;
        _session = new GameSession(
            State,
            _world,
            _scripts,
            _dialogs,
            _assets.Lines,
            _assets.Keywords,
            _assets.TextNumbers,
            header.Points.Select(point => (point.X, point.Y, point.Z)).ToArray(),
            _actors,
            _kinds,
            _headers,
            State.ObjectPool,
            matrixCatalog: _matrix,
            locationMusic: header.Music,
            dialogMusicModes: _assets.Sound.DialogMusicModes,
            fontWidths: _assets.Font.Widths,
            cutscenes: _assets.Cutscenes,
            actionBoxes: _actionBoxes,
            waveTable: _assets.WaveTable,
            actionTimings: _assets.ActionTimings,
            colourCycles: [],
            pictures: _pictures,
            cover: _assets.ComposeLocationCover(location));
        Rooms++;
        Log($"== room {location} at {spawn.X},{spawn.Y},{spawn.Z}, frame {Frames}");
    }

    private CollisionWorld BuildCollision(LocationHeader header, DrawingRecord drawing) =>
        CollisionWorld.Build(
            header.Collision.Select(Volume),
            header.Scripts.Select(script => Volume(script.Box)).Concat(header.Exits.Select(exit => Volume(exit.Box))),
            drawing.FirstLayer.Concat(drawing.SecondLayer).Select(item => new FurniturePlacement(
                item.X,
                item.Y,
                item.Z,
                item.FlipHorizontal,
                _assets.ObjectTypes[item.Type].Boxes.Select(box =>
                    new FurnitureBox(box.X, box.XSize, box.Y, box.YSize, box.Z, box.ZSize)).ToArray())),
            header.Sight.Select(wall => new SightWall(wall.X0, wall.Y0, wall.X1, wall.Y1, wall.Height)));

    private void LogTalk()
    {
        foreach (var notice in Session.Notices)
        {
            LackedMoney |= notice.Text.Contains("Not enough money", StringComparison.Ordinal);
            if (_loggedNotices.Add(notice))
            {
                Log($"  [{OneLine(notice.Text)}]");
            }
        }

        string line = Session.Conversation?.Line ?? "";
        if (line != _loggedLine && line.Length > 0)
        {
            Log($"  \"{OneLine(line)}\"");
        }

        _loggedLine = line;
    }

    private static string OneLine(string text) => new(text.Select(letter => letter < ' ' ? ' ' : letter).ToArray());
}
