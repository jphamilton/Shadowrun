using Shadowrun.Core;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Playthrough;

/// <summary>What the player has to remember when it goes back to a checkpoint.</summary>
internal sealed record PlayerMemory(
    int[] AvoidedTriggers,
    int[] OpenedDoorRooms,
    int[] OpenedDoorSlots,
    int Draws,
    int FallBackHealth,
    int HealBelow,
    int HealCost,
    bool StandStill);

/// <summary>Plays the game with the pad. It reads the running room to decide, but changes it only through buttons.</summary>
internal sealed partial class Player(PlayedGame game)
{
    /// <summary>This trigger goes back to the first morgue room, so paths keep clear of it.</summary>
    private const int MorgueTrigger = 622;

    private static readonly PadButtons[] Directions =
    [
        PadButtons.Up,
        PadButtons.Down,
        PadButtons.Left,
        PadButtons.Right,
        PadButtons.Up | PadButtons.Left,
        PadButtons.Up | PadButtons.Right,
        PadButtons.Down | PadButtons.Left,
        PadButtons.Down | PadButtons.Right
    ];

    private readonly HashSet<int> _avoidedTriggers = [MorgueTrigger];
    private readonly HashSet<(int Room, int Slot)> _openedDoors = [];
    private int _draws;
    private bool _standStill;

    private GameSession Session => game.Session;
    private Overworld World => game.World;
    private bool InMatrix => Session.Matrix is { Finished: false };
    private bool InScene => Session.Cutscene is { Finished: false };

    private bool WindowOpen => Session.Conversation is not null
        || Session.Menu is not null
        || Session.StatusView is not null
        || Session.ChoiceMenu is not null
        || Session.KarmaView is not null
        || Session.PartyView is not null
        || Session.ItemUseTargeting;

    public PlayerMemory Keep() => new(
        [.. _avoidedTriggers],
        [.. _openedDoors.Select(door => door.Room)],
        [.. _openedDoors.Select(door => door.Slot)],
        _draws,
        _fallBackHealth,
        _healBelow,
        _healCost,
        _standStill);

    public void Restore(PlayerMemory memory)
    {
        _avoidedTriggers.Clear();
        _avoidedTriggers.UnionWith(memory.AvoidedTriggers);
        _openedDoors.Clear();
        _openedDoors.UnionWith(memory.OpenedDoorRooms.Zip(memory.OpenedDoorSlots));
        _draws = memory.Draws;
        _fallBackHealth = memory.FallBackHealth;
        _healBelow = memory.HealBelow;
        _healCost = memory.HealCost;
        _standStill = memory.StandStill;
        _lastAdvance = 0;
        _failedHeals = 0;
        _doorRoom = -1;
    }

    public void ChangeLuck(int amount)
    {
        _draws += amount;
        Hold(PadButtons.None, amount * 7);
    }

    private static int Distance(PlacedObject item, int fineX, int fineY) =>
        Math.Abs(item.FineX - fineX) + Math.Abs(item.FineY - fineY);

    private int DistanceToJake(PlacedObject item) => Distance(item, World.FineX, World.FineY);

    private PadButtons RandomDirection() => Directions[new Random(5 + _draws++).Next(Directions.Length)];

    private void Hold(PadButtons pad, int frames)
    {
        for (int i = 0; i < frames && !game.Over; i++)
        {
            game.Frame(pad);
        }
    }

    private void Wait(int frames) => Hold(PadButtons.None, frames);

    private void Press(PadButtons pad)
    {
        Hold(pad, 1);
        Wait(1);
    }

    private void WaitUntil(Func<bool> done, int frames, string what)
    {
        for (int i = 0; i < frames; i++)
        {
            if (game.Over || done())
            {
                return;
            }

            if (Session.WaitsForButton)
            {
                Press(PadButtons.A);
            }
            else
            {
                Wait(1);
            }
        }

        throw new StallException($"gave up waiting for {what}");
    }

    /// <summary>Lets notices, scenes, and closing windows finish. Stops at a menu that needs a choice.</summary>
    private void Settle(int quietFrames = 12)
    {
        const int longest = 4000;
        int quiet = 0;
        for (int i = 0; i < longest && quiet < quietFrames && !game.Over; i++)
        {
            if (InMatrix)
            {
                return;
            }

            if (InScene)
            {
                SkipScene();
                quiet = 0;
            }
            else if (Session.WaitsForButton)
            {
                Press(PadButtons.A);
                quiet = 0;
            }
            else if (Session.ChoiceMenu is not null
                || Session.KarmaView is not null
                || Session.ItemUseTargeting
                || Session.Menu is not null)
            {
                return;
            }
            else if (Session.Conversation is { } talk)
            {
                if (talk.Phase is ConversationPhase.Menu or ConversationPhase.Ask
                    && talk.Portraits.Opened
                    && !talk.Portraits.Closing)
                {
                    return;
                }

                Wait(1);
                quiet = 0;
            }
            else if (Session.StatusView is { } status)
            {
                if (status.Portrait.Opened && !status.Portrait.Closing)
                {
                    return;
                }

                Wait(1);
                quiet = 0;
            }
            else
            {
                Wait(1);
                quiet = Session.Notices.Count > 0 ? 0 : quiet + 1;
            }
        }
    }

    private void SkipScene()
    {
        int room = game.Rooms;
        for (int i = 0; i <= 20000 && InScene && game.Rooms == room; i++)
        {
            if (i % 40 == 0)
            {
                Press(PadButtons.B);
            }
            else
            {
                Wait(1);
            }
        }
    }

    /// <summary>
    /// Finds the nearest object by part of its name or by its actor number. <c>Name#1</c> is the second nearest.
    /// </summary>
    private PlacedObject Find(string key)
    {
        string[] parts = key.Split('#');
        int nth = parts.Length > 1 ? Number(parts[1]) : 0;
        return World.Objects
            .Where(item => !item.Removed && item.Slot != 0 && Matches(item, parts[0]))
            .OrderBy(DistanceToJake)
            .ElementAtOrDefault(nth)
            ?? throw new StallException($"no object '{key}' in room {World.LocationId}");
    }

    private static bool Matches(PlacedObject item, string key) => int.TryParse(key, out int actor)
        ? item.Actor == actor
        : item.Name?.Contains(key, StringComparison.OrdinalIgnoreCase) == true;

    private ushort WaitMaskOf(PlacedObject item) => Session.ObjectTask(item.Slot)?.Innermost.WaitMask ?? 0;

    private int HealthOf(PlacedObject item) =>
        item.Record is int record ? ObjectPool.GetHealth(game.State.ObjectPool, record) : 0;
}
