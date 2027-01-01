using System.Diagnostics;
using System.Globalization;
using Shadowrun.Playthrough;

string story = Path.Combine(AppContext.BaseDirectory, "story.txt");
uint seed = 1;
int until = int.MaxValue;
bool verbose = false;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--verbose":
            verbose = true;
            break;
        case "--seed" when i + 1 < args.Length:
            seed = uint.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--until" when i + 1 < args.Length:
            until = int.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--story" when i + 1 < args.Length:
            story = args[++i];
            break;
        default:
            Console.Error.WriteLine("Usage: [--verbose] [--seed N] [--until LINE] [--story FILE]");
            return 2;
    }
}

var watch = Stopwatch.StartNew();
var run = new StoryRun(StoryRun.ReadCommands(story, until), seed, verbose);
bool finished = run.Play();
Console.WriteLine(
    $"{run.Outcome}: {run.Done} of {run.Total} commands, {run.Game.Frames} frames, {run.Game.Rooms} rooms, "
    + $"{run.Retries} retries, {watch.Elapsed.TotalSeconds:F0} s");
return finished ? 0 : 1;
