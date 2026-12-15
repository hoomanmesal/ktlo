using Ktlo.Engine;

/// <summary>The numbers every unit test relies on. Retuning Tuning.Default does not change these.</summary>
static class TestTuning
{
    public static Tuning Fixed { get; } = new()
    {
        TicksPerGameMinute = 20,
        ShiftGameMinutes = 360,
        BaseTrafficPerTick = 100,
        HourShapePercent = [100, 80, 60, 60, 80, 120],
        ApiInstancesStart = 3,
        ApiCapacityPerInstance = 50,
        MaxApiInstances = 8,
        ApiTimeoutTicks = 30,
        BaseLatencyMs = 80,
        SlowThresholdMs = 1000,
        BudgetPermille = 5,
        HashEveryTicks = 200,
        DbPoolSize = 50,
        ConnsPerInstance = 12,
        WritePercent = 30,
        DiskCapacityUnits = 100000,
        DiskStartUsedUnits = 60000,
        DiskBaseUnits = 50000,
        LogMilliUnitsPerRequest = 14,
        DiskReadOnlyClearPercent = 95,
    };
}
