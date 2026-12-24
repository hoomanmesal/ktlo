namespace Ktlo.Engine;

/// <summary>Every number the engine uses. Replays record <see cref="Hash"/> so a retune is detected.</summary>
public sealed record Tuning
{
    public static Tuning Default { get; } = new();

    public int TicksPerGameMinute { get; init; } = 20;
    public int ShiftGameMinutes { get; init; } = 360;
    public int BaseTrafficPerTick { get; init; } = 100;
    /// <summary>Traffic per game hour, in percent of <see cref="BaseTrafficPerTick"/>. One entry per hour; the last one also covers any later hours.</summary>
    public IReadOnlyList<int> HourShapePercent { get; init; } = [100, 80, 60, 60, 80, 120];
    public int ApiInstancesStart { get; init; } = 3;
    public int ApiCapacityPerInstance { get; init; } = 50;
    public int MaxApiInstances { get; init; } = 8;
    public int ApiTimeoutTicks { get; init; } = 30;
    public int BaseLatencyMs { get; init; } = 80;
    public int SlowThresholdMs { get; init; } = 1000;
    public int BudgetPermille { get; init; } = 5;
    public int HashEveryTicks { get; init; } = 200;
    public int DbPoolSize { get; init; } = 50;
    public int ConnsPerInstance { get; init; } = 12;
    /// <summary>Share of served requests that write; these fail while the database is read-only.</summary>
    public int WritePercent { get; init; } = 30;
    public int DiskCapacityUnits { get; init; } = 100000;
    public int DiskStartUsedUnits { get; init; } = 60000;
    public int DiskBaseUnits { get; init; } = 50000;
    public int LogMilliUnitsPerRequest { get; init; } = 14;
    /// <summary>The database leaves read-only once the disk is back at or below this percent.</summary>
    public int DiskReadOnlyClearPercent { get; init; } = 95;
    public int RestartTicks { get; init; } = 10;
    public int ScaleTicks { get; init; } = 20;
    public int LogRotateTicks { get; init; } = 10;
    /// <summary>Share of the log volume that one log rotation removes.</summary>
    public int LogRotateFreesPercent { get; init; } = 80;
    public int DiskAlertPercent { get; init; } = 90;
    public int ErrorAlertPermille { get; init; } = 20;
    public int ConnAlertPercent { get; init; } = 98;
    /// <summary>An alert clears after its condition has been false for this many ticks in a row.</summary>
    public int AlertClearTicks { get; init; } = 20;
    /// <summary>An incident closes after this many ticks in a row without a bad request.</summary>
    public int IncidentQuietTicks { get; init; } = 40;
    public IReadOnlyList<FaultDefinition> Faults { get; init; } =
    [
        new("traffic-spike", District.Network, Modifier.TrafficPercent, 250, 600, null),
        new("disk-filling", District.App, Modifier.LogGrowthPercent, 2000, null, IntentKind.SetLogLevel),
        new("slow-database", District.Data, Modifier.DbBlockedConnsPer100Ticks, 25, null, IntentKind.DbTerminate),
    ];

    /// <summary>The definition with this id; throws <see cref="ArgumentException"/> when there is none.</summary>
    public FaultDefinition Fault(string id)
    {
        foreach (var f in Faults) if (f.Id == id) return f;
        throw new ArgumentException($"Unknown fault id '{id}'.", nameof(id));
    }

    /// <summary>Feeds every property, in declaration order, into a <see cref="StateHasher"/>.</summary>
    public ulong Hash()
    {
        var h = new StateHasher();
        h.Add(TicksPerGameMinute);
        h.Add(ShiftGameMinutes);
        h.Add(BaseTrafficPerTick);
        h.Add(HourShapePercent.Count);
        foreach (var p in HourShapePercent) h.Add(p);
        h.Add(ApiInstancesStart);
        h.Add(ApiCapacityPerInstance);
        h.Add(MaxApiInstances);
        h.Add(ApiTimeoutTicks);
        h.Add(BaseLatencyMs);
        h.Add(SlowThresholdMs);
        h.Add(BudgetPermille);
        h.Add(HashEveryTicks);
        h.Add(DbPoolSize);
        h.Add(ConnsPerInstance);
        h.Add(WritePercent);
        h.Add(DiskCapacityUnits);
        h.Add(DiskStartUsedUnits);
        h.Add(DiskBaseUnits);
        h.Add(LogMilliUnitsPerRequest);
        h.Add(DiskReadOnlyClearPercent);
        h.Add(RestartTicks);
        h.Add(ScaleTicks);
        h.Add(LogRotateTicks);
        h.Add(LogRotateFreesPercent);
        h.Add(DiskAlertPercent);
        h.Add(ErrorAlertPermille);
        h.Add(ConnAlertPercent);
        h.Add(AlertClearTicks);
        h.Add(IncidentQuietTicks);
        h.Add(Faults.Count);
        foreach (var f in Faults)
        {
            h.Add(f.Id);
            h.Add((int)f.District);
            h.Add((int)f.Modifier);
            h.Add(f.Value);
            h.Add(f.DurationTicks.HasValue);
            h.Add(f.DurationTicks ?? 0);
            h.Add(f.EndedBy.HasValue);
            h.Add((int)(f.EndedBy ?? 0));
        }
        return h.Value;
    }
}
