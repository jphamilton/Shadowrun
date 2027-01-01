using Shadowrun.Core.Audio;
using Shadowrun.Core.Combat;

namespace Shadowrun.Core.Matrix;

public enum MatrixPhase
{
    Loading,
    FadeIn,
    Login,
    FlashUp,
    FlashDown,
    Grid,
    JackOut,
    FadeOut,
    Done
}

public sealed class MatrixEngine
{
    public const int TilePixels = 16;
    public const int HeadingUp = 0;
    public const int HeadingRight = 4;
    public const int HeadingDown = 8;
    public const int HeadingLeft = 12;
    public const int DeckMemory = 0x40;
    public const int CombatRange = 7;
    public const int CpuProgramMemory = 10;
    public const int LoadFrames = 46;
    public const int JackOutFrames = 60;
    public const int TurnFrames = 5;
    public const int HitBlinkSteps = 15;
    public const int FullBrightness = 15;
    public const int FullFlash = 31;
    public const int ViewWidth = 256;
    public const int ViewHeight = 224;
    public const int VanishSound = 5;
    public const int HitSound = 19;
    public const int FoundIcSound = 23;
    public const int SoundVolume = 0x7F7F;
    public const int SoundVoiceMask = 0x0F;
    public const int TextAttacked = 1;
    public const int TextCombat = 2;
    public const int TextCombatWon = 3;
    public const int TextCombatLost = 4;
    public const int TextFoundIc = 5;
    public const int TextJackedOut = 6;
    public const int TextConditionOk = 7;
    public const int TextTransfer = 8;
    public const int TextPhonebook = 9;
    public const int TextDataReceived = 10;
    public const int TextProgramModified = 11;
    public const int TextGuardDestroyed = 12;
    public const int TextLinesOpened = 13;
    public const int TextPassword = 14;
    public const int TextOutOfStorage = 15;

    private const int LoginLines = 24;
    private const int LoginLettersPerFrame = 16;
    private const int GridLines = 9;
    private const int GridLettersPerFrame = 32;
    private const int ObjectLimit = 32;
    private const int FirstFoundNote = 0x50;
    private const int ViewEdgeNear = 96;
    private const int ViewEdgeFar = 145;
    private const int SpriteMargin = 8;

    // Sprites are drawn one row up, level with the tiles.
    private const int SpriteLift = 1;
    private const ushort BrokenTile = 7;
    private const ushort VerticalPath = 2;
    private const ushort HorizontalPath = 1;

    private static readonly int[] DamageRanges = [6, 12, 18, 24, 30, 36, 42, 48];
    private static readonly int[] NeighbourX = [0, 1, 1, 1, 0, -1, -1, -1];
    private static readonly int[] NeighbourY = [-1, -1, 0, 1, 1, 1, 0, -1];
    private static readonly int[] SideX = [0, 1, 0, -1];
    private static readonly int[] SideY = [-1, 0, 1, 0];
    private static readonly int[] SideValues = [63, 62, 63, 62];
    private static readonly int[] GateColumnStep = [0, 1, 0, -1];
    private static readonly int[] GateRowStep = [-1, 0, 1, 0];

    private readonly MatrixCatalog _catalog;
    private readonly GameRandom _random;
    private readonly MatrixObject?[] _objects = new MatrixObject?[ObjectLimit];
    private readonly List<MatrixSprite> _sprites = [];
    private readonly List<AudioCue> _sounds = [];
    private readonly int[] _nodeColumns = new int[7];
    private readonly int[] _nodeRows = new int[7];
    private MatrixSystemMap _map = null!;
    private MatrixSystemMap _picture = null!;
    private MatrixAnimation _persona = MatrixAnimation.Standing(HeadingRight);
    private MatrixRequest _request;
    private int _x;
    private int _y;
    private int _speedX;
    private int _speedY;
    private int _heading = HeadingRight;
    private int _turnTarget;
    private int _phase = 2;
    private int _clock = 1;
    private int _frames = 1;
    private int _blink;
    private int _health;
    private int _shownHealth;
    private int _memory;
    private int _shownMemory;
    private int _memoryLimit = DeckMemory;
    private byte _computer;
    private byte _cpuBits;
    private byte _dataBits;
    private byte _downloadBits;
    private bool _icCounted;
    private int _phaseFrames;
    private int _frame;
    private bool _personaShown;

    public MatrixEngine(MatrixCatalog catalog, GameRandom random)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        Console = new MatrixConsole(catalog.Texts);
    }

    public MatrixPhase Phase { get; private set; } = MatrixPhase.Done;
    public MatrixSystemMap Map => _map;
    public int PersonaX => _x;
    public int PersonaY => _y;
    public int Heading => _heading;
    public int Health => _health;
    public int ShownHealth => _shownHealth;
    public int Memory => _memory;
    public int ShownMemory => _shownMemory;
    public int MemoryLimit => _memoryLimit;
    public byte ComputerSkill => _computer;
    public byte CpuBits => _cpuBits;
    public byte DataBits => _dataBits;
    public byte DownloadBits => _downloadBits;
    public MatrixConsole Console { get; }

    /// <summary>The map as it is drawn. A tile changes here once the animation over it has ended.</summary>
    public MatrixSystemMap Picture => _picture;
    public IReadOnlyList<MatrixSprite> Sprites => _sprites;

    /// <summary>The sounds this frame starts.</summary>
    public IReadOnlyList<AudioCue> Sounds => _sounds;
    public int CameraX { get; private set; }
    public int CameraY { get; private set; }

    /// <summary>0 is black and 15 is full brightness.</summary>
    public int Brightness { get; private set; }

    /// <summary>How much white is added to the picture, up to 31.</summary>
    public int Flash { get; private set; }

    /// <summary>The grid and its sprites are on the screen, not the login page.</summary>
    public bool ShowGrid { get; private set; }

    /// <summary>The messages and meters lie over the grid.</summary>
    public bool ShowOverlay => ShowGrid && Phase != MatrixPhase.FlashDown;
    public int ReturnLocation => _request.ReturnLocation;
    public bool Finished => Phase == MatrixPhase.Done;

    public void Start(MatrixRequest request)
    {
        if ((uint)request.System >= (uint)_catalog.Systems.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.System, "Matrix system is outside the map table.");
        }

        _request = request;
        _map = _catalog.Systems[request.System].Copy();
        _computer = request.ComputerSkill;
        _health = request.Health;
        _shownHealth = 0;
        _memory = 0;
        _shownMemory = 0;
        _memoryLimit = DeckMemory;
        _cpuBits = 0;
        _dataBits = 0;
        _downloadBits = 0;
        _icCounted = false;
        _picture = _map.Copy();
        Array.Clear(_objects);
        _sprites.Clear();
        _sounds.Clear();
        ShowGrid = false;
        Brightness = 0;
        Flash = 0;
        RecordNodes();
        Console.Reset(LoginLines, LoginLettersPerFrame);
        Console.Queue(_catalog.LoginTexts[request.Messages]);
        Phase = MatrixPhase.Loading;
        _phaseFrames = 0;
    }

    public MatrixResult Tick(MatrixInput input)
    {
        _sounds.Clear();
        _frame++;
        switch (Phase)
        {
            case MatrixPhase.Loading:
                if (_phaseFrames == LoadFrames - 1)
                {
                    EnterPhase(MatrixPhase.FadeIn);
                }

                break;
            case MatrixPhase.FadeIn:
                Brightness = _phaseFrames;
                if (Brightness == FullBrightness)
                {
                    EnterPhase(MatrixPhase.Login);
                }

                break;
            case MatrixPhase.Login:
                TickLogin();
                break;
            case MatrixPhase.FlashUp:
                TickFlashUp();
                break;
            case MatrixPhase.FlashDown:
                Flash = FullFlash - _phaseFrames;
                if (Flash == 0)
                {
                    EnterPhase(MatrixPhase.Grid);
                }

                break;
            case MatrixPhase.Grid:
                TickGrid(input);
                break;
            case MatrixPhase.JackOut:
                TickJackOut();
                break;
            case MatrixPhase.FadeOut:
                TickFadeOut();
                break;
        }

        // A new phase sets this to -1, so its first frame is frame 0.
        _phaseFrames++;
        Console.Refresh(_frame);
        return Result();
    }

    public MatrixResult Result() => new()
    {
        ReturnLocation = _request.ReturnLocation,
        Health = (byte)_health,
        DataBits = _dataBits,
        DownloadBits = _downloadBits
    };

    private void EnterPhase(MatrixPhase phase)
    {
        _phaseFrames = -1;
        Phase = phase;
    }

    private void TickLogin()
    {
        if (!Console.Type())
        {
            EnterPhase(_request.Messages == 0 ? MatrixPhase.FadeOut : MatrixPhase.FlashUp);
        }
    }

    private void TickFlashUp()
    {
        if (_phaseFrames <= FullFlash)
        {
            Flash = _phaseFrames;
            return;
        }

        EnterGrid();
        EnterPhase(MatrixPhase.FlashDown);
    }

    private void EnterGrid()
    {
        CameraX = 0;
        CameraY = 0;
        PlacePersona();
        _heading = HeadingRight;
        _persona = MatrixAnimation.Standing(HeadingRight);
        _personaShown = true;
        _speedX = 0;
        _speedY = 0;
        _phase = 2;
        _clock = 1;
        _frames = 1;
        Console.Reset(GridLines, GridLettersPerFrame);
        Console.Queue(TextConditionOk);
        StepMeters();
        OpenNodeGates(_request.ExtraNodes);
        FollowPersona();
        MoveSprites();
        ShowGrid = true;
    }

    private void TickGrid(MatrixInput input)
    {
        StepMeters();
        Console.Type();
        FollowPersona();
        StepPersona(input);
        UseNodeAhead(input.UsePressed);
        ReadNodeAhead(input.ReadPressed);
        ChangeObjectTiles();
        MoveSprites();
        if (input.JackOutPressed || _shownHealth == 0)
        {
            Console.Queue(TextJackedOut);
            _personaShown = false;
            _speedX = 0;
            _speedY = 0;
            EnterPhase(MatrixPhase.JackOut);
        }
    }

    private void TickJackOut()
    {
        StepMeters();
        Console.Type();
        ChangeObjectTiles();
        MoveSprites();
        if (_phaseFrames == JackOutFrames - 1)
        {
            EnterPhase(MatrixPhase.FadeOut);
        }
    }

    private void TickFadeOut()
    {
        Brightness = FullBrightness - _phaseFrames;
        if (Brightness == 0)
        {
            Phase = MatrixPhase.Done;
            ShowGrid = false;
        }
    }

    private void StepMeters()
    {
        StepShown(ref _shownMemory, _memory);
        StepShown(ref _shownHealth, _health);
    }

    /// <summary>Scrolls just enough to keep the persona near the middle of the screen.</summary>
    private void FollowPersona()
    {
        CameraX += CameraStep(_x - CameraX);
        CameraY += CameraStep(_y - CameraY);
    }

    private static int CameraStep(int position) => position switch
    {
        < ViewEdgeNear => position - ViewEdgeNear,
        >= ViewEdgeFar => position - ViewEdgeFar,
        _ => 0
    };

    private void MoveSprites()
    {
        _sprites.Clear();
        _x += _speedX;
        _y += _speedY;
        if (_personaShown)
        {
            _persona.Advance();
            AddSprite(_x, _y, _persona, isPersona: true);
        }

        foreach (MatrixObject? obj in _objects)
        {
            if (obj is null)
            {
                continue;
            }

            obj.Animation.Advance();
            if (!obj.Animation.Ended)
            {
                AddSprite(obj.Column * TilePixels, obj.Row * TilePixels, obj.Animation, isPersona: false);
            }
        }
    }

    private void AddSprite(int x, int y, MatrixAnimation animation, bool isPersona)
    {
        x -= CameraX;
        y -= CameraY + SpriteLift;
        if (x is >= -SpriteMargin and < ViewWidth - SpriteMargin && y is >= -SpriteMargin and < ViewHeight - SpriteMargin)
        {
            _sprites.Add(new MatrixSprite(x, y, animation.Picture, isPersona));
        }
    }

    /// <summary>Keeps going when the persona already shows this animation.</summary>
    private void Animate(MatrixAnimation animation)
    {
        if (!_persona.IsSameAs(animation))
        {
            _persona = animation;
        }
    }

    private void PlaySound(int sound, int note = AudioCue.PatchNote) =>
        _sounds.Add(new AudioCue(AudioCueKind.Sound, sound, SoundVolume, SoundVoiceMask, note));

    private void StepPersona(MatrixInput input)
    {
        _clock--;
        if (_clock != 0)
        {
            return;
        }

        _clock = _frames;
        switch (_phase)
        {
            case 2:
                ControlPersona(input);
                break;
            case 4:
                RunOnTrack();
                break;
            case 6:
                TurnPersona(2);
                break;
            case 8:
                TurnPersona(-2);
                break;
            case 10:
                BlinkPersona();
                break;
        }
    }

    private void ControlPersona(MatrixInput input)
    {
        if (!OnGrid)
        {
            return;
        }

        AnnounceNearbyIcs();
        int heading = input.HeldHeading;
        if (heading < 0)
        {
            StopPersona();
            return;
        }

        MovePersona(heading);
    }

    private void MovePersona(int heading)
    {
        if (heading != _heading)
        {
            _speedX = 0;
            _speedY = 0;
            _frames = TurnFrames;
            _turnTarget = heading;
            int delta = (heading - _heading) & 0xF;
            _phase = delta >= 8 ? 8 : 6;
            SufferIcAttack();
            return;
        }

        ushort ahead = TileAhead();
        if (Blocks(ahead))
        {
            StopPersona();
            return;
        }

        _icCounted = false;
        Animate(MatrixAnimation.Walking(heading));
        if (ahead is 1 or 2)
        {
            SetFastSpeed();
            _phase = 4;
            return;
        }

        SetSlowSpeed();
        SufferIcAttack();
    }

    private void StopPersona()
    {
        Animate(MatrixAnimation.Standing(_heading));
        _speedX = 0;
        _speedY = 0;
        SufferIcAttack();
    }

    private void RunOnTrack()
    {
        if (!OnGrid)
        {
            return;
        }

        if (FollowTrack())
        {
            return;
        }

        _speedX = 0;
        _speedY = 0;
        _phase = 2;
    }

    private bool FollowTrack()
    {
        ushort tile = TileUnder();
        int stop = _heading switch
        {
            HeadingUp => 2,
            HeadingRight => 1,
            HeadingDown => 2,
            HeadingLeft => 1,
            _ => -1
        };
        if (tile == stop)
        {
            SetFastSpeed();
            return true;
        }

        int turn1 = _heading switch
        {
            HeadingUp => 3,
            HeadingRight => 4,
            HeadingDown => 5,
            HeadingLeft => 3,
            _ => -1
        };
        int turn2 = _heading switch
        {
            HeadingUp => 4,
            HeadingRight => 6,
            HeadingDown => 6,
            HeadingLeft => 5,
            _ => -1
        };
        if (tile == turn1)
        {
            _heading = _heading switch
            {
                HeadingUp => HeadingRight,
                HeadingRight => HeadingDown,
                HeadingDown => HeadingRight,
                _ => HeadingDown
            };
            Animate(MatrixAnimation.Walking(_heading));
            SetFastSpeed();
            return true;
        }

        if (tile == turn2)
        {
            _heading = _heading switch
            {
                HeadingUp => HeadingLeft,
                HeadingRight => HeadingUp,
                HeadingDown => HeadingLeft,
                _ => HeadingUp
            };
            Animate(MatrixAnimation.Walking(_heading));
            SetFastSpeed();
            return true;
        }

        return false;
    }

    private void TurnPersona(int step)
    {
        if (_heading != _turnTarget)
        {
            _heading = (_heading + step) & 0xF;
            Animate(MatrixAnimation.Standing(_heading));
            return;
        }

        _phase = 2;
        _frames = 1;
    }

    private void BlinkPersona()
    {
        Animate(MatrixAnimation.Standing(_heading));
        if (_frame % 2 != 0)
        {
            return;
        }

        _blink--;
        if (_blink >= 0)
        {
            _personaShown = !_personaShown;
            return;
        }

        _personaShown = true;
        _phase = 2;
        _frames = 1;
    }

    private void UseNodeAhead(bool pressed)
    {
        if (!pressed || _phase != 2 || !OnGrid)
        {
            return;
        }

        ushort tile = TileAhead();
        if (tile == 7)
        {
            TakeDamage(1);
            return;
        }

        if (tile == 0x20)
        {
            if (OpenGatesAroundPersona() != 0)
            {
                Console.Queue(TextCombat);
                Console.Queue(TextLinesOpened);
            }

            return;
        }

        if (tile is >= 0x21 and < 0x28)
        {
            if ((_cpuBits & Bit(tile - 0x20)) == 0)
            {
                Console.Queue(TextPassword);
            }

            return;
        }

        if (IsIc(tile))
        {
            Console.Queue(TextCombat);
            int draw = _random.Below(CombatRange);
            if (draw < _computer)
            {
                AddObject(AheadColumn, AheadRow, BrokenTile);
                Console.Queue(TextCombatWon);
                return;
            }

            TakeDamage(_random.Below(DamageRanges[tile - 8]) + 1);
            Console.Queue(TextCombatLost);
            return;
        }

        if (tile != 0x40 && tile is < 0x10 or >= 0x18)
        {
            return;
        }

        _dataBits |= tile == 0x40 ? (byte)0x05 : Bit(tile - 0x10);

        SetAhead(0x41);
        Console.Queue(TextCombat);
        if (DropRoomIcs() != 0)
        {
            Console.Queue(TextGuardDestroyed);
        }
    }

    private void ReadNodeAhead(bool pressed)
    {
        if (!pressed || _phase != 2 || !OnGrid)
        {
            return;
        }

        ushort tile = TileAhead();
        if (tile is >= 0x20 and < 0x28)
        {
            if (!StoreDownload(CpuProgramMemory))
            {
                Console.Queue(TextPhonebook);
            }

            return;
        }

        if (tile is >= 0x10 and < 0x18)
        {
            int index = tile - 0x10;
            _dataBits |= Bit(index);
            if (StoreDownload(index + 1))
            {
                return;
            }

            SetAhead(0x40);
            Console.Queue(TextProgramModified);
            return;
        }

        if (tile is < 0x18 or >= 0x20)
        {
            return;
        }

        int download = tile - 0x18;
        byte bit = Bit(download);
        _downloadBits |= bit;
        if (StoreDownload(download + 1))
        {
            return;
        }

        if (OpenNodeGates(bit) != 0)
        {
            Console.Queue(TextLinesOpened);
        }

        SetAhead(0x42);
        Console.Queue(TextDataReceived);
    }

    private bool StoreDownload(int size)
    {
        int memory = (size & 0xFF) + _memory;
        if (memory >= _memoryLimit)
        {
            memory = DeckMemory;
        }

        if (memory >= DeckMemory)
        {
            Console.Queue(TextOutOfStorage);
            return true;
        }

        _memory = memory;
        Console.Queue(TextTransfer);
        return false;
    }

    private void AnnounceNearbyIcs()
    {
        int ics = 0;
        (int column, int row) = PersonaTile;
        for (int i = 0; i < 8; i++)
        {
            if (IsIc(_map[column + NeighbourX[i], row + NeighbourY[i]]))
            {
                ics++;
            }
        }

        if (ics == 0 || _icCounted)
        {
            return;
        }

        Console.IcCount = ics;
        Console.Queue(TextFoundIc);
        PlaySound(FoundIcSound, FirstFoundNote + ics * 2);
        _icCounted = true;
    }

    private void SufferIcAttack()
    {
        ushort tile = TileUnder();
        if (!IsIc(tile))
        {
            return;
        }

        _icCounted = false;
        TakeDamage(_random.Below(DamageRanges[tile - 8]) + 1);
        _x += PushX(_heading);
        _y += PushY(_heading);
        _clock = 1;
        _frames = 1;
        _phase = 10;
        _blink = HitBlinkSteps;
        _speedX = 0;
        _speedY = 0;
        Console.Queue(TextAttacked);
        PlaySound(HitSound);
    }

    private int OpenNodeGates(byte bits)
    {
        int opened = 0;
        for (int node = 0; node < 7; node++)
        {
            if (_nodeColumns[node] < 0)
            {
                break;
            }

            byte bit = Bit(node + 1);
            if ((bits & bit) == 0)
            {
                continue;
            }

            _cpuBits |= bit;
            int side = 0;
            while (side < 4)
            {
                if (_map[_nodeColumns[node] + SideX[side], _nodeRows[node] + SideY[side]] == 7)
                {
                    break;
                }

                side++;
            }

            if (side == 4)
            {
                _nodeColumns[node] += -1;
                _nodeRows[node] += 0x1464;
            }
            else
            {
                _nodeColumns[node] += GateColumnStep[side];
                _nodeRows[node] += GateRowStep[side];
            }

            opened += AddSideObjects(_nodeColumns[node], _nodeRows[node]);
        }

        return opened;
    }

    private int OpenGatesAroundPersona()
    {
        (int column, int row) = PersonaTile;
        return AddSideObjects(column, row);
    }

    private int AddSideObjects(int column, int row)
    {
        int opened = 0;
        for (int side = 0; side < 4; side++)
        {
            if (_map[column + SideX[side], row + SideY[side]] != SideValues[side])
            {
                continue;
            }

            opened++;
            AddObject(column + SideX[side], row + SideY[side], side is 0 or 2 ? VerticalPath : HorizontalPath);
        }

        return opened;
    }

    private int DropRoomIcs()
    {
        (int column, int row) = PersonaTile;
        while (!IsRoomEdge(_map[column, row]))
        {
            column--;
        }

        column++;
        while (!IsRoomEdge(_map[column, row]))
        {
            row--;
        }

        row++;
        int width = 0;
        while (_map[column + width, row] != 0)
        {
            width++;
        }

        int height = 0;
        while (_map[column, row + height] != 0)
        {
            height++;
        }

        int dropped = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!IsIc(_map[column + x, row + y]))
                {
                    continue;
                }

                AddObject(column + x, row + y, BrokenTile);
                dropped++;
            }
        }

        return dropped;
    }

    private void AddObject(int column, int row, ushort tile)
    {
        int free = Array.IndexOf(_objects, null);
        if (free < 0)
        {
            return;
        }

        _objects[free] = new MatrixObject(column, row, tile, MatrixAnimation.Vanishing());
        PlaySound(VanishSound);
    }

    /// <summary>The new tile counts for walking at once. It is drawn when the animation has ended.</summary>
    private void ChangeObjectTiles()
    {
        for (int i = 0; i < _objects.Length; i++)
        {
            if (_objects[i] is not MatrixObject obj)
            {
                continue;
            }

            _map.Set(obj.Column, obj.Row, obj.Tile);
            if (obj.Animation.Ended)
            {
                _picture.Set(obj.Column, obj.Row, obj.Tile);
                _objects[i] = null;
            }
        }
    }

    private void RecordNodes()
    {
        Array.Fill(_nodeColumns, -1);
        Array.Fill(_nodeRows, -1);
        for (int row = 0; row < MatrixSystemMap.Size; row++)
        {
            for (int column = 0; column < MatrixSystemMap.Size; column++)
            {
                ushort tile = _map[column, row];
                if (tile is < 0x21 or >= 0x28)
                {
                    continue;
                }

                int node = tile - 0x21;
                _nodeColumns[node] = column;
                _nodeRows[node] = row;
            }
        }
    }

    private void PlacePersona()
    {
        _x = _map.StartColumn * TilePixels;
        _y = _map.StartRow * TilePixels;
    }

    private void TakeDamage(int damage)
    {
        _health = _health >= damage ? _health - damage : 0;
    }

    public void StandAt(int column, int row, int heading)
    {
        _x = column * TilePixels;
        _y = row * TilePixels;
        _heading = heading;
        _speedX = 0;
        _speedY = 0;
        _phase = 2;
        _clock = 1;
        _frames = 1;
    }

    private void SetSlowSpeed()
    {
        _speedX = HeadingDeltaX(_heading);
        _speedY = HeadingDeltaY(_heading);
    }

    private void SetFastSpeed()
    {
        _speedX = HeadingDeltaX(_heading) * 4;
        _speedY = HeadingDeltaY(_heading) * 4;
    }

    private ushort TileUnder()
    {
        (int column, int row) = PersonaTile;
        return _map[column, row];
    }

    private ushort TileAhead() => _map[AheadColumn, AheadRow];

    private void SetAhead(ushort tile)
    {
        _map.Set(AheadColumn, AheadRow, tile);
        _picture.Set(AheadColumn, AheadRow, tile);
    }

    private (int Column, int Row) PersonaTile => ((_x + 8) >> 4, (_y + 8) >> 4);

    private int AheadColumn => PersonaTile.Column + HeadingDeltaX(_heading);

    private int AheadRow => PersonaTile.Row + HeadingDeltaY(_heading);

    private bool OnGrid => ((_x | _y) & (TilePixels - 1)) == 0;

    private static bool Blocks(ushort tile) =>
        tile == 0 || tile == 0x58 || tile is >= 0x10 and < 0x50;

    private static bool IsIc(ushort tile) => tile is >= 8 and < 16;

    private static bool IsRoomEdge(ushort tile) => tile <= 2;

    private static byte Bit(int index) => (byte)(1 << index);

    private static void StepShown(ref int shown, int value)
    {
        if (shown < value)
        {
            shown++;
        }
        else if (shown > value)
        {
            shown--;
        }
    }

    private static int HeadingDeltaX(int heading) => heading switch
    {
        HeadingRight => 1,
        HeadingLeft => -1,
        _ => 0
    };

    private static int HeadingDeltaY(int heading) => heading switch
    {
        HeadingUp => -1,
        HeadingDown => 1,
        _ => 0
    };

    private static int PushX(int heading) => heading switch
    {
        HeadingRight => -TilePixels,
        HeadingLeft => TilePixels,
        _ => 0
    };

    private static int PushY(int heading) => heading switch
    {
        HeadingUp => TilePixels,
        HeadingDown => -TilePixels,
        _ => 0
    };

    private sealed record MatrixObject(int Column, int Row, ushort Tile, MatrixAnimation Animation);
}
