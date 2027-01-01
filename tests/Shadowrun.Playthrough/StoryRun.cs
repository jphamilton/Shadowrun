namespace Shadowrun.Playthrough;

internal readonly record struct StoryCommand(int Line, string Text);

/// <summary>Plays the commands of a story in order. After a stall it goes back a few commands and tries again with other luck.</summary>
internal sealed class StoryRun
{
    private const int KeptCheckpoints = 100;
    private const int StepsBeforeGivingUpOnTheSameFault = 14;
    private const int LogTail = 25;

    /// <summary>How many commands each retry of the same stall goes back.</summary>
    private static readonly int[] StepsBack =
    [
        1, 1, 2, 3, 4, 6, 8, 12, 16, 24, 8, 32, 12, 40, 16, 50, 24, 60, 32, 70, 40, 80, 50, 90,
        60, 70, 80, 90, 3, 6, 9, 14, 20, 30, 40, 50, 60, 70, 80, 90
    ];

    /// <summary>Stalls that luck rarely cures, so they get fewer retries.</summary>
    private static readonly string[] LikelyFaults = ["has no exit", "no object", "not known", "not held", "no trigger"];

    private readonly IReadOnlyList<StoryCommand> _commands;
    private readonly Player _player;
    private readonly SortedDictionary<int, byte[]> _checkpoints = [];
    private readonly List<string> _log = [];

    public StoryRun(IReadOnlyList<StoryCommand> commands, uint seed, bool verbose)
    {
        _commands = commands;
        Game = new PlayedGame(
            seed,
            line =>
            {
                _log.Add(line);
                if (verbose)
                {
                    Console.WriteLine(line);
                }
            });
        _player = new Player(Game);
    }

    public PlayedGame Game { get; }
    public int Done { get; private set; }
    public int Total => _commands.Count;
    public int Retries { get; private set; }
    public string Outcome { get; private set; } = "Stopped";

    /// <summary>Reads one command per line. Empty lines and lines that start with <c>#</c> are left out.</summary>
    public static IReadOnlyList<StoryCommand> ReadCommands(string path, int until) =>
        File.ReadLines(path)
            .Select((text, index) => new StoryCommand(index + 1, text.Trim()))
            .Where(command => command.Line <= until && command.Text.Length > 0 && command.Text[0] != '#')
            .ToArray();

    /// <summary>Returns true when the game ended by itself, back at the start menu.</summary>
    public bool Play()
    {
        int furthest = -1;
        int tries = 0;
        while (Done < _commands.Count && !Game.Over)
        {
            StoryCommand command = _commands[Done];
            Game.Log($"> {command.Line}: {command.Text}");
            try
            {
                _player.Run(command.Text);
                if (Game.Died)
                {
                    throw new StallException("Jake died");
                }

                Done++;
                if (!Game.Over)
                {
                    KeepCheckpoint();
                }
            }
            catch (StallException stall)
            {
                if (Done > furthest)
                {
                    furthest = Done;
                    tries = 0;
                }

                tries++;
                Retries++;
                Console.WriteLine($"Line {command.Line} \"{command.Text}\" (try {tries}): {stall.Message}");
                bool likelyFault = LikelyFaults.Any(stall.Message.Contains);
                if (tries > StepsBack.Length || (likelyFault && tries > StepsBeforeGivingUpOnTheSameFault) || !GoBack(tries))
                {
                    _log.TakeLast(LogTail).ToList().ForEach(Console.WriteLine);
                    Outcome = $"Stalled at line {command.Line}";
                    return false;
                }
            }
        }

        if (Game.Over)
        {
            Outcome = "Played to the end, back at the start menu";
        }

        return Game.Over;
    }

    private void KeepCheckpoint()
    {
        _checkpoints[Done] = Game.Save(_player.Keep());
        foreach (int old in _checkpoints.Keys.Where(at => at < Done - KeptCheckpoints).ToArray())
        {
            _checkpoints.Remove(old);
        }
    }

    private bool GoBack(int tries)
    {
        if (_checkpoints.Count == 0)
        {
            return false;
        }

        int first = _checkpoints.Keys.First();
        int target = Math.Max(first, Done + 1 - StepsBack[tries - 1]);
        int at = _checkpoints.Keys.Last(kept => kept <= target);
        _player.Restore((PlayerMemory)Game.Load(_checkpoints[at]));
        Done = at;
        Game.ChangeLuck(tries);
        _player.ChangeLuck(tries);
        return true;
    }
}
