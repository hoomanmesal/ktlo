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
        RestartTicks = 10,
        ScaleTicks = 20,
        LogRotateTicks = 10,
        LogRotateFreesPercent = 80,
        DiskAlertPercent = 90,
        ErrorAlertPermille = 20,
        ConnAlertPercent = 98,
        AlertClearTicks = 20,
        IncidentQuietTicks = 40,
        Faults =
        [
            new("traffic-spike", District.Network, Modifier.TrafficPercent, 250, 600, null),
            new("disk-filling", District.App, Modifier.LogGrowthPercent, 2000, null, IntentKind.SetLogLevel),
            new("slow-database", District.Data, Modifier.DbBlockedConnsPer100Ticks, 25, null, IntentKind.DbTerminate),
        ],
    };
}
