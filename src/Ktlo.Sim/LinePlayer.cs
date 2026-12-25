using Ktlo.Engine;

namespace Ktlo.Sim;

/// <summary>Plays one shift as lines of text from the first seat, and records it.</summary>
public sealed class LinePlayer(GameConfig config, TextReader input, TextWriter output, TextWriter replay)
{
    private readonly RecordedGame _recorded = new(config, replay);

    /// <summary>
    /// Plays until the shift ends or <paramref name="waitForNextTick"/> returns false; the status is then still Running.
    /// Reads at most one line of input per tick. A null line means no input for this tick, so the input is asked again on the next.
    /// </summary>
    public GameStatus RunToEnd(Func<bool> waitForNextTick)
    {
        var game = _recorded.Game;
        while (game.Status == GameStatus.Running && waitForNextTick())
        {
            if (input.ReadLine() is { } line) _recorded.Submit(0, line);
            var events = game.VisibleTo(0, _recorded.Step());
            var view = game.View(0);
            foreach (var e in events) Print(view, e);
            if (game.Status == GameStatus.Running && game.Tick % (60 * config.Tuning.TicksPerGameMinute) == 0)
                output.WriteLine($"{view.Clock} status: uptime {Uptime(view.UptimePermyriad)}, budget {view.BudgetLeft} requests left, alerts {view.Alerts.Count}");
        }
        if (game.Status == GameStatus.Running) output.WriteLine($"{game.View(0).Clock} shift stopped, uptime {Uptime(game.View(0).UptimePermyriad)}");
        return game.Status;
    }

    private void Print(SeatView view, GameEvent e)
    {
        output.WriteLine($"{view.Clock} {Describe(view, e)}");
        if (e is CommandResult result)
            foreach (var line in result.Output) output.WriteLine(line);
    }

    private string Describe(SeatView view, GameEvent e) => e switch
    {
        CommandResult r => $"$ {r.Input}",
        ActionCompleted a => $"done: {a.Summary}",
        AlertRaised a => $"alert: {Name(a.Kind)} ({a.Value}{Unit(a.Kind)})",
        AlertCleared a => $"alert cleared: {Name(a.Kind)}",
        DbReadOnlyChanged d => d.ReadOnly ? "database is read-only" : "database accepts writes again",
        IncidentOpened i => $"incident {i.Number} opened",
        IncidentClosed i => $"incident {i.Number} closed after {i.DurationTicks / config.Tuning.TicksPerGameMinute} min, {i.BadRequests} bad requests",
        ShiftEnded s => $"shift {(s.Outcome == GameStatus.Won ? "won" : "lost")}, uptime {Uptime(view.UptimePermyriad)}",
        _ => e.GetType().Name,
    };

    private static string Name(AlertKind kind) => kind switch
    {
        AlertKind.ApiLatencyHigh => "api latency high",
        AlertKind.ErrorRateHigh => "error rate high",
        AlertKind.DiskAlmostFull => "disk almost full",
        _ => "database connections high",
    };

    private static string Unit(AlertKind kind) => kind switch
    {
        AlertKind.ApiLatencyHigh => " ms",
        AlertKind.ErrorRateHigh => " per 1000 requests",
        _ => "%",
    };

    internal static string Uptime(int permyriad) => $"{permyriad / 100}.{permyriad % 100:D2}%";
}
