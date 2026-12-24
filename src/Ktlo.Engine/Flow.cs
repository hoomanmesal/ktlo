namespace Ktlo.Engine;

/// <summary>The per-tick flow model: traffic into the api and db, logs onto the disk, and the budget it burns.</summary>
internal static class Flow
{
    public static int Hour(int tick, Tuning t) => Math.Min(t.HourShapePercent.Count - 1, tick / t.TicksPerGameMinute / 60);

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
        int arrivals = Arrivals(w.Tick, t, w.TrafficPercent);
        w.ApiQueue += arrivals;
        int capacity = w.ApiInstancesUp * t.ApiCapacityPerInstance;
        int admitted = Math.Min(w.ApiQueue, capacity); w.ApiQueue -= admitted;
        int overflow = Math.Max(0, w.ApiQueue - capacity * t.ApiTimeoutTicks); w.ApiQueue -= overflow;
        int dropped = w.ApiDropped; w.ApiDropped = 0;
        int failed = overflow + dropped;
        int ok = DbAndDiskStep(w, t, admitted, ref failed);
        int latencyMs = t.BaseLatencyMs + (capacity == 0 ? t.ApiTimeoutTicks * 100 : w.ApiQueue * 100 / capacity);
        int bad = failed + (latencyMs > t.SlowThresholdMs ? ok : 0);
        w.Total += arrivals; w.TotalBad += bad; w.BudgetLeft -= bad;

        w.Arrivals = arrivals;
        w.ApiHandled = admitted + overflow + dropped;
        w.ApiFailed = failed;
        w.ApiAdmitted = admitted;
        w.ApiTimedOut = overflow;
        w.ApiLatencyMs = latencyMs;
        w.TickBad = bad;
    }

    /// <summary>
    /// Admitted requests need a db connection; those without one fail. Writes fail while the db is read-only.
    /// Every request logs to disk; a full disk turns the db read-only from the next tick. Returns the requests served.
    /// </summary>
    private static int DbAndDiskStep(World w, Tuning t, int admitted, ref int failed)
    {
        int heldConns = w.HeldConns;
        int connDemand = w.ApiInstancesUp * t.ConnsPerInstance;
        int connAvail = Math.Max(0, t.DbPoolSize - heldConns);
        int connsGranted = Math.Min(connDemand, connAvail);
        w.DbConnsInUse = Math.Min(t.DbPoolSize, connsGranted + heldConns);
        int dbOk = connDemand == 0 ? 0 : admitted * connsGranted / connDemand;
        w.ApiConnFailed = admitted - dbOk;
        failed += w.ApiConnFailed;
        int writeFail = w.DbReadOnly ? dbOk * t.WritePercent / 100 : 0;
        w.ApiWriteFailed = writeFail;
        failed += writeFail;
        int ok = dbOk - writeFail;

        long capacityMilli = (long)t.DiskCapacityUnits * 1000;
        w.DiskMilli += (long)(ok + failed) * t.LogMilliUnitsPerRequest * w.LogGrowthPercent / 100;
        w.DiskMilli = Math.Min(w.DiskMilli, capacityMilli);
        if (w.DiskMilli >= capacityMilli) w.DbReadOnly = true;
        if (w.DbReadOnly && w.DiskMilli <= (long)t.DiskCapacityUnits * 10 * t.DiskReadOnlyClearPercent) w.DbReadOnly = false;
        return ok;
    }

    /// <summary>Failures over requests handled in the last tick, in permille.</summary>
    public static int ErrorPermille(World w) => w.ApiHandled == 0 ? 0 : w.ApiFailed * 1000 / w.ApiHandled;

    public static int DiskUsedPercent(World w, Tuning t) => (int)(w.DiskMilli / ((long)t.DiskCapacityUnits * 10));
}
