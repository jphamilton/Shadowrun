using Shadowrun.Assets.Loading;
using Shadowrun.Core;
using Shadowrun.Core.Runners;
using Shadowrun.Core.Combat;
using Shadowrun.Core.Inventory;
using Shadowrun.Core.Spells;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

public class CombatTests
{
    [Fact]
    public void RandomBelow_RangeEight_UsesNibbleMaskAndRejectsOverflow()
    {
        Assert.Equal(0x000F, GameRandom.MaskFor(8));
        Assert.Equal(0x0001, GameRandom.MaskFor(1));
        Assert.Equal(0xFFFF, GameRandom.MaskFor(0x8000));

        var draws = new Queue<ushort>([0x00F8, 0x0003]);
        var random = new GameRandom(() => draws.Dequeue());

        Assert.Equal(3, random.Below(8));
        Assert.Empty(draws);
        Assert.Equal(0, new GameRandom(() => 0xFFFF).Below(0));
    }

    [Fact]
    public void ArmedBonus_OddSkill_RoundsUp()
    {
        Assert.Equal(0, CombatMath.ArmedBonus(0));
        Assert.Equal(1, CombatMath.ArmedBonus(1));
        Assert.Equal(1, CombatMath.ArmedBonus(2));
        Assert.Equal(4, CombatMath.ArmedBonus(7));
    }

    [Fact]
    public void CloseBonus_LowWall_SubtractsTwoAndFloorsAtZero()
    {
        Assert.Equal(1, CombatMath.CloseBonus(1, lowWall: false));
        Assert.Equal(0, CombatMath.CloseBonus(1, lowWall: true));
        Assert.Equal(3, CombatMath.CloseBonus(5, lowWall: true));
    }

    [Fact]
    public void JakeArmorRating_DermalArmor_AddsTwo()
    {
        Assert.Equal(0, CombatMath.JakeArmorRating(0, dermalArmor: false));
        Assert.Equal(2, CombatMath.JakeArmorRating(0, dermalArmor: true));
        Assert.Equal(5, CombatMath.JakeArmorRating(3, dermalArmor: true));
    }

    [Fact]
    public void HitRoll_NewGameJakeUnarmed_HitsWhenDrawBelowTwo()
    {
        ShotRequest request = NewGameJakeShot(targetX: 400, targetY: 476, targetZ: 64);

        Assert.True(CombatMath.ResolveShot(request, Draws(1)).Hit);
        Assert.False(CombatMath.ResolveShot(request, Draws(2)).Hit);
        Assert.Equal(1, CombatMath.ResolveShot(request, Draws(0)).Damage);
    }

    [Theory]
    [InlineData(3, 3, -1, 5)]
    [InlineData(2, 0, -1, 1)]
    [InlineData(2, 2, -2, 2)]
    [InlineData(2, 3, 0, 4)]
    [InlineData(2, 0, 2, 3)]
    public void HitRoll_NegativeRange_HitsOnOneExtraDraw(int offset, int bonus, int range, int hits)
    {
        Assert.Equal(hits, Enumerable.Range(0, 8).Count(draw => CombatMath.RollHits(draw, offset, bonus, range)));
    }

    [Fact]
    public void RunnerSkills_MatchTheirRecords()
    {
        Assert.Equal(new CombatSkills(10, 6, 6), CombatSkills.FromRunner(5, Jake.CreateNewGame()));
        Assert.Equal(new CombatSkills(8, 0, 5), CombatSkills.FromRunner(4, Jake.CreateNewGame()));
    }

    [Fact]
    public void UnarmedHit_AddsHalfUnarmedCombatToDamage()
    {
        ShotRequest request = NewGameJakeShot(targetX: 400, targetY: 476, targetZ: 64) with
        {
            Skills = new CombatSkills(1, 5, 0)
        };

        ShotResult result = CombatMath.ResolveShot(request, Draws(0));

        Assert.True(result.Hit);
        Assert.Equal(3, result.Damage);
    }

    [Fact]
    public void RangedShot_AxisReachSixtyFour_MissesWithoutRolling()
    {
        ShotRequest request = NewGameJakeShot(targetX: 396 + 64, targetY: 476, targetZ: 64) with
        {
            Weapon = new ShotWeapon(4, 6, 2),
            Skills = new CombatSkills(8, 0, 8)
        };

        ShotResult result = CombatMath.ResolveShot(request, Draws(0));

        Assert.False(result.Hit);
        Assert.True(result.OutOfReach);
    }

    [Fact]
    public void CloseWeapon_SkipsReachCheck()
    {
        ShotRequest request = NewGameJakeShot(targetX: 396 + 80, targetY: 476, targetZ: 64) with
        {
            Weapon = new ShotWeapon(0, 6, 0),
            Skills = new CombatSkills(8, 0, 0)
        };

        ShotResult result = CombatMath.ResolveShot(request, Draws(0));

        Assert.True(result.Hit);
        Assert.False(result.OutOfReach);
        Assert.Equal(6, result.Damage);
    }

    [Fact]
    public void Shot_BlockedSight_Misses()
    {
        ShotRequest request = NewGameJakeShot(targetX: 400, targetY: 476, targetZ: 64) with
        {
            SightBlocked = true
        };

        Assert.False(CombatMath.ResolveShot(request, Draws(0)).Hit);
    }

    [Fact]
    public void DamageAfterArmor_ZeroOrHighBit_DealsNothing()
    {
        Assert.Equal(0, CombatMath.DamageAfterArmor(0, 1));
        Assert.Equal(0, CombatMath.DamageAfterArmor(0, 2));
        Assert.Equal(1, CombatMath.DamageAfterArmor(0, 0));
        Assert.Equal(5, CombatMath.DamageAfterArmor(5, 1));
    }

    [Fact]
    public void ApplyHit_SubtractsDealtDamageAndClampsHealthAtZero()
    {
        DamageResult soaked = CombatMath.ApplyHit(30, 4, 3, Draws(0));
        DamageResult wounded = CombatMath.ApplyHit(10, 0, 6, Draws(2));
        DamageResult killed = CombatMath.ApplyHit(3, 0, 6, Draws(5));

        Assert.Equal(new DamageResult(0, 30, 0), soaked);
        Assert.Equal(new DamageResult(3, 7, 2), wounded);
        Assert.Equal(new DamageResult(6, 0, 5), killed);
        Assert.Equal(4, CombatMath.RemainingHealth(10, 6));
    }

    [Fact]
    public void ObjectPool_Health_ReadsAndWritesRecordByteTwo()
    {
        GameAssets assets = GameAssets.Load();
        byte[] pool = [.. assets.NewGameObjectPool];
        int record = FirstHeldOrAnyRecord(assets);

        byte health = ObjectPool.GetHealth(pool, record);
        ObjectPool.SetHealth(pool, record, CombatMath.RemainingHealth(health, 1));

        Assert.Equal(health == 0 ? 0 : health - 1, ObjectPool.GetHealth(pool, record));
    }

    [Fact]
    public void KindFlags_HeavyDudeAndMortician_MatchDamageableAndHittableBits()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(CombatMath.DamageableFlag | CombatMath.HittableFlag, (ushort)(assets.Kinds[0].Flags & (CombatMath.DamageableFlag | CombatMath.HittableFlag)));
        Assert.Equal("Heavy Dude", assets.Kinds[0].Name);
        Assert.Equal(CombatMath.HittableFlag, (ushort)(assets.Kinds[3].Flags & (CombatMath.DamageableFlag | CombatMath.HittableFlag)));
        Assert.Equal("Mortician", assets.Kinds[3].Name);
        Assert.Equal(CombatMath.DamageableFlag | CombatMath.HittableFlag, (ushort)(assets.Kinds[11].Flags & (CombatMath.DamageableFlag | CombatMath.HittableFlag)));
    }

    [Fact]
    public void SpellDrain_LevelCosts_MatchMenuTotals()
    {
        Assert.Equal(5, SpellDrain.Cost(SpellId.Powerball, 1));
        Assert.Equal(10, SpellDrain.Cost(SpellId.Heal, 6));
        Assert.Equal(5, SpellDrain.Cost(SpellId.Invisibility, 1));
        Assert.Equal(10, SpellDrain.Cost(SpellId.Armor, 6));
        Assert.Equal(10, SpellDrain.Cost(SpellId.SummonSpirit, 1));
        Assert.Equal(20, SpellDrain.Cost(SpellId.SummonSpirit, 6));
        Assert.Equal(7, SpellDrain.Cost(SpellId.Freeze, 3));
    }

    [Fact]
    public void MagicPoints_Spend_FailsWhenRunnerCannotPay()
    {
        PartyInventory inventory = PartyInventory.CreateNewGame();

        Assert.False(inventory.TrySpendMagicPoints(0, 5));
        Assert.Equal(0, inventory.MagicPoints[0]);
        Assert.True(inventory.TrySpendMagicPoints(1, 5));
        Assert.Equal(0x50 - 5, inventory.MagicPoints[1]);
        Assert.False(inventory.TrySpendMagicPoints(1, 80));
        Assert.Equal(0x50 - 5, inventory.MagicPoints[1]);
    }

    private static ShotRequest NewGameJakeShot(int targetX, int targetY, int targetZ)
    {
        GameState game = GameState.CreateNewGame();
        return new ShotRequest(
            CombatSkills.FromJake(game.Jake),
            ShotWeapon.FromEquipment(game.Inventory.Rows[0]),
            396,
            476,
            64,
            targetX,
            targetY,
            targetZ,
            SightBlocked: false,
            LowWall: false);
    }

    private static GameRandom Draws(params ushort[] words)
    {
        var draws = new Queue<ushort>(words);
        return new GameRandom(() => draws.Dequeue());
    }

    private static int FirstHeldOrAnyRecord(GameAssets assets)
    {
        for (int record = 0; record < ObjectPool.RecordCount; record++)
        {
            if (ObjectPool.GetHealth(assets.NewGameObjectPool, record) != 0)
            {
                return record;
            }
        }

        return 0;
    }
}
