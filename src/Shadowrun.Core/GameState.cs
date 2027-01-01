using Shadowrun.Core.Inventory;
using Shadowrun.Core.Keywords;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Save;
using Shadowrun.Core.World;

namespace Shadowrun.Core;

public sealed class GameState
{
    public const int NewGameLocationId = 3;
    public const int AttractLocationId = 171;

    private readonly List<ushort> _phoneNumbers = [];

    public int LocationId { get; set; }
    public Jake Jake { get; }
    public PartyInventory Inventory { get; }
    public KeywordList Keywords { get; }
    public WorldFlags Flags { get; }
    public CortexBomb Bomb { get; }
    public ushort? SelectedSpell { get; set; }
    public int SelectedSpellScript { get; set; }
    public byte SelectedSpellLevel { get; set; }
    public byte MatrixDataBits { get; set; }
    public byte MatrixDownloadBits { get; set; }

    /// <summary>The last decker's Computer skill, health, and record. A run whose decker is not found uses them again.</summary>
    public byte MatrixComputer { get; set; }
    public byte MatrixHealth { get; set; }
    public int? MatrixRecord { get; set; }
    public byte BackgroundMusic { get; set; } = Audio.BackgroundMusic.Full;
    public byte Stereo { get; set; } = Save.SaveOptions.StereoDefault;
    public byte ControlType { get; set; } = Save.SaveOptions.ControlDefault;
    public Audio.MusicState Music { get; } = new();

    /// <summary>Draws carry on from room to room. The host sets its own source; the default repeats, for tests.</summary>
    public Combat.GameRandom Random { get; set; } = Combat.GameRandom.FromSeed(1);

    public IReadOnlyList<ushort> PhoneNumbers => _phoneNumbers;
    public byte[] ObjectPool { get; private set; } = new byte[SaveGameSerializer.PoolSize];
    public HiredParty Party { get; } = new();
    public byte[] Sram { get; set; } = new byte[SaveChecksum.SramSize];

    public GameState(
        int locationId,
        Jake jake,
        PartyInventory inventory,
        KeywordList keywords,
        WorldFlags flags,
        CortexBomb bomb)
    {
        LocationId = locationId;
        Jake = jake;
        Inventory = inventory;
        Keywords = keywords;
        Flags = flags;
        Bomb = bomb;
        Party.ResetToJake();
    }

    public void ReplacePool(ReadOnlySpan<byte> pool)
    {
        if (pool.Length != SaveGameSerializer.PoolSize)
        {
            throw new ArgumentException($"Object pool needs {SaveGameSerializer.PoolSize} bytes.", nameof(pool));
        }

        ObjectPool = pool.ToArray();
    }

    public void EnsurePool(ReadOnlySpan<byte> newGamePool)
    {
        if (ObjectPool.AsSpan().IndexOfAnyExcept((byte)0) < 0)
        {
            ReplacePool(newGamePool);
        }
    }

    public void ReplaceJake(Jake jake)
    {
        Jake.Body = jake.Body;
        Jake.Magic = jake.Magic;
        Jake.Strength = jake.Strength;
        Jake.Charisma = jake.Charisma;
        Jake.MaxHealth = jake.MaxHealth;
        Jake.Firearms = jake.Firearms;
        Jake.UnarmedCombat = jake.UnarmedCombat;
        Jake.ArmedCombat = jake.ArmedCombat;
        Jake.Computer = jake.Computer;
        Jake.Leadership = jake.Leadership;
        Jake.Negotiation = jake.Negotiation;
        Jake.PowerballLevel = jake.PowerballLevel;
        Jake.HealLevel = jake.HealLevel;
        Jake.InvisibilityLevel = jake.InvisibilityLevel;
        Jake.ArmorLevel = jake.ArmorLevel;
        Jake.SummonSpiritLevel = jake.SummonSpiritLevel;
        Jake.FreezeLevel = jake.FreezeLevel;
        Jake.AlternatePortrait = jake.AlternatePortrait;
        Jake.DermalArmor = jake.DermalArmor;
        Jake.WiredReflexes = jake.WiredReflexes;
    }

    public void ClearPhoneNumbers() => _phoneNumbers.Clear();

    public bool AddPhoneNumber(ushort textNumber)
    {
        if (textNumber == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(textNumber), textNumber, "Phone number 0 is the list terminator.");
        }

        if (_phoneNumbers.Contains(textNumber))
        {
            return false;
        }

        _phoneNumbers.Add(textNumber);
        return true;
    }

    public void SelectSpell(Spells.SpellId spell)
    {
        SelectedSpell = (ushort)spell;
        SelectedSpellScript = Spells.SpellCatalog.JakeScript(spell);
        SelectedSpellLevel = Jake.SpellLevel(spell);
    }

    public void SelectSpell(Spells.SpellId spell, byte level)
    {
        switch (spell)
        {
            case Spells.SpellId.Powerball:
                Jake.PowerballLevel = level;
                break;
            case Spells.SpellId.Heal:
                Jake.HealLevel = level;
                break;
            case Spells.SpellId.Invisibility:
                Jake.InvisibilityLevel = level;
                break;
            case Spells.SpellId.Armor:
                Jake.ArmorLevel = level;
                break;
            case Spells.SpellId.SummonSpirit:
                Jake.SummonSpiritLevel = level;
                break;
            case Spells.SpellId.Freeze:
                Jake.FreezeLevel = level;
                break;
        }

        SelectSpell(spell);
    }

    /// <summary>A save keeps the chosen spell by its script. Script 0 means none is chosen.</summary>
    public void RestoreSelectedSpell(ushort script)
    {
        SelectedSpell = null;
        SelectedSpellLevel = 0;
        SelectedSpellScript = script;
        foreach (Spells.SpellId spell in Spells.SpellCatalog.MemberOrder)
        {
            if (Spells.SpellCatalog.JakeScript(spell) == script)
            {
                SelectSpell(spell);
            }
        }
    }

    public static GameState CreateNewGame()
    {
        var bomb = new CortexBomb();
        bomb.Stop();
        var state = new GameState(
            NewGameLocationId,
            Jake.CreateNewGame(),
            PartyInventory.CreateNewGame(),
            new KeywordList(),
            new WorldFlags(),
            bomb);
        Save.SaveOptions.EnsureValid(state.Sram);
        state.ApplyOptions();
        return state;
    }

    /// <summary>A new game for the attract scene. Its music is on whatever the saved option says.</summary>
    public static GameState CreateAttractScene(byte[] sram)
    {
        GameState state = CreateNewGame();
        state.Sram = sram;
        state.ApplyOptions();
        state.BackgroundMusic = Audio.BackgroundMusic.Full;
        return state;
    }

    public void ApplyOptions()
    {
        Stereo = Sram[Save.SaveOptions.Offset];
        ControlType = Sram[Save.SaveOptions.Offset + 1];
        BackgroundMusic = Sram[Save.SaveOptions.Offset + 2];
    }

    public void WriteOptions()
    {
        Sram[Save.SaveOptions.Offset] = Stereo;
        Sram[Save.SaveOptions.Offset + 1] = ControlType;
        Sram[Save.SaveOptions.Offset + 2] = BackgroundMusic;
        Save.SaveOptions.WriteChecksum(Sram);
    }
}
