namespace Ktlo.Engine;

/// <summary>The per-tick flow model: traffic into the api, and the budget it burns.</summary>
internal static class Flow
{
    public static int Hour(int tick, Tuning t) => Math.Min(5, tick / t.TicksPerGameMinute / 60);

    public static int Arrivals(int tick, Tuning t, int trafficPercent) =>
        t.BaseTrafficPerTick * t.HourShapePercent[Hour(tick, t)] / 100 * trafficPercent / 100;

    /// <summary>Budget at start: the given share of every request the shift expects at normal traffic.</summary>
    public static long StartingBudget(Tuning t)
    {
        long expected = 0;
        int shiftTicks = t.ShiftGameMinutes * t.TicksPerGameMinute;
        for (int tick = 1; tick <= shiftTicks; tick++) expected += Arrivals(tick, t, 100);
        return expected * t.BudgetPermille / 1000;
    }

    public static void ApiStep(World w, Tuning t)
    {
        const int trafficPercent = 100;
        int arrivals = Arrivals(w.Tick, t, trafficPercent);
        w.ApiQueue += arrivals;
        int capacity = w.ApiInstancesUp * t.ApiCapacityPerInstance;
        int admitted = Math.Min(w.ApiQueue, capacity); w.ApiQueue -= admitted;
        int overflow = Math.Max(0, w.ApiQueue - capacity * t.ApiTimeoutTicks); w.ApiQueue -= overflow;
        int failed = overflow;
        int ok = admitted;
        int latencyMs = t.BaseLatencyMs + (capacity == 0 ? t.ApiTimeoutTicks * 100 : w.ApiQueue * 100 / capacity);
        int bad = failed + (latencyMs > t.SlowThresholdMs ? ok : 0);
        w.Total += arrivals; w.TotalBad += bad; w.BudgetLeft -= bad;

        w.Arrivals = arrivals;
        w.ApiFailed = failed;
        w.ApiLatencyMs = latencyMs;
    }
}
