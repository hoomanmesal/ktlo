using Ktlo.Engine;

namespace Ktlo.Sim;

/// <summary>A scripted player. Each tick it gets what its seat sees and returns the command lines it types.</summary>
public interface IBot
{
    IEnumerable<string> Act(SeatView view, IReadOnlyList<GameEvent> visibleEvents);
}

/// <summary>Never types anything.</summary>
public sealed class IdleBot : IBot
{
    public IEnumerable<string> Act(SeatView view, IReadOnlyList<GameEvent> visibleEvents) => [];
}

/// <summary>
/// Plays well with only what a player sees: its view and the results of its own commands.
/// It answers a condition once, and again only if the condition still holds <see cref="RetryTicks"/> ticks later.
/// </summary>
public sealed class IdealBot : IBot
{
    private const int RetryTicks = 100;
    private const int Instances = 4; // the most that the database pool has connections for

    private int _tick;
    private int? _diskSent, _dbSent, _loadSent; // when each condition was last answered; null while it does not hold

    public IEnumerable<string> Act(SeatView view, IReadOnlyList<GameEvent> visibleEvents)
    {
        if (view.Tick < _tick) _diskSent = _dbSent = _loadSent = null; // a new shift
        _tick = view.Tick;

        int instances = view.Api?.InstancesTotal ?? 0;
        bool connections = Has(view, AlertKind.DbConnectionsHigh);
        bool overloaded = Has(view, AlertKind.ApiLatencyHigh) || Has(view, AlertKind.ErrorRateHigh);

        var lines = new List<string>();
        if (Due(ref _diskSent, Has(view, AlertKind.DiskAlmostFull))) lines.AddRange(["loglevel api info", "logrotate -f /etc/logrotate.conf"]);
        if (Due(ref _dbSent, connections && instances <= Instances)) lines.Add("select * from pg_stat_activity;");
        if (Due(ref _loadSent, overloaded && !connections && instances < Instances)) lines.Add($"scale api {Instances}");
        foreach (var result in visibleEvents.OfType<CommandResult>())
            if (BlockerPid(result) is { } pid) lines.Add($"select pg_terminate_backend({pid});");
        return lines;
    }

    private static bool Has(SeatView view, AlertKind kind) => view.Alerts.Any(a => a.Kind == kind);

    private bool Due(ref int? sent, bool holds)
    {
        if (!holds) { sent = null; return false; }
        if (_tick - sent < RetryTicks) return false;
        sent = _tick;
        return true;
    }

    /// <summary>The pid in the "idle in transaction" row of a pg_stat_activity table, or null when there is none.</summary>
    private static string? BlockerPid(CommandResult result)
    {
        foreach (var row in result.Output)
            if (row.Split('|', StringSplitOptions.TrimEntries) is [var pid, "idle in transaction", ..]) return pid;
        return null;
    }
}

/// <summary>What a bot did over many shifts. The average is rounded down.</summary>
public sealed record BotReport(int Games, int Wins, int AverageUptimePermyriad, IReadOnlyList<(ulong Seed, GameStatus Status, int UptimePermyriad)> Shifts);

/// <summary>Plays one whole shift per seed, alone, with the scenario generated from that seed.</summary>
public static class BotRunner
{
    public static BotReport Run(IBot bot, IEnumerable<ulong> seeds, Tuning tuning)
    {
        var shifts = new List<(ulong Seed, GameStatus Status, int UptimePermyriad)>();
        foreach (ulong seed in seeds)
        {
            var game = Game.Start(new GameConfig(seed, [Role.All], tuning, Scenario.Generate(seed, tuning, 1)));
            while (game.Status == GameStatus.Running)
            {
                var events = game.VisibleTo(0, game.Step());
                foreach (var line in bot.Act(game.View(0), events)) game.Submit(0, line);
            }
            shifts.Add((seed, game.Status, game.View(0).UptimePermyriad));
        }
        int average = shifts.Count == 0 ? 0 : (int)(shifts.Sum(s => (long)s.UptimePermyriad) / shifts.Count);
        return new BotReport(shifts.Count, shifts.Count(s => s.Status == GameStatus.Won), average, shifts);
    }
}
