namespace Ktlo.Engine;

/// <summary>What the read-only commands print, in the format of the real tools. Disk units are megabytes.</summary>
internal static class Output
{
    private const int MaxWaitingRows = 5;

    private static readonly string[] HelpLines =
    [
        "help",
        "status",
        "df [-h]",
        "du -sh /var/log/*",
        "top",
        "tail [-f] [-n <lines>] /var/log/api.log",
        "select * from pg_stat_activity;",
        "select pg_terminate_backend(<pid>);",
        "logrotate [-f /etc/logrotate.conf]",
        "loglevel <service> <info|debug>",
        "restart <service>",
        "scale <service> <count>",
    ];

    public static IReadOnlyList<string> For(Intent intent, World w, Tuning t) => intent.Kind switch
    {
        IntentKind.Help => HelpLines,
        IntentKind.Status => Status(w, t),
        IntentKind.DiskFree => DiskFree(w, t),
        IntentKind.DiskUsage => DiskUsage(w, t),
        IntentKind.Top => Top(w, t),
        IntentKind.TailLog => TailLog(w, t, intent.Number),
        IntentKind.DbActivity => DbActivity(w),
        _ => throw new ArgumentException($"{intent.Kind} is not a read-only command.", nameof(intent)),
    };

    private static string[] Status(World w, Tuning t)
    {
        int uptime = Game.UptimePermyriad(w);
        return
        [
            $"time    {Game.Clock(w, t)}",
            $"uptime  {uptime / 100}.{uptime % 100:D2}%",
            $"budget  {w.BudgetLeft} requests left",
            "alerts  0", // the engine has no alerts yet
        ];
    }

    private static string[] DiskFree(World w, Tuning t)
    {
        long size = t.DiskCapacityUnits / 1000, used = w.DiskMilli / 1_000_000;
        return
        [
            Row("Filesystem", "Size", "Used", "Avail", "Use%", "Mounted on"),
            Row("/dev/sda1", $"{size}G", $"{used}G", $"{size - used}G", $"{Flow.DiskUsedPercent(w, t)}%", "/var"),
        ];

        static string Row(string fs, string size, string used, string avail, string use, string mount) =>
            $"{fs,-14} {size,5} {used,5} {avail,5} {use,4} {mount}";
    }

    private static string[] DiskUsage(World w, Tuning t)
    {
        long log = Math.Max(0, w.DiskMilli / 1000 - t.DiskBaseUnits);
        string size = log < 1000 ? $"{log}M" : log < 10000 ? $"{log / 1000}.{log % 1000 / 100}G" : $"{log / 1000}G";
        return [$"{size}\t/var/log/api.log", "120M\t/var/log/postgresql", "4.0K\t/var/log/syslog"];
    }

    private static List<string> Top(World w, Tuning t)
    {
        int capacity = w.ApiInstancesUp * t.ApiCapacityPerInstance;
        // The admitted count is from the last tick; an instance that went down since can make it exceed the capacity.
        int apiCpu = capacity == 0 ? 0 : Math.Min(100, w.ApiAdmitted * 100 / capacity);
        int dbCpu = t.DbPoolSize == 0 ? 0 : w.DbConnsInUse * 100 / t.DbPoolSize;
        var lines = new List<string> { $"top - {Game.Clock(w, t)} up 42 days, 1 user", Row("PID", "USER", "%CPU", "%MEM", "COMMAND") };
        for (int i = 1; i <= w.ApiInstancesUp; i++) lines.Add(Row($"{2100 + i}", "api", $"{apiCpu}", "6.2", $"api-{i}"));
        lines.Add(Row("812", "postgres", $"{dbCpu}", "24.8", "postgres"));
        return lines;

        static string Row(string pid, string user, string cpu, string mem, string command) => $"{pid,5} {user,-9} {cpu,4} {mem,4} {command}";
    }

    /// <summary>One line per condition true in the last tick, newest last; <paramref name="count"/> keeps only the last ones.</summary>
    private static List<string> TailLog(World w, Tuning t, int? count)
    {
        var lines = new List<string>();
        if (w.ApiConnFailed > 0) lines.Add("ERROR db: FATAL: sorry, too many clients already");
        if (w.DbReadOnly) lines.Add("ERROR db: cannot execute INSERT in a read-only transaction");
        if (w.ApiTimedOut > 0) lines.Add($"WARN request timed out after {t.ApiTimeoutTicks * 100}ms");
        if (w.ApiLogLevel == LogLevel.Debug) lines.Add("DEBUG orders: cache lookup key=order:88213");
        if (lines.Count == 0) lines.Add($"INFO GET /orders 200 {w.ApiLatencyMs}ms");

        if (count < lines.Count) lines.RemoveRange(0, lines.Count - count.Value);
        string clock = Game.Clock(w, t);
        return lines.ConvertAll(l => $"{clock} {l}");
    }

    private static List<string> DbActivity(World w)
    {
        List<string[]> rows;
        int total;
        if (w.DbBlockerPid is int blocker)
        {
            rows = [[$"{blocker}", "idle in transaction", "Client", "update orders set status = 'paid' where id = 88213;"]];
            for (int i = 0; i < Math.Min(MaxWaitingRows, w.HeldConns); i++)
                rows.Add([$"{641 + i}", "active", "Lock", "update orders set status = 'shipped' where id = 88213;"]);
            total = 1 + w.HeldConns;
        }
        else
        {
            rows =
            [
                ["641", "active", "", "select id, status from orders where id = 88190;"],
                ["642", "active", "", "insert into orders (customer_id, total) values (5127, 1840);"],
            ];
            total = rows.Count;
        }
        return Table(["pid", "state", "wait_event_type", "query"], rows, total);
    }

    /// <summary>A psql table: centred headers, a dashed rule, the first column right-aligned, and a row count.</summary>
    private static List<string> Table(string[] headers, List<string[]> rows, int total)
    {
        var widths = new int[headers.Length];
        for (int c = 0; c < headers.Length; c++)
        {
            widths[c] = headers[c].Length;
            foreach (var row in rows) widths[c] = Math.Max(widths[c], row[c].Length);
        }

        var lines = new List<string>
        {
            Line("|", c => $" {headers[c].PadLeft((widths[c] + headers[c].Length) / 2).PadRight(widths[c])} ").TrimEnd(),
            Line("+", c => new string('-', widths[c] + 2)),
        };
        foreach (var row in rows)
            lines.Add(Line("|", c => $" {(c == 0 ? row[c].PadLeft(widths[c]) : row[c].PadRight(widths[c]))} ").TrimEnd());
        lines.Add(total == 1 ? "(1 row)" : $"({total} rows)");
        return lines;

        string Line(string separator, Func<int, string> cell) => string.Join(separator, Enumerable.Range(0, headers.Length).Select(cell));
    }
}
