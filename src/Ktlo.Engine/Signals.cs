namespace Ktlo.Engine;

/// <summary>An alert that is active now.</summary>
internal sealed class ActiveAlert
{
    public required AlertKind Kind;
    public required long RaisedId;
    public required int Value;
    public required int SinceTick;
    public int QuietTicks; // in a row with the condition false
}

/// <summary>Turns the state after the flow step into alerts.</summary>
internal static class Signals
{
    private static readonly AlertKind[] Kinds =
        [AlertKind.ApiLatencyHigh, AlertKind.ErrorRateHigh, AlertKind.DiskAlmostFull, AlertKind.DbConnectionsHigh];

    public static District DistrictOf(AlertKind kind) =>
        kind is AlertKind.ApiLatencyHigh or AlertKind.ErrorRateHigh ? District.App : District.Data;

    /// <summary>Runs once per tick, after the flow step.</summary>
    public static void Run(World w, Tuning t, List<GameEvent> events)
    {
        foreach (var kind in Kinds) UpdateAlert(w, t, kind, events);
    }

    private static void UpdateAlert(World w, Tuning t, AlertKind kind, List<GameEvent> events)
    {
        var (value, high) = Measure(w, t, kind);
        var alert = w.Alerts.Find(a => a.Kind == kind);
        if (high)
        {
            if (alert is null)
            {
                alert = new ActiveAlert { Kind = kind, RaisedId = w.NextEventId++, Value = value, SinceTick = w.Tick };
                w.Alerts.Add(alert);
                events.Add(new AlertRaised(kind, value) { Id = alert.RaisedId, Tick = w.Tick, Visibility = Visibility.Everyone, District = DistrictOf(kind) });
            }
            alert.QuietTicks = 0;
        }
        else if (alert is not null && ++alert.QuietTicks >= t.AlertClearTicks)
        {
            w.Alerts.Remove(alert);
            events.Add(new AlertCleared(kind) { Id = w.NextEventId++, Tick = w.Tick, Visibility = Visibility.Everyone, District = DistrictOf(kind) });
        }
    }

    private static (int Value, bool High) Measure(World w, Tuning t, AlertKind kind)
    {
        switch (kind)
        {
            case AlertKind.ApiLatencyHigh:
                return (w.ApiLatencyMs, w.ApiLatencyMs > t.SlowThresholdMs);
            case AlertKind.ErrorRateHigh:
                int errors = Flow.ErrorPermille(w);
                return (errors, errors >= t.ErrorAlertPermille);
            case AlertKind.DiskAlmostFull:
                int used = Flow.DiskUsedPercent(w, t);
                return (used, used >= t.DiskAlertPercent);
            default: // DbConnectionsHigh
                int conns = t.DbPoolSize == 0 ? 0 : w.DbConnsInUse * 100 / t.DbPoolSize;
                return (conns, conns >= t.ConnAlertPercent);
        }
    }
}
