namespace Shadowrun.Core.Inventory;

public sealed class PartyInventory
{
    public const int RunnerCount = 13;
    public const uint MaxNuyen = 0xFFFFFFFF;

    private readonly EquipmentRow[] _rows;
    private readonly byte[] _magicPoints;

    public PartyInventory(IReadOnlyList<EquipmentRow> rows, IReadOnlyList<byte> magicPoints)
    {
        if (rows.Count != RunnerCount)
        {
            throw new ArgumentException($"Party inventory needs {RunnerCount} equipment rows.", nameof(rows));
        }

        if (magicPoints.Count != RunnerCount)
        {
            throw new ArgumentException($"Party inventory needs {RunnerCount} magic-point bytes.", nameof(magicPoints));
        }

        _rows = [.. rows];
        _magicPoints = [.. magicPoints];
    }

    public uint Nuyen { get; private set; }
    public ushort Karma { get; private set; }
    public IReadOnlyList<EquipmentRow> Rows => _rows;
    public IReadOnlyList<byte> MagicPoints => _magicPoints;

    public void RestoreTotals(uint nuyen, ushort karma)
    {
        Nuyen = nuyen;
        Karma = karma;
    }

    public void ReplaceRow(int runner, EquipmentRow row)
    {
        if ((uint)runner >= RunnerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(runner), runner, "Runner index is outside the party.");
        }

        _rows[runner] = row;
    }

    public void AddNuyen(uint amount)
    {
        ulong sum = (ulong)Nuyen + amount;
        Nuyen = sum > MaxNuyen ? MaxNuyen : (uint)sum;
    }

    public void ClampSpendNuyen(uint amount)
    {
        Nuyen = amount >= Nuyen ? 0 : Nuyen - amount;
    }

    public bool TrySpendNuyen(uint amount)
    {
        if (amount > Nuyen)
        {
            return false;
        }

        Nuyen -= amount;
        return true;
    }

    public void AddKarma(ushort amount)
    {
        Karma = unchecked((ushort)(Karma + amount));
    }

    public void SpendKarma(ushort amount)
    {
        Karma = amount >= Karma ? (ushort)0 : (ushort)(Karma - amount);
    }

    public bool TrySpendKarma(ushort amount)
    {
        if (amount > Karma)
        {
            return false;
        }

        Karma -= amount;
        return true;
    }

    /// <summary>
    /// Puts back the starting equipment of the runner who wore or wielded an item that was given away.
    /// Only the last such runner in the list changes, armour before weapon.
    /// </summary>
    public void ReturnEquipment(ushort objectNumber)
    {
        for (int runner = RunnerCount - 1; runner >= 0; runner--)
        {
            if (_rows[runner].ArmorObject == objectNumber)
            {
                RestoreStartingArmor(runner);
                return;
            }

            if (_rows[runner].WeaponObject == objectNumber)
            {
                RestoreStartingWeapon(runner);
                return;
            }
        }
    }

    public void RestoreStartingArmor(int runner)
    {
        if ((uint)runner >= RunnerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(runner), runner, "Runner index is outside the party.");
        }

        EquipmentRow start = NewGameRows[runner];
        EquipmentRow row = _rows[runner];
        _rows[runner] = row with
        {
            ArmorObject = start.ArmorObject,
            ArmorRating = start.ArmorRating
        };
    }

    public void RestoreStartingWeapon(int runner)
    {
        if ((uint)runner >= RunnerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(runner), runner, "Runner index is outside the party.");
        }

        EquipmentRow start = NewGameRows[runner];
        EquipmentRow row = _rows[runner];
        ushort weaponObject = start.WeaponObject ?? EquipmentRow.NoObject;
        _rows[runner] = row with
        {
            WeaponObject = weaponObject == EquipmentRow.NoObject ? null : weaponObject,
            WeaponKind = (byte)weaponObject,
            WeaponDamage = (byte)(weaponObject >> 8),
            WeaponRange = unchecked((sbyte)(byte)weaponObject)
        };
    }

    public void SetWeapon(int runner, ushort weaponObject, byte kind, byte damage, sbyte range)
    {
        if ((uint)runner >= RunnerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(runner), runner, "Runner index is outside the party.");
        }

        EquipmentRow row = _rows[runner];
        _rows[runner] = row with
        {
            WeaponObject = weaponObject == EquipmentRow.NoObject ? null : weaponObject,
            WeaponKind = kind,
            WeaponDamage = damage,
            WeaponRange = range
        };
    }

    public bool TrySpendMagicPoints(int runner, byte cost)
    {
        if ((uint)runner >= RunnerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(runner), runner, "Runner index is outside the party.");
        }

        if (cost > _magicPoints[runner])
        {
            return false;
        }

        _magicPoints[runner] -= cost;
        return true;
    }

    public void SetMagicPoints(int runner, byte points)
    {
        if ((uint)runner >= RunnerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(runner), runner, "Runner index is outside the party.");
        }

        _magicPoints[runner] = points;
    }

    public void AddMagicPoints(int runner, byte amount)
    {
        if ((uint)runner >= RunnerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(runner), runner, "Runner index is outside the party.");
        }

        _magicPoints[runner] = unchecked((byte)(_magicPoints[runner] + amount));
    }

    public static PartyInventory CreateNewGame() =>
        new(NewGameRows, NewGameMagicPoints);

    private static readonly EquipmentRow[] NewGameRows =
    [
        EquipmentRow.FromSaved(0xFFFF, 0, 0xFFFF, 5, 1, 0),
        EquipmentRow.FromSaved(0x0888, 1, 0x0142, 0, 6, 2),
        EquipmentRow.FromSaved(0x088F, 1, 0x194B, 6, 3, 1),
        EquipmentRow.FromSaved(0x086C, 1, 0x0196, 1, 6, 3),
        EquipmentRow.FromSaved(0x18B1, 3, 0x0BEC, 0, 6, 2),
        EquipmentRow.FromSaved(0x0873, 1, 0x019D, 1, 5, 2),
        EquipmentRow.FromSaved(0xFFFF, 0, 0xFFFF, 5, 0, 0),
        EquipmentRow.FromSaved(0xFFFF, 0, 0xFFFF, 5, 0, 0),
        EquipmentRow.FromSaved(0x18AA, 4, 0x0134, 6, 9, 4),
        EquipmentRow.FromSaved(0x0857, 2, 0x12FA, 0, 4, 1),
        EquipmentRow.FromSaved(0x0881, 1, 0x0268, 0, 5, 2),
        EquipmentRow.FromSaved(0x0865, 1, 0x026F, 1, 6, 3),
        EquipmentRow.FromSaved(0xFFFF, 0, 0xFFFF, 5, 2, 1)
    ];

    private static readonly byte[] NewGameMagicPoints =
        [0x00, 0x50, 0x00, 0x00, 0x00, 0x00, 0xC8, 0xAA, 0x00, 0x28, 0x00, 0x00, 0x32];
}
