namespace Ktlo.Engine;

/// <summary>What one seat sees. Parts a seat cannot see are null.</summary>
public sealed record SeatView(int Tick, string Clock, GameStatus Status, int UptimePermyriad, long BudgetLeft,
    IReadOnlyList<AlertView> Alerts, ApiView? Api, DbView? Db, DiskView? Disk, TrafficView? Traffic);

public sealed record ApiView(int InstancesUp, int InstancesTotal, int Queue, int LatencyMs, int ErrorPermille, LogLevel LogLevel);

public sealed record TrafficView(int RequestsPerTick);

public sealed record AlertView(AlertKind Kind, District District, int Value, int SinceTick);

public sealed record DbView(int PoolSize, int ConnsInUse, bool ReadOnly);

public sealed record DiskView(int UsedPercent);
