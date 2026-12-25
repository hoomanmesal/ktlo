using System.Collections.Concurrent;
using Ktlo.Engine;
using Ktlo.Sim;

if (SimArgs.Parse(args, out var error) is not { } options)
{
    Console.Error.WriteLine(error);
    Console.Error.WriteLine(SimArgs.Usage);
    return 2;
}

try
{
    if (options.Command == "replay")
    {
        using var file = File.OpenText(options.Path!);
        return Check(file);
    }
    if (options.Command == "bots")
    {
        RunBots(options);
        return 0;
    }
    using var replay = File.CreateText(options.Path!);
    Play(options, replay);
    return 0;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

static int Check(TextReader file)
{
    var result = Replay.Verify(file, Tuning.Default);
    string where = result.MismatchTick is { } tick ? $" at tick {tick}" : "";
    Console.WriteLine(result.Matches ? "replay matches" : $"replay differs{where}: {result.Reason}");
    return result.Matches ? 0 : 1;
}

static void RunBots(SimArgs options)
{
    IBot bot = options.Bot == "idle" ? new IdleBot() : new IdealBot();
    var report = BotRunner.Run(bot, Enumerable.Range(1, options.Seeds).Select(i => (ulong)i), Tuning.Default);
    Console.WriteLine($"bot {options.Bot}: {report.Games} games, {report.Wins} wins, average uptime {LinePlayer.Uptime(report.AverageUptimePermyriad)}");
    foreach (var (seed, status, uptime) in report.Shifts)
        if (status == GameStatus.Lost) Console.WriteLine($"lost: seed {seed}, uptime {LinePlayer.Uptime(uptime)}");
}

static void Play(SimArgs options, TextWriter replay)
{
    using var stop = new ManualResetEventSlim();
    ConsoleCancelEventHandler onCtrlC = (_, e) => { e.Cancel = true; stop.Set(); };
    Console.CancelKeyPress += onCtrlC;

    var typed = new TypedLines();
    new Thread(() => typed.Collect(Console.In)) { IsBackground = true }.Start();

    var tick = TimeSpan.FromMilliseconds(100.0 / options.Speed);
    var tuning = Tuning.Default;
    var config = new GameConfig(options.Seed, [Role.All], tuning, Scenario.Generate(options.Seed, tuning, 1));
    new LinePlayer(config, typed, Console.Out, replay).RunToEnd(() => !stop.Wait(tick));

    Console.CancelKeyPress -= onCtrlC;
}

/// <summary>Lines typed so far, collected on another thread so that reading them never holds up the clock.</summary>
internal sealed class TypedLines : TextReader
{
    private readonly BlockingCollection<string> _lines = new(1000); // bounded, so endless piped input cannot fill the memory

    /// <summary>Returns when the input ends.</summary>
    public void Collect(TextReader input)
    {
        while (input.ReadLine() is { } line) _lines.Add(line);
    }

    /// <summary>The next line, or null when none is waiting.</summary>
    public override string? ReadLine() => _lines.TryTake(out var line) ? line : null;
}
