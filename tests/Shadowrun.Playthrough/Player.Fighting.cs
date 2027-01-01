using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Playthrough;

/// <summary>Shoots, heals, and collects what the enemies drop.</summary>
internal sealed partial class Player
{
    private const int TalkWait = 0x0002;
    private const int PickupWait = 0x0010;
    private const int HitWait = 0x0800;
    private const int AnyWait = 0xFFFF;
    private const int DrakeActor = 748;

    private int _fallBackHealth;
    private int _healBelow;
    private int _healCost = 7;
    private int _failedHeals;
    private long _lastAdvance;

    private int MagicPoints => game.State.Inventory.MagicPoints[0];

    /// <summary>Everyone who can be hit, is up, and does not wait to be talked to.</summary>
    private IEnumerable<PlacedObject> Foes(string? name) => World.Objects.Where(item =>
        !item.Removed
        && item.Slot != 0
        && (item.Hittable || item.Damageable)
        && (WaitMaskOf(item) == AnyWait || (WaitMaskOf(item) & TalkWait) == 0)
        && item.ActionActive
        && item.Name is not null and not "Doggie"
        && !game.State.Party.Members.Any(member => member.Slot == item.Slot)
        && (name is null || name.Split('|').Any(part => Matches(item, part)))
        && (item.Record is null || HealthOf(item) != 0 || (WaitMaskOf(item) & HitWait) != 0));

    private bool Sees(PlacedObject item) =>
        !LineOfSight.Trace(World.Collision, World.Objects[0].Body, item.Body).Blocked;

    /// <summary>
    /// Shoots with the crosshair until nobody is left, and goes closer when the shots do not get through. With a name,
    /// it stalls when one of them is still up at the end.
    /// </summary>
    private void Fight(string? name, int frames = 6000, int quietFrames = 90)
    {
        long end = game.Frames + frames;
        int room = game.Rooms;
        int quiet = 0;
        int misses = 0;
        while (game.Frames < end && !game.Over && game.Rooms == room)
        {
            if (Session.JakeHealth < _fallBackHealth)
            {
                game.Log($"  falls back with health {Session.JakeHealth}");
                break;
            }

            if (Session.WaitsForButton || WindowOpen)
            {
                Settle(1);
                if (WindowOpen)
                {
                    return;
                }
            }

            if (_healBelow > 0
                && Session.JakeHealth > 0
                && Session.JakeHealth < _healBelow
                && MagicPoints >= _healCost)
            {
                HealInFight();
                if (game.Over || game.Rooms != room)
                {
                    break;
                }
            }

            PlacedObject? foe = Foes(name)
                .Where(item => Sees(item) && PointOn(item, PointerKind.Crosshair) is not null)
                .OrderBy(DistanceToJake)
                .FirstOrDefault();
            if (foe is null)
            {
                quiet += LookForFoe(name);
                if (quiet > quietFrames)
                {
                    break;
                }

                continue;
            }

            quiet = 0;
            if (World.Pointer.Kind != PointerKind.Crosshair)
            {
                Press(PadButtons.A);
                if (Session.WaitsForButton)
                {
                    throw new StallException("Jake is unarmed");
                }

                continue;
            }

            misses += Shoot(foe);
            if (misses > 11)
            {
                misses = 0;
                if (!TryAdvance(foe))
                {
                    Wait(10);
                }
            }
        }

        if (game.Rooms == room && World.Pointer.IsOpen)
        {
            Press(PadButtons.B);
        }

        Settle(2);
        int left = Foes(name).Count();
        game.Log($"  the fight is over: {left} left, health {Session.JakeHealth}");
        if (name is not null && left > 0 && game.Rooms == room)
        {
            throw new StallException("enemies are still up");
        }
    }

    /// <summary>Fights everyone for a while. Enemies may be left over.</summary>
    private void Skirmish(string? name, int frames = 1500, int quietFrames = 90)
    {
        try
        {
            Fight(name, frames, quietFrames);
        }
        catch (StallException stall) when (!game.Died)
        {
            game.Log($"  {stall.Message}");
        }
    }

    /// <summary>Returns how much to add to the misses.</summary>
    private int Shoot(PlacedObject foe)
    {
        if (!PointAt(foe, 90))
        {
            Wait(1);
            return 1;
        }

        Press(PadButtons.A);
        Wait(2);
        return Session.Notices.Any(notice => notice.Text.Contains("range", StringComparison.OrdinalIgnoreCase)) ? 2 : 0;
    }

    /// <summary>Goes towards an enemy who is out of sight. Returns how many quiet frames to count.</summary>
    private int LookForFoe(string? name)
    {
        const int framesBetween = 120;
        const int floorHeight = 250;
        PlacedObject? foe = Foes(name).OrderBy(DistanceToJake).FirstOrDefault();
        bool worthIt = foe is not null
            && (name is not null
                || (game.Frames > _lastAdvance + framesBetween && Math.Abs(foe.FineZ - World.FineZ) < floorHeight));
        if (foe is null || !worthIt)
        {
            Wait(1);
            return 1;
        }

        _lastAdvance = game.Frames;
        if (TryAdvance(foe))
        {
            return 0;
        }

        Wait(30);
        return 30;
    }

    private bool TryAdvance(PlacedObject foe)
    {
        const int attempts = 6;
        try
        {
            if (World.Pointer.IsOpen)
            {
                ClosePointer();
                Wait(4);
            }

            int distance = DistanceToJake(foe);
            bool sees = Sees(foe);
            int wanted = sees ? Math.Max(160, distance * 2 / 3) : Math.Max(700, distance);
            PlacedObject jake = World.Objects[0];
            Walk(
                (x, y, z) => Distance(foe, x, y) < wanted
                    && (sees || !LineOfSight.Trace(World.Collision, jake.Body.At(x >> 2, y >> 2, z >> 2), foe.Body).Blocked),
                "a place nearer the enemy",
                (x, y, _) => Distance(foe, x, y) / FineUnits,
                attempts: attempts);
            return true;
        }
        catch (StallException) when (!game.Died)
        {
            return false;
        }
    }

    /// <summary>Casts the selected spell, which has to be Heal, on Jake.</summary>
    private void HealInFight()
    {
        int health = Session.JakeHealth;
        int points = MagicPoints;
        int room = game.Rooms;
        bool Waiting() => MagicPoints == points && !game.Over;

        for (int i = 0; i < 60 && World.Pointer.Kind != PointerKind.Spell && !game.Over && game.Rooms == room; i++)
        {
            if (i % 20 == 12 && World.Pointer.Kind == PointerKind.Crosshair)
            {
                Press(PadButtons.B);
            }

            Press(PadButtons.X);
        }

        for (int i = 0; i < 12 && Waiting() && game.Rooms == room && PointAt(World.Objects[0], 100); i++)
        {
            Hold(PadButtons.X, 1);
            for (int frame = 0; frame < 12 && Waiting(); frame++)
            {
                Wait(1);
            }
        }

        for (int i = 0; i < 40 && Session.JakeHealth <= health && !Waiting() && !game.Over && game.Rooms == room; i++)
        {
            Wait(1);
        }

        if (game.Rooms != room)
        {
            return;
        }

        game.Log($"  heals: health {health} to {Session.JakeHealth}, magic {points} to {MagicPoints}");
        if (MagicPoints == points && ++_failedHeals > 6)
        {
            _healBelow = 0;
            _failedHeals = 0;
            game.Log("  healing does not work");
        }
    }

    /// <summary>Walks up to each one with the name in turn and fights what gets up.</summary>
    private void Hunt(string name, int fallBackHealth)
    {
        _fallBackHealth = fallBackHealth;
        var skipped = new HashSet<int>();
        int room = game.Rooms;
        for (int i = 0; i < 40 && game.Rooms == room; i++)
        {
            Settle(1);
            if (Session.JakeHealth < _fallBackHealth)
            {
                break;
            }

            PlacedObject? prey = World.Objects
                .Where(item => !item.Removed
                    && item.Slot != 0
                    && !skipped.Contains(item.Slot)
                    && item.Name?.Contains(name) == true
                    && HealthOf(item) > 0)
                .OrderBy(DistanceToJake)
                .FirstOrDefault();
            if (prey is null)
            {
                break;
            }

            try
            {
                Walk(
                    (x, y, _) => Distance(prey, x, y) < 200 || (prey.ActionActive && Foes(null).Any()),
                    "the next one",
                    (x, y, _) => Distance(prey, x, y) / FineUnits,
                    attempts: 6);
            }
            catch (StallException) when (!game.Died)
            {
                skipped.Add(prey.Slot);
            }

            Fight(null, 900, 40);
            if (HealthOf(prey) != 0 && !Foes(null).Any())
            {
                skipped.Add(prey.Slot);
            }
        }

        Loot();
        _fallBackHealth = 0;
    }

    private void Loot()
    {
        for (int i = 0; i < 12; i++)
        {
            bool found = World.Objects.Any(item =>
                !item.Removed && item.Name == "Nuyen" && (WaitMaskOf(item) & PickupWait) != 0);
            if (!found)
            {
                break;
            }

            try
            {
                Do("Nuyen", "Pickup");
            }
            catch (StallException stall) when (!game.Died)
            {
                game.Log($"  {stall.Message}");
                break;
            }
        }

        game.Log($"  has {game.State.Inventory.Nuyen} nuyen");
    }

    /// <summary>
    /// Fights in one room over and over until Jake has the nuyen. He starts in the hall of his apartment, and sleeps
    /// there and spends his karma when his health is low.
    /// </summary>
    private void Farm(int room, int nuyen, int fallBackHealth, KarmaPlan[] plans)
    {
        const int longest = 80;
        const int apartment = 57;
        const int bedTrigger = 923;
        _fallBackHealth = fallBackHealth;
        for (int i = 0; i < longest && game.State.Inventory.Nuyen < nuyen; i++)
        {
            Exit(room);
            Skirmish("Mage|Dude", 2500, 60);
            if (Session.JakeHealth >= fallBackHealth)
            {
                Loot();
            }

            Exit(World.Exits.First(exit => exit.Destination is 71 or 327).Destination);
            if (Session.JakeHealth < Math.Min(fallBackHealth + 8, game.State.Jake.MaxHealth))
            {
                StepOnTrigger(bedTrigger);
                Sleep(0, plans);
                Exit(apartment);
            }
        }

        _fallBackHealth = 0;
        game.Log($"  has {game.State.Inventory.Nuyen} nuyen and {game.State.Inventory.Karma >> 3} karma");
    }

    /// <summary>Examines every coffin in the room and fights what climbs out.</summary>
    private void OpenCoffins()
    {
        foreach (int actor in World.Objects.Where(item => item.Name == "Coffin Lid").Select(item => item.Actor).ToArray())
        {
            try
            {
                Do($"{actor}", "Examine");
            }
            catch (StallException stall) when (!game.Died)
            {
                game.Log($"  {stall.Message}");
            }

            if (Session.JakeHealth < 14)
            {
                break;
            }

            Fight(null, 900, 20);
        }

        Loot();
    }

    /// <summary>Casts Powerball at Drake from one place, and goes back to a safe one to heal.</summary>
    private void FightDrake(int x, int y, int healBelow, int safeY)
    {
        const int healCost = 8;
        const int powerballCost = 10;
        string spell = "";
        for (int i = 0; i < 60 && !game.Over && Session.JakeHealth > 0; i++)
        {
            try
            {
                PlacedObject? drake = World.Objects.FirstOrDefault(item => item.Actor == DrakeActor && !item.Removed);
                if (drake is null || HealthOf(drake) == 0)
                {
                    return;
                }

                game.Log($"  Drake {HealthOf(drake)}, Jake {Session.JakeHealth}, magic {MagicPoints}");
                if (Session.JakeHealth < healBelow && MagicPoints >= healCost)
                {
                    RetreatTo(x, safeY);
                    if (spell != "Heal")
                    {
                        SelectSpell("Heal");
                        spell = "Heal";
                    }

                    Cast("Heal", Jake);
                    continue;
                }

                if (MagicPoints < powerballCost)
                {
                    return;
                }

                if (spell != "Powerball")
                {
                    if (World.CoarseY > safeY + 10)
                    {
                        RetreatTo(x, safeY);
                    }

                    SelectSpell("Powerball");
                    spell = "Powerball";
                }

                GoTo(x, y, 3);
                Settle(4);
                if (PointOn(drake, PointerKind.Crosshair) is null)
                {
                    Wait(10);
                    continue;
                }

                CastAtDrake();
            }
            catch (StallException stall) when (!game.Over && !game.Died)
            {
                game.Log($"  {stall.Message}");
                spell = "";
                if (WindowOpen)
                {
                    CloseStatus();
                }

                if (World.Pointer.IsOpen)
                {
                    Press(PadButtons.B);
                }

                Wait(12);
            }
        }
    }

    private void RetreatTo(int x, int y)
    {
        GoTo(x, y, 6);
        Settle(4);
    }

    private void CastAtDrake()
    {
        try
        {
            Cast("Powerball", $"{DrakeActor}");
        }
        catch (StallException stall) when (!game.Died)
        {
            game.Log($"  {stall.Message}");
        }
    }
}
