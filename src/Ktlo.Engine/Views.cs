namespace Ktlo.Engine;

/// <summary>What one seat sees. Parts a seat cannot see are null.</summary>
public sealed record SeatView(int Tick, string Clock, GameStatus Status, int UptimePermyriad, long BudgetLeft,
    IReadOnlyList<AlertView> Alerts, ApiView? Api, DbView? Db, DiskView? Disk, TrafficView? Traffic);

public sealed record ApiView(int InstancesUp, int InstancesTotal, int Queue, int LatencyMs, int ErrorPermille, LogLevel LogLevel);

public sealed record TrafficView(int RequestsPerTick);

public sealed record AlertView(AlertKind Kind, District District, int Value, int SinceTick);

public sealed record DbView(int PoolSize, int ConnsInUse, bool ReadOnly);

public sealed record DiskView(int UsedPercent);

/// <summary>What a role may see. It never limits which actions a seat can run.</summary>
internal static class Fog
{
    public static bool Sees(Role role, District district) => district switch
    {
        District.Overview => true,
        District.App => role is Role.All or Role.App,
        District.Data => role is Role.All or Role.Data,
        District.Network => role is Role.All or Role.Network,
        _ => false,
    };

    public static bool Shows(GameEvent e, int seat, Role role) => e.Visibility switch
    {
        Visibility.Everyone => true,
        Visibility.DistrictOnly => Sees(role, e.District),
        Visibility.SeatOnly => e.Seat == seat,
        _ => false, // Truth
    };
}
