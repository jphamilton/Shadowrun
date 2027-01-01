using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadowrun.Assets;
using Shadowrun.Assets.Frontend;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.World;
using Shadowrun.Core;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Conversation;
using Shadowrun.Core.Cutscene;
using Shadowrun.Core.Frontend;
using Shadowrun.Core.Matrix;
using Shadowrun.Core.Save;
using Shadowrun.Core.Scripts;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Microsoft.Xna.Framework.Audio;

namespace Shadowrun.Host;

internal sealed class ShadowrunGame : Game
{
    private const int ViewWidth = FloorComposer.ViewWidth;
    private const int ViewHeight = FloorComposer.ViewHeight;
    private const int WindowScale = 4;
    private const int ColourMax = 31;

    private static readonly BlendState AddColour = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private static readonly BlendState SubtractColour = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private readonly GraphicsDeviceManager _graphics;
    private SpriteBatch? _spriteBatch;
    private RenderTarget2D? _view;
    private Texture2D? _map;
    private Texture2D? _pixel;
    private readonly Dictionary<int, SceneComposer> _sceneComposers = [];
    private Texture2D? _sceneTexture;
    private MatrixComposer? _matrixComposer;
    private int? _musicBeforeFight;
    private Texture2D? _matrixTexture;
    private readonly Dictionary<(ushort Picture, byte Palette), ActorImage> _actorImages = [];
    private readonly ActorLayer _actorLayer = new(ViewWidth, ViewHeight);
    private Texture2D? _actorTexture;
    private readonly Dictionary<(PointerKind Kind, byte Palette), Texture2D> _pointerTextures = [];
    private FloorScene? _scene;
    private OverlayPainter? _overlay;
    private GameAssets? _assets;
    private GameState? _state;
    private readonly Core.Combat.GameRandom _random = Core.Combat.GameRandom.Unseeded();
    private GameSession? _session;
    private RoomChange? _roomChange;
    private Overworld? _overworld;
    private FrontendSession? _frontend;
    private FrontendSession? _frontendAfterAttract;
    private FrontendContent? _frontendContent;
    private FrontendComposer? _frontendComposer;
    private Texture2D? _frontendTexture;
    private byte[]? _mapPixels;
    private SceneryCycleMap? _mapCycles;
    private int[] _shownCycleSteps = [];
    private string? _sramPath;
    private bool _showValues;
    private bool _showOrigins;
    private bool _valuesWasDown;
    private bool _originsWasDown;
    private bool _fullScreenWasDown;
    private PadButtons _padWasDown;
    private bool _escapeWasDown;
    private readonly PauseSwitch _pause = new();
    private const int AudioBufferMilliseconds = 50;
    private const int AudioTargetPendingBuffers = 4;
    private const int AudioBufferSamples = SoundSequencer.SampleRate * AudioBufferMilliseconds / 1000;
    private SoundSequencer? _sequencer;
    private DynamicSoundEffectInstance? _audio;
    private readonly short[] _audioStereo = new short[AudioBufferSamples * 2];
    private readonly byte[] _audioBytes = new byte[AudioBufferSamples * 2 * sizeof(short)];

    public ShadowrunGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = ViewWidth * WindowScale,
            PreferredBackBufferHeight = ViewHeight * WindowScale,
            HardwareModeSwitch = false
        };
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / Simulation.FrameRateHz);
        IsMouseVisible = false;
        Window.Title = "Shadowrun";
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _view = new RenderTarget2D(GraphicsDevice, ViewWidth, ViewHeight);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });

        _assets = GameAssets.Load();
        _overlay = new OverlayPainter(_assets, Fill);
        SoundCatalog sound = SoundCatalogLoader.Load(_assets.Sound);
        _sequencer = new SoundSequencer(sound);
        _frontendContent = FrontendContentLoader.Load(_assets, sound);
        _frontendComposer = new FrontendComposer(_assets.Frontend, _assets.FrontendStreams);
        _frontendTexture = new Texture2D(GraphicsDevice, ViewWidth, ViewHeight);
        try
        {
            _audio = new DynamicSoundEffectInstance(SoundSequencer.SampleRate, AudioChannels.Stereo);
        }
        catch (NoAudioHardwareException)
        {
            _audio = null;
        }

        _sramPath = SramPath();
        byte[] sram = LoadSram(_sramPath);
        _frontend = new FrontendSession(_frontendContent, sram);
    }

    protected override void Update(GameTime gameTime)
    {
        KeyboardState keyboard = Keyboard.GetState();
        if (keyboard.IsKeyDown(Keys.Escape)
            && _frontend is null
            && _session?.Conversation is null
            && _session?.Menu is null
            && _session?.StatusView is null
            && _session?.ChoiceMenu is null
            && _session?.KarmaView is null
            && _session?.PartyView is null
            && _session?.Cutscene is null)
        {
            Exit();
        }

        if (keyboard.IsKeyDown(Keys.Escape) && _frontend is not null && !_escapeWasDown)
        {
            if (_frontend.Phase is not (FrontendPhase.SavedMenu or FrontendPhase.Options))
            {
                Exit();
            }
        }

        bool valuesDown = keyboard.IsKeyDown(Keys.F1);
        bool originsDown = keyboard.IsKeyDown(Keys.F2);
        if (valuesDown && !_valuesWasDown)
        {
            _showValues = !_showValues;
        }

        if (originsDown && !_originsWasDown)
        {
            _showOrigins = !_showOrigins;
        }

        _valuesWasDown = valuesDown;
        _originsWasDown = originsDown;
        bool fullScreenDown = keyboard.IsKeyDown(Keys.F11)
            || (keyboard.IsKeyDown(Keys.Enter) && (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt)));
        if (fullScreenDown && !_fullScreenWasDown)
        {
            ToggleFullScreen();
        }

        _fullScreenWasDown = fullScreenDown;
        if (_pause.Update(keyboard.IsKeyDown(Keys.P)))
        {
            ShowPause();
        }

        if (_pause.Paused)
        {
            // Buttons pressed during the pause must not count as new when it ends.
            _padWasDown = KeyboardMap.Read(keyboard);
            _escapeWasDown = keyboard.IsKeyDown(Keys.Escape);
            base.Update(gameTime);
            return;
        }

        if (_frontend is not null)
        {
            TickFrontend(keyboard);
        }
        else if (_roomChange is not null)
        {
            TickRoomChange();
            PersistSram();
        }
        else if (_session is not null)
        {
            int? destination = _session.Tick(ReadSession(keyboard));
            if (_session.ResetRequested)
            {
                Restart(startAtMenu: false);
            }
            else if (_session.LocationLoopEnded && _frontendAfterAttract is not null)
            {
                LeaveRoom();
                _frontend = _frontendAfterAttract;
                _frontendAfterAttract = null;
            }
            else if (_session.LocationLoopEnded)
            {
                Restart(startAtMenu: true);
            }
            else if (destination is int locationId)
            {
                ChangeRoom(locationId, _session.Fade, _session.RoomWaitFrames);
            }

            PersistSram();
        }
        else
        {
            PersistSram();
        }

        _escapeWasDown = keyboard.IsKeyDown(Keys.Escape);
        PlayAudio();
        base.Update(gameTime);
    }

    private void ShowPause()
    {
        Window.Title = _pause.Paused ? "Shadowrun (paused)" : "Shadowrun";
        if (_pause.Paused)
        {
            _audio?.Pause();
        }
        else
        {
            _audio?.Resume();
        }
    }

    private void ToggleFullScreen()
    {
        bool fullScreen = !_graphics.IsFullScreen;
        DisplayMode display = GraphicsDevice.Adapter.CurrentDisplayMode;
        _graphics.PreferredBackBufferWidth = fullScreen ? display.Width : ViewWidth * WindowScale;
        _graphics.PreferredBackBufferHeight = fullScreen ? display.Height : ViewHeight * WindowScale;
        _graphics.IsFullScreen = fullScreen;
        _graphics.ApplyChanges();
    }

    private void Present()
    {
        if (_pause.Paused)
        {
            _spriteBatch!.Begin(samplerState: SamplerState.PointClamp);
            _overlay!.DrawPaused();
            _spriteBatch.End();
        }

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        Rectangle picture = ScreenFit.Fit(ViewWidth, ViewHeight, GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        _spriteBatch!.Begin(samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_view, picture, Color.White);
        _spriteBatch.End();
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_spriteBatch is null || _view is null || _pixel is null)
        {
            return;
        }

        if (_frontend is not null)
        {
            GraphicsDevice.SetRenderTarget(_view);
            GraphicsDevice.Clear(Color.Black);
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _frontendTexture!.SetData(_frontendComposer!.Compose(_frontend.View));
            _spriteBatch.Draw(_frontendTexture, Vector2.Zero, Color.White);
            _spriteBatch.End();
            Present();
            base.Draw(gameTime);
            return;
        }

        if (_roomChange is { Brightness: 0 })
        {
            GraphicsDevice.SetRenderTarget(_view);
            GraphicsDevice.Clear(Color.Black);
            Present();
            base.Draw(gameTime);
            return;
        }

        if (_session?.Cutscene is { Finished: false } playback)
        {
            GraphicsDevice.SetRenderTarget(_view);
            GraphicsDevice.Clear(Color.Black);
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            DrawCutscene(playback);
            _spriteBatch.End();
            Present();
            base.Draw(gameTime);
            return;
        }

        if (_session?.Matrix is { Finished: false } matrix)
        {
            GraphicsDevice.SetRenderTarget(_view);
            GraphicsDevice.Clear(Color.Black);
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            DrawMatrix(matrix);
            _spriteBatch.End();
            Present();
            base.Draw(gameTime);
            return;
        }

        if (_map is null || _scene is null || _overworld is null)
        {
            return;
        }

        RecolourScenery();
        (int cropX, int cropY) = _overworld.Camera.CropOrigin(_map.Width, _map.Height);
        GraphicsDevice.SetRenderTarget(_view);
        GraphicsDevice.Clear(Color.Black);
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_map, Vector2.Zero, new Rectangle(cropX, cropY, ViewWidth, ViewHeight), Color.White);
        DrawScreenFlash();
        DrawActors(cropX, cropY);
        DrawPointer();
        _overlay?.DrawFrame(_session!);
        DrawNameTag();
        DrawOverlay();
        Darken(_roomChange?.Brightness ?? _session!.Fade.Brightness);
        if (_showOrigins)
        {
            DrawOrigins(cropX, cropY);
        }

        if (_showValues)
        {
            DrawValues(cropX, cropY);
        }

        _spriteBatch.End();

        Present();

        base.Draw(gameTime);
    }

    private static WalkInput ReadWalk(PadButtons pad) =>
        new(
            (pad & PadButtons.Up) != 0,
            (pad & PadButtons.Down) != 0,
            (pad & PadButtons.Left) != 0,
            (pad & PadButtons.Right) != 0);

    private static ushort PackHeldPad(PadButtons pad)
    {
        ushort word = 0;
        if ((pad & PadButtons.B) != 0)
        {
            word |= 0x8000;
        }

        if ((pad & PadButtons.Y) != 0)
        {
            word |= 0x4000;
        }

        if ((pad & PadButtons.Select) != 0)
        {
            word |= 0x2000;
        }

        if ((pad & PadButtons.Start) != 0)
        {
            word |= 0x1000;
        }

        if ((pad & PadButtons.Up) != 0)
        {
            word |= 0x0800;
        }

        if ((pad & PadButtons.Down) != 0)
        {
            word |= 0x0400;
        }

        if ((pad & PadButtons.Left) != 0)
        {
            word |= 0x0200;
        }

        if ((pad & PadButtons.Right) != 0)
        {
            word |= 0x0100;
        }

        if ((pad & PadButtons.A) != 0)
        {
            word |= 0x0080;
        }

        if ((pad & PadButtons.X) != 0)
        {
            word |= 0x0040;
        }

        if ((pad & PadButtons.L) != 0)
        {
            word |= 0x0020;
        }

        if ((pad & PadButtons.R) != 0)
        {
            word |= 0x0010;
        }

        return word;
    }

    private SessionInput ReadSession(KeyboardState keyboard)
    {
        PadButtons pad = KeyboardMap.Read(keyboard);
        PadButtons pressed = pad & ~_padWasDown;
        bool escapeDown = keyboard.IsKeyDown(Keys.Escape);
        bool targeting = _session?.ItemUseTargeting == true;
        bool buttonWait = _session?.WaitsForButton == true;
        bool partyOpen = _session?.PartyView is not null;
        bool confirm = (pressed & (targeting || buttonWait || partyOpen ? KeyboardMap.TargetConfirm : KeyboardMap.MenuConfirm)) != 0;
        bool cancel = (pressed & PadButtons.Select) != 0 || (escapeDown && !_escapeWasDown);
        int delta = 0;
        if ((pressed & PadButtons.Down) != 0)
        {
            delta = 1;
        }
        else if ((pressed & PadButtons.Up) != 0)
        {
            delta = -1;
        }

        int pageDelta = (pressed & PadButtons.L) != 0 ? -1 : (pressed & PadButtons.R) != 0 ? 1 : 0;

        _padWasDown = pad;
        _escapeWasDown = escapeDown;
        bool matrixOpen = _session?.Matrix is { Finished: false };
        bool cutsceneOpen = _session?.Cutscene is { Finished: false };
        bool menuOpen = matrixOpen
            || cutsceneOpen
            || _session?.Conversation is not null
            || _session?.Menu is not null
            || _session?.StatusView is not null
            || _session?.ChoiceMenu is not null
            || _session?.KarmaView is not null
            || partyOpen;
        WalkInput walk = matrixOpen || cutsceneOpen ? WalkInput.None : ReadWalk(pad);
        PointerInput pointer = ReadPointer(pad, pressed, menuOpen, targeting);
        bool openStatus = !menuOpen && !targeting && (pressed & PadButtons.Start) != 0;
        bool openItems = !menuOpen && !targeting && (pressed & PadButtons.Y) != 0;
        bool openParty = !menuOpen && !targeting && (pressed & PadButtons.Select) != 0;
        bool skipScene = cutsceneOpen && ((pressed & (PadButtons.B | PadButtons.Start)) != 0);
        MatrixInput matrix = matrixOpen
            ? new MatrixInput(
                (pad & PadButtons.Up) != 0,
                (pad & PadButtons.Down) != 0,
                (pad & PadButtons.Left) != 0,
                (pad & PadButtons.Right) != 0,
                (pressed & PadButtons.A) != 0,
                (pressed & PadButtons.B) != 0,
                (pressed & PadButtons.X) != 0)
            : MatrixInput.None;
        return new SessionInput(walk, pointer, confirm, cancel, delta, openStatus, openItems, matrix, openParty, skipScene, PackHeldPad(pad), pageDelta);
    }

    private PointerInput ReadPointer(
        PadButtons pad,
        PadButtons pressed,
        bool menuOpen,
        bool targeting)
    {
        bool glovePressed = (pressed & KeyboardMap.ActionGlove) != 0;
        bool aPressed = (pressed & PadButtons.A) != 0;
        bool xPressed = (pressed & PadButtons.X) != 0;
        PointerKind kind = _overworld?.Pointer.Kind ?? PointerKind.Closed;
        bool pointerOpen = kind != PointerKind.Closed;
        bool openAtPlayer = glovePressed && !pointerOpen && !menuOpen && !targeting;
        bool openCrosshair = aPressed && kind != PointerKind.Crosshair && !menuOpen && !targeting;
        bool openSpell = xPressed && (!pointerOpen || kind == PointerKind.Crosshair) && !menuOpen && !targeting;
        bool close = !targeting
            && ((glovePressed && (kind == PointerKind.Crosshair || kind == PointerKind.Spell) && !menuOpen)
                || ((aPressed || xPressed) && kind == PointerKind.Action && !menuOpen));
        bool fire = kind == PointerKind.Crosshair && !menuOpen && aPressed;
        bool fireHeld = kind == PointerKind.Crosshair && !menuOpen && (pad & PadButtons.A) != 0;
        bool cast = kind == PointerKind.Spell && !menuOpen && !targeting && xPressed;
        bool act = !menuOpen
            && (targeting
                ? (pressed & KeyboardMap.TargetConfirm) != 0
                : kind == PointerKind.Action && glovePressed);
        GloveButton button = (pressed & PadButtons.B) != 0
            ? GloveButton.List
            : (pressed & PadButtons.L) != 0 ? GloveButton.Examine : GloveButton.Handle;
        return new PointerInput(
            false,
            0,
            0,
            openAtPlayer,
            act,
            openCrosshair && !close,
            fire,
            fireHeld,
            close,
            openSpell && !close,
            cast,
            Button: button);
    }

    private void ChangeRoom(int locationId, BrightnessFade fade, int waitFrames = 0)
    {
        GameAssets assets = _assets ?? throw new InvalidOperationException("Game assets are not loaded.");
        if (assets.Locations.Entries[locationId].HeaderIndex is not int headerIndex)
        {
            return;
        }

        ApplySessionCues();
        MusicChange music = _state!.Music.ForRoom(
            assets.GetLocation(locationId).Music,
            (_state.BackgroundMusic & BackgroundMusic.RoomBit) != 0);
        _roomChange = new RoomChange(locationId, RoomLoadTimes.Of(headerIndex), fade, music, waitFrames);
    }

    private void TickRoomChange()
    {
        RoomChange change = _roomChange!;
        change.Tick();
        foreach (AudioCue cue in change.TakeAudioCues())
        {
            _sequencer?.Apply(cue);
        }

        if (change.LeavesRoom)
        {
            LoadLocation(change.Destination);
        }

        if (change.Finished)
        {
            _roomChange = null;
        }
    }

    private void LoadLocation(int locationId)
    {
        GameAssets assets = _assets ?? throw new InvalidOperationException("Game assets are not loaded.");
        LocationEntry spawn = assets.Locations.Entries[locationId];
        LocationHeader header = assets.GetLocation(locationId);
        DrawingRecord drawing = assets.GetDrawing(header.Drawing);
        FloorImage map = assets.ComposeLocationMap(locationId);
        _map?.Dispose();
        _map = new Texture2D(GraphicsDevice, map.Width, map.Height);
        _map.SetData(map.Rgba);
        _mapPixels = map.Rgba;
        _mapCycles = assets.ComposeLocationCycles(locationId);
        _shownCycleSteps = new int[_mapCycles.Cycles.Count];
        _scene = FloorComposer.ComposeScene(
            drawing,
            assets.Tilesets[drawing.Tileset],
            assets.OccupancyTiles,
            assets.Palettes,
            viewX: 0,
            viewY: 0,
            types: assets.ObjectTypes,
            graphics: assets.ObjectGraphics);

        CameraBox? cameraBox = header.Camera is LocationCamera camera
            ? new CameraBox(camera.Min0, camera.Max0, camera.Min1, camera.Max1)
            : null;
        _overworld = new Overworld(
            locationId,
            spawn.Facing,
            spawn.X,
            spawn.Y,
            spawn.Z,
            BuildCollision(assets, header, drawing),
            cameraBox,
            header.Exits.Select(exit => new RoomExit(
                new CollisionVolume(
                    exit.Box.LowX,
                    exit.Box.LowY,
                    exit.Box.LowZ,
                    exit.Box.HighX,
                    exit.Box.HighY,
                    exit.Box.HighZ),
                exit.Destination)).ToArray(),
            PlaceObjects(assets, header, spawn.X, spawn.Y, spawn.Z, spawn.Facing, EnsureState(assets)),
            header.Scripts.Select(trigger => new RoomScript(
                new CollisionVolume(
                    trigger.Box.LowX,
                    trigger.Box.LowY,
                    trigger.Box.LowZ,
                    trigger.Box.HighX,
                    trigger.Box.HighY,
                    trigger.Box.HighZ),
                trigger.Script)).ToArray());
        _state!.LocationId = locationId;
        _state.Random = _random;
        _overworld.ControlType = _state.ControlType;
        _session = new GameSession(
            _state,
            _overworld,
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
                    entry.Text)).ToArray(),
                dialog.Music,
                dialog.MirrorPortrait)).ToArray()),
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
            _state!.ObjectPool,
            matrixCatalog: assets.Matrix.ToCatalog(),
            locationMusic: header.Music,
            dialogMusicModes: assets.Sound.DialogMusicModes,
            fontWidths: assets.Font.Widths,
            cutscenes: assets.Cutscenes,
            actionBoxes: assets.KindActions.Select(kind =>
                (IReadOnlyList<HitBox>)kind.Actions.Select(action =>
                    new HitBox(action.BoxX0, action.BoxX1, action.BoxY0, action.BoxY1, action.Height)).ToArray()).ToArray(),
            waveTable: assets.WaveTable,
            actionTimings: assets.ActionTimings,
            colourCycles: _mapCycles.Cycles.Select(cycle =>
                new ColourCycle(cycle.Speed, cycle.Steps, SceneryCycleMap.IsBackward(cycle))),
            pictures: assets.PictureOf,
            cover: assets.ComposeLocationCover(locationId));
    }

    private void PlayAudio()
    {
        if (_sequencer is null)
        {
            return;
        }

        byte stereo = _frontend?.Stereo ?? _state?.Stereo ?? SaveOptions.StereoDefault;
        _sequencer.Stereo = (stereo & SaveOptions.StereoBit) != 0;
        if (_roomChange is null)
        {
            ApplySessionCues();
        }

        if (_audio is null)
        {
            _sequencer.RenderFrame();
            return;
        }

        while (_audio.PendingBufferCount < AudioTargetPendingBuffers)
        {
            _sequencer.Render(_audioStereo);
            Buffer.BlockCopy(_audioStereo, 0, _audioBytes, 0, _audioBytes.Length);
            _audio.SubmitBuffer(_audioBytes);
        }

        if (_audio.State != SoundState.Playing)
        {
            _audio.Play();
        }
    }

    private void ApplySessionCues()
    {
        foreach (AudioCue cue in _session?.TakeAudioCues() ?? [])
        {
            _sequencer?.Apply(cue);
        }
    }

    private GameState EnsureState(GameAssets assets)
    {
        _state ??= GameState.CreateNewGame();
        _state.EnsurePool(assets.NewGameObjectPool);
        return _state;
    }

    private void TickFrontend(KeyboardState keyboard)
    {
        if (_frontend is null)
        {
            return;
        }

        PadButtons pad = KeyboardMap.Read(keyboard);
        _padWasDown = pad;
        FrontendOutcome outcome = _frontend.Tick(ReadFrontendPad(pad, keyboard.IsKeyDown(Keys.Escape)));
        foreach (FrontendCue cue in _frontend.TakeCues())
        {
            _sequencer?.Apply(cue);
        }

        switch (outcome.Kind)
        {
            case FrontendOutcomeKind.Continue:
                break;
            case FrontendOutcomeKind.Attract:
                PlayAttract();
                break;
            case FrontendOutcomeKind.Reset:
                Restart(startAtMenu: false);
                break;
            default:
                BeginPlay(outcome);
                break;
        }
    }

    private static FrontendPad ReadFrontendPad(PadButtons pad, bool cancel)
    {
        const PadButtons confirm = PadButtons.B | PadButtons.Start;
        const PadButtons next = PadButtons.Down | PadButtons.Select;
        FrontendPad held = cancel ? FrontendPad.Cancel : FrontendPad.None;
        held |= (pad & confirm) != 0 ? FrontendPad.Confirm : FrontendPad.None;
        held |= (pad & PadButtons.Up) != 0 ? FrontendPad.Previous : FrontendPad.None;
        held |= (pad & next) != 0 ? FrontendPad.Next : FrontendPad.None;
        held |= (pad & ~(confirm | next | PadButtons.Up)) != 0 ? FrontendPad.Other : FrontendPad.None;
        held |= PackHeldPad(pad) == GameSession.ResetPad ? FrontendPad.Reset : FrontendPad.None;
        return held;
    }

    /// <summary>Goes back to the start menu after a game, or to the boot screens after a reset.</summary>
    private void Restart(bool startAtMenu)
    {
        FrontendContent content = _frontendContent ?? throw new InvalidOperationException("Game assets are not loaded.");
        byte[] sram = _frontend?.Sram ?? _state?.Sram ?? LoadSram(_sramPath ?? SramPath());
        LeaveRoom();
        _frontendAfterAttract = null;
        _frontend = new FrontendSession(content, sram, startAtMenu);
    }

    private void LeaveRoom()
    {
        _musicBeforeFight = _state?.Music.BeforeFight ?? _musicBeforeFight;
        _session = null;
        _overworld = null;
        _state = null;
    }

    private void PlayAttract()
    {
        GameAssets assets = _assets ?? throw new InvalidOperationException("Game assets are not loaded.");
        _frontendAfterAttract = _frontend;
        _state = GameState.CreateAttractScene(_frontend!.Sram);
        _frontend = null;
        _state.Music.BeforeFight = _musicBeforeFight;
        _state.EnsurePool(assets.NewGameObjectPool);
        _sequencer?.LoadGameSet();
        EnterGame(GameState.AttractLocationId);
    }

    private void BeginPlay(FrontendOutcome outcome)
    {
        GameAssets assets = _assets ?? throw new InvalidOperationException("Game assets are not loaded.");
        byte[] sram = _frontend?.Sram ?? LoadSram(_sramPath ?? SramPath());
        _frontend = null;
        _state = GameState.CreateNewGame();
        _state.Music.BeforeFight = _musicBeforeFight;
        _state.Sram = sram;
        _state.ApplyOptions();
        _state.EnsurePool(assets.NewGameObjectPool);
        int location = GameState.NewGameLocationId;
        if (outcome.Kind == FrontendOutcomeKind.Resume)
        {
            location = LoadResume(outcome.Slot);
        }
        else
        {
            _state.Bomb.Stop();
            _state.Party.Clear();
        }

        _sequencer?.LoadGameSet();
        EnterGame(location);
        PersistSram();
    }

    private void EnterGame(int locationId)
    {
        var fade = new BrightnessFade();
        fade.Blacken();
        ChangeRoom(locationId, fade, RoomChange.GameSoundFrames);
    }

    private int LoadResume(int slot)
    {
        GameState state = _state ?? throw new InvalidOperationException("Game state is not loaded.");
        ReadOnlySpan<byte> blob = state.Sram.AsSpan(slot * SaveChecksum.SlotStride, SaveChecksum.SlotSize);
        SaveGameSerializer.ReadSlot(state, blob);
        state.Bomb.Stop();
        return state.LocationId;
    }

    private void PersistSram()
    {
        if (_sramPath is null)
        {
            return;
        }

        byte[]? sram = _frontend?.Sram ?? _state?.Sram;
        if (sram is null)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_sramPath)!);
        File.WriteAllBytes(_sramPath, sram);
    }

    private static string SramPath()
    {
        string assets = AssetPaths.FindAssetsDirectory();
        string root = Directory.GetParent(assets)?.FullName ?? assets;
        return Path.Combine(root, "saves", "shadowrun.srm");
    }

    private static byte[] LoadSram(string path)
    {
        var sram = new byte[SaveChecksum.SramSize];
        if (File.Exists(path))
        {
            byte[] stored = File.ReadAllBytes(path);
            stored.AsSpan(0, Math.Min(stored.Length, sram.Length)).CopyTo(sram);
        }

        SaveOptions.EnsureValid(sram);
        return sram;
    }

    private static IReadOnlyList<PlacedObject> PlaceObjects(
        GameAssets assets,
        LocationHeader header,
        int jakeX,
        int jakeY,
        int jakeZ,
        int facing,
        GameState? state)
    {
        state ??= GameState.CreateNewGame();
        state.EnsurePool(assets.NewGameObjectPool);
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
                jakeX,
                jakeY,
                jakeZ)
        ];
        ObjectPlacement.PlaceHired(placed, state.Party, actors, kinds, jakeX, jakeY, jakeZ, facing);
        return placed;
    }

    private static CollisionWorld BuildCollision(GameAssets assets, LocationHeader header, DrawingRecord drawing) =>
        CollisionWorld.Build(
            header.Collision.Select(box => new CollisionVolume(box.LowX, box.LowY, box.LowZ, box.HighX, box.HighY, box.HighZ)),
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
                    .Select(box => new FurnitureBox(box.X, box.XSize, box.Y, box.YSize, box.Z, box.ZSize))
                    .ToArray())),
            header.Sight.Select(wall => new SightWall(wall.X0, wall.Y0, wall.X1, wall.Y1, wall.Height)));

    private void RecolourScenery()
    {
        if (_session is null || _map is null || _mapPixels is null || _mapCycles is null)
        {
            return;
        }

        bool changed = false;
        for (int cycle = 0; cycle < _shownCycleSteps.Length; cycle++)
        {
            int step = _session.ColourCycles.StepOf(cycle);
            if (step != _shownCycleSteps[cycle])
            {
                _mapCycles.Apply(_mapPixels, cycle, step);
                _shownCycleSteps[cycle] = step;
                changed = true;
            }
        }

        if (changed)
        {
            _map.SetData(_mapPixels);
        }
    }

    /// <summary>Tints the scenery only, so it must run before anything else is drawn over the map.</summary>
    private void DrawScreenFlash()
    {
        if (_session?.ScreenFlash is not { Visible: true } flash)
        {
            return;
        }

        var colour = new Color(
            flash.Red * byte.MaxValue / ColourMax,
            flash.Green * byte.MaxValue / ColourMax,
            flash.Blue * byte.MaxValue / ColourMax);
        _spriteBatch!.End();
        _spriteBatch.Begin(
            blendState: flash.Subtracts ? SubtractColour : AddColour,
            samplerState: SamplerState.PointClamp);
        Fill(0, 0, ViewWidth, ViewHeight, colour);
        _spriteBatch.End();
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
    }

    private void Darken(int brightness)
    {
        int alpha = byte.MaxValue * (BrightnessFade.Full - brightness) / BrightnessFade.Full;
        Fill(0, 0, ViewWidth, ViewHeight, new Color(0, 0, 0, alpha));
    }

    private void DrawActors(int cropX, int cropY)
    {
        if (_session is null)
        {
            return;
        }

        GameAssets assets = _assets ?? throw new InvalidOperationException("Game assets are not loaded.");
        _actorLayer.Clear();
        foreach (PlacedObject actor in _session.ObjectOrder.BackToFront.Reverse())
        {
            if (actor.Visible
                && assets.TryGetActorFrame(actor.Kind, actor.Action, actor.Facing, actor.AnimFrame, out ActorPictureRecord picture, out byte palette))
            {
                _actorLayer.Add(actor, picture.Layout, ActorPicture(assets, picture, palette), _session.Cover, cropX, cropY);
            }
        }

        _actorTexture ??= new Texture2D(GraphicsDevice, ViewWidth, ViewHeight);
        _actorTexture.SetData(_actorLayer.Rgba);
        _spriteBatch!.Draw(_actorTexture, Vector2.Zero, Color.White);
    }

    private ActorImage ActorPicture(GameAssets assets, ActorPictureRecord picture, byte palette)
    {
        var key = (picture.Id, palette);
        if (!_actorImages.TryGetValue(key, out ActorImage? image))
        {
            image = assets.ComposeActor(picture, palette);
            _actorImages[key] = image;
        }

        return image;
    }

    /// <summary>The pointer shares the colours Jake is drawn with.</summary>
    private Texture2D PointerTexture(PointerKind kind)
    {
        GameAssets assets = _assets ?? throw new InvalidOperationException("Game assets are not loaded.");
        PlacedObject jake = _overworld!.Objects[ObjectPlacement.JakeSlot];
        byte palette = assets.KindActions[jake.Kind].Actions[jake.Action].Palette;
        if (_pointerTextures.TryGetValue((kind, palette), out Texture2D? cached))
        {
            return cached;
        }

        int picture = kind switch
        {
            PointerKind.Crosshair => 0,
            PointerKind.Spell => 2,
            _ => 1
        };
        ReadOnlySpan<byte> pixels = assets.PointerPictures.AsSpan(
            picture * PointerPictureRom.PicturePixels,
            PointerPictureRom.PicturePixels);
        var texture = new Texture2D(GraphicsDevice, PointerPictureRom.Size, PointerPictureRom.Size);
        texture.SetData(ActorSprite.Colour(pixels, assets.ObjPalettes[palette]));
        _pointerTextures[(kind, palette)] = texture;
        return texture;
    }

    private void DrawPointer()
    {
        ActionPointer pointer = _overworld!.Pointer;
        if (!pointer.IsOpen)
        {
            return;
        }

        _spriteBatch!.Draw(PointerTexture(pointer.Kind), new Vector2(pointer.PixelX, pointer.PixelY), Color.White);
    }

    private void DrawNameTag()
    {
        ActionPointer pointer = _overworld!.Pointer;
        if (pointer.IsOpen && pointer.Target is PlacedObject target && _session?.NameTag(target) is string name)
        {
            _overlay?.DrawNameTag(name);
        }
    }

    private void DrawOverlay()
    {
        if (_session is not null)
        {
            _overlay?.Draw(_session);
        }
    }

    private void DrawCutscene(CutscenePlayback playback)
    {
        GameAssets assets = _assets ?? throw new InvalidOperationException("Game assets are not loaded.");
        if (playback.Ending is EndingScene ending)
        {
            _frontendTexture!.SetData(_frontendComposer!.Compose(ending.View));
            _spriteBatch!.Draw(_frontendTexture, Vector2.Zero, Color.White);
        }
        else if (playback.Motion is SceneMotion motion)
        {
            if (!_sceneComposers.TryGetValue(playback.Scene, out SceneComposer? composer))
            {
                composer = new SceneComposer(
                    assets.CutsceneLists.Scenes[playback.Scene],
                    assets.CutsceneStreams,
                    playback.Scene == CutsceneCatalog.Credits
                        ? new CreditsText(assets.Frontend.CreditsPages, assets.Frontend.CreditsMap)
                        : null);
                _sceneComposers[playback.Scene] = composer;
            }

            _sceneTexture ??= new Texture2D(GraphicsDevice, SceneComposer.ViewWidth, SceneComposer.ViewHeight);
            _sceneTexture.SetData(composer.Compose(motion));
            _spriteBatch!.Draw(_sceneTexture, Vector2.Zero, Color.White);
        }
    }

    private void DrawMatrix(MatrixEngine matrix)
    {
        GameAssets assets = _assets!;
        _matrixComposer ??= new MatrixComposer(assets.Matrix, assets.MatrixSceneStreams);
        _matrixTexture ??= new Texture2D(GraphicsDevice, MatrixComposer.ViewWidth, MatrixComposer.ViewHeight);
        _matrixTexture.SetData(_matrixComposer.Compose(matrix));
        _spriteBatch!.Draw(_matrixTexture, Vector2.Zero, Color.White);
    }

    private void DrawText(int x, int y, string text, Color color)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (x + i * AsciiFont.Advance + AsciiFont.GlyphWidth > ViewWidth)
            {
                break;
            }

            ReadOnlySpan<byte> rows = AsciiFont.Rows(text[i]);
            for (int row = 0; row < rows.Length; row++)
            {
                byte bits = rows[row];
                for (int column = 0; column < AsciiFont.GlyphWidth; column++)
                {
                    if ((bits & (1 << (AsciiFont.GlyphWidth - 1 - column))) != 0)
                    {
                        Fill(x + i * AsciiFont.Advance + column, y + row, 1, 1, color);
                    }
                }
            }
        }
    }

    private void DrawOrigins(int cropX, int cropY)
    {
        foreach (FloorCellOrigin cell in _scene!.Cells)
        {
            DrawRect(
                cell.ViewX - cropX,
                cell.ViewY - cropY,
                FloorComposer.ScreenCellWidth,
                FloorComposer.ScreenCellHeight,
                new Color(255, 80, 40, 180));
            Fill(cell.ViewX - cropX, cell.ViewY - cropY, 2, 2, Color.Yellow);
        }
    }

    private void DrawValues(int cropX, int cropY)
    {
        foreach (FloorCellOrigin cell in _scene!.Cells)
        {
            DrawNumber(cell.ViewX - cropX + 2, cell.ViewY - cropY + 2, cell.Block, Color.White);
        }
    }

    private void DrawRect(int x, int y, int width, int height, Color color)
    {
        Fill(x, y, width, 1, color);
        Fill(x, y + height - 1, width, 1, color);
        Fill(x, y, 1, height, color);
        Fill(x + width - 1, y, 1, height, color);
    }

    private void Fill(int x, int y, int width, int height, Color color)
    {
        if (width <= 0 || height <= 0 || x >= ViewWidth || y >= ViewHeight || x + width <= 0 || y + height <= 0)
        {
            return;
        }

        _spriteBatch!.Draw(_pixel, new Rectangle(x, y, width, height), color);
    }

    private void DrawNumber(int x, int y, int value, Color color)
    {
        string text = value.ToString();
        for (int i = 0; i < text.Length; i++)
        {
            DrawDigit(x + i * 4, y, text[i] == '-' ? -1 : text[i] - '0', color);
        }
    }

    private void DrawDigit(int x, int y, int digit, Color color)
    {
        ReadOnlySpan<byte> rows = DigitRows(digit);
        for (int row = 0; row < rows.Length; row++)
        {
            byte bits = rows[row];
            for (int column = 0; column < 3; column++)
            {
                if ((bits & (1 << (2 - column))) != 0)
                {
                    Fill(x + column, y + row, 1, 1, color);
                }
            }
        }
    }

    private static ReadOnlySpan<byte> DigitRows(int digit) => digit switch
    {
        0 => [7, 5, 5, 5, 7],
        1 => [2, 2, 2, 2, 2],
        2 => [7, 1, 7, 4, 7],
        3 => [7, 1, 7, 1, 7],
        4 => [5, 5, 7, 1, 1],
        5 => [7, 4, 7, 1, 7],
        6 => [7, 4, 7, 5, 7],
        7 => [7, 1, 1, 1, 1],
        8 => [7, 5, 7, 5, 7],
        9 => [7, 5, 7, 1, 7],
        -1 => [0, 0, 7, 0, 0],
        _ => [0, 0, 0, 0, 0],
    };

    protected override void UnloadContent()
    {
        PersistSram();
        _audio?.Dispose();
        _map?.Dispose();
        _sceneTexture?.Dispose();
        _matrixTexture?.Dispose();
        _pixel?.Dispose();
        _actorTexture?.Dispose();
        _view?.Dispose();
        _spriteBatch?.Dispose();
        base.UnloadContent();
    }
}
