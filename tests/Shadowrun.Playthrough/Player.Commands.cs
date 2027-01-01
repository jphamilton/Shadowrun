using System.Globalization;
using Shadowrun.Core.World;
using Shadowrun.Host;

namespace Shadowrun.Playthrough;

/// <summary>One raise on the karma screens, for example <c>Skills/Firearm/2</c>.</summary>
internal readonly record struct KarmaPlan(string Category, string What, int Times)
{
    public static KarmaPlan Parse(string text)
    {
        string[] parts = text.Split('/');
        return new KarmaPlan(
            parts[0],
            parts[1],
            parts.Length > 2 ? int.Parse(parts[2], CultureInfo.InvariantCulture) : 1);
    }
}

/// <summary>The commands of a story file. <c>README.md</c> lists them.</summary>
internal sealed partial class Player
{
    public void Run(string command)
    {
        string[] words = command.Split(' ', 2, StringSplitOptions.TrimEntries);
        string text = words.Length > 1 ? words[1] : "";
        string[] parts = text.Split(',', StringSplitOptions.TrimEntries);
        string? name = text.Length > 0 ? text : null;
        switch (words[0])
        {
            case "new":
                game.NewGame();
                Settle();
                break;
            case "resume":
                game.Resume(Number(text) - 1);
                Settle();
                break;
            case "wait":
                Wait(Number(text));
                break;
            case "settle":
                Settle(Number(text));
                break;
            case "hold":
                Hold(Enum.Parse<PadButtons>(parts[0].Replace('+', ',')), Number(parts[1]));
                break;
            case "exit":
                Exit(Number(text));
                break;
            case "trigger":
                StepOnTrigger(Number(text));
                break;
            case "avoid":
                Avoid(text);
                break;
            case "goto":
                GoTo(Number(parts[0]), Number(parts[1]), parts.Length > 2 ? Number(parts[2]) : 4);
                Settle(4);
                break;
            case "near":
                GoNear(Find(text));
                break;
            case "board":
                Board(Number(parts[0]), Number(parts[1]), Number(parts[2]));
                break;
            case "stay":
                _standStill = text == "on";
                break;
            case "do":
                Do(parts[0], parts[1]);
                break;
            case "get":
                Do(text, "Pickup");
                break;
            case "open":
                Do(text, "Open");
                break;
            case "buy":
                Do(text, "Buy");
                break;
            case "look":
                Do(text, "Examine");
                break;
            case "talk":
                Talk(parts[0], parts.Skip(1));
                break;
            case "ask":
                parts.ToList().ForEach(Ask);
                break;
            case "bye":
                EndTalk();
                break;
            case "pick":
                Pick(text);
                break;
            case "use":
                Use(parts[0], parts.Length > 1 ? parts[1] : null);
                break;
            case "read":
                OpenRow(ItemsPage, text, "Examine", null);
                break;
            case "give":
                OpenRow(ItemsPage, parts[0], "Give", parts[1]);
                break;
            case "weapon":
                OpenRow(WeaponPage, text, "Use", null);
                break;
            case "armor":
                OpenRow(ArmourPage, text, "Use", null);
                break;
            case "spell":
                SelectSpell(text);
                break;
            case "cast":
                Cast(parts[0], parts[1]);
                break;
            case "sleep":
                Sleep(Number(parts[0]), parts.Skip(1).Select(KarmaPlan.Parse));
                break;
            case "fight":
                Fight(name);
                break;
            case "fight!":
                Skirmish(name);
                break;
            case "clear":
                Fight(null);
                Loot();
                break;
            case "hunt":
                Hunt(parts[0], parts.Length > 1 ? Number(parts[1]) : 0);
                break;
            case "farm":
                Farm(Number(parts[0]), Number(parts[1]), Number(parts[2]), parts.Skip(3).Select(KarmaPlan.Parse).ToArray());
                break;
            case "drake":
                FightDrake(Number(parts[0]), Number(parts[1]), Number(parts[2]), Number(parts[3]));
                break;
            case "coffins":
                OpenCoffins();
                break;
            case "loot":
                Loot();
                break;
            case "bail":
                _fallBackHealth = Number(text);
                break;
            case "healat":
                _healBelow = Number(parts[0]);
                _healCost = Number(parts[1]);
                break;
            case "matrix":
                new MatrixPlayer(game).Run(Number(text));
                Settle();
                break;
            case "try":
                Try(text);
                break;
            default:
                throw new FormatException($"Unknown story command '{command}'.");
        }
    }

    private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    private void Try(string command)
    {
        try
        {
            Run(command);
        }
        catch (StallException stall) when (!game.Died)
        {
            game.Log($"  ({stall.Message})");
        }
    }

    private void Avoid(string scripts)
    {
        _avoidedTriggers.Clear();
        _avoidedTriggers.UnionWith(scripts == "default" ? [MorgueTrigger] : scripts.Split(',').Select(Number));
    }

    /// <summary>Steps on and off a trigger until it takes Jake along, as a boat or a train does when it is there.</summary>
    private void Board(int script, int waitX, int waitY)
    {
        int room = game.Rooms;
        for (int i = 0; i < 40 && game.Rooms == room; i++)
        {
            try
            {
                GoTo(waitX, waitY, 6);
                if (game.Rooms == room)
                {
                    StepOnTrigger(script);
                }
            }
            catch (StallException) when (game.Rooms != room)
            {
                // The trigger took Jake along while he was still on his way.
            }

            Wait(30);
        }

        Settle();
    }
}
