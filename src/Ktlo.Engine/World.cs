namespace Ktlo.Engine;

/// <summary>The mutable state of one shift.</summary>
internal sealed class World
{
    public int Tick;
    public GameStatus Status = GameStatus.Running;
    public long NextEventId = 1;
    public required Rng Rng;

    // Faults active now, with the tick each started, and the modifier totals the flow step reads.
    public readonly List<(FaultDefinition Def, int StartTick)> ActiveFaults = [];
    public int TrafficPercent = 100;
    public int LogGrowthPercent = 100;
    public int BlockedCounter;
    public int HeldConns;
    public int? DbBlockerPid;

    // Traffic and api, as of the last tick.
    public int Arrivals;
    public int ApiInstancesUp;
    public int ApiInstancesTotal;
    public int ApiQueue;
    public int ApiLatencyMs;
    public int ApiHandled;
    public int ApiFailed;
    public int ApiAdmitted;
    public int ApiConnFailed;
    public int ApiWriteFailed;
    public int ApiTimedOut;
    public int TickBad;
    public int ApiDropped; // by a restart since the last flow step, which counts them and sets this back to 0
    public LogLevel ApiLogLevel = LogLevel.Info;

    // Database and disk.
    public int DbConnsInUse;
    public bool DbReadOnly;
    public bool ReadOnlyReported; // the value the last DbReadOnlyChanged gave
    public long DiskMilli;

    // Error budget.
    public long Total;
    public long TotalBad;
    public long BudgetLeft;

    // Per Component, the id of the last event worth blaming and the tick it was set.
    public readonly long?[] Markers = new long?[4];
    public readonly int[] MarkerTicks = new int[4];

    // Alerts active now, in the order they were raised.
    public readonly List<ActiveAlert> Alerts = [];

    public int IncidentCount;
    public OpenIncident? Incident;

    // Commands submitted since the last tick, in submission order.
    public readonly List<(int Seat, string Text)> Pending = [];

    // Accepted actions that have not finished yet, in the order they were started.
    public readonly List<RunningAction> RunningActions = [];

    /// <summary>
    /// Every field above, in a fixed order. <see cref="Pending"/> is left out: it is input still to be applied, and always empty after a step.
    /// </summary>
    public ulong Hash()
    {
        var h = new StateHasher();
        h.Add(Tick);
        h.Add((int)Status);
        h.Add(BudgetLeft);
        h.Add(Total);
        h.Add(TotalBad);

        h.Add(Arrivals);
        h.Add(ApiInstancesUp);
        h.Add(ApiInstancesTotal);
        h.Add(ApiQueue);
        h.Add(ApiLatencyMs);
        h.Add(ApiHandled);
        h.Add(ApiFailed);
        h.Add(ApiAdmitted);
        h.Add(ApiConnFailed);
        h.Add(ApiWriteFailed);
        h.Add(ApiTimedOut);
        h.Add(TickBad);
        h.Add(ApiDropped);
        h.Add(DbConnsInUse);
        h.Add(DbReadOnly);
        h.Add(ReadOnlyReported);
        h.Add(DiskMilli);
        h.Add((int)ApiLogLevel);

        h.Add(ActiveFaults.Count);
        foreach (var (def, startTick) in ActiveFaults)
        {
            h.Add(def.Id);
            h.Add(startTick);
        }
        h.Add(TrafficPercent);
        h.Add(LogGrowthPercent);
        h.Add(BlockedCounter);
        h.Add(HeldConns);
        AddOptional(ref h, DbBlockerPid);

        h.Add(RunningActions.Count);
        foreach (var a in RunningActions)
        {
            h.Add((int)a.Kind);
            h.Add(a.Seat);
            h.Add((int)a.District);
            h.Add(a.DoneTick);
            h.Add(a.Number);
        }

        h.Add(Alerts.Count);
        foreach (var a in Alerts)
        {
            h.Add((int)a.Kind);
            h.Add(a.RaisedId);
            h.Add(a.Value);
            h.Add(a.SinceTick);
            h.Add(a.QuietTicks);
            h.Add((int)a.Source);
            AddOptional(ref h, a.EndedById);
        }

        h.Add(IncidentCount);
        h.Add(Incident is not null);
        if (Incident is { } open)
        {
            h.Add(open.OpenedTick);
            h.Add(open.LastBadTick);
            h.Add(open.BadRequests);
            h.Add((int)open.Source);
            AddOptional(ref h, open.EndedById);
        }

        foreach (var m in Markers) AddOptional(ref h, m);
        foreach (var tick in MarkerTicks) h.Add(tick);
        h.Add(NextEventId);
        h.Add(Rng.State);
        return h.Value;
    }

    private static void AddOptional(ref StateHasher h, long? v)
    {
        h.Add(v.HasValue);
        h.Add(v ?? 0);
    }
}
