namespace Ktlo.Engine;

public enum GameStatus { Running, Won, Lost }
public enum District { Overview, App, Data, Network }
public enum Role { All, App, Data, Network, Runbook }
public enum Visibility { Truth, Everyone, DistrictOnly, SeatOnly }
public enum Modifier { TrafficPercent, LogGrowthPercent, DbBlockedConnsPer100Ticks }
public enum AlertKind { ApiLatencyHigh, ErrorRateHigh, DiskAlmostFull, DbConnectionsHigh }
public enum LogLevel { Info, Debug }
public enum IntentKind { Help, Status, DiskFree, DiskUsage, Top, TailLog, DbActivity,
                         DbTerminate, LogRotate, SetLogLevel, Restart, Scale }
