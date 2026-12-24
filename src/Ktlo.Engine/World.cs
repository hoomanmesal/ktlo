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
}
