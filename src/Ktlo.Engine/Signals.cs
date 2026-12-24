namespace Ktlo.Engine;

/// <summary>The parts of the system that remember the last event that changed them.</summary>
internal enum Component { Traffic, Api, Db, Disk }

/// <summary>An alert that is active now.</summary>
internal sealed class ActiveAlert
{
    public required AlertKind Kind;
    public required long RaisedId;
    public required int Value;
    public required int SinceTick;
    public int QuietTicks; // in a row with the condition false
    public Component Source; // where the condition came from when it last held
    public long? EndedById; // what stopped it, while quiet
}

/// <summary>The incident that is open now.</summary>
internal sealed class OpenIncident
{
    public required int OpenedTick;
    public int LastBadTick;
    public long BadRequests;
    public Component Source; // where the last bad requests came from
    public long? EndedById; // what stopped them, while quiet
}

/// <summary>Turns the state after the flow step into alerts and incidents, each with the id of the event that caused it.</summary>
internal static class Signals
{
    private static readonly AlertKind[] Kinds =
        [AlertKind.ApiLatencyHigh, AlertKind.ErrorRateHigh, AlertKind.DiskAlmostFull, AlertKind.DbConnectionsHigh];

    public static District DistrictOf(AlertKind kind) =>
        kind is AlertKind.ApiLatencyHigh or AlertKind.ErrorRateHigh ? District.App : District.Data;

    /// <summary>Makes an event the latest cause for a component.</summary>
    public static void Mark(World w, Component component, long eventId)
    {
        w.Markers[(int)component] = eventId;
        w.MarkerTicks[(int)component] = w.Tick;
    }

    /// <summary>Runs once per tick, after the flow step.</summary>
    public static void Run(World w, Tuning t, List<GameEvent> events)
    {
        foreach (var kind in Kinds) UpdateAlert(w, t, kind, events);
        ReportReadOnly(w, events);
        UpdateIncident(w, t, events);
    }

    /// <summary>Reports a change of read-only. Turning it on makes that event the latest cause for the database.</summary>
    private static void ReportReadOnly(World w, List<GameEvent> events)
    {
        if (w.DbReadOnly == w.ReadOnlyReported) return;
        w.ReadOnlyReported = w.DbReadOnly;
        long? cause = w.DbReadOnly
            ? w.Alerts.Find(a => a.Kind == AlertKind.DiskAlmostFull)?.RaisedId ?? w.Markers[(int)Component.Disk]
            : EndedBy(w, Component.Disk);
        long id = w.NextEventId++;
        events.Add(new DbReadOnlyChanged(w.DbReadOnly) { Id = id, Tick = w.Tick, CauseId = cause, Visibility = Visibility.DistrictOnly, District = District.Data });
        if (w.DbReadOnly) Mark(w, Component.Db, id);
    }

    private static void UpdateIncident(World w, Tuning t, List<GameEvent> events)
    {
        if (w.TickBad > 0)
        {
            var (cause, source) = BlameBadRequests(w);
            if (w.Incident is null)
            {
                w.Incident = new OpenIncident { OpenedTick = w.Tick };
                events.Add(new IncidentOpened(++w.IncidentCount) { Id = w.NextEventId++, Tick = w.Tick, CauseId = cause, Visibility = Visibility.Everyone, District = District.Overview });
            }
            w.Incident.LastBadTick = w.Tick;
            w.Incident.BadRequests += w.TickBad;
            w.Incident.Source = source;
            return;
        }

        if (w.Incident is not { } open) return;
        int quietTicks = w.Tick - open.LastBadTick;
        if (quietTicks == 1) open.EndedById = EndedBy(w, open.Source);
        if (quietTicks < t.IncidentQuietTicks) return;
        w.Incident = null;
        events.Add(new IncidentClosed(w.IncidentCount, open.LastBadTick - open.OpenedTick + 1, open.BadRequests)
        {
            Id = w.NextEventId++, Tick = w.Tick, CauseId = open.EndedById, Visibility = Visibility.Everyone, District = District.Overview,
        });
    }

    private static void UpdateAlert(World w, Tuning t, AlertKind kind, List<GameEvent> events)
    {
        var (value, high) = Measure(w, t, kind);
        var alert = w.Alerts.Find(a => a.Kind == kind);
        if (high)
        {
            var (cause, source) = Blame(w, kind);
            if (alert is null)
            {
                alert = new ActiveAlert { Kind = kind, RaisedId = w.NextEventId++, Value = value, SinceTick = w.Tick };
                w.Alerts.Add(alert);
                events.Add(new AlertRaised(kind, value) { Id = alert.RaisedId, Tick = w.Tick, CauseId = cause, Visibility = Visibility.Everyone, District = DistrictOf(kind) });
            }
            alert.QuietTicks = 0;
            alert.Source = source;
            return;
        }

        if (alert is null) return;
        if (++alert.QuietTicks == 1) alert.EndedById = EndedBy(w, alert.Source);
        if (alert.QuietTicks >= t.AlertClearTicks)
        {
            w.Alerts.Remove(alert);
            events.Add(new AlertCleared(kind) { Id = w.NextEventId++, Tick = w.Tick, CauseId = alert.EndedById, Visibility = Visibility.Everyone, District = DistrictOf(kind) });
        }
    }

    /// <summary>The event behind a condition that holds now, and the component where a change would end it.</summary>
    private static (long? CauseId, Component Source) Blame(World w, AlertKind kind) => kind switch
    {
        AlertKind.ApiLatencyHigh => BlameApi(w),
        AlertKind.ErrorRateHigh => BlameBadRequests(w),
        AlertKind.DiskAlmostFull => (w.Markers[(int)Component.Disk], Component.Disk),
        _ => (w.Markers[(int)Component.Db], Component.Db),
    };

    /// <summary>Blames the largest source of bad requests this tick; on a tie, the first of the three below.</summary>
    private static (long? CauseId, Component Source) BlameBadRequests(World w)
    {
        int slowOrTimedOut = w.TickBad - w.ApiConnFailed - w.ApiWriteFailed;
        long? db = w.Markers[(int)Component.Db];
        if (w.ApiConnFailed >= Math.Max(w.ApiWriteFailed, slowOrTimedOut)) return (db, Component.Db);
        if (w.ApiWriteFailed >= slowOrTimedOut) return (db, Component.Disk); // only freeing the disk ends read-only
        return BlameApi(w);
    }

    private static (long? CauseId, Component Source) BlameApi(World w) =>
        (w.Markers[(int)Component.Api] ?? w.Markers[(int)Component.Traffic], Component.Api);

    /// <summary>
    /// The event that ended a condition on its first quiet tick: the one that changed its source this tick, or null.
    /// Writes recover one tick after the disk does, so the disk may also have changed on the tick before.
    /// </summary>
    private static long? EndedBy(World w, Component source)
    {
        int since = source == Component.Disk ? w.Tick - 1 : w.Tick;
        return w.MarkerTicks[(int)source] >= since ? w.Markers[(int)source] : null;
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
