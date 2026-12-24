using System.Text.RegularExpressions;
using Ktlo.Engine;
using static TestGames;

public class CommandOutputTests
{
    static IReadOnlyList<string> Ask(Game g, string cmd)
    {
        g.Submit(0, cmd); var r = Result(g.Step(), 0);
        Assert.True(r.Accepted); return r.Output;
    }

    static string Collapse(string line) => Regex.Replace(line, " +", " ");

    [Fact] public void Df_shows_the_disk_in_whole_gigabytes() => Assert.Equal(
        ["Filesystem      Size  Used Avail Use% Mounted on",
         "/dev/sda1       100G   60G   40G  60% /var"], Ask(Solo(), "df -h"));

    [Fact] public void Du_lists_the_log_volume_first() => Assert.Equal(
        ["10G\t/var/log/api.log", "120M\t/var/log/postgresql", "4.0K\t/var/log/syslog"], Ask(Solo(), "du -sh /var/log/*"));

    [Theory]
    [InlineData(59999, "9.9G")]
    [InlineData(59800, "9.8G")]
    [InlineData(51000, "1.0G")]
    [InlineData(50999, "999M")]
    [InlineData(50500, "500M")]
    [InlineData(40000, "0M")]
    public void Du_picks_the_unit_by_size(int usedUnits, string size) =>
        Assert.Equal($"{size}\t/var/log/api.log", Ask(Solo(TestTuning.Fixed with { DiskStartUsedUnits = usedUnits }), "du -sh /var/log/*")[0]);

    [Fact] public void Pg_stat_activity_on_a_healthy_database_has_two_active_rows()
    {
        var o = Ask(Solo(), "select * from pg_stat_activity;");
        Assert.Equal(" pid | state | wait_event_type | query", Collapse(o[0])); Assert.Matches(@"^-+\+-+\+-+\+-+$", o[1]);
        Assert.Equal(2, o.Count(l => l.Contains("| active"))); Assert.Equal("(2 rows)", o[^1]); Assert.Equal(5, o.Count);
    }

    [Fact] public void Pg_stat_activity_shows_the_blocker_then_five_waiting_rows_and_counts_all()
    {   // 25 per 100 ticks: 20 connections held after 80 ticks
        var g = With(new ScheduledFault("slow-database", 1)); Run(g, 80); var o = Ask(g, "select * from pg_stat_activity;");
        Assert.Matches(@"^ \d{4} \| idle in transaction \| Client +\| update orders set status = 'paid' where id = 88213;$", o[2]);
        Assert.All(o.Skip(3).Take(5), l => Assert.Matches(@"^ +\d+ \| active +\| Lock +\| update orders set ", l));
        Assert.Equal("(21 rows)", o[^1]); Assert.Equal(9, o.Count);
        Assert.Single(o.Take(8).Select(l => l.IndexOfAny(['|', '+'])).Distinct());
    }

    [Fact] public void Pg_stat_activity_with_only_the_blocker_says_one_row()
    {
        var g = With(new ScheduledFault("slow-database", 1)); g.Step();
        Assert.Equal("(1 row)", Ask(g, "select * from pg_stat_activity;")[^1]);
    }

    [Fact] public void Top_has_a_row_per_instance_and_one_for_postgres()
    {   // 100 requests on 150 capacity; 36 of 50 connections
        var g = Solo(); g.Step(); var o = Ask(g, "top");
        Assert.StartsWith("top - 00:00", o[0]); Assert.Equal("PID USER %CPU %MEM COMMAND", Collapse(o[1]).Trim());
        Assert.Equal(["api-1", "api-2", "api-3", "postgres"], o.Skip(2).Select(l => l.Split(' ')[^1]));
        Assert.Equal(["66", "66", "66", "72"], o.Skip(2).Select(l => Collapse(l).Trim().Split(' ')[2]));
    }

    [Fact] public void Top_lists_only_instances_that_are_up()
    {
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 1 }); g.Submit(0, "restart api"); g.Step();
        Assert.Equal("postgres", Assert.Single(Ask(g, "top").Skip(2)).Split(' ')[^1]);
    }

    [Fact] public void Tail_on_a_healthy_api_is_one_info_line() =>
        Assert.Equal(["00:00 INFO GET /orders 200 80ms"], Ask(Solo(), "tail /var/log/api.log"));

    [Fact] public void Tail_reports_connection_failures()
    {
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 5 }); g.Step();
        Assert.Equal(["00:00 ERROR db: FATAL: sorry, too many clients already"], Ask(g, "tail /var/log/api.log"));
    }

    [Fact] public void Tail_reports_a_read_only_database()
    {
        var g = Solo(TestTuning.Fixed with { DiskStartUsedUnits = 100000 }); Run(g, 2);
        Assert.Equal(["00:00 ERROR db: cannot execute INSERT in a read-only transaction"], Ask(g, "tail /var/log/api.log"));
    }

    [Fact] public void Tail_reports_timeouts()
    {
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 1, ApiTimeoutTicks = 1 }); Run(g, 2);
        Assert.Equal(["00:00 WARN request timed out after 100ms"], Ask(g, "tail /var/log/api.log"));
    }

    [Fact] public void Tail_shows_debug_lines_while_the_log_level_is_debug()
    {
        var g = With(new ScheduledFault("disk-filling", 1)); Run(g, 20);
        Assert.Equal(["00:01 DEBUG orders: cache lookup key=order:88213"], Ask(g, "tail /var/log/api.log"));
    }

    [Fact] public void Tail_keeps_the_newest_lines()
    {
        var g = With(TestTuning.Fixed with { ApiInstancesStart = 5 }, new ScheduledFault("disk-filling", 1)); g.Step();
        Assert.Equal(["ERROR", "DEBUG"], Ask(g, "tail -f /var/log/api.log").Select(l => l.Split(' ')[1]));
        Assert.Equal(["DEBUG"], Ask(g, "tail -n 1 /var/log/api.log").Select(l => l.Split(' ')[1]));
    }

    [Fact] public void Status_shows_clock_uptime_budget_and_alerts()
    {   // tick 1 fails 17 of 100 requests and fills the pool: two alerts
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 5 }); g.Step();
        Assert.Equal(["time    00:00", "uptime  83.00%", "budget  2983 requests left", "alerts  2"], Ask(g, "status"));
    }

    [Fact] public void Help_lists_a_working_pattern_for_every_command()
    {
        var kinds = Ask(Solo(), "help").Select(l => CommandParser.Parse(Regex.Replace(l, @" \[.*?\]", "")
            .Replace("<service>", "api").Replace("<info|debug>", "info").Replace("<count>", "4").Replace("<pid>", "1")).Intent!.Kind);
        Assert.Equal(Enum.GetValues<IntentKind>(), kinds);
    }
}
