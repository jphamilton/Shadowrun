using Shadowrun.Core.Audio;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.Inventory;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Matrix;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Save;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Spells;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;

namespace Shadowrun.Core;

public enum ConversationPhase
{
    Greeting,
    Menu,
    Ask,
    Answer
}

public sealed class ConversationUi
{
    public int Dialog { get; init; }
    public int PartnerSlot { get; init; }
    public string Line { get; set; } = string.Empty;
    public IReadOnlyList<string> Lines { get; set; } = [];

    /// <summary>The texts that were printed one after the other to make the line.</summary>
    public IReadOnlyList<string> Parts { get; set; } = [];
    public ConversationPhase Phase { get; set; }
    public int GreetingFrames { get; set; }
    public int Selection { get; set; }
    public IReadOnlyList<string> Choices { get; set; } = [];
    public IReadOnlyList<string> MenuChoices { get; set; } = [];
    public IReadOnlyList<byte> AskKeys { get; set; } = [];
    public WindowCells TextWindow { get; init; } = WindowLayout.TalkText;
    public WindowCells MenuWindow { get; init; } = WindowLayout.TalkMenu;
    public int JakePortraitDialog { get; init; }
    public bool MirrorPartner { get; init; }
    public PortraitWipe Portraits { get; } = new(PortraitWipe.TalkLoadFrames);
}

public sealed class ActionMenuUi
{
    public PlacedObject Target { get; init; } = null!;
    public IReadOnlyList<ActionChoice> Choices { get; init; } = [];
    public int Selection { get; set; }
    public WindowCells Window { get; init; }
}

public readonly record struct SessionInput(
    WalkInput Walk,
    PointerInput Pointer,
    bool Confirm,
    bool Cancel,
    int MenuDelta,
    bool OpenStatus = false,
    bool OpenItems = false,
    MatrixInput Matrix = default,
    bool OpenParty = false,
    bool SkipScene = false,
    ushort HeldPad = 0,
    int PageDelta = 0);

public sealed class ChoiceMenuUi
{
    public required string Kind { get; init; }
    public required IReadOnlyList<string> Choices { get; init; }
    public int Selection { get; set; }
    public WindowCells Window { get; init; }
    public int PageRows => Math.Min(MenuLoop.ActionPageRows, Window.Rows - 2);
}

public readonly record struct CutsceneRequest(int Scene, int Argument, int ReturnLocation);

public sealed class PartyUi
{
    public required string Heading { get; init; }
    public required IReadOnlyList<PartySheetRow> Rows { get; init; }
    public WindowCells Window { get; init; }
}

public sealed record PartySheetRow(string Name, byte Health, byte HealthMaximum, byte MagicPoints, byte MagicPointMaximum);

public sealed class CutscenePlayback
{
    public CutscenePlayback(int scene, bool mirrored, int argument, int returnLocation, SceneMotion? motion = null, EndingScene? ending = null)
    {
        Motion = motion;
        Ending = ending;
        Mirrored = mirrored;
        Scene = scene;
        Argument = argument;
        ReturnLocation = returnLocation;
    }

    public int Scene { get; }
    public bool Mirrored { get; }

    /// <summary>The moving picture, or null in the ending over the title city.</summary>
    public SceneMotion? Motion { get; }

    public EndingScene? Ending { get; }
    public int Argument { get; }
    public int ReturnLocation { get; }
    public bool Finished { get; set; }
}

public sealed class GameSession : IScriptHost
{
    public const int GreetingFrames = 61;
    public const ushort TimerEvent = 1;
    public const ushort TalkEvent = 2;
    public const ushort ArrivedEvent = 4;
    public const ushort AnimationEvent = 8;
    public const ushort DefeatedEvent = 0x800;
    public const ushort ConversationWaitMask = 0xFFFF;
    public const int UnarmedNotice = 3;
    private const ushort SkipSceneButtons = 0x9000;
    public const int TargetNotVisibleNotice = 6;
    public const int ShotNoticeFrames = 60;
    public const int HarmlessNoticeFrames = 30;
    public const int KarmaGainFrames = 120;
    private const int KarmaLine = 927;
    public const int BombNoticeFrames = 180;
    private const int BombHoursLine = 982;
    private const int BombLastHourLine = 983;
    public const int BlockedShotLimit = 5;
    private const ushort ShotStopped = 1;
    private const ushort TargetDefeated = 0xFFFF;
    private const ushort AttackedFlag = 0x0010;
    public const int AfterFireFrames = 10;
    public const int BlockedRecoveryFrames = 30;
    public const int WiredBlockedRecoveryFrames = 20;
    public const byte AutomaticWeaponKind = 1;
    public const string NoSpellNotice = "No spell selected!";
    public const ushort JakeObjectNumber = 0x08B2;
    public const int PlayerDeathWaitFrames = 30;
    public const int PlayerDeathLocation = 346;
    public const int PlayerDeathEffect = 0x14;
    private const int FullEffectLevel = 0xFF;
    private const int AlertVoices = 0x07;
    private const int MenuConfirmLevel = 0x40;
    private const int MenuConfirmVoices = 0x03;
    private const ushort NoSlot = 0xFFFF;
    public const int PlayerDeathKind = 0xB8;
    public const int PlayerDeathScript = 381;
    public const int PlayerDeathSkipWord = 5;

    /// <summary>The step of the ending to play. While it is not 0, scripts move Jake instead of the pad.</summary>
    public const int EndingStepWord = 22;
    public const int EndingScript = 38;
    public const ushort ShopHolder = 0x1538;
    public const ushort MenuWaitMask = 0xFFFD;
    public const ushort StatusWaitMask = 0xFFFB;
    public const ushort ItemUseWaitMask = 0xFFFC;
    public const int ItemUseReach = 0x81;
    public const int NotEnoughMoneyNotice = 2;
    public const int BuyYesLine = 934;
    public const int BuyNoLine = 935;
    public const int ExitLine = 903;
    public const int SaveGameLine = 980;
    public const int UseKarmaLine = 981;
    public const int SaveGame1Line = 978;
    public const int SaveGame2Line = 979;
    public const int BombSaveLine = 897;
    public const int SpeechFrames = 30;
    private const int SpeechSoundOdds = 0x3333;
    private const int SpeechLevel = 0x20;
    private const int SpeechVoices = 0x03;
    private static readonly int[] SpeechSounds = [0x18, 0x1A, 0x1C];

    private static readonly byte[] NativeArguments =
    [
        1, 1, 1, 2, 3, 1, 1, 1, 1, 1, 1, 1, 1, 2, 3, 1, 6, 0, 2, 1, 2, 2, 1, 1, 0, 1, 1, 2, 0, 2, 1, 1,
        0, 1, 1, 4, 2, 2, 2, 2, 0, 1, 0, 1, 2, 1, 0, 3, 2, 1, 1, 2, 2, 1, 1, 1, 1, 1, 1, 1, 0, 5, 1, 2,
        1, 1, 2, 1, 1, 0, 1, 1, 1, 1, 0, 2, 4, 1, 1, 1, 1, 1, 2, 2, 3, 1, 1, 1, 0, 0, 2, 1, 1, 1, 1, 1,
        2, 0, 2, 0, 1, 1, 2, 0, 2, 2, 2, 0, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 1, 1, 7, 4, 2, 1, 2, 5, 0, 0,
        2, 0, 4, 1, 0, 1, 2, 0, 0, 0, 0, 1, 1, 0, 0, 1, 1, 2, 1, 0, 2, 2, 1, 1, 1, 1, 2, 2, 2, 1, 2, 2,
        1, 1, 0, 1, 0, 1, 0, 1, 5, 4, 1, 1, 1, 1, 1, 1, 2, 2, 2, 1, 2, 2, 1, 0, 1, 3, 1, 2, 0, 1, 1, 1,
        0, 0, 1, 0, 1, 1, 1, 7, 0, 0, 2, 1, 1, 0, 2, 0, 2, 3, 0, 1, 0, 1, 1, 0, 2, 0, 1
    ];

    private static readonly byte[] NativeReturns =
    [
        0, 2, 2, 0, 0, 0, 2, 2, 2, 0, 2, 0, 2, 0, 0, 2, 2, 0, 0, 2, 0, 0, 0, 2, 0, 2, 0, 0, 0, 0, 0, 2,
        0, 0, 2, 0, 0, 0, 0, 0, 2, 2, 0, 2, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 2, 0,
        2, 2, 2, 0, 2, 0, 2, 2, 2, 0, 2, 0, 0, 0, 2, 2, 2, 2, 0, 0, 0, 0, 0, 2, 2, 2, 2, 0, 2, 2, 0, 2,
        0, 2, 2, 2, 0, 0, 0, 2, 0, 2, 0, 2, 0, 0, 2, 0, 0, 0, 2, 2, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 2, 0,
        0, 0, 0, 0, 2, 2, 0, 0, 2, 2, 2, 0, 0, 0, 2, 2, 2, 2, 2, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 2, 0,
        0, 0, 0, 2, 2, 2, 0, 0, 2, 0, 2, 0, 0, 0, 0, 0, 0, 2, 0, 2, 0, 0, 0, 2, 0, 0, 2, 0, 2, 0, 2, 0,
        2, 2, 2, 2, 0, 2, 2, 0, 0, 2, 0, 2, 2, 2, 0, 2, 0, 0, 2, 2, 2, 2, 0, 2, 2, 0, 0
    ];

    private readonly ScriptCatalog _scripts;
    private readonly ConversationBook _dialogs;
    private readonly IReadOnlyList<string> _lines;
    private readonly IReadOnlyList<string> _keywords;
    private readonly IReadOnlyList<string> _textNumbers;
    private readonly IReadOnlyList<(int X, int Y, int Z)> _points;
    private readonly IReadOnlyList<ActorDefinition> _actors;
    private readonly IReadOnlyList<KindDefinition> _kinds;
    private readonly IReadOnlyList<int> _locationHeaders;
    private readonly byte[] _pool;
    private readonly List<ScriptTask> _tasks = [];
    private readonly Dictionary<int, ScriptTask> _objectTasks = [];
    private readonly FightList _fight = new();
    private ushort _encounterLock;
    private bool _healthBarOn = true;
    private ushort _heldPad;
    private ushort _playerHitFrames;
    private bool _playerDying;
    private int _playerDeathFrames;
    private ushort _locationLoopWord;
    private ushort _locationEndWord;
    private readonly GameRandom _random;
    private PlayerWait _playerWait;
    private int _playerWaitFrames;
    private int _poseAfterWait;
    private int _aimAction;
    private int _blockedShots;
    private ushort _harmlessHits;
    private ushort _effectCount;
    private bool _fightCounted;
    private ushort _fightKarmaMark;
    private ushort _aimTarget;
    private byte _castingLock;
    private byte _armorCasts;
    private byte _freezeCasts;
    private byte _spiritActive;
    private ushort _selectedRunner;
    private const string RunnerSpellMenu = "runnerspell";
    private IReadOnlyList<MagicChoice> _runnerSpells = [];
    private ushort _statusObjectSlot;
    private ScriptTask? _heldItemTask;
    private ScriptTask? _itemUseTask;
    private int _itemUseMover;
    private ScriptTask? _runnerSpellTask;
    private ushort _runnerSpellTarget;
    private ScriptTask? _buttonWaitTask;
    private int _speechFrames;
    private bool _saveRefused;
    private InventoryClass _heldItemClass;
    private bool _heldItemItemsOnly;
    private bool _heldItemNoticeWaits;

    // A script asked for the open talk or status sheet to close, or Select did. Each reads it only between its steps.
    private bool _endWindows;
    private ScriptTask? _talkTask;

    // The room's frame, held up in the middle while a window is open.
    private IEnumerator<bool>? _roomFrame;
    private SessionInput _roomInput = new(WalkInput.None, PointerInput.None, false, false, 0);
    private int? _destination;
    private readonly MatrixCatalog? _matrixCatalog;
    private MatrixRequest? _pendingMatrix;
    private readonly List<AudioCue> _audioCues = [];
    private readonly MenuLoop _menuLoop = new();
    private long _tickNumber;
    private long _lastMenuTick = -1;
    private readonly IReadOnlyList<byte> _dialogMusicModes;
    private int _dialogSavedMusic = MusicModes.Keep;
    private readonly IReadOnlyList<byte> _fontWidths;
    private readonly List<NoticeWindow> _notices = [];
    private readonly CutsceneCatalog _cutscenes;
    private readonly PartyFollow _follow = new();
    private bool _playerStanding = true;

    // Holds Jake's place in the task order. The host plays his script.
    private readonly ScriptTask _jakeTurn = new(new ScriptProgram(0xFFFF, 0, 0, 0, 0, []), [], slot: -1);
    private bool _jakeStarted;
    private bool _jakeAbsent;
    private readonly IReadOnlyList<IReadOnlyList<HitBox>> _actionBoxes;
    private readonly IReadOnlyList<IReadOnlyList<ActionTiming>> _actionTimings;
    private readonly int _locationFacing;
    private ScriptTask? _menuTask;
    private CutsceneRequest? _pendingScene;
    private readonly PathSwarm _pathSwarm = new();
    private readonly CircleOrbit _circleOrbit = new();
    private readonly NagaSwarm _nagaSwarm = new();
    private readonly byte[] _waveTable;
    private readonly ObjectPictureSource _pictures;

    public GameSession(
        GameState state,
        Overworld world,
        ScriptCatalog scripts,
        ConversationBook dialogs,
        IReadOnlyList<string> lines,
        IReadOnlyList<string> keywords,
        IReadOnlyList<string> textNumbers,
        IReadOnlyList<(int X, int Y, int Z)> points,
        IReadOnlyList<ActorDefinition> actors,
        IReadOnlyList<KindDefinition> kinds,
        IReadOnlyList<int> locationHeaders,
        ReadOnlySpan<byte> pool,
        GameRandom? random = null,
        MatrixCatalog? matrixCatalog = null,
        byte locationMusic = MusicModes.Keep,
        IReadOnlyList<byte>? dialogMusicModes = null,
        IReadOnlyList<byte>? fontWidths = null,
        CutsceneCatalog? cutscenes = null,
        IReadOnlyList<IReadOnlyList<HitBox>>? actionBoxes = null,
        byte[]? waveTable = null,
        IReadOnlyList<IReadOnlyList<ActionTiming>>? actionTimings = null,
        IEnumerable<ColourCycle>? colourCycles = null,
        ObjectPictureSource? pictures = null,
        SceneryCover? cover = null)
    {
        State = state;
        World = world;
        _scripts = scripts;
        _dialogs = dialogs;
        _lines = lines;
        _keywords = keywords;
        _textNumbers = textNumbers;
        _points = points;
        _actors = actors;
        _kinds = kinds;
        _locationHeaders = locationHeaders;
        state.EnsurePool(pool);
        _pool = state.ObjectPool;
        _random = random ?? state.Random;
        _cutscenes = cutscenes ?? CutsceneCatalog.Empty;
        _locationFacing = world.Facing;
        _actionBoxes = actionBoxes ?? [];
        _actionTimings = actionTimings ?? [];
        _pictures = pictures ?? (static _ => null);
        Cover = cover ?? SceneryCover.Empty;
        ColourCycles = new ColourCycles(colourCycles ?? []);
        _waveTable = waveTable ?? [];
        ScreenFlash = new ScreenFlash(_waveTable);
        _matrixCatalog = matrixCatalog;
        Matrix = matrixCatalog is null ? null : new MatrixEngine(matrixCatalog, _random);
        _dialogMusicModes = dialogMusicModes ?? [9, 10];
        _fontWidths = fontWidths ?? GameFont.UsaWidths;
        PlacePartyArmour();
        StartPlayerIdle();
        RefillInvincibleJake();
        if (!PlayerPlaced && World.Objects.Count > 0)
        {
            World.Objects[0].Removed = true;
        }

        StartActorScripts();
        ObjectOrder.Join(ArrivalOrder().ToArray());
        PlayLocationMusic(locationMusic);
    }

    public byte[] ObjectPoolBytes => _pool;
    public PathSwarm PathSwarm => _pathSwarm;
    public CircleOrbit CircleOrbit => _circleOrbit;
    public NagaSwarm NagaSwarm => _nagaSwarm;
    public ushort LocationLoopWord => _locationLoopWord;
    public bool LocationLoopEnded => _locationLoopWord != 0 || _locationEndWord != 0;
    public ushort CircleLeaderAlive => _circleOrbit.LeaderWord;
    public int HarmlessHits => _harmlessHits;
    public IReadOnlyList<int> FightSlots => _fight.Slots;

    public GameState State { get; }
    public Overworld World { get; }
    public ColourCycles ColourCycles { get; }
    public ScreenFlash ScreenFlash { get; }

    /// <summary>The picture's brightness. Every room starts black and gets light while it already plays.</summary>
    public BrightnessFade Fade { get; } = BrightnessFade.FromBlack(RoomChange.FadeStep);
    public ObjectOrder ObjectOrder => World.ObjectOrder;
    public SceneryCover Cover { get; }
    public ConversationUi? Conversation { get; private set; }
    public ActionMenuUi? Menu { get; private set; }
    /// <summary>The open status sheet. Sound is quieter while it is up.</summary>
    public StatusUi? StatusView
    {
        get;
        private set
        {
            if (field is null != value is null)
            {
                _audioCues.Add(new AudioCue(
                    AudioCueKind.FadeMainVolume,
                    value is null ? SoundSequencer.MainVolume : SoundSequencer.MenuVolume));
            }

            field = value;
        }
    }
    /// <summary>A scene script can put the bar away. It returns with the next room.</summary>
    public bool HealthBarShown => _healthBarOn && PlayerPlaced;
    public byte JakeHealth => ObjectPool.GetHealth(_pool, ObjectPlacement.JakeRecord);
    public string? Notice => _notices.Count == 0 ? null : _notices[^1].Text;
    public IReadOnlyList<NoticeWindow> Notices => _notices;
    public string? Status { get; private set; }
    public MatrixEngine? Matrix { get; }

    /// <summary>False during the opening, until the wake-up script places Jake.</summary>
    public bool PlayerPlaced => State.Party.Members.Count > 0;

    public ChoiceMenuUi? ChoiceMenu { get; private set; }
    public KarmaUi? KarmaView { get; private set; }
    public bool ItemUseTargeting => _itemUseTask?.PendingNative is 0xD7 or 0xC0 or 0x8E or 0xA5 or 0xA7 or 0xBC;
    public PartyUi? PartyView { get; private set; }
    public CutscenePlayback? Cutscene { get; private set; }

    /// <summary>Black frames before the next room starts to load, while the game's sounds come back.</summary>
    public int RoomWaitFrames { get; private set; }
    public int MusicMode => State.Music.Playing;

    public IReadOnlyList<AudioCue> TakeAudioCues()
    {
        AudioCue[] cues = [.. _audioCues];
        _audioCues.Clear();
        return cues;
    }

    /// <summary>The game stands still until B, Y, A, X, or Select is pressed. Start does not count.</summary>
    public bool WaitsForButton =>
        _buttonWaitTask is not null
        || _heldItemNoticeWaits
        || KarmaView?.Notice is not null
        || StatusView?.Page is StatusPage.Skills or StatusPage.Cyber
        || _notices.Exists(notice => notice.WaitsForButton);

    private bool WindowOpen =>
        KarmaView is not null
        || ChoiceMenu is not null
        || Conversation is not null
        || Menu is not null
        || StatusView is not null
        || PartyView is not null;

    /// <summary>A window that a script opened and now waits for.</summary>
    private bool ScriptWindowOpen =>
        ChoiceMenu is not null
        || KarmaView is not null
        || ItemUseTargeting
        || _buttonWaitTask is not null
        || _notices.Exists(notice => notice.WaitsForButton);

    /// <summary>Scripts, objects, notice counts, and colours all stand still until this is false again.</summary>
    private bool WorldStops => WindowOpen || ItemUseTargeting || WaitsForButton;

    /// <summary>L, R, Start, and Select held with nothing else.</summary>
    public const ushort ResetPad = 0x3030;

    /// <summary>The reset buttons were held: the game starts over from power-on.</summary>
    public bool ResetRequested { get; private set; }

    public int? Tick(SessionInput input)
    {
        if (input.HeldPad == ResetPad)
        {
            ResetRequested = true;
        }

        if (ResetRequested)
        {
            return null;
        }

        _heldPad = input.HeldPad;
        _tickNumber++;
        if (LocationLoopEnded && _roomFrame is null)
        {
            return null;
        }

        if (Matrix is { Finished: false })
        {
            return TickMatrix(input.Matrix);
        }

        if (Cutscene is { Finished: false })
        {
            return TickCutscene(input);
        }

        // It goes on under an open window.
        Fade.Tick();
        Status = null;
        input = input with { Pointer = input.Pointer with { Direction = input.Walk } };
        if (WorldStops)
        {
            TickWindow(input);
            if (WorldStops)
            {
                return null;
            }

            // The button that closed the window is used up. The rest of the frame sees only what is held.
            input = new SessionInput(
                input.Walk,
                PointerInput.None with { Direction = input.Walk },
                Confirm: false,
                Cancel: false,
                MenuDelta: 0,
                HeldPad: input.HeldPad);
        }

        _roomInput = _playerDying || !PlayerPlaced
            ? new SessionInput(WalkInput.None, PointerInput.None, false, false, 0, HeldPad: input.HeldPad)
            : input;
        _roomFrame ??= RunRoomFrame();
        if (_roomFrame.MoveNext())
        {
            return null;
        }

        _roomFrame = null;
        int? destination = _destination;
        _destination = null;
        return destination;
    }

    /// <summary>
    /// Steps the topmost window. When it closes, the script that opened it goes on at once, and a talk or a
    /// status sheet under it goes on after that script.
    /// </summary>
    private void TickWindow(SessionInput input)
    {
        if (_notices.Exists(notice => notice.WaitsForButton))
        {
            TickButtonNotice(input);
        }
        else if (_buttonWaitTask is not null)
        {
            TickButtonWait(input);
        }
        else if (ItemUseTargeting)
        {
            TickItemUseTarget(input);
        }
        else if (KarmaView is not null)
        {
            TickKarma(input);
        }
        else if (ChoiceMenu is not null)
        {
            TickChoiceMenu(input);
        }
        else if (Conversation is not null)
        {
            TickConversation(input);
        }
        else if (Menu is not null)
        {
            TickMenu(input);
        }
        else if (StatusView is not null)
        {
            TickStatus(input);
        }
        else if (input.Cancel || input.Confirm)
        {
            PartyView = null;
        }

        if (_talkTask is not null && !ScriptWindowOpen)
        {
            RunTalkScript();
        }

        if (_heldItemTask is not null && !ScriptWindowOpen && Conversation is null)
        {
            RunHeldItemScript();
        }
    }

    /// <summary>
    /// One frame of the room. It yields while a window that opened inside it is up, and then goes on from
    /// that same place. The scripts run first, and Jake's control is one of them. Then the exits are tested,
    /// and only a frame that stays in the room moves anyone.
    /// </summary>
    private IEnumerator<bool> RunRoomFrame()
    {
        ScreenFlash.Tick();
        ColourCycles.Tick();
        World.ControlType = State.ControlType;
        World.StepPointer(_roomInput.Pointer);
        if (_roomInput.Pointer.Activate && World.Pointer.Kind == PointerKind.Action)
        {
            ActivatePointer(_roomInput.Pointer.Button);
        }

        while (WorldStops)
        {
            yield return true;
        }

        // Newest first. Each script counts its own wait down and runs before the next is visited, so an event
        // raised by a newer one reaches an older one in the same frame. One started here first runs next frame.
        _tasks.RemoveAll(task => task.Ended);
        ScriptTask[] walk = _tasks.ToArray();
        for (int i = walk.Length - 1; i >= 0; i--)
        {
            RunTask(walk[i]);
            while (WorldStops)
            {
                yield return true;
                if (!WorldStops && walk[i] != _jakeTurn)
                {
                    ScriptVm.Run(walk[i], this);
                }
            }
        }

        FinishRoomFrame();
    }

    private void RunTask(ScriptTask task)
    {
        if (task == _jakeTurn)
        {
            if (PlayerPlaced)
            {
                StartJake();
                if (!_jakeAbsent)
                {
                    ControlJake(_roomInput);
                }
            }

            return;
        }

        if (task.Ended || task.Halted || task.Child is { Ended: false })
        {
            return;
        }

        AdvanceWait(task);
        if (!task.Waiting)
        {
            ScriptVm.Run(task, this);
        }
    }

    private void FinishRoomFrame()
    {
        if (PlayerPlaced)
        {
            StartHeaderScripts();
            if (World.FindExit() is int destination)
            {
                _destination = LeaveThrough(destination);
                return;
            }
        }

        if (_pendingMatrix is MatrixRequest request && Matrix is not null)
        {
            _pendingMatrix = null;
            StartMatrix(request);
            return;
        }

        if (_pendingScene is not null)
        {
            _destination = TakePendingScene();
            return;
        }

        StepPlayerHit();
        StepActors();
        if (_jakeAbsent)
        {
            World.Face(World.Objects[ObjectPlacement.JakeSlot].Facing);
        }

        if (_playerHitFrames != 0)
        {
            _follow.Stand();
        }
        else if (PlayerPlaced)
        {
            _follow.Record(World.FineX, World.FineY, World.FineZ, World.Facing);
        }

        World.StepCamera(follow: PlayerPlaced);
        ArrangeObjects();
        TickNotice();
        TickSpeech();
        StepBomb();
    }

    /// <summary>An exit wins over a scene asked for in the same frame. The scene then returns to the new room.</summary>
    private int? LeaveThrough(int destination)
    {
        if (_pendingScene is not CutsceneRequest scene || scene.Scene == CutsceneCatalog.ReloadRoom)
        {
            _pendingScene = null;
            return destination;
        }

        State.LocationId = destination;
        _pendingScene = scene with { ReturnLocation = destination };
        return TakePendingScene();
    }

    /// <summary>Jake's turn among the scripts.</summary>
    private void ControlJake(SessionInput input)
    {
        if (World.Objects[ObjectPlacement.JakeSlot].Halted)
        {
            return;
        }

        StepPlayerDeath();
        if (_playerDying)
        {
            return;
        }

        TickPlayerWait();
        if (_playerWait != PlayerWait.None)
        {
            // Jake takes no input until his shot or cast is over.
            input = input with
            {
                Walk = WalkInput.None,
                OpenStatus = false,
                OpenItems = false,
                OpenParty = false,
                Pointer = PointerInput.None with { Direction = input.Pointer.Direction }
            };
        }

        if (input.OpenParty)
        {
            OpenParty();
            return;
        }

        if (input.OpenStatus || input.OpenItems)
        {
            ushort slot = World.Pointer.Target is { Removed: false } pointed
                ? (ushort)pointed.Slot
                : PlayerObjectSlot();
            OpenStatus(input.OpenItems, slot);
            return;
        }

        PointerKind pointerBefore = World.Pointer.Kind;
        PointerInput pointer = PreparePointer(input.Pointer);
        World.KeepsVelocity = _playerWait != PlayerWait.None;
        World.ControlJake(input.Walk, pointer);
        bool pointing = pointerBefore != PointerKind.Closed || World.Pointer.IsOpen;
        AnimatePlayer(pointing ? WalkInput.None : input.Walk);
        PoseForPointer(pointerBefore, pointer);
        if (_playerWait == PlayerWait.None)
        {
            UseAimPointer(pointerBefore, input.Pointer);
        }
    }

    private void TickButtonWait(SessionInput input)
    {
        if (_buttonWaitTask is not ScriptTask task || !ButtonPressed(input))
        {
            return;
        }

        _buttonWaitTask = null;
        task.Waiting = false;
        task.PendingNative = null;
    }

    private static bool ButtonPressed(SessionInput input) =>
        input.Confirm || input.Cancel || input.Pointer.Activate || input.OpenItems;

    private void RequestMatrix(ushort[] arguments)
    {
        if (Matrix is null || arguments.Length < 5)
        {
            return;
        }

        FindDecker(arguments[4]);
        _pendingMatrix = new MatrixRequest(
            (byte)arguments[0],
            arguments[1],
            (byte)arguments[2],
            (byte)arguments[3],
            State.MatrixComputer,
            State.MatrixHealth);
        State.LocationId = arguments[1];
    }

    /// <summary>Whatever is not found keeps its value from the run before.</summary>
    private void FindDecker(ushort decker)
    {
        int runner = RunnerCatalog.IndexOf(decker);
        if (runner < 0)
        {
            return;
        }

        State.MatrixComputer = RunnerCatalog.Record(runner, State.Jake).Computer;
        if (State.Party.FindMatrixBody(decker, runner) is ushort body && MemberRecord(body) is int record)
        {
            State.MatrixHealth = ObjectPool.GetHealth(_pool, record);
            State.MatrixRecord = record;
        }
    }

    private int? MemberRecord(ushort objectNumber)
    {
        if (objectNumber == JakeObjectNumber)
        {
            return ObjectPlacement.JakeRecord;
        }

        HiredMember? member = State.Party.Members.FirstOrDefault(hired => hired.ObjectNumber == objectNumber);
        return member is not null && TrySlot((ushort)member.Slot, out PlacedObject? runner)
            ? runner.Record
            : _actors.FirstOrDefault(actor => actor.Index == objectNumber / 7)?.Record;
    }

    private int? TickMatrix(MatrixInput input)
    {
        MatrixEngine matrix = Matrix ?? throw new InvalidOperationException("Matrix engine is missing.");
        MatrixResult result = matrix.Tick(input);
        _audioCues.AddRange(matrix.Sounds);
        if (!matrix.Finished)
        {
            return null;
        }

        State.MatrixHealth = result.Health;
        if (State.MatrixRecord is int deckerRecord)
        {
            ObjectPool.SetHealth(_pool, deckerRecord, result.Health);
        }

        State.MatrixDataBits = result.DataBits;
        State.MatrixDownloadBits = result.DownloadBits;
        State.LocationId = result.ReturnLocation;
        Fade.Blacken();
        State.Music.Playing = MusicModes.Keep;
        return result.ReturnLocation;
    }

    public byte NativeArgumentWords(byte native) =>
        native < NativeArguments.Length ? NativeArguments[native] : (byte)0;

    public byte NativeReturnBytes(byte native) =>
        native < NativeReturns.Length ? NativeReturns[native] : (byte)0;

    public bool NativeYields(byte native) =>
        native is 0x13 or 0x3C or 0x72 or 0x94 or 0x9E or 0xA2 or 0xAF or 0xD7 or 0xC0 or 0x8E
        || (native == 0x89 && ChoiceMenu is not null);

    public ScriptProgram GetScript(int scriptId) => _scripts[scriptId];

    public ScriptTask StartScript(int scriptId, ushort[] arguments, int slot)
    {
        var task = new ScriptTask(_scripts[scriptId], arguments, slot);
        _tasks.Add(task);
        return task;
    }

    /// <summary>Starts a called script. It takes the place right after its caller in the task order.</summary>
    public ScriptTask StartChild(int scriptId, ushort[] arguments, ScriptTask parent)
    {
        var task = new ScriptTask(_scripts[scriptId], arguments, parent.Slot);
        _tasks.Insert(_tasks.IndexOf(parent) + 1, task);
        return task;
    }

    private void StartHeaderScripts()
    {
        int slot = World.Objects.Count > 0 ? World.Objects[0].Slot : 0;
        foreach (RoomScript trigger in World.Scripts)
        {
            if (trigger.Box.Contains(World.CoarseX, World.CoarseY, World.CoarseZ))
            {
                StartScript(trigger.Script, [], slot);
            }
        }
    }

    public void StartObjectScript(PlacedObject obj)
    {
        if (obj.Script == 0xFFFF)
        {
            return;
        }

        ScriptTask task = StartScript(obj.Script, [(ushort)obj.Slot], obj.Slot);
        _objectTasks[obj.Slot] = task;
    }

    public ushort LoadState(ushort address, bool word) => address switch
    {
        0x2DE2 => (ushort)State.LocationId,
        0x2DE6 => State.Party.Tail,
        0x3BFC => State.Jake.Magic,
        0x3BFF => State.Jake.Charisma,
        0x3C05 => State.Jake.Leadership,
        0x3C06 => State.Jake.Negotiation,
        0x3C07 => State.Jake.PowerballLevel,
        0x3C08 => State.Jake.HealLevel,
        0x3C09 => State.Jake.InvisibilityLevel,
        0x3C0A => State.Jake.ArmorLevel,
        0x3C0B => State.Jake.SummonSpiritLevel,
        0x3C0C => State.Jake.FreezeLevel,
        0x3C0D => (ushort)State.Inventory.Nuyen,
        0x3C0F => (ushort)(State.Inventory.Nuyen >> 16),
        0x3C17 => State.Jake.AlternatePortrait ? (ushort)1 : (ushort)0,
        0x3C18 => State.Jake.DermalArmor ? (ushort)1 : (ushort)0,
        0x3C19 => State.Jake.WiredReflexes ? (ushort)1 : (ushort)0,
        0x3C13 => (ushort)State.SelectedSpellScript,
        0x1D87 => _encounterLock,
        0x1D83 => _aimTarget,
        0x1D8E => _castingLock,
        0x1D8B => _armorCasts,
        0x1D8C => _freezeCasts,
        0x1D8D => _spiritActive,
        0x1F7C => _selectedRunner,
        0x1F78 => _statusObjectSlot,
        0x1FEE => _runnerSpellTarget,
        0x1FF8 => ScreenFlash.Word,
        0x0CDE => PlayerObjectSlot(),
        0x1DAD => State.MatrixDownloadBits,
        0x1DAE => State.MatrixDataBits,
        0x1D25 => _circleOrbit.LeaderWord,
        0x1D53 => _circleOrbit.CirclePhaseSpeed,
        0x01E6 => _heldPad,
        0x1FF4 => _locationLoopWord,
        0x1FF6 => _locationEndWord,
        0x1D81 => _playerHitFrames,
        ShotEffects.EffectCountAddress => _effectCount,
        _ => throw new InvalidOperationException($"Script state read ${address:X4} is not mapped.")
    };

    public void StoreState(ushort address, ushort value, bool word)
    {
        switch (address)
        {
            case 0x2DE2:
                State.LocationId = value;
                break;
            case 0x3BFC:
                State.Jake.Magic = (byte)value;
                break;
            case 0x3C05:
                State.Jake.Leadership = (byte)value;
                break;
            case 0x3C06:
                State.Jake.Negotiation = (byte)value;
                break;
            case 0x3C07:
                State.Jake.PowerballLevel = (byte)value;
                break;
            case 0x3C08:
                State.Jake.HealLevel = (byte)value;
                break;
            case 0x3C09:
                State.Jake.InvisibilityLevel = (byte)value;
                break;
            case 0x3C0A:
                State.Jake.ArmorLevel = (byte)value;
                break;
            case 0x3C0B:
                State.Jake.SummonSpiritLevel = (byte)value;
                break;
            case 0x3C0C:
                State.Jake.FreezeLevel = (byte)value;
                break;
            case 0x3C17:
                State.Jake.AlternatePortrait = value != 0;
                break;
            case 0x3C18:
                State.Jake.DermalArmor = value != 0;
                break;
            case 0x3C19:
                State.Jake.WiredReflexes = value != 0;
                break;
            case 0x1D87:
                _encounterLock = value;
                break;
            case 0x1D83:
                _aimTarget = value;
                break;
            case 0x1D8E:
                _castingLock = (byte)value;
                break;
            case 0x1D8B:
                _armorCasts = (byte)value;
                break;
            case 0x1D8C:
                _freezeCasts = (byte)value;
                break;
            case 0x1D8D:
                _spiritActive = (byte)value;
                break;
            case 0x1F7C:
                _selectedRunner = value;
                break;
            case 0x1FF8:
                ScreenFlash.Word = value;
                break;
            case ShotEffects.EffectCountAddress:
                _effectCount = value;
                break;
            case 0x1DAD:
                State.MatrixDownloadBits = (byte)value;
                break;
            case 0x1DAE:
                State.MatrixDataBits = (byte)value;
                break;
            case 0x1D25:
                _circleOrbit.StoreLeaderWord(value);
                break;
            case 0x1D53:
                _circleOrbit.StoreCirclePhaseSpeed(value);
                break;
            case 0x1FF2:
                State.BackgroundMusic = (byte)value;
                break;
            case 0x1FF4:
                _locationLoopWord = value;
                break;
            case 0x1FF6:
                _locationEndWord = value;
                break;
            case 0x1D81:
                _playerHitFrames = value;
                break;
            default:
                throw new InvalidOperationException($"Script state write ${address:X4} is not mapped.");
        }
    }

    public ushort CallNative(byte native, ushort[] arguments, ScriptTask task)
    {
        switch (native)
        {
            case 0x02:
                return RecordFlags(SlotObject(arguments[0]));
            case 0x07:
                return ChooseEnemyTarget(arguments[0]);
            case 0x0F:
                return RunnerStrength(arguments[0]);
            case 0x08:
                return RecordHealth(SlotObject(arguments[0]));
            case 0x14:
                AddArmour(SlotObject(arguments[0]), arguments[1]);
                return 0;
            case 0x27:
                AddPartyHealth(SlotObject(arguments[0]), (byte)arguments[1]);
                return 0;
            case 0x2C:
                AndObjectFlags(SlotObject(arguments[0]), arguments[1]);
                return 0;
            case 0x30:
                SubtractArmour(SlotObject(arguments[0]), arguments[1]);
                return 0;
            case 0x13:
                if (OpenScriptActionMenu(arguments[0], task))
                {
                    task.PendingNative = 0x13;
                }

                return 0;
            case 0x10:
                return ShootWithCallerWeapon(arguments);
            case 0x1B:
                TurnToward(arguments[0], arguments[1]);
                return 0;
            case 0xBA:
                return ActorRecordFlags(arguments[0]);
            case 0x0A:
                return DistanceToJake(SlotObject(arguments[0]));
            case 0x0D:
                OrActorFlags(arguments[0], (byte)arguments[1]);
                return 0;
            case 0x4B:
                AndActorFlags(arguments[0], (byte)arguments[1]);
                return 0;
            case 0x60:
                SetActorFlags(arguments[0], (byte)arguments[1]);
                return 0;
            case 0x12:
                State.Flags.SetScriptWord(ScriptWordIndex(arguments[0]), arguments[1]);
                return 0;
            case 0x9A:
                State.Flags.OrScriptWord(ScriptWordIndex(arguments[0]), arguments[1]);
                return 0;
            case 0x03:
                State.Flags.AndScriptWord(ScriptWordIndex(arguments[0]), arguments[1]);
                return 0;
            case 0x17:
                return LocationHeader(arguments[0]);
            case 0x1D:
                MoveToPoint(SlotObject(arguments[0]), arguments[1], mode: 1);
                return 0;
            case 0x80:
                MoveToPoint(SlotObject(arguments[0]), arguments[1], mode: 0);
                return 0;
            case 0x22:
                return SlotObject(arguments[0]).Armour;
            case 0x2B:
                return DecrementRecordCount(SlotObject(arguments[0]));
            case 0x28:
                return PlayerObjectSlot();
            case 0x33:
                OrSlotFlags(SlotObject(arguments[0]), (byte)arguments[1]);
                return 0;
            case 0x3C:
                OpenSleepMenu(task);
                task.PendingNative = 0x3C;
                return 0;
            case 0x42:
                return ActorHolderEquals(arguments[1], arguments[0]) ? (ushort)0xFFFF : (ushort)0;
            case 0x6D:
                if (arguments[0] != 0)
                {
                    State.AddPhoneNumber(arguments[0]);
                }

                return 0;
            case 0x89:
                return OpenPhoneNumberMenu(task);
            case 0x3B:
                {
                    PlacedObject stopped = SlotObject(arguments[0]);
                    stopped.Motion = false;
                    stopped.MotionWait = 0;
                    return 0;
                }
            case 0x4D:
                ClearVelocity(SlotObject(arguments[0]));
                return 0;
            case 0x3E:
                return (ushort)_random.Below(arguments[0]);
            case 0x48:
                return FightNeighbour(arguments[0]);
            case 0x49:
                ObjectDepth.Fix(SlotObject(arguments[0]));
                return 0;
            case 0x4C:
                RequestEffect(arguments[1], arguments[0], arguments[2], arguments[3]);
                return 0;
            case 0x5F:
                return _fight.Contains(arguments[0]) ? (ushort)0xFFFF : (ushort)0;
            case 0x64:
                HaltObject(SlotObject(arguments[0]));
                return 0;
            case 0x69:
                return CanAttack(arguments[0], arguments[1]) ? (ushort)0xFFFF : (ushort)0;
            case 0x91:
                return DistanceBetween(arguments[0], arguments[1]);
            case 0x4F:
                return CoarsePosition(arguments[0], static obj => obj.FineX);
            case 0x50:
                return CoarsePosition(arguments[0], static obj => obj.FineY);
            case 0x51:
                return CoarsePosition(arguments[0], static obj => obj.FineZ);
            case 0x56:
                RequestRoomChange(arguments[0]);
                return 0;
            case 0xDA:
                State.Flags.RaiseProgress(arguments[0]);
                return 0;
            case 0x57:
                return State.Flags.GetScriptWord(ScriptWordIndex(arguments[0]));
            case 0x5D:
                return (ushort)SlotObject(arguments[0]).Facing;
            case 0x63:
                return _random.Word();
            case 0x6A:
                ActionPlayback.Turn(SlotObject(arguments[0]), arguments[1] & 7);
                return 0;
            case 0x29:
                return FacingTowardPlayer(arguments[0]);
            case 0x6C:
                TurnTowardPlayer(arguments[0]);
                return 0;
            case 0x62:
                return LeapTowardObject(arguments[0], arguments[1]);
            case 0x4E:
                return ChooseFighter(arguments[0]);
            case 0x5A:
                return ShootWithOwnWeapon(arguments[0], arguments[1]);
            case 0x73:
                return (ushort)SpellMotion.StepToward(SlotObject(arguments[0]), SlotObject(arguments[1]));
            case 0x9B:
                RaiseFineZ(arguments[0], arguments[1]);
                return 0;
            case 0x7C:
                Blast(SlotObject(arguments[0]), (byte)arguments[1]);
                return 0;
            case 0x79:
                SetVelocity(SlotObject(arguments[0]), arguments[1], arguments[2], arguments[3]);
                return 0;
            case 0x44:
                return VelocityX(arguments[0]);
            case 0x46:
                return VelocityY(arguments[0]);
            case 0x47:
                return VelocityZ(arguments[0]);
            case 0xB3:
                return unchecked((ushort)((short)arguments[0] >> 1));
            case 0x7A:
                AndSlotFlags(SlotObject(arguments[0]), (byte)arguments[1]);
                return 0;
            case 0x7B:
                State.Inventory.AddKarma(arguments[0]);
                return 0;
            case 0x7E:
                return LocationHeader(State.LocationId);
            case 0x7F:
                _endWindows = true;
                return 0;
            case 0xD7:
                BeginItemUseTarget(task, 0xD7);
                return 0;
            case 0xC0:
                BeginItemUseTarget(task, 0xC0);
                return 0;
            case 0x8E:
                BeginItemUseTarget(task, 0x8E);
                return 0;
            case 0x01:
                OpenRunnerSpells(arguments[0], task);
                return 0;
            case 0x6E:
                return SlotObject(arguments[0]).ActionActive ? (ushort)0 : (ushort)0xFFFF;
            case 0xA5:
                BeginItemUseTarget(task, 0xA5);
                return 0;
            case 0xA7:
                BeginItemUseTarget(task, 0xA7);
                _itemUseMover = arguments[0];
                return 0;
            case 0xAF:
                OpenStatus(itemsOnly: false, arguments[0]);
                task.WaitMask = StatusWaitMask;
                return 0;
            case 0xBC:
                BeginItemUseTarget(task, 0xBC);
                return 0;
            case 0x5C:
                return ActorKindFlags(arguments[0]);
            case 0x1F:
                return ActorKindIndex(arguments[0]);
            case 0x82:
                SetFinePosition(SlotObject(arguments[0]), arguments[1], arguments[2], arguments[3]);
                return 0;
            case 0x8B:
                State.Inventory.AddMagicPoints(SelectedRunner, (byte)arguments[0]);
                return 0;
            case 0x92:
                return TrySlot(arguments[0], out PlacedObject? flagged) ? FlagWord(flagged) : (ushort)0;
            case 0x93:
                StartSelectedSpell();
                return 0;
            case 0x94:
                OpenConversation(arguments[0], arguments[1], task);
                return 0;
            case 0x95:
                SetRecordFlags(SlotObject(arguments[0]), (byte)arguments[1]);
                return 0;
            case 0x99:
                if (Conversation is not null)
                {
                    SetConversationLine(Conversation, TextNumber(arguments[0]));
                }

                return 0;
            case 0xD6:
                if (Conversation is not null)
                {
                    SetConversationLine(Conversation, [.. Conversation.Parts, TextNumber(arguments[0])]);
                }

                return 0;
            case 0x9E:
                task.WaitMask = arguments[0];
                task.WaitFrames = arguments[1];
                task.WaitEvents = 0;
                task.Halted = false;
                // Waiting for nothing removes the task.
                task.Ended = arguments[0] == 0;
                return 0;
            case 0xA2:
                _buttonWaitTask = task;
                task.PendingNative = 0xA2;
                task.Waiting = true;
                return 0;
            case 0x9D:
                ResumeObject(SlotObject(arguments[0]));
                return 0;
            case 0x9F:
                SetRecordHealth(SlotObject(arguments[0]), (byte)arguments[1]);
                return 0;
            case 0xA3:
                return (ushort)(SlotObject(arguments[0]).DepthMode & 0x8001);
            case 0xA8:
                return CreateObject(arguments);
            case 0xAA:
                return SpendMagic(arguments[0]);
            case 0xAB:
                AppendFight(arguments[0]);
                return 0;
            case 0xB2:
                {
                    PlacedObject obj = SlotObject(arguments[0]);
                    obj.DepthMode = (ushort)((obj.DepthMode & 0x7FFE) | arguments[1]);
                    return 0;
                }
            case 0xB4:
                SlotObject(arguments[0]).Dialog = arguments[1];
                return 0;
            case 0xB5:
                PlaceAtPoint(SlotObject(arguments[0]), arguments[1]);
                return 0;
            case 0xB8:
                RemoveObject(SlotObject(arguments[0]));
                return 0;
            case 0xBF:
                RemoveFight(arguments[0]);
                return 0;
            case 0xC7:
                ShowNotice(
                    WindowLayout.Clamp((short)arguments[0], (short)arguments[1], arguments[2], arguments[3], arguments[4]),
                    TextNumber(arguments[5]),
                    arguments[6]);
                return 0;
            case 0xCE:
                OrObjectFlags(SlotObject(arguments[0]), arguments[1]);
                return 0;
            case 0xCB:
                return unchecked((ushort)SlotObject(arguments[0]).ActorOffset);
            case 0xD0:
                SetAction(SlotObject(arguments[0]), arguments[1]);
                return 0;
            case 0xD1:
                {
                    PlacedObject obj = SlotObject(arguments[0]);
                    SetAction(obj, arguments[1]);
                    ActionPlayback.Turn(obj, arguments[2] & 7);
                    return 0;
                }
            case 0x54:
                RequestScene(arguments);
                return 0;
            case 0x6F:
                SetObjectHolder(SlotObject(arguments[0]), JakeObjectNumber);
                return 0;
            case 0x70:
                SetObjectHolder(SlotObject(arguments[0]), ObjectPool.Unheld);
                return 0;
            case 0x72:
                OpenYesNoMenu((short)arguments[0], (short)arguments[1], task);
                task.PendingNative = 0x72;
                return 0;
            case 0x74:
                SetActorHolder(arguments[0], arguments[1]);
                return 0;
            case 0x75:
                GiveItem(arguments[0], arguments[1]);
                return 0;
            case 0xBB:
                GiveActorItem(arguments[0], arguments[1]);
                return 0;
            case 0x78:
                HireRunner(arguments);
                return 0;
            case 0x84:
                return PlayerObjectSlot();
            case 0x98:
                State.Inventory.AddNuyen(arguments[0]);
                return 0;
            case 0xB6:
                State.Inventory.ClampSpendNuyen(arguments[0]);
                return 0;
            case 0xBE:
                return State.Inventory.TrySpendNuyen(arguments[0]) ? (ushort)0xFFFF : (ushort)0;
            case 0xC4:
                SetObjectHolder(SlotObject(arguments[0]), ShopHolder);
                return 0;
            case 0xC5:
                return ObjectHeld(SlotObject(arguments[0])) ? (ushort)0xFFFF : (ushort)0;
            case 0x7D:
                RequestMatrix(arguments);
                return 0;
            case 0x0B:
                PlaceOnTrail(arguments[0]);
                return 0;
            case 0x1A:
                FaceRoomDirection(arguments[0]);
                return 0;
            case 0x20:
                RestoreRunners();
                return 0;
            case 0x24:
                SlotObject(arguments[0]).Armour = arguments[1];
                return 0;
            case 0x34:
                WearArmour(arguments[0], arguments[1]);
                return 0;
            case 0x23:
                EquipWeapon(arguments[0], arguments[1], arguments[2], arguments[3]);
                return 0;
            case 0x45:
                World.Pointer.Close();
                _healthBarOn = false;
                return 0;
            case 0x59:
                return HasFightTarget() ? (ushort)0xFFFF : (ushort)0;
            case 0x5B:
                ClearObjectTask(arguments[0]);
                return 0;
            case 0x76:
                BindObjectTask(arguments[0], task);
                return 0;
            case 0x83:
                RemovePartyMemberBySlot(arguments[0]);
                return 0;
            case 0x71:
                State.Keywords.Learn((KeywordId)(byte)arguments[0]);
                return 0;
            case 0x8F:
                return State.Keywords.Forget((KeywordId)(byte)arguments[0]) ? (ushort)0xFFFF : (ushort)0;
            case 0x97:
                return State.Keywords.Knows((KeywordId)(byte)arguments[0]) ? (ushort)0xFFFF : (ushort)0;
            case 0xCA:
                AddRunnerMagic(arguments[0], (byte)arguments[1]);
                return 0;
            case 0xD5:
                return PartyFightsLeft(arguments[0]);
            case 0xB1:
                return ActionBoxBlocked(arguments[0], arguments[1]);
            case 0x21:
                MoveStraightToPlayer(arguments[0]);
                return 0;
            case 0x2F:
                MoveToCoarsePoint(arguments[0], arguments[1], arguments[2], mode: 0);
                return 0;
            case 0xB9:
                MoveToCoarsePoint(arguments[0], arguments[1], arguments[2], mode: 1);
                return 0;
            case 0x3F:
                WriteFlagWord(SlotObject(arguments[0]), arguments[1]);
                return 0;
            case 0xAD:
                MoveTowardPlayer(arguments[0], mode: 1);
                return 0;
            case 0xB0:
                MoveStraightToObject(arguments[0], arguments[1], mode: 1);
                return 0;
            case 0x25:
                MoveStraightToObject(arguments[0], arguments[1], mode: 0);
                return 0;
            case 0x26:
                AddActorCount(arguments[0], arguments[1]);
                return 0;
            case 0xAE:
                ResetObject(SlotObject(arguments[0]));
                return 0;
            case 0xD4:
                return (ushort)(State.Flags.Progress & 0xFF);
            case 0xA6:
                _notices.Clear();
                return 0;
            case 0xC6:
                return ActorRecordCount(arguments[0]);
            case 0xCC:
                return ActorRecordHolder(arguments[0]);
            case 0x52:
                PanSongLevelToObject(arguments[0], arguments[1]);
                return 0;
            case 0x77:
                StartPathSwarm(arguments[0]);
                return 0;
            case 0xA1:
                _pathSwarm.SetPathStartXyGoal(arguments[0]);
                return 0;
            case 0xBD:
                _pathSwarm.SetPathSpeedXyGoal(arguments[0]);
                return 0;
            case 0x05:
                _pathSwarm.SetPathStartHeightGoal(arguments[0]);
                return 0;
            case 0x16:
                _pathSwarm.SetPathSpeedHeightGoal(arguments[0]);
                return 0;
            case 0x1E:
                _pathSwarm.MoveAlongPath(_waveTable, World.Objects);
                return 0;
            case 0xAC:
                StartSwarmOrbit(arguments[0]);
                return 0;
            case 0x8C:
                MoveSwarmOrbit();
                return 0;
            case 0x5E:
                BobObject(arguments[0]);
                return 0;
            case 0x65:
                BobSecondObject(arguments[0]);
                return 0;
            case 0x31:
                AdvanceOrbitFollower(arguments[0], 0);
                return 0;
            case 0x32:
                AdvanceOrbitFollower(arguments[0], 1);
                return 0;
            case 0x35:
                AdvanceOrbitFollower(arguments[0], 2);
                return 0;
            case 0x36:
                AdvanceOrbitFollower(arguments[0], 3);
                return 0;
            case 0x37:
                AdvanceOrbitFollower(arguments[0], 4);
                return 0;
            case 0x38:
                AdvanceOrbitFollower(arguments[0], 5);
                return 0;
            case 0x39:
                AdvanceOrbitFollower(arguments[0], 6);
                return 0;
            case 0x3A:
                AdvanceOrbitFollower(arguments[0], 7);
                return 0;
            case 0xD8:
                return JumpTowardPoint(arguments[0], arguments[1]);
            case 0x18:
                _circleOrbit.ResetFollowers();
                return 0;
            case 0x09:
                StartNagaSwarm(task);
                return 0;
            case 0xA9:
                AimOrStepNagaSwarm(arguments);
                return 0;
            case 0x85:
                return ChooseNearestPartyMember(arguments[0]);
            case 0x55:
                StartBrightnessFade(arguments[0]);
                return 0;
            case 0x11:
                _locationEndWord = 0xFFFF;
                return 0;
            case 0x2A:
                State.Bomb.Stop();
                return 0;
            case 0xC8:
                State.Bomb.Start();
                return 0;
            case 0xD9:
                _locationLoopWord = 0xFFFF;
                return 0;
            default:
                throw new InvalidOperationException(
                    $"Script {task.Program.Index} called unhandled native ${native:X2}.");
        }
    }

    public void OrRecordFlags(int record, byte bits) => ObjectPool.OrFlags(_pool, record, bits);

    public bool ActorWaitsForTalk(int actor)
    {
        PlacedObject? obj = World.Objects.FirstOrDefault(candidate => candidate.Actor == actor && !candidate.Removed);
        if (obj is null)
        {
            return false;
        }

        ScriptTask? waiter = FindWaiter(obj.Slot);
        return waiter is not null && (waiter.WaitMask & TalkEvent) != 0;
    }

    public ushort ActorWaitMask(int actor)
    {
        PlacedObject? obj = World.Objects.FirstOrDefault(candidate => candidate.Actor == actor && !candidate.Removed);
        if (obj is null)
        {
            return 0;
        }

        return FindWaiter(obj.Slot)?.WaitMask ?? 0;
    }

    public ScriptTask? ObjectTask(int slot) =>
        _objectTasks.TryGetValue(slot, out ScriptTask? task) ? task : null;

    public void OpenConversation(int partnerSlot, int dialogIndex)
    {
        ScreenFlash.Hide();
        World.Pointer.Close();
        _notices.Clear();
        _endWindows = false;
        Conversation = new ConversationUi
        {
            Dialog = dialogIndex,
            PartnerSlot = partnerSlot,
            Phase = ConversationPhase.Greeting,
            GreetingFrames = GreetingFrames,
            JakePortraitDialog = State.Jake.AlternatePortrait
                ? WindowLayout.JakeAlternatePortraitDialog
                : WindowLayout.JakePortraitDialog,
            MirrorPartner = _dialogs[dialogIndex].MirrorPortrait
        };
        PlayDialogMusic(_dialogs[dialogIndex].Music);
    }

    private void StartActorScripts()
    {
        foreach (PlacedObject obj in ArrivalOrder())
        {
            if (obj.Slot == ObjectPlacement.JakeSlot && PlayerPlaced)
            {
                _tasks.Add(_jakeTurn);
            }

            if (obj.Removed || obj.Actor < 0 || obj.Script == 0xFFFF)
            {
                continue;
            }

            ScriptTask task = StartScript(obj.Script, [(ushort)obj.Slot], obj.Slot);
            _objectTasks[obj.Slot] = task;
        }
    }

    /// <summary>A room takes the hired runners first, last one leading, then Jake, then its own actors.</summary>
    private IEnumerable<PlacedObject> ArrivalOrder()
    {
        PlacedObject[] party = State.Party.Members
            .Where(member => (uint)member.Slot < (uint)World.Objects.Count)
            .Select(member => World.Objects[member.Slot])
            .Reverse()
            .ToArray();
        return party.Concat(World.Objects.Except(party));
    }

    /// <summary>
    /// A room whose own script puts the health bar away before Jake's first turn plays without him:
    /// he is not drawn and takes no input. Putting it away later changes neither. During the ending a script
    /// has Jake instead, and he is not drawn until it gives him an action.
    /// </summary>
    private void StartJake()
    {
        if (_jakeStarted)
        {
            return;
        }

        _jakeStarted = true;
        bool ending = State.Flags.GetScriptWord(EndingStepWord) != 0;
        if (!ending && _healthBarOn)
        {
            return;
        }

        _jakeAbsent = true;
        ResetObject(World.Objects[ObjectPlacement.JakeSlot]);
        if (ending)
        {
            StartEndingStep();
        }
    }

    private void StartEndingStep()
    {
        int slot = ObjectPlacement.JakeSlot;
        var task = new ScriptTask(_scripts[EndingScript], [(ushort)slot], slot);
        _tasks.Insert(_tasks.IndexOf(_jakeTurn) + 1, task);
        _objectTasks[slot] = task;
        ScriptVm.Run(task, this);
    }

    private void AdvanceWait(ScriptTask task)
    {
        // The masks for conversations, menus and targets are negative, and end when those close.
        if (!task.Waiting || task.WaitMask == 0 || (short)task.WaitMask < 0)
        {
            return;
        }

        ushort matched = (ushort)(task.WaitMask & task.WaitEvents & 0x6FFE);
        if ((task.WaitMask & TimerEvent) != 0)
        {
            // A wait of 0 frames wraps round and lasts 65536.
            task.WaitFrames = (ushort)(task.WaitFrames - 1);
            if (task.WaitFrames == 0)
            {
                matched |= TimerEvent;
            }
        }

        if (matched == 0)
        {
            return;
        }

        task.Waiting = false;
        task.WaitMask = 0;
        if (NativeReturnBytes(0x9E) != 0)
        {
            task.Stack.Push(matched);
        }
    }

    private PointerInput PreparePointer(PointerInput pointer)
    {
        if (World.Pointer.Kind is PointerKind.Crosshair or PointerKind.Spell)
        {
            // An open aim pointer switches in place instead of opening again over Jake.
            return pointer with { OpenCrosshair = false, OpenSpell = false };
        }

        if (pointer.OpenCrosshair && State.Inventory.Rows[0].WeaponObject is null)
        {
            ShowNotice(WindowLayout.Unarmed, TextNumber(UnarmedNotice), 0, waitsForButton: true);
            pointer = pointer with { OpenCrosshair = false };
        }

        if (pointer.OpenSpell && State.SelectedSpellScript == 0)
        {
            ShowNotice(WindowLayout.NoSpell, NoSpellNotice, 0, waitsForButton: true);
            pointer = pointer with { OpenSpell = false };
        }

        return pointer;
    }

    private void UseAimPointer(PointerKind before, PointerInput pointer)
    {
        PointerKind kind = World.Pointer.Kind;
        if (kind == PointerKind.Crosshair)
        {
            if (WantsFire(pointer))
            {
                FireCrosshair();
            }
            else if (before == kind && pointer.OpenSpell && CanCast(kind))
            {
                SwitchAim(PointerKind.Spell, JakeBody.SpellAimAction);
            }
        }
        else if (kind == PointerKind.Spell)
        {
            if (before == kind && WantsCrosshair(pointer) && State.Inventory.Rows[0].WeaponObject is not null)
            {
                if (_aimAction == 0)
                {
                    // Stand-in: see "Not verified" under Targeting cursor and shots in docs/behavior.md.
                    _aimAction = WeaponAimAction();
                }

                SwitchAim(PointerKind.Crosshair, _aimAction);
            }
            else if (pointer.Cast && CanCast(kind))
            {
                CastSpell();
            }
        }
    }

    private bool WantsFire(PointerInput pointer) =>
        pointer.Fire
        || (pointer.FireHeld
            && State.Inventory.Rows[0].WeaponKind == AutomaticWeaponKind
            && PointsAtHittable);

    // Holding the button is enough for an automatic weapon over a target, and for Summon spirit anywhere.
    private bool WantsCrosshair(PointerInput pointer) =>
        pointer.OpenCrosshair
        || (pointer.FireHeld
            && (State.SelectedSpellScript == SpellCatalog.SummonSpiritScript
                || (State.Inventory.Rows[0].WeaponKind == AutomaticWeaponKind && PointsAtHittable)));

    private bool PointsAtHittable => World.Pointer.Target is { Removed: false, Hittable: true };

    private bool CanCast(PointerKind kind)
    {
        if (State.SelectedSpellScript == 0 || _castingLock != 0)
        {
            return false;
        }

        return PointsAtHittable
            || (kind == PointerKind.Spell && State.SelectedSpellScript == SpellCatalog.SummonSpiritScript);
    }

    private void SwitchAim(PointerKind kind, int action)
    {
        World.Pointer.Switch(kind);
        WaitThenPose(1, action);
    }

    private void FireCrosshair()
    {
        if (ShootPointerTarget() != ShotStopped)
        {
            _blockedShots = 0;
            BeginFireAction();
            return;
        }

        _blockedShots++;
        if (_blockedShots >= BlockedShotLimit)
        {
            _blockedShots = 0;
            ShowNotice(WindowLayout.TargetNotVisible, TextNumber(TargetNotVisibleNotice), ShotNoticeFrames);
        }

        WaitThenPose(State.Jake.WiredReflexes ? WiredBlockedRecoveryFrames : BlockedRecoveryFrames, _aimAction);
    }

    private ushort ShootPointerTarget()
    {
        PlacedObject jake = World.Objects[0];
        ShotWeapon weapon = ShotWeapon.FromEquipment(State.Inventory.Rows[0]);
        PlayShotSound(weapon.Kind, PlayerObjectSlot());
        if (World.Pointer.Target is not { Removed: false } target)
        {
            return 0;
        }

        SightResult sight = LineOfSight.Trace(World.Collision, jake.Body, target.Body);
        if (sight.Blocked)
        {
            return ShotStopped;
        }

        OrObjectFlags(target, AttackedFlag);
        return ResolveShot(jake, target, CombatSkills.FromJake(State.Jake), weapon, sight.LowWall);
    }

    /// <summary>
    /// Returns <see cref="TargetDefeated"/> when the shot takes the last health,
    /// <see cref="ShotStopped"/> after a warning for harmless attacks, and 0 otherwise.
    /// </summary>
    private ushort ResolveShot(PlacedObject shooter, PlacedObject target, CombatSkills skills, ShotWeapon weapon, bool lowWall)
    {
        ShotResult shot = CombatMath.ResolveShot(
            new ShotRequest(
                skills,
                weapon,
                shooter.FineX,
                shooter.FineY,
                shooter.FineZ,
                target.FineX,
                target.FineY,
                target.FineZ,
                SightBlocked: false,
                lowWall),
            _random);
        if (!shot.Hit)
        {
            SpawnMiss(target);
            return 0;
        }

        return ApplyDamage(shooter, target, shot.Damage);
    }

    private void PlayShotSound(byte weaponKind, ushort shooterSlot)
    {
        int? effect = weaponKind switch
        {
            0 => SoundEffectOffsets.LightShot,
            AutomaticWeaponKind => SoundEffectOffsets.AutomaticShot,
            6 => SoundEffectOffsets.LauncherShot,
            _ => null
        };
        if (effect is int offset)
        {
            RequestEffect(offset, shooterSlot, FullEffectLevel, SoundVoices.AllVoices);
        }
    }

    /// <summary>A blast has no shooter, so it leaves no impact mark.</summary>
    private ushort ApplyDamage(PlacedObject? shooter, PlacedObject target, byte damage)
    {
        if (!target.Damageable)
        {
            return CountHarmlessHit(target);
        }

        ushort outcome = 0;
        byte health = target.Record is int record ? ObjectPool.GetHealth(_pool, record) : (byte)0;
        DamageResult result = CombatMath.ApplyHit(health, (byte)target.Armour, damage, _random);
        if (result.Dealt != 0)
        {
            if (target.Record is int healthRecord)
            {
                ObjectPool.SetHealth(_pool, healthRecord, result.RemainingHealth);
            }

            if (result.RemainingHealth == 0)
            {
                DeliverEvent(target.Slot, DefeatedEvent);
                outcome = TargetDefeated;
            }

            SpawnHitSpark(target, result.Draw, result.Dealt);
        }

        if (shooter is not null)
        {
            SpawnImpact(target, shooter.Facing);
        }

        // Jake flinches even when his armour stops all the damage.
        StartPlayerHit(target);
        return outcome;
    }

    private ushort CountHarmlessHit(PlacedObject target)
    {
        if (!target.Hittable)
        {
            return 0;
        }

        _harmlessHits++;
        if (_harmlessHits == CombatMath.HarmlessWarningHits)
        {
            ShowNotice(
                WindowLayout.HarmlessWarning,
                "Jake, do not attack those who mean you no harm.",
                HarmlessNoticeFrames,
                waitsForButton: true);
            return ShotStopped;
        }

        if (_harmlessHits < CombatMath.HarmlessPenaltyHits)
        {
            return 0;
        }

        if (State.Inventory.Karma >= CombatMath.HarmlessKarmaPenalty)
        {
            ShowNotice(
                WindowLayout.HarmlessPenalty,
                "Jake, I must punish you for your lack of compassion. -1 Karma.",
                HarmlessNoticeFrames,
                waitsForButton: true);
        }

        // Less than one whole point of karma is lost without a notice.
        State.Inventory.SpendKarma(CombatMath.HarmlessKarmaPenalty);
        _harmlessHits = 0;
        return ShotStopped;
    }

    private void SpawnMiss(PlacedObject target)
    {
        int heightDraw = _random.Below(ShotEffects.MissHeightRange(target));
        int spot = _random.Below(ShotEffects.MissSpotCount);
        (int x, int y, int z, ushort armour) = ShotEffects.MissPlacement(target, heightDraw, spot);
        SpawnEffect(ShotEffects.MissKind, ShotEffects.MissScript, x, y, z, armour);
    }

    private void SpawnHitSpark(PlacedObject target, int draw, byte dealt)
    {
        (int x, int y, int z, ushort armour) = ShotEffects.HitSparkPlacement(target, draw, dealt);
        SpawnEffect(ShotEffects.HitSparkKind, ShotEffects.HitSparkScript, x, y, z, armour);
    }

    private void SpawnImpact(PlacedObject target, int shooterFacing)
    {
        (int x, int y, int z, ushort armour) = ShotEffects.ImpactPlacement(target, shooterFacing);
        SpawnEffect(ShotEffects.ImpactKind, ShotEffects.MissScript, x, y, z, armour);
    }

    private void SpawnEffect(int kind, int script, int x, int y, int z, ushort armour)
    {
        if (!TryAllocateSlot(out int slot))
        {
            return;
        }

        PlacedObject effect = ShotEffects.Create(slot, kind, script, x, y, z, armour);
        PlaceObject(effect);
        ScriptTask task = StartScript(script, [(ushort)slot], slot);
        _objectTasks[slot] = task;
    }

    private int WeaponAimAction() =>
        State.Inventory.Rows[0].WeaponDamage < JakeBody.HeavyWeaponDamage
            ? JakeBody.LightAimAction
            : JakeBody.HeavyAimAction;

    private void BeginFireAction() =>
        StartActionWait(PlayerWait.FireAction, _aimAction + 1, _aimAction);

    private void StartActionWait(PlayerWait wait, int action, int poseAfter)
    {
        PlacedObject jake = World.Objects[0];
        SetAction(jake, action);
        _playerWait = wait;
        _poseAfterWait = poseAfter;
    }

    private void WaitThenPose(int frames, int action)
    {
        _playerWait = PlayerWait.Frames;
        _playerWaitFrames = frames;
        _poseAfterWait = action;
    }

    private void TickPlayerWait()
    {
        if (_playerWait == PlayerWait.None)
        {
            return;
        }

        PlacedObject jake = World.Objects[0];
        if (_playerWait == PlayerWait.Frames)
        {
            _playerWaitFrames--;
            if (_playerWaitFrames > 0)
            {
                return;
            }
        }
        else
        {
            if (jake.ActionActive && !jake.AnimationDone)
            {
                return;
            }

            if (_playerWait == PlayerWait.CastAction)
            {
                StartSelectedSpell();
                WaitThenPose(1, _poseAfterWait);
                return;
            }

            if (!State.Jake.WiredReflexes)
            {
                WaitThenPose(AfterFireFrames, _poseAfterWait);
                return;
            }
        }

        _playerWait = PlayerWait.None;
        SetAction(jake, _poseAfterWait);
    }

    /// <summary>
    /// Opening a pointer starts its pose. While one is open, Jake turns toward it.
    /// </summary>
    private void PoseForPointer(PointerKind before, PointerInput pointer)
    {
        if (World.Objects.Count == 0 || _playerDying || ItemUseTargeting || _playerWait != PlayerWait.None)
        {
            return;
        }

        PlacedObject jake = World.Objects[0];
        PointerKind kind = World.Pointer.Kind;
        if (kind == PointerKind.Closed)
        {
            if (pointer.Close && before is PointerKind.Crosshair or PointerKind.Spell)
            {
                SetAction(jake, _playerStanding ? JakeBody.IdleAction : JakeBody.WalkAction);
            }

            return;
        }

        if (before != PointerKind.Closed)
        {
            int facing = PointerFacing.Toward(jake, World.Pointer, World.Camera.X, World.Camera.Y);
            World.Face(facing);
            ActionPlayback.Turn(jake, facing);
        }

        if (before == kind)
        {
            return;
        }

        if (kind == PointerKind.Crosshair)
        {
            _aimAction = WeaponAimAction();
            SetAction(jake, _aimAction);
        }
        else
        {
            SetAction(jake, kind == PointerKind.Spell ? JakeBody.SpellAimAction : JakeBody.IdleAction);
        }
    }

    private void PlacePartyArmour()
    {
        if (World.Objects.Count == 0)
        {
            return;
        }

        foreach (PlacedObject placed in World.Objects.Where(IsHiredRunner))
        {
            PlaceRunnerArmour(placed);
        }

        EquipmentRow row = State.Inventory.Rows[0];
        World.Objects[0].Armour = CombatMath.JakeArmorRating(row.ArmorRating, State.Jake.DermalArmor);
        World.Objects[0].Facing = World.Facing;
    }

    private bool IsHiredRunner(PlacedObject obj) =>
        !obj.Removed
        && obj.ActorOffset > 0
        && RunnerCatalog.IndexOf((ushort)obj.ActorOffset) > 0
        && State.Party.Contains((ushort)obj.ActorOffset);

    private void PlaceRunnerArmour(PlacedObject runner) =>
        runner.Armour = State.Inventory.Rows[RunnerCatalog.IndexOf((ushort)runner.ActorOffset)].ArmorRating;

    private void BeginItemUseTarget(ScriptTask task, byte native)
    {
        if (World.Objects.Count > 0)
        {
            if (native == 0xBC)
            {
                World.Pointer.OpenSpell(World.Objects[0], World.Camera.X, World.Camera.Y);
            }
            else
            {
                World.Pointer.OpenAtPlayer(World.Objects[0], World.Camera.X, World.Camera.Y);
            }
        }

        World.Pointer.AllowJake = native is 0xC0 or 0x8E;
        _itemUseTask = task;
        task.PendingNative = native;
        task.WaitMask = ItemUseWaitMask;
        task.Waiting = true;
    }

    private void TickItemUseTarget(SessionInput input)
    {
        World.StepPointer(input.Pointer with
        {
            Close = false,
            OpenAtPlayer = false,
            OpenCrosshair = false,
            OpenSpell = false
        });
        if (input.Confirm || input.Pointer.Activate)
        {
            FinishItemUseTarget();
        }
    }

    private void FinishItemUseTarget()
    {
        if (_itemUseTask is not ScriptTask task)
        {
            return;
        }

        ushort result = 0xFFFF;
        PlacedObject? target = World.Pointer.Target is { Removed: false } pointed ? pointed : null;
        if (task.PendingNative == 0xBC)
        {
            if (target is { Hittable: false })
            {
                return;
            }

            result = target is null ? (ushort)0xFFFF : (ushort)target.Slot;
            _runnerSpellTarget = result;
        }
        else if (task.PendingNative == 0xA5)
        {
            result = target is null ? (ushort)0xFFFF : (ushort)target.Slot;
        }
        else if (task.PendingNative == 0xA7)
        {
            PlacedObject mover = SlotObject((ushort)_itemUseMover);
            (int x, int y) = PointerHit.GroundPoint(
                World.Pointer.PixelX, World.Pointer.PixelY, mover.FineZ, World.Camera.X, World.Camera.Y);
            ActorMotion.StartPoint(mover, x, y, mode: 0);
        }
        else if (target is not null)
        {
            int dx = Math.Abs(World.FineX - target.FineX);
            int dy = Math.Abs(World.FineY - target.FineY);
            int dz = Math.Abs(World.FineZ - target.FineZ);
            if (dx + dy >= ItemUseReach || dz >= ItemUseReach)
            {
                ShowNotice(WindowLayout.TooFar, TextNumber(0), ShotNoticeFrames);
                Status = TextNumber(0);
            }
            else if (task.PendingNative == 0xC0)
            {
                result = (ushort)target.Slot;
            }
            else
            {
                // An object without an actor gives the same answer as no target.
                result = unchecked((ushort)target.ActorOffset);
            }
        }

        World.Pointer.Close();
        task.Result = result;
        task.Waiting = false;
        task.WaitMask = 0;
        _itemUseTask = null;
        if (task == _runnerSpellTask)
        {
            ScriptVm.Run(task, this);
            FinishRunnerSpell();
        }
    }

    /// <summary>Lists a hired runner's spells. The caller waits until one is cast or refused.</summary>
    private void OpenRunnerSpells(ushort slot, ScriptTask task)
    {
        int runner = RunnerIndexOfSlot(slot);
        _statusObjectSlot = slot;
        _selectedRunner = (ushort)(runner << 1);
        _runnerSpells = MagicList.Build(RunnerCatalog.Record(runner, State.Jake), _lines);
        if (_runnerSpells.Count == 1)
        {
            return;
        }

        ChoiceMenu = new ChoiceMenuUi
        {
            Kind = RunnerSpellMenu,
            Choices = _runnerSpells.Select(choice => choice.Label).ToArray(),
            Window = WindowLayout.Clamp(11, 15, 18, _runnerSpells.Count + 2, 0)
        };
        BeginMenuWait(task);
        task.PendingNative = 0x01;
    }

    private void CastRunnerSpell(int selection)
    {
        if (_runnerSpells[selection].Spell is not SpellId spell)
        {
            FinishChoice(0);
            return;
        }

        ChoiceMenu = null;
        byte level = RunnerCatalog.Record(SelectedRunner, State.Jake).SpellLevel(spell);
        _runnerSpellTask = StartScript(SpellCatalog.HiredScript(spell), [level], 0);
        ScriptVm.Run(_runnerSpellTask, this);
        FinishRunnerSpell();
    }

    /// <summary>The order ends once the spell script has its target and first waits, or gives up.</summary>
    private void FinishRunnerSpell()
    {
        if (_itemUseTask is not null && _itemUseTask == _runnerSpellTask)
        {
            return;
        }

        _runnerSpellTask = null;
        FinishChoice(0);
    }

    private void ActivatePointer(GloveButton button)
    {
        PlacedObject? target = World.Pointer.Target;
        if (target is null || target.Removed)
        {
            World.Pointer.Close();
            return;
        }

        if (FindWaiter(target.Slot) is not ScriptTask waiter)
        {
            return;
        }

        ushort mask = waiter.WaitMask;
        bool near = ActionMenu.InReach(World.FineX, World.FineY, World.FineZ, target.FineX, target.FineY, target.FineZ);
        bool distant = button == GloveButton.List && (mask & ActionMenu.DistantMask) != 0;
        if (!near && !distant)
        {
            ShowNotice(WindowLayout.TooFar, TextNumber(0), ShotNoticeFrames);
            Status = TextNumber(0);
            World.Pointer.Close();
            return;
        }

        if ((mask & ActionMenu.GloveMask) == 0)
        {
            return;
        }

        if (button != GloveButton.List)
        {
            DeliverEvent(target.Slot, ActionMenu.Quick(button, mask));
            World.Pointer.Close();
            return;
        }

        if (!near)
        {
            mask &= ActionMenu.DistantListMask;
        }

        IReadOnlyList<ActionChoice> choices = ActionMenu.Build(mask, _lines);
        Menu = new ActionMenuUi
        {
            Target = target,
            Choices = choices,
            Window = WindowLayout.ActionMenu(choices.Count)
        };
    }

    /// <summary>Opens the sheet of a party member. Any other object opens Jake's.</summary>
    private void OpenStatus(bool itemsOnly, ushort slot)
    {
        bool hired = TrySlot(slot, out PlacedObject? member) && IsHiredRunner(member);
        int runner = hired ? RunnerIndexOfSlot(slot) : 0;
        ScreenFlash.Hide();
        World.Pointer.Close();
        _notices.Clear();
        _statusObjectSlot = hired ? slot : PlayerObjectSlot();
        _selectedRunner = (ushort)(runner << 1);
        _endWindows = false;
        StatusFigures figures = RunnerFigures(runner);
        StatusView = new StatusUi
        {
            ItemsOnly = itemsOnly,
            Page = StatusPage.Menu,
            Runner = runner,
            Figures = figures,
            Sheet = StatusScreen.BuildSheet(State, runner, figures, _actors, _kinds, _lines),
            Menu = StatusScreen.BuildMenu(_lines),
            PortraitDialog = runner == 0 && State.Jake.AlternatePortrait
                ? WindowLayout.JakeAlternatePortraitDialog
                : RunnerCatalog.PortraitDialogs[runner],
            Portrait = new PortraitWipe(
                runner == 0 ? PortraitWipe.JakeSheetLoadFrames : PortraitWipe.RunnerSheetLoadFrames,
                narrowsToClose: false)
        };

        if (itemsOnly)
        {
            OpenInventory(InventoryClass.Items, itemsOnly: true);
        }
    }

    /// <summary>The sheet stays for as long as a talk takes to close.</summary>
    private void CloseStatus() => StatusView!.Portrait.Close();

    private void FinishStatus()
    {
        StatusView = null;
        ResumeWaiters(StatusWaitMask);
    }

    private void TickStatus(SessionInput input)
    {
        if (_heldItemNoticeWaits)
        {
            TickHeldItemNotice(input);
            return;
        }

        StatusUi ui = StatusView!;
        if (ui.Portrait.Closing || !ui.Portrait.Opened)
        {
            ui.Portrait.Tick();
            if (ui.Portrait.Closed)
            {
                FinishStatus();
            }

            return;
        }

        if (ui.Page is StatusPage.Skills or StatusPage.Cyber)
        {
            if (input.Cancel && ui.Page == StatusPage.Skills)
            {
                CloseStatus();
                return;
            }

            if (input.Confirm || input.Cancel)
            {
                ShowStatusMenu(ui);
            }

            return;
        }

        IReadOnlyList<string> rows = ui.Page == StatusPage.Menu ? ui.Menu : ui.Rows;
        MenuStep step = StepMenu(input, ui.Selection, rows.Count, ui.PageWindow.Rows - 2);
        ui.Selection = _menuLoop.Selection;
        if (step == MenuStep.Cancel)
        {
            CloseStatus();
            return;
        }

        if (step != MenuStep.Confirm)
        {
            return;
        }

        if (ui.Page == StatusPage.Menu)
        {
            ConfirmStatusMenu(ui);
            return;
        }

        if (ui.Selection == 0)
        {
            if (ui.ItemsOnly)
            {
                CloseStatus();
                return;
            }

            ShowStatusMenu(ui);
            return;
        }

        if (ui.Page == StatusPage.Magic)
        {
            ConfirmMagic(ui);
            return;
        }

        if (ui.Page == StatusPage.Inventory)
        {
            ConfirmHeldItem(ui);
        }
    }

    private void ConfirmStatusMenu(StatusUi ui)
    {
        switch (ui.Selection)
        {
            case 0:
                CloseStatus();
                break;
            case 1:
                OpenInventory(InventoryClass.Items, itemsOnly: false);
                break;
            case 2:
                OpenMagic(ui);
                break;
            case 3:
                OpenInventory(InventoryClass.Weapon, itemsOnly: false);
                break;
            case 4:
                OpenInventory(InventoryClass.Armor, itemsOnly: false);
                break;
            case 5:
                OpenSkills(ui);
                break;
            case 6:
                OpenCyber(ui);
                break;
        }
    }

    private void OpenCyber(StatusUi ui)
    {
        IReadOnlyList<string> cyberware = StatusScreen.BuildCyber(ui.Runner, State.Jake, _lines);
        if (cyberware.Count == 0)
        {
            return;
        }

        ui.Page = StatusPage.Cyber;
        ui.Rows = cyberware;
        ui.Selection = 0;
    }

    private void OpenMagic(StatusUi ui)
    {
        IReadOnlyList<MagicChoice> choices = MagicList.Build(ui.Figures.Record, _lines);
        if (choices.Count == 1)
        {
            RefreshStatusSheet(ui);
            return;
        }

        ui.Page = StatusPage.Magic;
        ui.Rows = choices.Select(choice => choice.Label).ToArray();
        ui.Selection = 0;
    }

    /// <summary>Only Jake arms a spell here. A hired runner's list is for reading.</summary>
    private void ConfirmMagic(StatusUi ui)
    {
        IReadOnlyList<MagicChoice> choices = MagicList.Build(ui.Figures.Record, _lines);
        if (ui.Runner == 0 && (uint)ui.Selection < (uint)choices.Count && choices[ui.Selection].Spell is SpellId spell)
        {
            State.SelectSpell(spell);
        }

        ShowStatusMenu(ui);
        RefreshStatusSheet(ui);
    }

    private void OpenInventory(InventoryClass itemClass, bool itemsOnly)
    {
        StatusUi ui = StatusView!;
        IReadOnlyList<InventoryChoice> choices = InventoryList.Build(
            itemClass,
            _actors,
            _kinds,
            _pool,
            State.Flags.Progress,
            RunnerCatalog.ObjectNumbers[ui.Runner],
            _lines);
        if (!itemsOnly && choices.Count == 1)
        {
            ShowStatusMenu(ui);
            return;
        }

        ui.Page = StatusPage.Inventory;
        ui.InventoryClass = itemClass;
        ui.Rows = choices.Select(choice => choice.Label).ToArray();
        ui.Selection = 0;
        ui.ItemRunning = false;
    }

    private void ConfirmHeldItem(StatusUi ui)
    {
        IReadOnlyList<InventoryChoice> choices = InventoryList.Build(
            ui.InventoryClass,
            _actors,
            _kinds,
            _pool,
            State.Flags.Progress,
            RunnerCatalog.ObjectNumbers[ui.Runner],
            _lines);
        if ((uint)ui.Selection >= (uint)choices.Count || choices[ui.Selection].Actor < 0)
        {
            return;
        }

        StartHeldItem(choices[ui.Selection].Actor, ui);
    }

    private void StartHeldItem(int actorIndex, StatusUi ui)
    {
        if ((uint)actorIndex >= (uint)_actors.Count)
        {
            return;
        }

        ActorDefinition actor = _actors[actorIndex];
        if ((uint)actor.Kind >= (uint)_kinds.Count || !TryAllocateSlot(out int slot))
        {
            return;
        }

        if (!TrySlot(_statusObjectSlot, out PlacedObject? runner) || runner.Removed)
        {
            runner = SlotObject(PlayerObjectSlot());
        }

        KindDefinition kind = _kinds[actor.Kind];
        var created = new PlacedObject(
            slot,
            actor.Index,
            kind.Index,
            kind.Name,
            runner.FineX & ~3,
            runner.FineY & ~3,
            runner.FineZ & ~3,
            box: default,
            actor.Record,
            actor.Script,
            kind.Flags)
        {
            DepthMode = ObjectDepth.ModeFor(actor.Flags)
        };
        PlaceObject(created);
        _heldItemClass = ui.InventoryClass;
        _heldItemItemsOnly = ui.ItemsOnly;
        ui.ItemRunning = true;
        if (actor.Script != 0xFFFF)
        {
            ScriptTask task = StartScript(actor.Script, [(ushort)slot], slot);
            _objectTasks[slot] = task;
            _heldItemTask = task;
            RunHeldItemScript();
            return;
        }

        FinishHeldItemAction();
    }

    /// <summary>
    /// The item's script runs alone until it ends or first waits. One that waits goes on as an ordinary script
    /// of the room once status is closed.
    /// </summary>
    private void RunHeldItemScript()
    {
        ScriptVm.Run(_heldItemTask!, this);
        if (ScriptWindowOpen || Conversation is not null)
        {
            return;
        }

        _heldItemTask = null;
        FinishHeldItemAction();
    }

    private void FinishHeldItemAction()
    {
        if (StatusView is not StatusUi ui)
        {
            return;
        }

        RefreshStatusSheet(ui);
        if (_endWindows)
        {
            CloseStatus();
            return;
        }

        if (_notices.Count > 0)
        {
            _heldItemNoticeWaits = true;
            return;
        }

        OpenInventory(_heldItemClass, _heldItemItemsOnly);
    }

    /// <summary>What an item printed stays over the sheet until a button is pressed. Then its list returns.</summary>
    private void TickHeldItemNotice(SessionInput input)
    {
        if (!ButtonPressed(input))
        {
            return;
        }

        _heldItemNoticeWaits = false;
        _notices.Clear();
        OpenInventory(_heldItemClass, _heldItemItemsOnly);
    }

    private ushort RunnerStrength(ushort slot)
    {
        return RunnerCatalog.Record(RunnerIndexOfSlot(slot), State.Jake).Strength;
    }

    private void OpenSkills(StatusUi ui)
    {
        IReadOnlyList<SkillRow> skills = StatusScreen.BuildSkills(ui.Figures.Record, _lines);
        if (skills.Count == 0)
        {
            return;
        }

        ui.Page = StatusPage.Skills;
        ui.Rows = skills.Select(skill => skill.Name).ToArray();
        ui.SkillValues = skills.Select(skill => skill.Value).ToArray();
        ui.Selection = 0;
    }

    private void ShowStatusMenu(StatusUi ui)
    {
        ui.Page = StatusPage.Menu;
        ui.Selection = 0;
        ui.Menu = StatusScreen.BuildMenu(_lines);
        RefreshStatusSheet(ui);
    }

    private void RefreshStatusSheet(StatusUi ui)
    {
        ui.Figures = RunnerFigures(ui.Runner);
        ui.Sheet = StatusScreen.BuildSheet(State, ui.Runner, ui.Figures, _actors, _kinds, _lines);
    }

    private StatusFigures RunnerFigures(int runner)
    {
        int? record = runner == 0 ? ObjectPlacement.JakeRecord : SlotObject(_statusObjectSlot).Record;
        return new StatusFigures(
            RunnerCatalog.Record(runner, State.Jake),
            record is int index ? ObjectPool.GetHealth(_pool, index) : (byte)0,
            State.Inventory.MagicPoints[runner],
            RunnerCatalog.MagicPointMaximum(runner, State.Jake.Magic));
    }

    /// <summary>Steps the cursor of the open menu, and plays the sound of a chosen row.</summary>
    private MenuStep StepMenu(
        SessionInput input,
        int selection,
        int rows,
        int pageRows,
        IReadOnlyList<int>? shortcuts = null)
    {
        if (_lastMenuTick != _tickNumber - 1)
        {
            _menuLoop.Restart();
        }

        _lastMenuTick = _tickNumber;
        MenuStep step = _menuLoop.Step(input, selection, rows, pageRows, shortcuts);
        if (step == MenuStep.Confirm)
        {
            RequestEffect(SoundEffectOffsets.MenuConfirm, NoSlot, MenuConfirmLevel, MenuConfirmVoices);
        }

        return step;
    }

    private void TickMenu(SessionInput input)
    {
        ActionMenuUi menu = Menu!;
        MenuStep step = StepMenu(
            input,
            menu.Selection,
            menu.Choices.Count,
            MenuLoop.ActionPageRows,
            menu.Choices.Select(ActionMenu.Shortcut).ToArray());
        menu.Selection = _menuLoop.Selection;
        if (step == MenuStep.Cancel)
        {
            Menu = null;
            World.Pointer.Close();
            return;
        }

        if (step != MenuStep.Confirm)
        {
            return;
        }

        ActionChoice choice = menu.Choices[menu.Selection];
        Menu = null;
        World.Pointer.Close();
        if (choice.Action == ActionId.Exit)
        {
            return;
        }

        if (choice.Action == ActionId.Talk)
        {
            if (menu.Target.Dialog != 0)
            {
                OpenConversation(menu.Target.Slot, menu.Target.Dialog);
                return;
            }

            DeliverEvent(menu.Target.Slot, TalkEvent);
            return;
        }

        DeliverEvent(menu.Target.Slot, (ushort)choice.Action);
    }

    private void TickConversation(SessionInput input)
    {
        ConversationUi ui = Conversation!;
        if (ui.Portraits.Closing)
        {
            ui.Portraits.Tick();
            if (ui.Portraits.Closed)
            {
                FinishConversation();
            }

            return;
        }

        if (!ui.Portraits.Opened)
        {
            ui.Portraits.Tick();
            if (ui.Portraits.Opened)
            {
                ShowKey((byte)ConversationKey.Greeting);
            }

            return;
        }

        if (ui.Phase == ConversationPhase.Greeting)
        {
            ui.GreetingFrames--;
            if (ui.GreetingFrames <= 0)
            {
                ShowConversationMenu();
            }

            return;
        }

        int pageRows = ui.Phase == ConversationPhase.Ask ? WindowLayout.AskVisibleRows : ui.Choices.Count;
        MenuStep step = StepMenu(input, ui.Selection, ui.Choices.Count, pageRows);
        ui.Selection = _menuLoop.Selection;
        if (step == MenuStep.Cancel)
        {
            _endWindows = true;
            EndConversation();
            return;
        }

        if (step != MenuStep.Confirm)
        {
            return;
        }

        if (ui.Phase == ConversationPhase.Ask)
        {
            AnswerKey(ui.AskKeys[ui.Selection]);
            return;
        }

        // The greeting's script may have asked for the end. Talk reads that only now.
        if (ui.Selection == 0 || _endWindows)
        {
            EndConversation();
            return;
        }

        if (ui.Selection == 1)
        {
            AnswerKey((byte)ConversationKey.Talk);
            return;
        }

        ShowAskMenu();
    }

    private void AnswerKey(byte key)
    {
        Conversation!.Phase = ConversationPhase.Answer;
        ShowKey(key);
        if (_talkTask is null)
        {
            FinishAnswer();
        }
    }

    /// <summary>An entry's script runs alone until it ends or first waits. Only then does the talk go on.</summary>
    private void RunTalkScript()
    {
        ScriptVm.Run(_talkTask!, this);
        if (ScriptWindowOpen)
        {
            return;
        }

        _talkTask = null;
        FinishAnswer();
    }

    private void FinishAnswer()
    {
        if (Conversation is not { Phase: ConversationPhase.Answer })
        {
            return;
        }

        if (_endWindows)
        {
            EndConversation();
        }
        else
        {
            ShowConversationMenu();
        }
    }

    private void ShowConversationMenu()
    {
        ConversationUi ui = Conversation!;
        ui.Phase = ConversationPhase.Menu;
        ui.Selection = 0;
        ui.MenuChoices = [Line(903), Line(904), Line(905)];
        ui.Choices = ui.MenuChoices;
        ui.AskKeys = [];
    }

    private void ShowAskMenu()
    {
        ConversationUi ui = Conversation!;
        if (State.Keywords.Known.Count == 0)
        {
            ShowConversationMenu();
            return;
        }

        ui.Phase = ConversationPhase.Ask;
        ui.Selection = 0;
        ui.AskKeys = State.Keywords.Known.Select(id => (byte)id).ToArray();
        ui.Choices = ui.AskKeys.Select(id => _keywords[id]).ToArray();
    }

    private void ShowKey(byte key)
    {
        ConversationUi ui = Conversation!;
        ConversationEntry? entry = _dialogs.Find(ui.Dialog, key);
        if (entry is null)
        {
            SetConversationLine(ui, string.Empty);
            return;
        }

        foreach (byte keyword in entry.LearnedKeywords)
        {
            State.Keywords.Learn((KeywordId)keyword);
        }

        SetConversationLine(ui, entry.Text);
        if (entry.ScriptId is ushort scriptId)
        {
            _talkTask = StartScript(scriptId, [(ushort)ui.PartnerSlot], ui.PartnerSlot);
            RunTalkScript();
        }
    }

    private void SetConversationLine(ConversationUi ui, params string[] parts)
    {
        ui.Parts = parts;
        ui.Line = string.Concat(parts);
        ui.Lines = TextLayout.Wrap(parts, WindowLayout.TalkTextWidth, _fontWidths, WindowLayout.TalkTextX);
    }

    /// <summary>The windows stay until the portraits have closed.</summary>
    private void EndConversation() => Conversation!.Portraits.Close();

    private void FinishConversation()
    {
        Conversation = null;
        RestoreDialogMusic();
        ResumeWaiters(ConversationWaitMask);
    }

    private void ResumeWaiters(ushort mask)
    {
        foreach (ScriptTask task in _tasks)
        {
            if (task.Waiting && task.WaitMask == mask)
            {
                task.Waiting = false;
                task.WaitMask = 0;
            }
        }
    }

    private void OpenConversation(ushort partner, ushort dialog, ScriptTask task)
    {
        OpenConversation(partner, dialog);
        task.WaitMask = ConversationWaitMask;
    }

    private void DeliverEvent(int slot, ushort bits)
    {
        ScriptTask? waiter = FindWaiter(slot);
        if (waiter is not null)
        {
            waiter.WaitEvents |= bits;
        }
    }

    // A finished task never answers here. See "Not verified" under Actor motion and waits in docs/behavior.md.
    private ScriptTask? FindWaiter(int slot)
    {
        if (!_objectTasks.TryGetValue(slot, out ScriptTask? task))
        {
            return null;
        }

        while (task is not null)
        {
            if (task.Waiting)
            {
                return task;
            }

            task = task.Child;
        }

        return null;
    }

    private ushort ChooseEnemyTarget(ushort enemySlot)
    {
        if (!TrySlot(enemySlot, out PlacedObject? enemy) || enemy.Removed)
        {
            return CombatTargets.NoTarget;
        }

        List<PlacedObject> members = PlacedPartyMembers();
        if (members.Count == 0)
        {
            members.Add(World.Objects[0]);
        }

        return CombatTargets.ChoosePartyTarget(enemy, members, World.Collision, _encounterLock, _random);
    }

    private List<PlacedObject> PlacedPartyMembers()
    {
        List<PlacedObject> members = [];
        foreach (HiredMember member in State.Party.Members)
        {
            if (member.Slot >= 0 && TrySlot((ushort)member.Slot, out PlacedObject? placed) && !placed.Removed)
            {
                members.Add(placed);
            }
        }

        return members;
    }

    private ushort ChooseNearestPartyMember(ushort callerSlot)
    {
        if (!TrySlot(callerSlot, out PlacedObject? caller) || caller.Removed)
        {
            return CombatTargets.NoTarget;
        }

        List<PlacedObject> members = [];
        int last = _encounterLock != 0 ? 0 : State.Party.Members.Count - 1;
        for (int index = 0; index <= last && index < State.Party.Members.Count; index++)
        {
            HiredMember member = State.Party.Members[index];
            if (member.Slot >= 0 && TrySlot((ushort)member.Slot, out PlacedObject? placed) && !placed.Removed)
            {
                members.Add(placed);
            }
        }

        return CombatTargets.ChooseNearestPartyMember(caller, members, World.Collision, encounterLock: 0);
    }

    private byte RecordHealth(PlacedObject obj) =>
        obj.Record is int record ? ObjectPool.GetHealth(_pool, record) : (byte)0;

    private void SetRecordHealth(PlacedObject obj, byte health)
    {
        if (obj.Record is int record)
        {
            ObjectPool.SetHealth(_pool, record, health);
        }
    }

    private void TurnToward(ushort slot, ushort targetSlot)
    {
        if ((short)targetSlot < 0 || !TrySlot(slot, out PlacedObject? obj) || !TrySlot(targetSlot, out PlacedObject? target))
        {
            return;
        }

        ActionPlayback.Turn(obj, CombatFacing.Toward(obj.FineX, obj.FineY, target.FineX, target.FineY));
    }

    private ushort ShootWithCallerWeapon(ushort[] arguments)
    {
        if ((short)arguments[1] < 0)
        {
            return 0;
        }

        byte bonus = (byte)arguments[2];
        return ShootObject(
            arguments[0],
            arguments[1],
            new CombatSkills(bonus, bonus, bonus),
            new ShotWeapon((byte)arguments[3], (byte)arguments[4], unchecked((sbyte)arguments[5])));
    }

    private ushort ShootWithOwnWeapon(ushort shooterSlot, ushort targetSlot)
    {
        int runner = RunnerIndexOfSlot(shooterSlot);
        ShotWeapon weapon = ShotWeapon.FromEquipment(State.Inventory.Rows[runner]);
        PlayShotSound(weapon.Kind, shooterSlot);
        return ShootObject(shooterSlot, targetSlot, CombatSkills.FromRunner(runner, State.Jake), weapon);
    }

    private ushort ShootObject(ushort shooterSlot, ushort targetSlot, CombatSkills skills, ShotWeapon weapon)
    {
        PlacedObject shooter = SlotObject(shooterSlot);
        PlacedObject target = SlotObject(targetSlot);
        SightResult sight = LineOfSight.Trace(World.Collision, shooter.Body, target.Body);
        if (sight.Blocked)
        {
            return 0xFFFF;
        }

        TurnToward(shooterSlot, targetSlot);
        return ResolveShot(shooter, target, skills, weapon, sight.LowWall);
    }

    private ushort ChooseFighter(ushort callerSlot)
    {
        if (!TrySlot(callerSlot, out PlacedObject? caller) || caller.Removed)
        {
            return CombatTargets.NoTarget;
        }

        PlacedObject[] fighters = _fight.Slots.Select(slot => World.Objects[slot]).ToArray();
        return CombatTargets.ChooseFighter(caller, fighters, World.Collision, _random);
    }

    private ushort CreateObject(ushort[] arguments)
    {
        int kindIndex = arguments[0];
        if ((uint)kindIndex >= (uint)_kinds.Count)
        {
            return 0xFFFF;
        }

        KindDefinition kind = _kinds[kindIndex];
        if (!TryAllocateSlot(out int slot))
        {
            return arguments[0];
        }

        int script = arguments[4];
        var created = new PlacedObject(
            slot,
            actor: -1,
            kind.Index,
            kind.Name,
            (arguments[1] << 2) & 0xFFFF,
            (arguments[2] << 2) & 0xFFFF,
            (arguments[3] << 2) & 0xFFFF,
            box: default,
            record: null,
            script,
            kind.Flags);
        PlaceObject(created);
        if (script != 0xFFFF)
        {
            ScriptTask task = StartScript(script, [(ushort)slot], slot);
            _objectTasks[slot] = task;
        }

        return (ushort)slot;
    }

    private void AppendFight(ushort slot)
    {
        if (_fight.IsEmpty)
        {
            _fightKarmaMark = (ushort)(State.Inventory.Karma >> 3);
            StartFightMusic();
        }

        _fight.Append(slot);
    }

    private void RemoveFight(ushort slot)
    {
        if (!_fight.Remove(slot))
        {
            return;
        }

        CountFight();
        if (!_fight.IsEmpty)
        {
            return;
        }

        ushort gain = (ushort)((State.Inventory.Karma >> 3) - _fightKarmaMark);
        if (gain != 0)
        {
            ShowNotice(WindowLayout.KarmaGain(gain), TextLayout.Join(gain.ToString(), Line(KarmaLine)), KarmaGainFrames);
            RequestEffect(SoundEffectOffsets.KarmaGain, NoSlot, FullEffectLevel, AlertVoices);
        }

        EndFightMusic();
    }

    /// <summary>Only the first fighter to leave a location uses up one of each runner's fights.</summary>
    private void CountFight()
    {
        if (_fightCounted)
        {
            return;
        }

        _fightCounted = true;
        if ((short)_encounterLock < 0)
        {
            return;
        }

        foreach (HiredMember member in State.Party.Members)
        {
            if (member.FightsLeft > 0)
            {
                member.FightsLeft--;
            }
        }
    }

    private bool TrySlot(ushort slot, out PlacedObject obj)
    {
        if (slot >= World.Objects.Count)
        {
            obj = null!;
            return false;
        }

        obj = World.Objects[slot];
        return true;
    }

    private PlacedObject SlotObject(ushort slot)
    {
        if (slot >= World.Objects.Count)
        {
            throw new InvalidOperationException($"Object slot {slot} is not placed.");
        }

        return World.Objects[slot];
    }

    private ushort LeapTowardObject(ushort slot, ushort target)
    {
        if (!TrySlot(slot, out PlacedObject mover) || !TrySlot(target, out PlacedObject dest))
        {
            return 0;
        }

        return (ushort)SpellMotion.LeapToward(mover, dest);
    }

    private ushort JumpTowardPoint(ushort slot, ushort point)
    {
        if (!TrySlot(slot, out PlacedObject mover) || mover.Removed || point >= _points.Count)
        {
            return 0;
        }

        (int x, int y, int z) = _points[point];
        return (ushort)SpellMotion.JumpToward(mover, x << 2, y << 2, z << 2);
    }

    private void RaiseFineZ(ushort slot, ushort amount)
    {
        if (!TrySlot(slot, out PlacedObject obj))
        {
            return;
        }

        obj.FineZ = (obj.FineZ + (amount << 2)) & 0xFFFF;
    }

    private ushort DistanceBetween(ushort slot, ushort other)
    {
        (int leftX, int leftY) = FinePositionOrCorner(slot);
        (int rightX, int rightY) = FinePositionOrCorner(other);
        return (ushort)(Math.Max(Math.Abs(leftX - rightX), Math.Abs(leftY - rightY)) >> 2);
    }

    /// <summary>No object counts as standing in the room's corner, so a missing target is far away, not close.</summary>
    private (int X, int Y) FinePositionOrCorner(ushort slot) =>
        TrySlot(slot, out PlacedObject obj) ? (obj.FineX, obj.FineY) : (0, 0);

    private ushort CoarsePosition(ushort slot, Func<PlacedObject, int> fine)
    {
        if (!TrySlot(slot, out PlacedObject obj))
        {
            return 0;
        }

        return (ushort)(fine(obj) >> 2);
    }

    private ushort VelocityX(ushort slot)
    {
        if (!TrySlot(slot, out PlacedObject obj))
        {
            return 0;
        }

        return unchecked((ushort)obj.VelX);
    }

    private ushort VelocityY(ushort slot)
    {
        if (!TrySlot(slot, out PlacedObject obj))
        {
            return 0;
        }

        return unchecked((ushort)obj.VelY);
    }

    private ushort VelocityZ(ushort slot)
    {
        if (!TrySlot(slot, out PlacedObject obj))
        {
            return 0;
        }

        return unchecked((ushort)obj.VelZ);
    }

    private void StartBrightnessFade(ushort argument)
    {
        Fade.Start(unchecked((short)-argument));
    }

    private byte RecordFlags(PlacedObject obj) =>
        obj.Record is int record ? ObjectPool.GetFlags(_pool, record) : (byte)0;

    private void SetRecordFlags(PlacedObject obj, byte flags)
    {
        if (obj.Record is int record)
        {
            ObjectPool.SetFlags(_pool, record, flags);
        }
    }

    private void OrSlotFlags(PlacedObject obj, byte bits)
    {
        if (obj.Record is int record)
        {
            ObjectPool.OrFlags(_pool, record, bits);
        }
    }

    private void AndSlotFlags(PlacedObject obj, byte bits)
    {
        if (obj.Record is int record)
        {
            ObjectPool.AndFlags(_pool, record, bits);
        }
    }

    private byte ActorRecordFlags(ushort actorOffset)
    {
        if (!TryActorRecord(actorOffset, out int record))
        {
            return 0;
        }

        return ObjectPool.GetFlags(_pool, record);
    }

    private ushort ActorKindFlags(ushort actorOffset)
    {
        if (actorOffset % 7 != 0)
        {
            return 0;
        }

        int index = actorOffset / 7;
        if ((uint)index >= (uint)_actors.Count)
        {
            return 0;
        }

        int kind = _actors[index].Kind;
        if ((uint)kind >= (uint)_kinds.Count)
        {
            return 0;
        }

        return _kinds[kind].Flags;
    }

    private ushort ActorKindIndex(ushort actorOffset)
    {
        if (actorOffset % 7 != 0)
        {
            return 0;
        }

        int index = actorOffset / 7;
        if ((uint)index >= (uint)_actors.Count)
        {
            return 0;
        }

        return (ushort)_actors[index].Kind;
    }

    private ushort ActorRecordCount(ushort actorOffset)
    {
        if (!TryActorRecord(actorOffset, out int record))
        {
            return 0;
        }

        return ObjectPool.GetCount(_pool, record);
    }

    private ushort ActorRecordHolder(ushort actorOffset)
    {
        if (!TryActorRecord(actorOffset, out int record))
        {
            return ObjectPool.Unheld;
        }

        return ObjectPool.GetHolder(_pool, record);
    }

    private void OrActorFlags(ushort actorOffset, byte bits)
    {
        if (TryActorRecord(actorOffset, out int record))
        {
            ObjectPool.OrFlags(_pool, record, bits);
        }
    }

    private void AndActorFlags(ushort actorOffset, byte bits)
    {
        if (TryActorRecord(actorOffset, out int record))
        {
            ObjectPool.AndFlags(_pool, record, bits);
        }
    }

    private void SetActorFlags(ushort actorOffset, byte flags)
    {
        if (TryActorRecord(actorOffset, out int record))
        {
            ObjectPool.SetFlags(_pool, record, flags);
        }
    }

    private void AddActorCount(ushort actorOffset, ushort amount)
    {
        if (!TryActorRecord(actorOffset, out int record))
        {
            return;
        }

        int sum = (byte)(ObjectPool.GetCount(_pool, record) + (byte)amount);
        ObjectPool.SetCount(_pool, record, (byte)(sum >= 7 ? 6 : sum));
    }

    /// <summary>Drops the object's action, box and goal. It keeps its speed, so a moving object coasts on.</summary>
    private static void ResetObject(PlacedObject obj)
    {
        obj.Motion = false;
        obj.MotionWait = 0;
        obj.Box = default;
        obj.Action = 0;
        ActionPlayback.Stop(obj);
    }

    private bool TryActorRecord(ushort actorOffset, out int record)
    {
        record = 0;
        if (actorOffset % 7 != 0)
        {
            return false;
        }

        int index = actorOffset / 7;
        if ((uint)index >= (uint)_actors.Count || _actors[index].Record is not int found)
        {
            return false;
        }

        record = found;
        return true;
    }

    private ushort DistanceToJake(PlacedObject obj)
    {
        int dx = Math.Abs(World.FineX - obj.FineX);
        int dy = Math.Abs(World.FineY - obj.FineY);
        return (ushort)(Math.Max(dx, dy) >> 2);
    }

    private void PlaceAtPoint(PlacedObject obj, ushort point)
    {
        if (point >= _points.Count)
        {
            return;
        }

        (int x, int y, int z) = _points[point];
        obj.FineX = x << 2;
        obj.FineY = y << 2;
        obj.FineZ = z << 2;
        obj.Motion = false;
    }

    private void MoveToPoint(PlacedObject obj, ushort point, int mode)
    {
        if (point >= _points.Count)
        {
            return;
        }

        (int x, int y, _) = _points[point];
        ActorMotion.StartPoint(obj, x << 2, y << 2, mode);
    }

    private void MoveStraightToPlayer(ushort slot) => MoveTowardPlayer(slot, mode: 0);

    private void MoveTowardPlayer(ushort slot, int mode)
    {
        MoveStraightToObject(slot, PlayerObjectSlot(), mode);
    }

    private void MoveToCoarsePoint(ushort slot, ushort x, ushort y, int mode)
    {
        ActorMotion.StartPoint(SlotObject(slot), (x << 2) & 0xFFFF, (y << 2) & 0xFFFF, mode);
    }

    private void MoveStraightToObject(ushort slot, ushort target, int mode)
    {
        if (!TrySlot(slot, out PlacedObject mover))
        {
            return;
        }

        ActorMotion.StartObject(mover, target, mode);
    }

    private void RemoveObject(PlacedObject obj)
    {
        ResetObject(obj);
        obj.Removed = true;
    }

    private bool TryAllocateSlot(out int slot)
    {
        // Slot 0 stays reserved for Jake until the opening places him.
        for (int candidate = PlayerPlaced ? 0 : 1; candidate < World.Objects.Count; candidate++)
        {
            if (World.Objects[candidate].Removed)
            {
                slot = candidate;
                return true;
            }
        }

        if (World.Objects.Count < ObjectPlacement.SlotCount)
        {
            slot = World.Objects.Count;
            return true;
        }

        slot = 0;
        return false;
    }

    private void PlaceObject(PlacedObject created)
    {
        if (created.Slot < World.Objects.Count)
        {
            World.Objects[created.Slot] = created;
            return;
        }

        World.Objects.Add(created);
    }

    private void StartMatrix(MatrixRequest request)
    {
        MatrixEngine matrix = Matrix ?? throw new InvalidOperationException("Matrix engine is missing.");
        matrix.Start(request);
        State.Music.EnterScene();
        PlayMusic(MusicModes.Matrix);
    }

    /// <summary>
    /// A room that names no music keeps what is playing. After a fight that was left behind, a scene, or the
    /// Matrix, there is nothing to keep, and the music from before the last fight plays.
    /// </summary>
    private void PlayLocationMusic(byte music)
    {
        MusicState state = State.Music;
        MusicChange change = state.ForRoom(music, (State.BackgroundMusic & BackgroundMusic.RoomBit) != 0);
        state.InFight = false;
        if (change.Song is int song)
        {
            state.Playing = MusicModes.Keep;
            PlayMusic(song);

            // The volume fell for the old song. It comes back for the effects even when no song follows.
            _audioCues.Add(new AudioCue(AudioCueKind.FadeMainVolume, SoundSequencer.MainVolume));
        }
    }

    private void StartFightMusic()
    {
        State.Music.InFight = true;
        State.Music.BeforeFight = MusicModes.Keep;
        if ((State.BackgroundMusic & BackgroundMusic.EventBit) != 0 && State.Music.Playing != MusicModes.Fight)
        {
            State.Music.BeforeFight = State.Music.Playing;
            PlayMusic(MusicModes.Fight);
        }
    }

    private void EndFightMusic()
    {
        State.Music.InFight = false;
        if ((State.BackgroundMusic & BackgroundMusic.RoomBit) == 0)
        {
            PlayMusic(MusicModes.Stop);
            return;
        }

        PlayMusic(State.Music.Fallback);
    }

    private void PlayDialogMusic(byte music)
    {
        _dialogSavedMusic = MusicModes.Keep;
        int index = music & 0x7F;
        if (index == 0 || (State.BackgroundMusic & BackgroundMusic.EventBit) == 0)
        {
            return;
        }

        if ((uint)(index - 1) >= (uint)_dialogMusicModes.Count)
        {
            return;
        }

        byte mode = _dialogMusicModes[index - 1];
        if (mode == State.Music.Playing)
        {
            return;
        }

        _dialogSavedMusic = State.Music.Playing;
        PlayMusic(mode);
    }

    private void RestoreDialogMusic()
    {
        if (_dialogSavedMusic == MusicModes.Keep)
        {
            return;
        }

        int restore = _dialogSavedMusic;
        _dialogSavedMusic = MusicModes.Keep;
        PlayMusic(restore);
    }

    private void PlayMusic(int mode)
    {
        if (mode == MusicModes.Keep || mode == State.Music.Playing)
        {
            return;
        }

        State.Music.Playing = mode;
        _audioCues.Add(mode == MusicModes.Stop
            ? new AudioCue(AudioCueKind.StopMusic, 0)
            : new AudioCue(AudioCueKind.Music, mode));
    }

    /// <summary>Plays an effect panned to an object, on one of the voices in the mask.</summary>
    private void RequestEffect(int offset, ushort slot, int level, int voices) =>
        _audioCues.Add(new AudioCue(AudioCueKind.Effect, offset, PanToObject(slot, level), voices & SoundVoices.AllVoices));

    private void StartSwarmOrbit(ushort leaderSlot)
    {
        _circleOrbit.Start(leaderSlot);
    }

    private void MoveSwarmOrbit()
    {
        PlacedObject? leader = null;
        if (_circleOrbit.LeaderSlot >= 0
            && TrySlot((ushort)_circleOrbit.LeaderSlot, out PlacedObject placed)
            && !placed.Removed)
        {
            leader = placed;
        }

        int? script = _circleOrbit.Step(_waveTable, leader);
        if (script is not int followerScript)
        {
            return;
        }

        ushort created = CreateObject(
        [
            CircleOrbit.FollowerKind,
            CircleOrbit.FollowerCoarseX,
            CircleOrbit.FollowerCoarseY,
            CircleOrbit.FollowerCoarseZ,
            (ushort)followerScript
        ]);
        _circleOrbit.StoreFollower(created);
    }

    private void BobObject(ushort slot)
    {
        _circleOrbit.Bob(_waveTable, SlotObject(slot));
    }

    private void BobSecondObject(ushort slot)
    {
        _circleOrbit.BobSecond(_waveTable, SlotObject(slot));
    }

    private void AdvanceOrbitFollower(ushort slot, int orbitSlot)
    {
        _circleOrbit.AdvanceFollower(_waveTable, SlotObject(slot), orbitSlot);
    }

    /// <summary>
    /// Starts the swarm around the calling Naga. The script marks the kind in bit 0 of the slot, which is free in the
    /// cartridge's even slot bytes but not in the port's slot indices, so the kind comes from the Naga itself.
    /// </summary>
    private void StartNagaSwarm(ScriptTask task)
    {
        if (!TrySlot((ushort)task.Slot, out PlacedObject origin) || origin.Removed)
        {
            return;
        }

        _nagaSwarm.Begin(origin.Slot, origin.FineX, origin.FineY, origin.FineZ);
        int kind = origin.Kind == NagaSwarm.FlaggedKind ? NagaSwarm.FlaggedKind : NagaSwarm.UnflaggedKind;
        for (int i = 0; i < NagaSwarm.MemberCount; i++)
        {
            ushort created = CreateObject(
            [
                (ushort)kind,
                NagaSwarm.SpawnCoarseX,
                NagaSwarm.SpawnCoarseY,
                NagaSwarm.SpawnCoarseZ,
                (ushort)NagaSwarm.MemberScripts[i]
            ]);
            _nagaSwarm.SetMember(i, created);
        }
    }

    private void AimOrStepNagaSwarm(ushort[] arguments)
    {
        if (arguments[0] == NagaSwarm.AimPoint)
        {
            ushort point = arguments[1];
            if (point < _points.Count)
            {
                (int x, int y, int z) = _points[point];
                _nagaSwarm.SetGoal(x << 2, y << 2, z << 2);
            }

            return;
        }

        _nagaSwarm.Step(_waveTable, World.Objects);
    }

    private void StartPathSwarm(ushort argument)
    {
        ushort originSlot = (ushort)(argument & PathSwarm.SlotMask);
        if (!TrySlot(originSlot, out PlacedObject origin) || origin.Removed)
        {
            return;
        }

        _pathSwarm.Begin(origin.Slot, origin.FineX, origin.FineY, origin.FineZ);
        int kind = (argument & PathSwarm.KindFlag) != 0 ? PathSwarm.FlaggedKind : PathSwarm.UnflaggedKind;
        ushort coarseX = (ushort)(origin.FineX >> 2);
        ushort coarseY = (ushort)(origin.FineY >> 2);
        ushort coarseZ = (ushort)(origin.FineZ >> 2);
        for (int i = 0; i < PathSwarm.MemberCount; i++)
        {
            ushort created = CreateObject(
            [
                (ushort)kind,
                coarseX,
                coarseY,
                coarseZ,
                PathSwarm.MemberScript
            ]);
            _pathSwarm.SetMember(i, created);
        }
    }

    private void PanSongLevelToObject(ushort slot, ushort level) =>
        _audioCues.Add(new AudioCue(AudioCueKind.SongVolume, PanToObject(slot, level)));

    private int PanToObject(ushort slot, int level)
    {
        int pan = (slot & 0x8000) == 0 && TrySlot(slot, out PlacedObject obj) && !obj.Removed
            ? SoundPan.PanFromObject(obj.FineX, obj.FineY, World.Camera.X)
            : SoundPan.CenterPan;
        (int left, int right) = SoundPan.Volumes(level, pan);
        return SoundPan.Pack(left, right);
    }

    private ushort LocationHeader(int locationId) =>
        (uint)locationId < (uint)_locationHeaders.Count
            ? (ushort)_locationHeaders[locationId]
            : (ushort)0xFFFF;

    private void TickButtonNotice(SessionInput input)
    {
        NoticeWindow notice = _notices.Find(candidate => candidate.WaitsForButton)!;
        if (notice.Frames > 0)
        {
            notice.Frames--;
        }
        else if (ButtonPressed(input))
        {
            _notices.Remove(notice);
            if (_saveRefused && _menuTask is ScriptTask sleepTask)
            {
                OpenSleepMenu(sleepTask);
            }

            _saveRefused = false;
        }
    }

    /// <summary>A speech notice is followed by random voice sounds for half a second.</summary>
    private void TickSpeech()
    {
        if (_speechFrames == 0)
        {
            return;
        }

        _speechFrames--;
        if (_random.Word() < SpeechSoundOdds)
        {
            RequestEffect(SpeechSounds[_random.Below(SpeechSounds.Length)], NoSlot, SpeechLevel, SpeechVoices);
        }
    }

    private void StepBomb()
    {
        switch (State.Bomb.Step())
        {
            case BombEvent.Hour:
                // The notice names the hours left before this one is taken off.
                int hours = State.Bomb.Hours + 1;
                string line = Line(hours == 1 ? BombLastHourLine : BombHoursLine);
                ShowNotice(WindowLayout.CortexBomb, TextLayout.Join(hours.ToString(), line), BombNoticeFrames);
                break;
            case BombEvent.Tick:
                RequestEffect(SoundEffectOffsets.BombTick, NoSlot, FullEffectLevel, AlertVoices);
                break;
        }
    }

    private void TickNotice()
    {
        for (int i = _notices.Count - 1; i >= 0; i--)
        {
            if (_notices[i].WaitsForButton)
            {
                continue;
            }

            // A count of 0 wraps round and stays up for 65536 frames.
            _notices[i].Frames = (ushort)(_notices[i].Frames - 1);
            if (_notices[i].Frames == 0)
            {
                _notices.RemoveAt(i);
            }
        }
    }

    private void ShowNotice(WindowCells window, string text, int frames, bool waitsForButton = false)
    {
        int slot = NoticeWindow.NoSlot;
        if (!waitsForButton)
        {
            if (window.Palette == WindowPalette.Speech)
            {
                _speechFrames = SpeechFrames;
            }

            slot = TakeNoticeSlot();
        }

        _notices.Add(new NoticeWindow
        {
            Window = window,
            Text = text,
            Lines = TextLayout.Wrap(text, window.TextPixelWidth, _fontWidths),
            Slot = slot,
            Frames = frames,
            WaitsForButton = waitsForButton
        });
    }

    /// <summary>
    /// The highest free slot. With none free, the notice with the fewest frames left closes; the lowest slot
    /// loses a tie.
    /// </summary>
    private int TakeNoticeSlot()
    {
        for (int slot = WindowLayout.NoticeSlots - 1; slot >= 0; slot--)
        {
            if (!_notices.Exists(notice => notice.Slot == slot))
            {
                return slot;
            }
        }

        NoticeWindow closed = _notices
            .Where(notice => notice.Slot != NoticeWindow.NoSlot)
            .OrderBy(notice => notice.Frames)
            .ThenBy(notice => notice.Slot)
            .First();
        _notices.Remove(closed);
        return closed.Slot;
    }

    private string TextNumber(int index) =>
        (uint)index < (uint)_textNumbers.Count ? _textNumbers[index] : string.Empty;

    private string Line(int index) =>
        (uint)index < (uint)_lines.Count ? _lines[index] : string.Empty;

    private string MenuLine(int index, string fallback)
    {
        string text = Line(index);
        return string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
    }

    private static int ScriptWordIndex(ushort byteOffset) => byteOffset >> 1;

    private int SelectedRunner => _selectedRunner >> 1;

    private void CastSpell()
    {
        if (PointsAtHittable && World.Pointer.Target is PlacedObject target)
        {
            _aimTarget = (ushort)target.Slot;
        }

        StartActionWait(PlayerWait.CastAction, JakeBody.CastAction, JakeBody.SpellAimAction);
    }

    private void StartSelectedSpell()
    {
        if (State.SelectedSpellScript == 0)
        {
            return;
        }

        byte level = State.SelectedSpell is ushort spell
            ? State.Jake.SpellLevel((SpellId)spell)
            : State.SelectedSpellLevel;
        StartScript(State.SelectedSpellScript, [level], 0);
    }

    private ushort SpendMagic(ushort cost)
    {
        if (State.Inventory.TrySpendMagicPoints(SelectedRunner, (byte)cost))
        {
            return 0xFFFF;
        }

        ShowNotice(WindowLayout.NotEnoughSpellPoints, TextNumber(SpellCatalog.DrainNotice), SpellCatalog.DrainNoticeFrames);
        return 0;
    }

    private ushort FightNeighbour(ushort slot)
    {
        if (_fight.IsEmpty)
        {
            return 0xFFFF;
        }

        if ((short)slot < 0)
        {
            return (ushort)_fight.LastOrNone();
        }

        if (_fight.Contains(slot))
        {
            return (ushort)_fight.Previous(slot);
        }

        return _fight.Slots.Count >= 2 ? (ushort)_fight.Slots[^2] : (ushort)0xFFFF;
    }

    private bool CanAttack(ushort attacker, ushort target) =>
        TrySlot(attacker, out PlacedObject? from)
        && TrySlot(target, out PlacedObject? to)
        && CombatTargets.CanAttack(from, to, World.Collision, _fight);

    private void Blast(PlacedObject origin, byte damage)
    {
        foreach (PlacedObject target in World.Objects.OrderByDescending(obj => obj.Slot).ToArray())
        {
            if (target.Removed || !target.Hittable)
            {
                continue;
            }

            if (Math.Abs(target.FineX - origin.FineX) >= SpellCatalog.BlastRadius
                || Math.Abs(target.FineY - origin.FineY) >= SpellCatalog.BlastRadius
                || Math.Abs(target.FineZ - origin.FineZ) >= SpellCatalog.BlastRadius)
            {
                continue;
            }

            ApplyDamage(shooter: null, target, damage);
        }
    }

    private void StartPlayerHit(PlacedObject target)
    {
        if (target.Slot == PlayerObjectSlot())
        {
            _playerHitFrames = 11;
            RequestEffect(SoundEffectOffsets.PlayerHit, (ushort)target.Slot, FullEffectLevel, AlertVoices);
        }
    }

    private void StepPlayerDeath()
    {
        if (!_playerDying)
        {
            bool defeated = ObjectPool.GetHealth(_pool, ObjectPlacement.JakeRecord) == 0
                && State.Flags.GetScriptWord(PlayerDeathSkipWord) == 0;

            // Invincibility does not help against the bomb, but a shot or cast ends first.
            bool blownUp = State.Bomb.HasExpired && _playerWait == PlayerWait.None;
            if (!defeated && !blownUp)
            {
                return;
            }

            BeginPlayerDeath();
        }

        if (_playerDeathFrames > 0)
        {
            _playerDeathFrames--;
            if (_playerDeathFrames == 0)
            {
                State.BackgroundMusic = BackgroundMusic.Full;
                RequestRoomChange(PlayerDeathLocation);
            }
        }
    }

    /// <summary>With the debug room's invincibility on, Jake enters every room with full health and magic.</summary>
    private void RefillInvincibleJake()
    {
        if (!PlayerPlaced || State.Flags.GetScriptWord(PlayerDeathSkipWord) == 0)
        {
            return;
        }

        ushort jake = PlayerObjectSlot();
        AddPartyHealth(SlotObject(jake), byte.MaxValue);
        AddRunnerMagic(jake, byte.MaxValue);
    }

    private void BeginPlayerDeath()
    {
        _playerDying = true;
        _playerWait = PlayerWait.None;
        _playerDeathFrames = PlayerDeathWaitFrames;
        ushort player = PlayerObjectSlot();
        if (player != 0xFFFF && TrySlot(player, out PlacedObject jake) && !jake.Removed)
        {
            ClearVelocity(jake);
            if (State.Bomb.HasExpired)
            {
                CreateObject(
                [
                    (ushort)PlayerDeathKind,
                    (ushort)((jake.FineX >> 2) - 1),
                    (ushort)((jake.FineY >> 2) - 1),
                    (ushort)((jake.FineZ >> 2) + 16),
                    (ushort)PlayerDeathScript
                ]);
            }
        }

        RequestEffect(PlayerDeathEffect, NoSlot, FullEffectLevel, voices: 0x55);
        RequestEffect(PlayerDeathEffect, NoSlot, FullEffectLevel, voices: 0xAA);
    }

    private void StepPlayerHit()
    {
        ushort player = PlayerObjectSlot();
        if (player == 0xFFFF || _playerHitFrames == 0)
        {
            return;
        }

        PlacedObject? jake = World.Objects.Find(obj => !obj.Removed && obj.Slot == player);
        if (jake is null)
        {
            return;
        }
        ushort remaining = _playerHitFrames;
        _playerHitFrames--;
        if (_playerHitFrames == 0)
        {
            jake.VelX = 0;
            jake.VelY = 0;
            return;
        }

        if ((remaining & 1) != 0)
        {
            jake.VelX = -4;
            jake.VelY = 4;
        }
        else
        {
            jake.VelX = 4;
            jake.VelY = -4;
        }
    }

    private void AddPartyHealth(PlacedObject target, byte amount)
    {
        // An object outside the party passes its healing on to Jake.
        bool inParty = target.ActorOffset >= 0 && State.Party.Contains((ushort)target.ActorOffset);
        int runner = inParty ? RunnerCatalog.IndexOf((ushort)target.ActorOffset) : 0;
        int? healed = runner > 0 ? target.Record : ObjectPlacement.JakeRecord;
        if (healed is not int record)
        {
            return;
        }

        byte max = runner > 0 ? RunnerCatalog.MaxHealth(runner) : State.Jake.MaxHealth;
        int next = ObjectPool.GetHealth(_pool, record) + amount;
        ObjectPool.SetHealth(_pool, record, (byte)Math.Min(next, max));
    }

    private static void AddArmour(PlacedObject target, ushort amount) =>
        target.Armour = (ushort)(target.Armour + amount);

    private static void SubtractArmour(PlacedObject target, ushort amount) =>
        target.Armour = (ushort)(target.Armour - amount);

    private void WearArmour(ushort slot, ushort rating)
    {
        PlacedObject worn = SlotObject(slot);
        ushort armourObject = worn.ActorOffset < 0 ? EquipmentRow.NoObject : (ushort)worn.ActorOffset;
        int runner = SelectedRunner;
        EquipmentRow row = State.Inventory.Rows[runner];
        State.Inventory.ReplaceRow(runner, row with
        {
            ArmorObject = armourObject == EquipmentRow.NoObject ? null : armourObject,
            ArmorRating = (byte)rating
        });
        PlacedObject wearer = World.Pointer.Target ?? SlotObject(PlayerObjectSlot());
        wearer.Armour = rating;
    }

    private void EquipWeapon(ushort slot, ushort kind, ushort damage, ushort range)
    {
        PlacedObject weapon = SlotObject(slot);
        ushort weaponObject = weapon.ActorOffset < 0 ? EquipmentRow.NoObject : (ushort)weapon.ActorOffset;
        State.Inventory.SetWeapon(SelectedRunner, weaponObject, (byte)kind, (byte)damage, (sbyte)range);
    }

    private static void AndObjectFlags(PlacedObject target, ushort mask) =>
        WriteFlagWord(target, (ushort)(FlagWord(target) & mask));

    private static void OrObjectFlags(PlacedObject target, ushort bits) =>
        WriteFlagWord(target, (ushort)(FlagWord(target) | bits));

    private void HaltObject(PlacedObject target)
    {
        target.Flags = (ushort)(target.Flags | SpellCatalog.HaltFlag);
        SetTaskHalted(target.Slot, halted: true);
    }

    private void ResumeObject(PlacedObject target)
    {
        target.Flags = (ushort)(target.Flags & ~SpellCatalog.HaltFlag);
        SetTaskHalted(target.Slot, halted: false);
    }

    private void SetTaskHalted(int slot, bool halted)
    {
        if (_objectTasks.TryGetValue(slot, out ScriptTask? task))
        {
            task.Innermost.Halted = halted;
        }
    }

    private static void SetFinePosition(PlacedObject target, ushort x, ushort y, ushort z)
    {
        target.FineX = x;
        target.FineY = y;
        target.FineZ = z;
    }

    public int SaveSlot(int slotIndex)
    {
        State.Sram = SaveGameSerializer.WriteSram(State, slotIndex, State.Sram);
        return slotIndex;
    }

    public int LoadSlot(int slotIndex)
    {
        ReadOnlySpan<byte> slot = State.Sram.AsSpan(slotIndex * SaveChecksum.SlotStride, SaveChecksum.SlotSize);
        if (!SaveChecksum.SlotMatches(slot))
        {
            throw new InvalidOperationException($"Save slot {slotIndex + 1} is empty.");
        }

        SaveGameSerializer.ReadSlot(State, slot);
        return State.LocationId;
    }

    /// <summary>With nothing to choose but Exit, no window opens.</summary>
    private bool OpenScriptActionMenu(ushort mask, ScriptTask task)
    {
        IReadOnlyList<ActionChoice> choices = ActionMenu.Build(mask, _lines);
        if (choices.Count == 1)
        {
            return false;
        }

        ChoiceMenu = new ChoiceMenuUi
        {
            Kind = "action",
            Choices = choices.Select(choice => choice.Label).ToArray(),
            Window = WindowLayout.ActionMenu(choices.Count)
        };
        BeginMenuWait(task);
        _menuActions = choices;
        return true;
    }

    private IReadOnlyList<ActionChoice> _menuActions = [];

    private void OpenYesNoMenu(int left, int top, ScriptTask task)
    {
        ChoiceMenu = new ChoiceMenuUi
        {
            Kind = "yesno",
            Choices = [MenuLine(BuyYesLine, "Yes"), MenuLine(BuyNoLine, "No")],
            Window = WindowLayout.Clamp(left, top, 6, 4, 0)
        };
        BeginMenuWait(task);
    }

    private ushort OpenPhoneNumberMenu(ScriptTask task)
    {
        if (State.PhoneNumbers.Count == 0)
        {
            return 0;
        }

        var choices = new List<string>(State.PhoneNumbers.Count + 1)
        {
            MenuLine(ExitLine, "Exit")
        };
        foreach (ushort id in State.PhoneNumbers)
        {
            choices.Add(TextNumber(id));
        }

        ChoiceMenu = new ChoiceMenuUi
        {
            Kind = "phone",
            Choices = choices,
            Window = WindowLayout.Clamp(14, 5, 16, 7, 0)
        };
        BeginMenuWait(task);
        task.PendingNative = 0x89;
        return 0;
    }

    private ushort PhoneMenuResult(int selection)
    {
        if (selection <= 0 || selection > State.PhoneNumbers.Count)
        {
            return 0;
        }

        return State.PhoneNumbers[selection - 1];
    }

    private void OpenSleepMenu(ScriptTask task)
    {
        ChoiceMenu = new ChoiceMenuUi
        {
            Kind = "sleep",
            Choices = [MenuLine(ExitLine, "Exit"), MenuLine(SaveGameLine, "Save game"), MenuLine(UseKarmaLine, "Use karma")],
            Window = WindowLayout.SleepMenu
        };
        BeginMenuWait(task);
    }

    private void OpenSaveSlotMenu()
    {
        ChoiceMenu = new ChoiceMenuUi
        {
            Kind = "saveslot",
            Choices = [MenuLine(ExitLine, "Exit"), MenuLine(SaveGame1Line, "Save game 1"), MenuLine(SaveGame2Line, "Save game 2")],
            Window = WindowLayout.SleepMenu
        };
    }

    private void BeginMenuWait(ScriptTask task)
    {
        _menuTask = task;
        task.WaitMask = MenuWaitMask;
        task.Waiting = true;
    }

    private void TickChoiceMenu(SessionInput input)
    {
        ChoiceMenuUi menu = ChoiceMenu!;
        MenuStep step = StepMenu(
            input,
            menu.Selection,
            menu.Choices.Count,
            menu.PageRows,
            menu.Kind == "action" ? _menuActions.Select(ActionMenu.Shortcut).ToArray() : null);
        menu.Selection = _menuLoop.Selection;
        if (step == MenuStep.Cancel)
        {
            FinishChoice(0, reopenSleep: menu.Kind == "saveslot");
            return;
        }

        if (step != MenuStep.Confirm)
        {
            return;
        }

        switch (menu.Kind)
        {
            case "action":
                ActionChoice choice = _menuActions[menu.Selection];
                FinishChoice(choice.Action == ActionId.Exit ? (ushort)0 : (ushort)choice.Action);
                break;
            case "yesno":
                FinishChoice(menu.Selection == 0 ? (ushort)0xFFFF : (ushort)0);
                break;
            case "sleep":
                HandleSleepChoice(menu.Selection);
                break;
            case "saveslot":
                if (menu.Selection > 0)
                {
                    SaveSlot(menu.Selection - 1);
                    RequestEffect(SoundEffectOffsets.SaveGame, NoSlot, FullEffectLevel, SoundVoices.AllVoices);
                }

                OpenSleepMenu(_menuTask!);
                break;
            case "phone":
                FinishChoice(PhoneMenuResult(menu.Selection));
                break;
            case RunnerSpellMenu:
                CastRunnerSpell(menu.Selection);
                break;
        }
    }

    private void HandleSleepChoice(int selection)
    {
        if (selection == 0)
        {
            FinishChoice(0);
            return;
        }

        if (selection == 1)
        {
            if (State.Bomb.BlocksSave)
            {
                ChoiceMenu = null;
                _saveRefused = true;
                ShowNotice(
                    WindowLayout.SaveRefused,
                    MenuLine(BombSaveLine, "You cannot save the game with the Cortex bomb active!"),
                    0,
                    waitsForButton: true);
                return;
            }

            OpenSaveSlotMenu();
            return;
        }

        ChoiceMenu = null;
        OpenKarma();
    }

    private void OpenKarma()
    {
        _notices.Clear();
        KarmaView = new KarmaUi
        {
            Page = KarmaPage.Category,
            ShownKarma = KarmaSpend.Shown(State.Inventory.Karma),
            BalanceLabel = StatusText.Line(_lines, StatusText.Karma, "Karma"),
            CategoryChoices = KarmaSpend.CategoryChoices(_lines)
        };
    }

    private void TickKarma(SessionInput input)
    {
        KarmaUi ui = KarmaView!;
        if (ui.Notice is not null)
        {
            if (input.Confirm || input.Cancel)
            {
                ui.Notice = null;
            }

            return;
        }

        if (ui.Page == KarmaPage.Category)
        {
            TickKarmaCategory(ui, input);
            return;
        }

        TickKarmaList(ui, input);
    }

    private void TickKarmaCategory(KarmaUi ui, SessionInput input)
    {
        MenuStep step = StepMenu(input, ui.CategorySelection, ui.CategoryChoices.Count, WindowLayout.KarmaCategory.Rows - 2);
        ui.CategorySelection = _menuLoop.Selection;
        if (step == MenuStep.Cancel)
        {
            CloseKarma();
            return;
        }

        if (step != MenuStep.Confirm)
        {
            return;
        }

        if (ui.CategorySelection <= 0)
        {
            CloseKarma();
            return;
        }

        ui.Page = ui.CategorySelection switch
        {
            1 => KarmaPage.Attribute,
            2 => KarmaPage.Skills,
            _ => KarmaPage.Magic
        };
        ui.ListSelection = 0;
        RefreshKarmaList(ui);
    }

    private void TickKarmaList(KarmaUi ui, SessionInput input)
    {
        MenuStep step = StepMenu(input, ui.ListSelection, ui.ListChoices.Count, WindowLayout.KarmaList.Rows - 2);
        ui.ListSelection = _menuLoop.Selection;
        if (step == MenuStep.Cancel)
        {
            ReturnToKarmaCategory(ui);
            return;
        }

        if (step != MenuStep.Confirm)
        {
            return;
        }

        if (ui.ListSelection <= 0)
        {
            ReturnToKarmaCategory(ui);
            return;
        }

        int row = ui.ListSelection - 1;
        if ((uint)row >= (uint)ui.ListRows.Count)
        {
            return;
        }

        KarmaRaiseRow raise = ui.ListRows[row];
        ushort cost = KarmaSpend.Cost(raise.Value);
        if (!State.Inventory.TrySpendKarma(cost))
        {
            ui.Notice = StatusText.Line(_lines, 928, "Not enough Karma");
            return;
        }

        KarmaSpend.Raise(State.Jake, raise.Target);
        if (raise.Target == KarmaTarget.Body)
        {
            AddJakeHealth(Jake.HealthPerBody);
        }

        int rowsBefore = ui.ListRows.Count;
        RefreshKarmaList(ui);
        if (ui.ListRows.Count != rowsBefore)
        {
            // The raised row reached its cap and left the list.
            ui.ListSelection = 0;
        }
    }

    private void RefreshKarmaList(KarmaUi ui)
    {
        ui.ListTitle = KarmaSpend.ListTitle(ui.Page, _lines);
        ui.ListRows = KarmaSpend.BuildList(ui.Page, State.Jake, _lines);
        ui.ListChoices = KarmaSpend.ListChoices(ui.ListRows, _lines);
        ui.ShownKarma = KarmaSpend.Shown(State.Inventory.Karma);
    }

    private void ReturnToKarmaCategory(KarmaUi ui)
    {
        ui.Page = KarmaPage.Category;
        ui.CategorySelection = 0;
        ui.ListTitle = null;
        ui.ListChoices = [];
        ui.ListRows = [];
        ui.ListSelection = 0;
        ui.ShownKarma = KarmaSpend.Shown(State.Inventory.Karma);
    }

    /// <summary>Leaving the karma screens fills Jake's health and magic points, raised maximums included.</summary>
    private void CloseKarma()
    {
        KarmaView = null;
        ObjectPool.SetHealth(_pool, ObjectPlacement.JakeRecord, State.Jake.MaxHealth);
        State.Inventory.SetMagicPoints(0, State.Jake.MagicPointMaximum);
        if (_menuTask is ScriptTask sleepTask)
        {
            OpenSleepMenu(sleepTask);
        }
    }

    private void AddJakeHealth(byte amount)
    {
        byte health = ObjectPool.GetHealth(_pool, ObjectPlacement.JakeRecord);
        int next = health + amount;
        byte max = State.Jake.MaxHealth;
        ObjectPool.SetHealth(_pool, ObjectPlacement.JakeRecord, (byte)(next > max ? max : next));
    }

    private void FinishChoice(ushort result, bool reopenSleep = false)
    {
        ChoiceMenu = null;
        if (reopenSleep && _menuTask is ScriptTask sleepTask)
        {
            OpenSleepMenu(sleepTask);
            return;
        }

        if (_menuTask is ScriptTask task)
        {
            task.Result = result;
            task.Waiting = false;
            task.WaitMask = 0;
        }

        _menuTask = null;
    }

    private void OpenParty()
    {
        World.Pointer.Close();
        _notices.Clear();
        // Hired runners leave a room with locked encounters, so only Jake is listed there.
        int listed = _encounterLock != 0 ? 1 : State.Party.Members.Count;
        PartySheetRow[] rows = State.Party.Members.Take(listed).Select(PartyRow).ToArray();
        PartyView = new PartyUi
        {
            // The heading keeps its control characters: they are the gaps between the columns.
            Heading = _lines[StatusText.PartyHeading],
            Rows = rows,
            Window = WindowLayout.PartySheet(rows.Length)
        };
    }

    private PartySheetRow PartyRow(HiredMember member)
    {
        int runner = Math.Max(0, RunnerCatalog.IndexOf(member.ObjectNumber));
        int? record = runner == 0 ? ObjectPlacement.JakeRecord : _actors[member.Actor].Record;
        return new PartySheetRow(
            RunnerName(runner),
            record is int index ? ObjectPool.GetHealth(_pool, index) : (byte)0,
            RunnerCatalog.Record(runner, State.Jake).MaxHealth,
            State.Inventory.MagicPoints[runner],
            RunnerCatalog.MagicPointMaximum(runner, State.Jake.Magic));
    }

    private string RunnerName(int runner) => _lines[RunnerCatalog.NameLines[runner]];

    /// <summary>The name shown for an object under the pointer. A party member shows a personal name.</summary>
    public string? NameTag(PlacedObject target)
    {
        int runner = SolidObject.IsRunner(target) && target.ActorOffset >= 0
            ? RunnerCatalog.IndexOf((ushort)target.ActorOffset)
            : -1;
        return runner >= 0 ? RunnerName(runner) : target.Name;
    }

    private void RequestRoomChange(ushort locationId)
    {
        State.LocationId = locationId;
        _pendingScene = new CutsceneRequest(CutsceneCatalog.ReloadRoom, 0, locationId);
    }

    private void RequestScene(ushort[] arguments)
    {
        if (arguments.Length < 3)
        {
            return;
        }

        _pendingScene = new CutsceneRequest(arguments[0], arguments[1], arguments[2]);
        State.LocationId = arguments[2];
    }

    private int? TakePendingScene()
    {
        if (_pendingScene is not CutsceneRequest request)
        {
            return null;
        }

        _pendingScene = null;
        if (request.Scene == CutsceneCatalog.ReloadRoom)
        {
            return request.ReturnLocation;
        }

        if (request.Scene == CutsceneCatalog.Matrix)
        {
            return null;
        }

        if (request.Scene == CutsceneCatalog.Ending)
        {
            Cutscene = new CutscenePlayback(
                request.Scene, mirrored: false, request.Argument, request.ReturnLocation, ending: new EndingScene());
            State.Music.EnterScene();
            State.Music.Playing = MusicModes.Stop;
            _audioCues.Add(new AudioCue(AudioCueKind.TitleSounds, 0));
            return null;
        }

        StartScene(request);
        State.Music.EnterScene();
        PlayMusic(MusicModes.Stop);
        return null;
    }

    private void StartScene(CutsceneRequest request)
    {
        int scene = request.Scene & ~CutsceneCatalog.MirrorFlag;
        bool mirrored = (request.Scene & CutsceneCatalog.MirrorFlag) != 0;
        SceneMotion? motion = _cutscenes.Scenes.Count > 0
            ? SceneMotion.For(_cutscenes[scene], mirrored, request.Argument)
            : null;
        Cutscene = new CutscenePlayback(scene, mirrored, request.Argument, request.ReturnLocation, motion);
    }

    private int? TickCutscene(SessionInput input)
    {
        CutscenePlayback playback = Cutscene!;
        if (playback.Ending is EndingScene ending)
        {
            bool cityRuns = ending.Tick(input.SkipScene || input.HeldPad != 0);
            _audioCues.AddRange(ending.Sounds);
            if (cityRuns)
            {
                return null;
            }

            // The credits start on the frame after the last black one. The song plays on.
            RoomWaitFrames = EndingScene.GameSoundFrames;
            StartScene(new CutsceneRequest(
                CutsceneCatalog.Credits | CutsceneCatalog.MirrorFlag, playback.Argument, playback.ReturnLocation));
            playback = Cutscene!;
        }

        bool running = false;
        if (playback.Motion is SceneMotion motion)
        {
            running = motion.Tick(input.SkipScene || (input.HeldPad & SkipSceneButtons) != 0);
            _audioCues.AddRange(motion.Sounds);
        }

        return running ? null : FinishCutscene(playback);
    }

    private int FinishCutscene(CutscenePlayback playback)
    {
        playback.Finished = true;
        Cutscene = null;
        Fade.Blacken();
        State.Music.Playing = MusicModes.Keep;
        if (RoomWaitFrames > 0)
        {
            _audioCues.Add(new AudioCue(AudioCueKind.GameSounds, 0));
        }

        return playback.ReturnLocation;
    }

    private void SetObjectHolder(PlacedObject obj, ushort holder)
    {
        if (obj.Record is int record)
        {
            ObjectPool.SetHolder(_pool, record, holder);
        }
    }

    private bool ObjectHeld(PlacedObject obj) =>
        obj.Record is int record && ObjectPool.IsHeld(_pool, record);

    private void GiveItem(ushort slot, ushort recipient)
    {
        if (!TrySlot(slot, out PlacedObject? item) || item.Record is not int)
        {
            return;
        }

        SetObjectHolder(item, recipient);
        if (item.ActorOffset >= 0)
        {
            State.Inventory.ReturnEquipment((ushort)item.ActorOffset);
        }
    }

    /// <summary>Gives away an item that has no object in the room, such as one sold to a fence.</summary>
    private void GiveActorItem(ushort actorOffset, ushort recipient)
    {
        if (!TryActorRecord(actorOffset, out int record))
        {
            return;
        }

        ObjectPool.SetHolder(_pool, record, recipient);
        State.Inventory.ReturnEquipment(actorOffset);
    }

    private void SetActorHolder(ushort actorOffset, ushort holder)
    {
        int index = actorOffset / 7;
        if ((uint)index >= (uint)_actors.Count || _actors[index].Record is not int record)
        {
            return;
        }

        ObjectPool.SetHolder(_pool, record, holder);
    }

    private bool ActorHolderEquals(ushort actorOffset, ushort holder)
    {
        int index = actorOffset / 7;
        return (uint)index < (uint)_actors.Count
            && _actors[index].Record is int record
            && ObjectPool.GetHolder(_pool, record) == holder;
    }

    private ushort DecrementRecordCount(PlacedObject obj)
    {
        if (obj.Record is not int record)
        {
            return 0xFFFF;
        }

        byte count = unchecked((byte)(ObjectPool.GetCount(_pool, record) - 1));
        ObjectPool.SetCount(_pool, record, count);
        return count == 0 ? (ushort)0xFFFF : (ushort)0;
    }

    private void HireRunner(ushort[] arguments)
    {
        if (arguments.Length < 7)
        {
            return;
        }

        ushort actorOffset = arguments[5];
        if (!PlayerPlaced && actorOffset == JakeObjectNumber && World.Objects.Count > 0)
        {
            PlaceJake(arguments);
            return;
        }

        if (State.Party.Contains(actorOffset))
        {
            if (actorOffset == JakeObjectNumber)
            {
                World.PlaceAt(arguments[1], arguments[2], arguments[3], arguments[4]);
            }

            return;
        }

        if (State.Party.IsFull)
        {
            return;
        }

        int actorIndex = actorOffset / 7;
        if ((uint)actorIndex >= (uint)_actors.Count || arguments[0] >= _kinds.Count)
        {
            return;
        }

        ActorDefinition actor = _actors[actorIndex];
        byte fights = HiredParty.HireFights((byte)arguments[6], State.Jake.Leadership);
        var member = new HiredMember(actorOffset, arguments[0], fights);
        if (!TryAllocateSlot(out int slot) || !State.Party.TryHire(member))
        {
            return;
        }

        KindDefinition kind = _kinds[member.Kind];
        var created = new PlacedObject(
            slot,
            actor.Index,
            kind.Index,
            kind.Name,
            JakeWalk.ToFine(arguments[1]),
            JakeWalk.ToFine(arguments[2]),
            JakeWalk.ToFine(arguments[3]),
            box: default,
            actor.Record,
            actor.Script,
            kind.Flags)
        {
            Facing = arguments[4],
            DepthMode = ObjectDepth.ModeFor(actor.Flags)
        };
        PlaceRunnerArmour(created);
        PlaceObject(created);
        member.Slot = slot;
        if (actor.Script != 0xFFFF)
        {
            ScriptTask hiredTask = StartScript(actor.Script, [(ushort)slot], slot);
            _objectTasks[slot] = hiredTask;
        }
    }

    private void PlaceJake(ushort[] arguments)
    {
        byte fights = HiredParty.HireFights((byte)arguments[6], State.Jake.Leadership);
        State.Party.TryHire(new HiredMember(
            JakeObjectNumber,
            ObjectPlacement.JakeKind,
            fights)
        {
            Slot = 0
        });
        World.Objects[0].Removed = false;
        // Whoever joins an empty party gets the runner class. The next room gives it to everyone but Jake.
        World.Objects[0].Flags |= SolidObject.RunnerClass;
        World.PlaceAt(arguments[1], arguments[2], arguments[3], arguments[4]);
        _follow.Reset();
        _tasks.Add(_jakeTurn);
    }

    private ushort PlayerObjectSlot()
    {
        foreach (PlacedObject obj in World.Objects)
        {
            if (!obj.Removed && obj.Kind == ObjectPlacement.JakeKind)
            {
                return (ushort)obj.Slot;
            }
        }

        return 0xFFFF;
    }

    private static void SetVelocity(PlacedObject obj, ushort x, ushort y, ushort z)
    {
        obj.VelX = (short)x;
        obj.VelY = (short)y;
        obj.VelZ = (short)z;
    }

    private void StepActors()
    {
        ObjectOrder.Join(World.Objects);
        PlacedObject[] frontToBack = [.. ObjectOrder.BackToFront.Reverse()];
        IReadOnlyList<SolidObject> solids = SolidObject.Snapshot(World.Objects);
        foreach (PlacedObject obj in frontToBack.Where(obj => !obj.Halted))
        {
            if (ActorMotion.Aim(obj, World.Objects))
            {
                DeliverEvent(obj.Slot, ArrivedEvent);
            }

            ActorMotion.Integrate(obj, World.Collision, solids);
        }

        // The pictures advance only after everyone has moved.
        foreach (PlacedObject obj in frontToBack.Where(obj => !obj.Halted))
        {
            if (ActionPlayback.Step(obj))
            {
                DeliverEvent(obj.Slot, AnimationEvent);
            }
        }
    }

    /// <summary>Sorts the objects for drawing and notes which of them stand among the scenery.</summary>
    private void ArrangeObjects()
    {
        ObjectOrder.Update(World.Objects, _pictures);
        foreach (PlacedObject obj in ObjectOrder.BackToFront)
        {
            if (obj.Visible && _pictures(obj) is ObjectPicture picture)
            {
                ObjectDepth.UpdateFlags(obj, picture, Cover, World.Camera.X, World.Camera.Y);
            }
        }
    }

    private void StartPlayerIdle()
    {
        if (World.Objects.Count > 0)
        {
            SetAction(World.Objects[0], JakeBody.IdleAction);
        }
    }

    private void AnimatePlayer(WalkInput walk)
    {
        if (World.Objects.Count == 0)
        {
            return;
        }

        PlacedObject jake = World.Objects[0];
        WalkStep step = WalkTable.FromPad(walk, State.ControlType);
        if (step.IsIdle)
        {
            if (!_playerStanding)
            {
                SetAction(jake, JakeBody.IdleAction);
                _playerStanding = true;
            }

            return;
        }

        if (_playerStanding)
        {
            SetAction(jake, JakeBody.WalkAction);
            _playerStanding = false;
        }

        ActionPlayback.Turn(jake, step.Facing);
    }

    private void SetAction(PlacedObject obj, int action)
    {
        if (obj.ActionActive && !obj.AnimationDone && obj.Action == action)
        {
            return;
        }

        obj.Action = action;
        if (!TryActionTiming(obj.Kind, action, out ActionTiming timing))
        {
            ActionPlayback.Stop(obj);
            return;
        }

        obj.Box = ActionBox(obj.Kind, (ushort)action);
        ActionPlayback.Start(obj, timing);
    }

    private bool TryActionTiming(int kind, int action, out ActionTiming timing)
    {
        timing = default;
        if ((uint)kind >= (uint)_actionTimings.Count)
        {
            return false;
        }

        IReadOnlyList<ActionTiming> actions = _actionTimings[kind];
        if ((uint)action >= (uint)actions.Count)
        {
            return false;
        }

        timing = actions[action];
        return true;
    }

    private static void ClearVelocity(PlacedObject obj)
    {
        obj.VelX = 0;
        obj.VelY = 0;
        obj.VelZ = 0;
    }

    private void TurnTowardPlayer(ushort slot)
    {
        ushort player = PlayerObjectSlot();
        if (player == 0xFFFF)
        {
            return;
        }

        TurnToward(slot, player);
    }

    private ushort FacingTowardPlayer(ushort slot)
    {
        ushort player = PlayerObjectSlot();
        if (player == 0xFFFF || !TrySlot(slot, out PlacedObject? obj) || !TrySlot(player, out PlacedObject? target))
        {
            return 0;
        }

        return (ushort)CombatFacing.Toward(obj.FineX, obj.FineY, target.FineX, target.FineY);
    }

    /// <summary>Whether a solid object stands where this action would need room, as a door does to swing.</summary>
    private ushort ActionBoxBlocked(ushort slot, ushort action)
    {
        if (!TrySlot(slot, out PlacedObject? obj) || obj.Removed)
        {
            return 0;
        }

        CollisionVolume body = ActionVolume(obj, ActionBox(obj.Kind, action));
        return WalkCollision.TouchesSolid(body, obj, SolidObject.Snapshot(World.Objects)) ? (ushort)0xFFFF : (ushort)0;
    }

    private HitBox ActionBox(int kind, ushort action)
    {
        if ((uint)kind < (uint)_actionBoxes.Count
            && action < _actionBoxes[kind].Count)
        {
            return _actionBoxes[kind][action];
        }

        return (uint)kind < (uint)_kinds.Count ? _kinds[kind].IdleBox : new HitBox(0, 0, 0, 0, 0);
    }

    private static CollisionVolume ActionVolume(PlacedObject obj, HitBox box)
    {
        int x = obj.FineX >> 2;
        int y = obj.FineY >> 2;
        int z = obj.FineZ >> 2;
        return new CollisionVolume(x + box.X0, y + box.Y0, z, x + box.X1, y + box.Y1, z + box.Height);
    }

    private void PlaceOnTrail(ushort slot)
    {
        int partyIndex = PartyIndexOfSlot(slot);
        if (partyIndex <= 0
            || !TrySlot(slot, out PlacedObject? obj)
            || obj.Removed
            || !_follow.TrySample(partyIndex, out int x, out int y, out int z, out int facing))
        {
            return;
        }

        obj.FineX = x;
        obj.FineY = y;
        obj.FineZ = z;
        ActionPlayback.Turn(obj, facing);
        SetAction(obj, _follow.Still ? JakeBody.IdleAction : JakeBody.WalkAction);
    }

    private void FaceRoomDirection(ushort slot)
    {
        if (!TrySlot(slot, out PlacedObject? obj) || obj.Removed)
        {
            return;
        }

        int facing = _locationFacing;
        int partyIndex = PartyIndexOfSlot(slot);
        if (partyIndex == 1)
        {
            facing++;
        }
        else if (partyIndex == 2)
        {
            facing--;
        }

        facing &= 7;
        SetAction(obj, 2);
        ActionPlayback.Turn(obj, facing);
        obj.VelX = FaceVelocityX[facing];
        obj.VelY = FaceVelocityY[facing];
    }

    private static readonly short[] FaceVelocityX = [0, 4, 4, 4, 0, -4, -4, -4];
    private static readonly short[] FaceVelocityY = [4, 4, 0, -4, -4, -4, 0, 4];

    private int PartyIndexOfSlot(ushort slot)
    {
        for (int i = 0; i < State.Party.Members.Count; i++)
        {
            if (State.Party.Members[i].Slot == slot)
            {
                return i;
            }
        }

        return 0;
    }

    private void RestoreRunners()
    {
        for (int runner = 0; runner < RunnerCatalog.Count; runner++)
        {
            ushort objectNumber = RunnerCatalog.ObjectNumbers[runner];
            int actorIndex = objectNumber / 7;
            if ((uint)actorIndex >= (uint)_actors.Count || _actors[actorIndex].Record is not int record)
            {
                continue;
            }

            byte maxHealth = runner == 0 ? State.Jake.MaxHealth : RunnerCatalog.MaxHealth(runner);
            State.Inventory.SetMagicPoints(runner, RunnerCatalog.MagicPointMaximum(runner, State.Jake.Magic));
            ObjectPool.SetHealth(_pool, record, maxHealth);
        }
    }

    /// <summary>The flag word scripts see. Being on screen and being blocked are two of its bits.</summary>
    private static ushort FlagWord(PlacedObject obj) =>
        (ushort)((obj.Flags & ~(OnScreen.Flag | ActorMotion.BlockedFlag))
            | (obj.OnScreen ? OnScreen.Flag : 0)
            | (obj.Blocked ? ActorMotion.BlockedFlag : 0));

    /// <summary>A script's write lasts until the next draw or move sets those two bits again.</summary>
    private static void WriteFlagWord(PlacedObject obj, ushort word)
    {
        obj.Flags = word;
        obj.OnScreen = (word & OnScreen.Flag) != 0;
        obj.Blocked = (word & ActorMotion.BlockedFlag) != 0;
    }

    private bool HasFightTarget()
    {
        foreach (int slot in _fight.Slots)
        {
            if (TrySlot((ushort)slot, out PlacedObject? obj)
                && !obj.Removed
                && obj.OnScreen
                && (obj.Flags & 0x1000) == 0)
            {
                return true;
            }
        }

        return false;
    }

    private void ClearObjectTask(ushort slot) => _objectTasks.Remove(slot);

    private void BindObjectTask(ushort slot, ScriptTask task) => _objectTasks[slot] = task;

    private void RemovePartyMemberBySlot(ushort slot)
    {
        if (!TrySlot(slot, out PlacedObject? obj))
        {
            return;
        }

        ushort objectNumber = obj.ActorOffset < 0 ? (ushort)0 : (ushort)obj.ActorOffset;
        State.Party.Remove(objectNumber);
    }

    private ushort PartyFightsLeft(ushort slot)
    {
        HiredMember? member = State.Party.Members.FirstOrDefault(candidate => candidate.Slot == slot);
        return member?.FightsLeft ?? (ushort)0;
    }

    private void AddRunnerMagic(ushort slot, byte amount)
    {
        // An object outside the party passes its magic points on to Jake.
        bool inParty = TrySlot(slot, out PlacedObject? target)
            && target.ActorOffset >= 0
            && State.Party.Contains((ushort)target.ActorOffset);
        int runner = inParty ? RunnerIndexOfSlot(slot) : 0;
        byte max = RunnerCatalog.MagicPointMaximum(runner, State.Jake.Magic);
        int next = State.Inventory.MagicPoints[runner] + amount;
        State.Inventory.SetMagicPoints(runner, (byte)(next < max ? next : max));
    }

    private int RunnerIndexOfSlot(ushort slot)
    {
        if (TrySlot(slot, out PlacedObject? obj) && obj.ActorOffset >= 0)
        {
            int runner = RunnerCatalog.IndexOf((ushort)obj.ActorOffset);
            if (runner >= 0)
            {
                return runner;
            }
        }

        return 0;
    }
}
