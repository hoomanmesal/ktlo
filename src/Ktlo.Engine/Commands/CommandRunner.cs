namespace Ktlo.Engine;

/// <summary>An accepted action that takes time. <see cref="Number"/> is the target count of a scale.</summary>
internal sealed record RunningAction(IntentKind Kind, int Seat, District District, int DoneTick, int Number);

/// <summary>Applies submitted commands, one <see cref="CommandResult"/> per input, and finishes the actions that take time.</summary>
internal static class CommandRunner
{
    /// <summary>Finishes every action due this tick, in the order they were started.</summary>
    public static void CompleteDue(World w, Tuning t, List<GameEvent> events)
    {
        for (int i = 0; i < w.RunningActions.Count;)
        {
            var action = w.RunningActions[i];
            if (action.DoneTick > w.Tick) { i++; continue; }
            w.RunningActions.RemoveAt(i);
            long id = w.NextEventId++;
            Mark(w, action.Kind, id);
            events.Add(new ActionCompleted(action.Kind, Complete(w, t, action))
            {
                Id = id, Tick = w.Tick, Visibility = Visibility.Everyone, District = action.District, Seat = action.Seat,
            });
        }
    }

    /// <summary>Applies the inputs submitted since the last tick, in seat order, then in the order submitted.</summary>
    public static void ApplyPending(World w, Tuning t, IReadOnlyList<Role> seats, List<GameEvent> events)
    {
        for (int seat = 0; seat < seats.Count; seat++)
            foreach (var p in w.Pending)
                if (p.Seat == seat) Apply(w, t, seat, seats[seat], p.Text, events);
        w.Pending.Clear();
    }

    private static void Apply(World w, Tuning t, int seat, Role role, string text, List<GameEvent> events)
    {
        var (intent, hint) = CommandParser.Parse(text);
        var (accepted, output) = intent is null ? (false, [hint!]) : intent.ReadsOnly ? Read(w, t, role, intent) : Act(w, t, seat, intent);
        long id = w.NextEventId++;
        events.Add(new CommandResult(text, accepted, output)
        {
            Id = id, Tick = w.Tick, Visibility = Visibility.SeatOnly, District = intent?.District ?? District.Overview, Seat = seat,
        });

        if (!accepted || intent is null) return;
        bool endsBlocker = intent.Kind == IntentKind.DbTerminate && intent.Number == w.DbBlockerPid;
        // Scale and logrotate change nothing until they complete; a restart takes an instance down at once.
        if (intent.Kind is IntentKind.SetLogLevel or IntentKind.Restart || endsBlocker) Mark(w, intent.Kind, id);

        // After the answer, so the answer comes first in the event list.
        if (intent is { Kind: IntentKind.SetLogLevel, Level: LogLevel.Info })
            FaultStep.EndByCommand(w, IntentKind.SetLogLevel, Modifier.LogGrowthPercent, id, events);
        if (endsBlocker)
            FaultStep.EndByCommand(w, IntentKind.DbTerminate, Modifier.DbBlockedConnsPer100Ticks, id, events);
    }

    /// <summary>Answers a read-only command, or names the role to ask when this one cannot see the district.</summary>
    private static (bool Accepted, IReadOnlyList<string> Output) Read(World w, Tuning t, Role role, Intent intent)
    {
        if (Fog.Sees(role, intent.District)) return (true, Output.For(intent, w, t));
        var (command, thing) = intent.Kind switch
        {
            IntentKind.DiskFree => ("df", "disk"),
            IntentKind.DiskUsage => ("du", "disk"),
            IntentKind.DbActivity => ("select", "database"),
            IntentKind.Top => ("top", "api"),
            IntentKind.TailLog => ("tail", "api"),
            _ => throw new ArgumentException($"{intent.Kind} does not read a district.", nameof(intent)),
        };
        return (false, [$"{command}: permission denied: {thing} belongs to the {intent.District} role"]);
    }

    /// <summary>Makes an event the latest cause for the components its action changes.</summary>
    private static void Mark(World w, IntentKind kind, long eventId)
    {
        switch (kind)
        {
            case IntentKind.Scale or IntentKind.Restart:
                Signals.Mark(w, Component.Api, eventId);
                Signals.Mark(w, Component.Db, eventId);
                break;
            case IntentKind.LogRotate or IntentKind.SetLogLevel:
                Signals.Mark(w, Component.Disk, eventId);
                break;
            case IntentKind.DbTerminate:
                Signals.Mark(w, Component.Db, eventId);
                break;
        }
    }

    private static (bool Accepted, IReadOnlyList<string> Output) Act(World w, Tuning t, int seat, Intent intent)
    {
        int number = intent.Number ?? 0;
        switch (intent.Kind)
        {
            case IntentKind.Scale:
                if (number < 1 || number > t.MaxApiInstances) return (false, [$"scale: api needs between 1 and {t.MaxApiInstances} instances"]);
                return TryStart(w, seat, intent, t.ScaleTicks) ? (true, [$"scaling api to {number}..."]) : InProgress("scale");

            case IntentKind.Restart:
                if (!TryStart(w, seat, intent, t.RestartTicks)) return InProgress("restart");
                w.ApiDropped += w.ApiQueue;
                w.ApiQueue = 0;
                w.ApiInstancesUp = Math.Max(0, w.ApiInstancesUp - 1);
                return (true, ["restarting api..."]);

            case IntentKind.LogRotate:
                return TryStart(w, seat, intent, t.LogRotateTicks) ? (true, ["rotating logs..."]) : InProgress("logrotate");

            case IntentKind.SetLogLevel:
                w.ApiLogLevel = intent.Level!.Value;
                return (true, [$"api log level set to {(w.ApiLogLevel == LogLevel.Debug ? "debug" : "info")}"]);

            case IntentKind.DbTerminate:
                return (true, number == w.DbBlockerPid
                    ? TerminateTable("t")
                    : [$"WARNING:  PID {number} is not a PostgreSQL server process", .. TerminateTable("f")]);

            default:
                throw new ArgumentException($"{intent.Kind} is not an action.", nameof(intent));
        }
    }

    private static string[] TerminateTable(string result) =>
        [" pg_terminate_backend ", "----------------------", $" {result}", "(1 row)"];

    /// <summary>Starts a timed action, unless one of the same kind is still running.</summary>
    private static bool TryStart(World w, int seat, Intent intent, int ticks)
    {
        foreach (var a in w.RunningActions) if (a.Kind == intent.Kind) return false;
        w.RunningActions.Add(new RunningAction(intent.Kind, seat, intent.District, w.Tick + ticks, intent.Number ?? 0));
        return true;
    }

    private static (bool, IReadOnlyList<string>) InProgress(string command) => (false, [$"{command}: already in progress"]);

    /// <summary>Applies the effect of a finished action and returns its summary.</summary>
    private static string Complete(World w, Tuning t, RunningAction action)
    {
        switch (action.Kind)
        {
            case IntentKind.Scale:
                w.ApiInstancesTotal = action.Number;
                w.ApiInstancesUp = action.Number;
                return $"api scaled to {action.Number}";

            case IntentKind.Restart:
                w.ApiInstancesUp = Math.Min(w.ApiInstancesTotal, w.ApiInstancesUp + 1);
                return "api restarted";

            default: // LogRotate, the only other action that takes time
                long logMilli = Math.Max(0, w.DiskMilli - (long)t.DiskBaseUnits * 1000);
                w.DiskMilli -= logMilli * t.LogRotateFreesPercent / 100;
                return "logs rotated";
        }
    }
}
