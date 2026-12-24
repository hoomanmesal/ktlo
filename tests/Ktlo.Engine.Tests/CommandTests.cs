using System.Text.RegularExpressions;
using Ktlo.Engine;
using static TestGames;

public class CommandTests
{
    [Fact] public void Very_long_input_is_answered_not_thrown() { var g = Solo(); g.Submit(0, new string('x', 10_000)); Assert.Equal("Command too long.", Result(g.Step(), 0).Output[0]); }

    [Fact] public void A_seat_that_does_not_exist_is_an_error() => Assert.Throws<ArgumentOutOfRangeException>(() => Solo().Submit(3, "help"));

    [Fact] public void Commands_after_the_shift_ended_are_ignored()
    {
        var g = Solo(TestTuning.Fixed with { ShiftGameMinutes = 1 }); Run(g, 20); g.Submit(0, "help"); Assert.Empty(g.Step());
    }

    [Fact] public void Commands_in_one_tick_apply_in_seat_order()
    {
        var g = Two(); g.Submit(1, "scale api 4"); g.Submit(0, "scale api 2"); var r = g.Step().OfType<CommandResult>().ToList();
        Assert.Equal([0, 1], r.Select(x => x.Seat!.Value)); Assert.True(r[0].Accepted);
        Assert.False(r[1].Accepted); Assert.Equal("scale: already in progress", r[1].Output[0]);
    }

    [Fact] public void Scaling_takes_time()
    {
        var g = Solo(); g.Submit(0, "scale api 4"); g.Step(); Assert.Equal(3, g.View(0).Api!.InstancesTotal);
        var done = Run(g, 20); Assert.Equal(4, g.View(0).Api!.InstancesTotal); Assert.Single(done.OfType<ActionCompleted>());   // applied on tick 1, done on tick 21
    }

    [Fact] public void Scaling_past_the_pool_causes_connection_errors()          // emergent cascade 1
    {
        var g = Solo(); g.Submit(0, "scale api 5"); Run(g, 22); Assert.Equal(170, g.View(0).Api!.ErrorPermille);
    }

    [Fact] public void Restart_takes_an_instance_down_then_brings_it_back()
    {
        var g = Solo(); g.Submit(0, "restart api"); g.Step(); Assert.Equal(2, g.View(0).Api!.InstancesUp);
        Run(g, 10); Assert.Equal(3, g.View(0).Api!.InstancesUp);
    }

    [Fact] public void Logrotate_frees_space_and_clears_read_only()              // emergent cascade 2, fix path
    {   // log volume 50,000 shrinks by 80% to 10,000: 60% used
        var g = Solo(TestTuning.Fixed with { DiskStartUsedUnits = 100000 }); Run(g, 2); Assert.True(g.View(0).Db!.ReadOnly);
        g.Submit(0, "logrotate -f /etc/logrotate.conf"); Run(g, 12);
        Assert.Equal(60, g.View(0).Disk!.UsedPercent); Assert.False(g.View(0).Db!.ReadOnly);
    }

    [Theory] [InlineData("scale api 0")] [InlineData("scale api 9")] [InlineData("scale api -1")]
    public void Out_of_range_scale_is_refused(string cmd)
    {
        var g = Solo(); g.Submit(0, cmd); var r = Result(g.Step(), 0);
        Assert.False(r.Accepted); Assert.Equal("scale: api needs between 1 and 8 instances", r.Output[0]);
    }

    [Fact] public void Terminating_the_blocker_ends_the_slow_database()
    {
        var g = With(new ScheduledFault("slow-database", 1)); Run(g, 80);
        g.Submit(0, "select * from pg_stat_activity;"); var rows = Result(g.Step(), 0).Output;
        var pid = Regex.Match(string.Join('\n', rows), @"^\s*(\d+) \| idle in transaction", RegexOptions.Multiline).Groups[1].Value;
        g.Submit(0, $"select pg_terminate_backend({pid});"); var ev = g.Step();
        Assert.Single(ev.OfType<FaultEnded>()); Assert.Equal(" t", Result(ev, 0).Output[2]); Assert.Equal(36, g.View(0).Db!.ConnsInUse);
    }

    [Fact] public void Terminating_an_unknown_pid_returns_f()
    {
        var g = Solo(); g.Submit(0, "select pg_terminate_backend(1);"); var o = Result(g.Step(), 0).Output;
        Assert.Equal("WARNING:  PID 1 is not a PostgreSQL server process", o[0]); Assert.Contains(" f", o);
    }

    [Fact] public void Setting_the_log_level_to_info_ends_disk_filling()
    {
        var g = With(new ScheduledFault("disk-filling", 1)); Run(g, 5); g.Submit(0, "loglevel api info");
        Assert.Single(g.Step().OfType<FaultEnded>()); Assert.Equal(LogLevel.Info, g.View(0).Api!.LogLevel);
    }

    // Beyond the plan's list

    [Fact] public void Every_input_gets_one_result_in_seat_then_submission_order()
    {
        var g = Two(); var tooLong = new string('x', 300);
        g.Submit(1, "restart db"); g.Submit(0, ""); g.Submit(0, "ls"); g.Submit(1, "help");
        g.Submit(0, tooLong); g.Submit(1, "scale api"); g.Submit(0, "status");
        var r = g.Step().OfType<CommandResult>().ToList();
        Assert.Equal([0, 0, 0, 0, 1, 1, 1], r.Select(x => x.Seat!.Value));
        Assert.Equal(["", "ls", tooLong[..201], "status", "restart db", "help", "scale api"], r.Select(x => x.Input));
        Assert.Equal([false, false, false, true, false, true, false], r.Select(x => x.Accepted));
        Assert.Empty(g.Step().OfType<CommandResult>());
    }

    [Fact] public void A_parse_failure_answers_only_its_seat_with_the_hint()
    {
        var g = Two(); Run(g, 4); g.Submit(1, "restart db"); var r = Result(g.Step(), 1);
        Assert.False(r.Accepted); Assert.Equal(["unknown service `db`. Services: api"], r.Output);
        Assert.Equal(District.Overview, r.District); Assert.Equal(Visibility.SeatOnly, r.Visibility); Assert.Equal(5, r.Tick);
    }

    [Fact] public void A_negative_seat_is_an_error() => Assert.Throws<ArgumentOutOfRangeException>(() => Solo().Submit(-1, "help"));

    [Theory]
    [InlineData("restart api", "restart: already in progress")]
    [InlineData("logrotate", "logrotate: already in progress")]
    [InlineData("scale api 2", "scale: already in progress")]
    public void A_second_action_of_a_running_kind_is_refused(string cmd, string refusal)
    {
        var g = Solo(); g.Submit(0, cmd); Assert.True(Result(g.Step(), 0).Accepted);
        g.Submit(0, cmd); var r = Result(g.Step(), 0);
        Assert.False(r.Accepted); Assert.Equal([refusal], r.Output);
    }

    [Theory]
    [InlineData("restart api", "restarting api...", 10)]
    [InlineData("logrotate", "rotating logs...", 10)]
    [InlineData("scale api 4", "scaling api to 4...", 20)]
    public void An_action_answers_at_once_and_can_run_again_when_done(string cmd, string answer, int ticks)
    {
        var g = Solo(); g.Submit(0, cmd); var first = g.Step();
        Assert.Equal([answer], Result(first, 0).Output); Assert.Empty(first.OfType<ActionCompleted>());
        Assert.Empty(Run(g, ticks - 1).OfType<ActionCompleted>());
        g.Submit(0, cmd); var done = g.Step();
        Assert.Single(done.OfType<ActionCompleted>()); Assert.True(Result(done, 0).Accepted);
    }

    [Fact] public void Different_kinds_run_side_by_side()
    {
        var g = Two(); g.Submit(0, "scale api 4"); g.Submit(1, "restart api"); g.Submit(1, "logrotate");
        Assert.All(g.Step().OfType<CommandResult>(), r => Assert.True(r.Accepted));
    }

    [Theory]
    [InlineData("scale api 4", IntentKind.Scale, District.App)]
    [InlineData("restart api", IntentKind.Restart, District.App)]
    [InlineData("logrotate", IntentKind.LogRotate, District.Data)]
    public void Everyone_sees_who_finished_an_action(string cmd, IntentKind kind, District district)
    {
        var g = Two(); g.Submit(1, cmd); var done = Assert.Single(Run(g, 21).OfType<ActionCompleted>());
        Assert.Equal(kind, done.Kind); Assert.Equal(district, done.District);
        Assert.Equal(1, done.Seat); Assert.Equal(Visibility.Everyone, done.Visibility);
    }

    [Fact] public void A_restart_across_a_scale_down_never_has_more_up_than_exist()
    {   // scale ends on tick 21, the restart on tick 25
        var g = Solo(); g.Submit(0, "scale api 2"); Run(g, 14); g.Submit(0, "restart api");
        for (int i = 0; i < 15; i++) { g.Step(); var api = g.View(0).Api!; Assert.True(api.InstancesUp <= api.InstancesTotal); }
        Assert.Equal(2, g.View(0).Api!.InstancesUp); Assert.Equal(2, g.View(0).Api!.InstancesTotal);
    }

    [Fact] public void Restart_drops_the_queue_as_failed_and_handled_requests()
    {   // 5 ticks queue 250; the restart drops them, then 25 of 100 new ones are served: 250 / 275 failed
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 2, ApiCapacityPerInstance = 25 }); Run(g, 5);
        g.Submit(0, "restart api"); g.Step(); var v = g.View(0);
        Assert.Equal(909, v.Api!.ErrorPermille); Assert.Equal(75, v.Api.Queue); Assert.Equal(1, v.Api.InstancesUp); Assert.Equal(2750, v.BudgetLeft);
        g.Step(); Assert.Equal(0, g.View(0).Api!.ErrorPermille);
    }

    [Fact] public void Logrotate_leaves_a_disk_without_log_volume_alone()
    {
        var g = Solo(TestTuning.Fixed with { DiskStartUsedUnits = 40000 }); g.Submit(0, "logrotate"); Run(g, 12);
        Assert.Equal(40, g.View(0).Disk!.UsedPercent);
    }

    static Tuning Plus(FaultDefinition f) => TestTuning.Fixed with { Faults = [.. TestTuning.Fixed.Faults, f] };

    [Fact] public void Setting_the_log_level_to_debug_ends_no_fault()
    {
        var g = Solo(); g.Submit(0, "loglevel api debug"); var ev = g.Step();
        Assert.True(Result(ev, 0).Accepted); Assert.Equal(["api log level set to debug"], Result(ev, 0).Output);
        Assert.Equal(LogLevel.Debug, g.View(0).Api!.LogLevel); Assert.Single(ev);

        g = With(new ScheduledFault("disk-filling", 1)); g.Step(); g.Submit(0, "loglevel api debug");
        Assert.Empty(g.Step().OfType<FaultEnded>());
    }

    [Fact] public void Info_leaves_a_log_fault_that_only_time_ends()
    {
        var g = With(Plus(new("chatty", District.App, Modifier.LogGrowthPercent, 500, 50, null)), new ScheduledFault("chatty", 1));
        Run(g, 5); g.Submit(0, "loglevel api info"); var ev = g.Step();
        Assert.Empty(ev.OfType<FaultEnded>()); Assert.Equal(LogLevel.Info, g.View(0).Api!.LogLevel);
    }

    [Fact] public void Terminating_the_blocker_keeps_what_another_blocker_holds()
    {   // 10 held by tick 20; the timed lock goes on holding them, so 36 + 10 stay in use
        var g = With(Plus(new("lock", District.Data, Modifier.DbBlockedConnsPer100Ticks, 25, 200, null)), new ScheduledFault("slow-database", 1), new ScheduledFault("lock", 1));
        Run(g, 20); g.Submit(0, "select * from pg_stat_activity;");
        var pid = Result(g.Step(), 0).Output[2].Split('|')[0].Trim();
        g.Submit(0, $"select pg_terminate_backend({pid});"); var ev = g.Step();
        Assert.Equal("slow-database", Assert.Single(ev.OfType<FaultEnded>()).FaultId);
        Assert.Contains(" t", Result(ev, 0).Output); Assert.Equal(46, g.View(0).Db!.ConnsInUse);
    }

    [Fact] public void Terminate_prints_the_psql_table()
    {
        string[] f = [" pg_terminate_backend ", "----------------------", " f", "(1 row)"];
        var g = Solo(); g.Submit(0, "select pg_terminate_backend(7);"); var r = Result(g.Step(), 0);
        Assert.True(r.Accepted); Assert.Equal(["WARNING:  PID 7 is not a PostgreSQL server process", .. f], r.Output);
    }

    [Fact] public void A_command_that_ends_a_fault_answers_first_and_has_no_completion()
    {
        var g = With(new ScheduledFault("disk-filling", 1)); g.Step(); g.Submit(0, "loglevel api info");
        var ev = g.Step(); Assert.Equal([typeof(CommandResult), typeof(FaultEnded)], ev.Select(e => e.GetType()));
        Assert.True(ev[0].Id < ev[1].Id);
    }
}
