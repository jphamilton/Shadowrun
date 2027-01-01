using Shadowrun.Core;
using Shadowrun.Core.Status;
using Shadowrun.Core.Ui;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Playthrough;

/// <summary>Points the glove, and works menus, talks, the status sheet, and the karma screens.</summary>
internal sealed partial class Player
{
    private const int ItemsPage = 1;
    private const int MagicPage = 2;
    private const int WeaponPage = 3;
    private const int ArmourPage = 4;
    private const int BedLocation = 347;
    private const string Jake = "me";

    private void ClosePointer() => Press(World.Pointer.Kind == PointerKind.Action ? PadButtons.A : PadButtons.B);

    /// <summary>Finds a screen point where the pointer hits the object, near the middle of all such points.</summary>
    private (int X, int Y)? PointOn(PlacedObject item, PointerKind kind)
    {
        (int centreX, int centreY) = PointerHit.Project(item, World.Camera.X, World.Camera.Y, kind);
        return PointOn(item, kind, centreX, centreY, 3) ?? PointOn(item, kind, centreX, centreY, 1);
    }

    private (int X, int Y)? PointOn(PlacedObject item, PointerKind kind, int centreX, int centreY, int spacing)
    {
        var hits = new List<(int X, int Y)>();
        for (int y = Math.Max(3, centreY - 70); y <= Math.Min(206, centreY + 24); y += spacing)
        {
            for (int x = Math.Max(3, centreX - 50); x <= Math.Min(239, centreX + 50); x += spacing)
            {
                PlacedObject? hit = PointerHit.Find(
                    World.ObjectOrder.BackToFront,
                    x,
                    y,
                    World.Camera.X,
                    World.Camera.Y,
                    kind,
                    World.Pointer.AllowJake);
                if (hit == item)
                {
                    hits.Add((x, y));
                }
            }
        }

        if (hits.Count == 0)
        {
            return null;
        }

        double middleX = hits.Average(hit => hit.X);
        double middleY = hits.Average(hit => hit.Y);
        return hits.MinBy(hit => Math.Abs(hit.X - middleX) + Math.Abs(hit.Y - middleY));
    }

    /// <summary>Moves the open pointer onto the object. Returns false when that cannot be done.</summary>
    private bool PointAt(PlacedObject item, int attempts = 400)
    {
        for (int i = 0; i < attempts; i++)
        {
            if (!World.Pointer.IsOpen || game.Over || item.Removed)
            {
                return false;
            }

            if (World.Pointer.Target == item)
            {
                return true;
            }

            if (PointOn(item, World.Pointer.Kind) is not (int x, int y))
            {
                Wait(1);
                if (i > 60)
                {
                    return false;
                }

                continue;
            }

            int right = x - World.Pointer.PixelX;
            int down = y - World.Pointer.PixelY;
            PadButtons pad = right > 1 ? PadButtons.Right : right < -1 ? PadButtons.Left : PadButtons.None;
            pad |= down > 1 ? PadButtons.Down : down < -1 ? PadButtons.Up : PadButtons.None;
            Hold(pad, 1);
            if (Math.Abs(right) < 8 && Math.Abs(down) < 8)
            {
                Wait(1);
            }
        }

        return false;
    }

    /// <summary>Walks to an object, points the glove at it, and picks a row of its action list.</summary>
    private void Do(string who, string verb)
    {
        PlacedObject item = Find(who);
        string fault = "";
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Settle(1);
            int room = game.Rooms;
            if (item.Removed)
            {
                throw new StallException($"{who} went away");
            }

            if (!_standStill)
            {
                GoNear(item);
            }

            if (game.Rooms != room)
            {
                throw new StallException("the room changed on the way");
            }

            if (WindowOpen)
            {
                if (Session.Conversation is not null && verb == "Talk")
                {
                    return;
                }

                CloseWindows();
                continue;
            }

            Wait(3);
            if (!World.Pointer.IsOpen)
            {
                Press(PadButtons.B);
            }

            if (!PointAt(item))
            {
                fault = $"the glove cannot point at {item.Name}";
                CloseGlove();
                Wait(20);
                if (attempt % 3 == 2)
                {
                    Wander(14);
                    Wander(14);
                }

                continue;
            }

            Press(PadButtons.B);
            if (Session.Menu is not { } menu)
            {
                fault = $"{item.Name} has no action list";
                CloseGlove();
                Wait(60);
                continue;
            }

            string[] verbs = menu.Choices.Select(choice => choice.Label).ToArray();
            int row = RowOf(verbs, verb);
            if (row < 0)
            {
                fault = $"{item.Name} offers only {string.Join("/", verbs)}";
                Press(PadButtons.Select);
                Wait(60);
                continue;
            }

            ChooseRow(() => Session.Menu?.Selection ?? row, row, verb);
            Settle();
            return;
        }

        throw new StallException(fault);
    }

    private void CloseGlove()
    {
        if (World.Pointer.IsOpen)
        {
            Press(PadButtons.A);
        }
    }

    private void ChooseRow(Func<int> selection, int row, string what)
    {
        for (int i = 0; i < 200 && selection() != row; i++)
        {
            Press(selection() < row ? PadButtons.Down : PadButtons.Up);
        }

        if (selection() != row)
        {
            throw new StallException($"the cursor did not reach {what}");
        }

        Press(PadButtons.B);
    }

    private static int RowOf(IReadOnlyList<string> rows, string text)
    {
        List<string> list = [.. rows];
        int exact = list.FindIndex(row => row.Trim().Equals(text.Trim(), StringComparison.OrdinalIgnoreCase));
        return exact >= 0
            ? exact
            : list.FindIndex(row => row.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private void CloseWindows()
    {
        Settle(4);
        EndTalk();
        if (Session.StatusView is not null)
        {
            CloseStatus();
        }

        if (Session.ChoiceMenu is { } menu)
        {
            throw new StallException($"a menu is in the way: {string.Join(" | ", menu.Choices)}");
        }
    }

    private void Talk(string who, IEnumerable<string> keywords)
    {
        Do(who, "Talk");
        for (int i = 0; i < 400 && Session.Conversation is null && Session.ChoiceMenu is null; i++)
        {
            Wait(1);
        }

        foreach (string keyword in keywords)
        {
            Ask(keyword);
        }
    }

    private void Ask(string keyword)
    {
        const int talkRow = 1;
        const int askRow = 2;
        WaitUntil(
            () => Session.Conversation is not { } open
                || (open.Phase == ConversationPhase.Menu && Session.ChoiceMenu is null),
            900,
            "the talk menu");
        if (Session.Conversation is not { } talk)
        {
            throw new StallException("no talk is open");
        }

        if (keyword == "Talk")
        {
            ChooseRow(() => talk.Selection, talkRow, "Talk");
            Settle();
            return;
        }

        ChooseRow(() => talk.Selection, askRow, "Ask");
        int row = RowOf(talk.Choices, keyword);
        if (talk.Phase != ConversationPhase.Ask || row < 0)
        {
            throw new StallException($"the keyword {keyword} is not known");
        }

        ChooseRow(() => Session.Conversation?.Selection ?? row, row, keyword);
        Settle();
    }

    private void EndTalk()
    {
        if (Session.Conversation is null)
        {
            return;
        }

        WaitUntil(() => Session.Conversation is not { } talk || talk.Phase == ConversationPhase.Menu, 900, "the talk menu");
        if (Session.Conversation is null)
        {
            return;
        }

        Press(PadButtons.Select);
        WaitUntil(() => Session.Conversation is null, 300, "the talk to close");
        Settle();
    }

    private void Choose(string text)
    {
        if (Session.ChoiceMenu is not { } menu)
        {
            throw new StallException($"no menu to choose '{text}'");
        }

        int row = RowOf(menu.Choices, text);
        if (row < 0)
        {
            throw new StallException($"the menu has no '{text}': {string.Join(" | ", menu.Choices)}");
        }

        ChooseRow(() => Session.ChoiceMenu == menu ? menu.Selection : row, row, text);
        Settle();
    }

    private void Pick(string text)
    {
        game.LackedMoney = false;
        Choose(text);
        if (game.LackedMoney)
        {
            throw new StallException("not enough nuyen");
        }
    }

    private void CloseStatus()
    {
        for (int i = 0; i < 30 && Session.StatusView is not null; i++)
        {
            if (Session.ChoiceMenu is not null)
            {
                ChooseRow(() => Session.ChoiceMenu?.Selection ?? 0, 0, "Exit");
            }
            else
            {
                Press(Session.WaitsForButton ? PadButtons.A : PadButtons.Select);
            }

            Wait(8);
        }

        Settle();
    }

    /// <summary>
    /// Uses an item. The Cyberdeck has no Use while a fight goes on, so this ends the fight and tries again.
    /// </summary>
    private void Use(string name, string? target)
    {
        const int attempts = 5;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                OpenRow(ItemsPage, name, "Use", target);
                return;
            }
            catch (StallException stall) when (attempt < attempts && stall.Message.Contains(" offers "))
            {
                Fight(null, 1500);
                Wait(100);
            }
        }
    }

    /// <summary>Confirms a row of a status page, picks a verb for it, and points at a target when one is given.</summary>
    private void OpenRow(int page, string name, string? verb, string? target)
    {
        CloseWindows();
        if (World.Pointer.IsOpen)
        {
            ClosePointer();
            Wait(1);
        }

        PlacedObject? aim = target switch
        {
            null => null,
            Jake => World.Objects[0],
            _ => Find(target)
        };
        if (aim is not null && target != Jake)
        {
            GoNear(aim, 42);
        }

        Wait(4);
        Press(page == ItemsPage ? PadButtons.Y : PadButtons.Start);
        WaitUntil(() => Session.StatusView is { Portrait.Opened: true }, 400, "the status sheet");
        if (page != ItemsPage)
        {
            ChooseRow(() => Session.StatusView?.Selection ?? page, page, "the page");
        }

        if (Session.StatusView is not { } status || (page != ItemsPage && status.Page == StatusPage.Menu))
        {
            CloseStatus();
            throw new StallException("that list is empty");
        }

        int row = RowOf(status.Rows, name);
        if (row < 0)
        {
            string held = string.Join(" | ", status.Rows);
            CloseStatus();
            throw new StallException($"not held: {name}; the list is {held}");
        }

        ChooseRow(() => Session.StatusView is { Page: not StatusPage.Menu } open ? open.Selection : row, row, name);
        for (int i = 0; i < 20 && Session.ChoiceMenu is null && !Session.WaitsForButton; i++)
        {
            Wait(1);
        }

        if (verb is not null)
        {
            ChooseVerb(name, verb);
        }

        Wait(2);
        if (aim is not null)
        {
            PointItemAt(aim);
        }

        if (!Session.ItemUseTargeting && (Session.ChoiceMenu is not { } left || left.Kind == "action"))
        {
            CloseStatus();
        }

        Settle();
    }

    private void ChooseVerb(string name, string verb)
    {
        if (Session.ChoiceMenu is not { } menu)
        {
            if (Session.WaitsForButton)
            {
                Settle(1);
            }

            CloseStatus();
            throw new StallException($"{name} opened no list");
        }

        int row = RowOf(menu.Choices, verb);
        if (row < 0)
        {
            string verbs = string.Join("/", menu.Choices);
            CloseStatus();
            throw new StallException($"{name} offers {verbs}");
        }

        ChooseRow(() => Session.ChoiceMenu == menu ? menu.Selection : row, row, verb);
    }

    private void PointItemAt(PlacedObject aim)
    {
        for (int i = 0; i < 120 && !Session.ItemUseTargeting; i++)
        {
            if (Session.WaitsForButton)
            {
                Press(PadButtons.A);
            }
            else
            {
                Wait(1);
            }
        }

        if (!Session.ItemUseTargeting)
        {
            throw new StallException("no target was asked for");
        }

        if (!PointAt(aim))
        {
            throw new StallException($"the item glove cannot point at {aim.Name}");
        }

        Press(PadButtons.B);
        Wait(3);
    }

    private void SelectSpell(string spell)
    {
        OpenRow(MagicPage, spell, null, null);
        CloseStatus();
    }

    private void Cast(string spell, string target)
    {
        SelectSpell(spell);
        PlacedObject aim = target == Jake ? World.Objects[0] : Find(target);
        if (World.Pointer.IsOpen && World.Pointer.Kind != PointerKind.Spell)
        {
            ClosePointer();
            Wait(5);
        }

        if (!World.Pointer.IsOpen)
        {
            Press(PadButtons.X);
        }

        Wait(4);
        if (!PointAt(aim))
        {
            throw new StallException($"the spell glove cannot point at {aim.Name}");
        }

        Press(PadButtons.X);
        Wait(90);
        if (World.Pointer.IsOpen)
        {
            Press(PadButtons.B);
        }

        Settle(2);
    }

    /// <summary>Uses a bed: spends karma first, then saves when a slot is given, and gets up.</summary>
    private void Sleep(int slot, IEnumerable<KarmaPlan> plans)
    {
        if (World.LocationId != BedLocation)
        {
            Do("Bed", "Use");
        }

        int room = game.Rooms;
        bool AtSleepMenu() => Session.ChoiceMenu?.Kind == "sleep";
        WaitUntil(AtSleepMenu, 600, "the sleep menu");
        foreach (KarmaPlan plan in plans)
        {
            Choose("Use karma");
            SpendKarma(plan);
            CloseKarma();
            WaitUntil(AtSleepMenu, 300, "the sleep menu");
        }

        if (slot != 0)
        {
            Choose("Save game");
            WaitUntil(() => Session.ChoiceMenu?.Kind == "saveslot", 100, "the save slots");
            Choose($"Save game {slot}");
            WaitUntil(() => AtSleepMenu() || Session.WaitsForButton, 200, "the sleep menu");
            if (Session.WaitsForButton)
            {
                Settle(2);
            }

            WaitUntil(AtSleepMenu, 300, "the sleep menu");
        }

        Choose("Exit");
        WaitUntil(() => game.Rooms != room, 900, "Jake to get up");
        Settle();
    }

    private void SpendKarma(KarmaPlan plan)
    {
        WaitUntil(() => Session.KarmaView is not null, 200, "the karma screen");
        for (int i = 0; i < plan.Times; i++)
        {
            if (Session.KarmaView is not { } karma)
            {
                return;
            }

            if (karma.Page == KarmaPage.Category)
            {
                int category = RowOf(karma.CategoryChoices, plan.Category);
                ChooseRow(
                    () => karma.Page == KarmaPage.Category ? karma.CategorySelection : category,
                    category,
                    plan.Category);
                Wait(3);
            }

            int row = RowOf(karma.ListChoices, plan.What);
            if (row < 0)
            {
                game.Log($"  the karma rows are {string.Join(" | ", karma.ListChoices)}");
                return;
            }

            int before = game.State.Inventory.Karma;
            ChooseRow(() => karma.ListSelection, row, plan.What);
            Wait(2);
            if (karma.Notice is not null)
            {
                Press(PadButtons.A);
            }

            Wait(130);
            if (game.State.Inventory.Karma == before)
            {
                return;
            }

            game.Log($"  raises {plan.What}");
        }
    }

    private void CloseKarma()
    {
        for (int i = 0; i < 10 && Session.KarmaView is { } karma; i++)
        {
            Press(karma.Notice is not null ? PadButtons.A : PadButtons.Select);
            Wait(10);
        }

        Settle();
    }
}
