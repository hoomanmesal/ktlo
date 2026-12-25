using Ktlo.Engine;
using Ktlo.Sim;
using static TestGames;

public class BotTests
{
    static readonly ulong[] Seeds = [.. Enumerable.Range(1, 50).Select(i => (ulong)i)];

    [Fact] public void The_idle_bot_loses_every_shift() => Assert.Equal(0, BotRunner.Run(new IdleBot(), Seeds, Tuning.Default).Wins);
    [Fact] public void The_ideal_bot_wins_almost_every_shift() => Assert.True(BotRunner.Run(new IdealBot(), Seeds, Tuning.Default).Wins >= 45);
    [Fact] public void Bot_runs_repeat_exactly()
    {
        var a = BotRunner.Run(new IdealBot(), Seeds, Tuning.Default); var b = BotRunner.Run(new IdealBot(), Seeds, Tuning.Default);
        Assert.Equal(a.Shifts, b.Shifts);
    }

    // Beyond the plan.

    const string Activity = "select * from pg_stat_activity;";

    [Fact] public void A_full_disk_alert_is_answered_once_and_again_after_100_ticks()
    {
        var bot = new IdealBot(); string[] fix = ["loglevel api info", "logrotate -f /etc/logrotate.conf"];
        Assert.Equal(fix, bot.Act(View(10, 3, AlertKind.DiskAlmostFull), []));
        Assert.Empty(bot.Act(View(11, 3, AlertKind.DiskAlmostFull), []));
        Assert.Empty(bot.Act(View(109, 3, AlertKind.DiskAlmostFull), []));
        Assert.Equal(fix, bot.Act(View(110, 3, AlertKind.DiskAlmostFull), []));
    }

    [Fact] public void A_condition_that_comes_back_is_answered_at_once()
    {
        var bot = new IdealBot();
        Assert.NotEmpty(bot.Act(View(10, 3, AlertKind.DiskAlmostFull), []));
        Assert.Empty(bot.Act(View(11, 3), []));
        Assert.NotEmpty(bot.Act(View(12, 3, AlertKind.DiskAlmostFull), []));
    }

    [Fact] public void The_bot_starts_afresh_when_a_new_shift_begins()
    {
        var bot = new IdealBot();
        Assert.NotEmpty(bot.Act(View(500, 3, AlertKind.DiskAlmostFull), []));
        Assert.NotEmpty(bot.Act(View(1, 3, AlertKind.DiskAlmostFull), []));
    }

    [Fact] public void The_pid_to_terminate_is_read_from_the_command_result()
    {
        var bot = new IdealBot(); var alert = AlertKind.DbConnectionsHigh;
        Assert.Equal([Activity], bot.Act(View(10, 4, alert), []));
        var result = new CommandResult(Activity, true,
            [" pid  | state | wait_event_type | query", "------+-------", " 641 | active | Lock | update", " 4321 | idle in transaction | Client | update", "(2 rows)"]);
        Assert.Equal(["select pg_terminate_backend(4321);"], bot.Act(View(11, 4, alert), [result]));
        Assert.Empty(bot.Act(View(12, 4, alert), []));
    }

    [Fact] public void Connections_used_up_by_too_many_instances_are_not_blamed_on_a_query() =>
        Assert.Empty(new IdealBot().Act(View(10, 5, AlertKind.DbConnectionsHigh), []));

    [Theory] [InlineData(AlertKind.ApiLatencyHigh)] [InlineData(AlertKind.ErrorRateHigh)]
    public void An_overloaded_api_is_scaled_to_4_unless_the_database_is_the_problem(AlertKind kind)
    {
        Assert.Equal(["scale api 4"], new IdealBot().Act(View(10, 3, kind), []));
        Assert.Empty(new IdealBot().Act(View(10, 4, kind), []));
        Assert.DoesNotContain("scale api 4", new IdealBot().Act(View(10, 3, kind, AlertKind.DbConnectionsHigh), []));
    }

    [Fact] public void The_ideal_bot_ends_a_slow_database_before_any_request_fails()
    {
        var g = With(new ScheduledFault("slow-database", 100)); var bot = new IdealBot();
        while (g.Status == GameStatus.Running)
        {
            var events = g.VisibleTo(0, g.Step());
            foreach (var line in bot.Act(g.View(0), events)) g.Submit(0, line);
        }
        Assert.Equal((GameStatus.Won, 10000), (g.Status, g.View(0).UptimePermyriad));
    }

    [Fact] public void The_report_covers_every_seed_in_order()
    {
        var r = BotRunner.Run(new IdleBot(), [3, 1, 2], TestTuning.Fixed);
        Assert.Equal(3, r.Games); Assert.Equal([3UL, 1UL, 2UL], r.Shifts.Select(s => s.Seed));
        Assert.Equal(r.Shifts.Count(s => s.Status == GameStatus.Won), r.Wins);
        Assert.Equal(r.Shifts.Sum(s => s.UptimePermyriad) / 3, r.AverageUptimePermyriad);
    }

    [Fact] public void A_run_without_faults_is_all_wins()
    {
        var r = BotRunner.Run(new IdleBot(), [1, 2], TestTuning.Fixed with { Faults = [] });
        Assert.Equal((2, 2, 10000), (r.Games, r.Wins, r.AverageUptimePermyriad));
    }

    static SeatView View(int tick, int instances, params AlertKind[] alerts) =>
        new(tick, "00:00", GameStatus.Running, 10000, 1000, [.. alerts.Select(k => new AlertView(k, District.Overview, 0, tick))],
            new ApiView(instances, instances, 0, 80, 0, LogLevel.Info), new DbView(50, 36, false), new DiskView(60), new TrafficView(100));
}
