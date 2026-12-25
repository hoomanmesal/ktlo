using System.Globalization;

namespace Ktlo.Sim;

/// <summary>
/// The command line. <see cref="Path"/> is the replay file to write or check.
/// <see cref="Seeds"/> and <see cref="Bot"/> are for bot runs only.
/// </summary>
public sealed record SimArgs(string Command, ulong Seed, int Speed, string? Path, int Seeds, string Bot)
{
    public const string Usage = """
        Usage:
          play [--seed N] [--speed X] [--out FILE]   play a shift and save its replay
          replay FILE                                check a saved replay
          bots [--seeds N] [--bot idle|ideal]        let a bot play seeds 1 to N and report
        """;

    /// <summary>Null when the arguments are bad; <paramref name="error"/> then says why.</summary>
    public static SimArgs? Parse(string[] args, out string error)
    {
        error = "";
        switch (args)
        {
            case ["play", .. var options]: return ParsePlay(options, out error);
            case ["replay", var file] when file != "" && !file.StartsWith("--", StringComparison.Ordinal): return new SimArgs("replay", 0, 0, file, 0, "");
            case ["replay", ..]: error = "replay needs one file"; return null;
            case ["bots", .. var options]: return ParseBots(options, out error);
            case [var other, ..]: error = $"unknown command '{other}'"; return null;
            default: error = "no command given"; return null;
        }
    }

    private static SimArgs? ParsePlay(string[] options, out string error)
    {
        error = "";
        ulong seed = 1;
        int speed = 1;
        string? path = null;
        for (int i = 0; i < options.Length; i += 2)
        {
            string name = options[i];
            string? value = i + 1 < options.Length ? options[i + 1] : null;
            switch (name)
            {
                case "--seed":
                    if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out seed)) error = "--seed needs a whole number, 0 or more";
                    break;
                case "--speed":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out speed) || speed < 1) error = "--speed needs a whole number, 1 or more";
                    break;
                case "--out":
                    path = value;
                    if (string.IsNullOrEmpty(value)) error = "--out needs a file name";
                    break;
                default:
                    error = $"unknown option '{name}'";
                    break;
            }
            if (error != "") return null;
        }
        return new SimArgs("play", seed, speed, path ?? $"shift-{seed}.jsonl", 0, "");
    }

    private static SimArgs? ParseBots(string[] options, out string error)
    {
        error = "";
        int seeds = 50;
        string bot = "ideal";
        for (int i = 0; i < options.Length; i += 2)
        {
            string name = options[i];
            string? value = i + 1 < options.Length ? options[i + 1] : null;
            switch (name)
            {
                case "--seeds":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out seeds) || seeds < 1) error = "--seeds needs a whole number, 1 or more";
                    break;
                case "--bot":
                    if (value is "idle" or "ideal") bot = value;
                    else error = "--bot needs idle or ideal";
                    break;
                default:
                    error = $"unknown option '{name}'";
                    break;
            }
            if (error != "") return null;
        }
        return new SimArgs("bots", 0, 0, null, seeds, bot);
    }
}
