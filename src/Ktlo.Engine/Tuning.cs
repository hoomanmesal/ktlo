namespace Ktlo.Engine;

/// <summary>Every number the engine uses. Replays record <see cref="Hash"/> so a retune is detected.</summary>
public sealed record Tuning
{
    public static Tuning Default { get; } = new();

    public int TicksPerGameMinute { get; init; } = 20;
    public int ShiftGameMinutes { get; init; } = 360;
    public int BaseTrafficPerTick { get; init; } = 100;
    /// <summary>Traffic per game hour, in percent of <see cref="BaseTrafficPerTick"/>. One entry per hour of the shift.</summary>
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
        return h.Value;
    }
}
