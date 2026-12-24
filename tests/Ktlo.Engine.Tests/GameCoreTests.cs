using Ktlo.Engine;
using static TestGames;

public class GameCoreTests
{
    [Fact] public void Healthy_tick_serves_all_traffic()
    {
        var g = Solo(); g.Step(); var v = g.View(0);
        Assert.Equal(100, v.Traffic!.RequestsPerTick); Assert.Equal(0, v.Api!.Queue);
        Assert.Equal(80, v.Api.LatencyMs); Assert.Equal(10000, v.UptimePermyriad); Assert.Equal("00:00", v.Clock);
    }

    [Fact] public void Budget_starts_at_half_a_percent_of_expected_traffic() => Assert.Equal(3000, Solo().View(0).BudgetLeft);

    [Fact] public void Traffic_follows_the_hour_shape()
    {
        var g = Solo(); Run(g, 1201);
        Assert.Equal(80, g.View(0).Traffic!.RequestsPerTick); Assert.Equal("01:00", g.View(0).Clock);
    }

    [Fact] public void Shift_is_won_at_the_end_with_budget_left()
    {
        var g = Solo(TestTuning.Fixed with { ShiftGameMinutes = 6 }); IReadOnlyList<GameEvent> last = [];
        for (int i = 0; i < 120; i++) last = g.Step();
        Assert.Equal(GameStatus.Won, g.Status); Assert.Single(last.OfType<ShiftEnded>());
        Assert.Empty(g.Step()); Assert.Equal(120, g.Tick);
    }

    [Fact] public void Shift_is_lost_when_the_budget_runs_out()
    {
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 1 });
        for (int i = 0; i < 200 && g.Status == GameStatus.Running; i++) g.Step();
        Assert.Equal(GameStatus.Lost, g.Status); Assert.True(g.View(0).BudgetLeft <= 0);
    }

    [Fact] public void Traffic_shape_may_have_any_number_of_hours_but_not_none()
    {   // ticks 1..1199 at 100, then 6001 at 80: 599,980 requests, half a percent of it
        Assert.Equal(2999, Solo(TestTuning.Fixed with { HourShapePercent = [100, 80] }).View(0).BudgetLeft);
        Assert.Throws<ArgumentException>(() => Solo(TestTuning.Fixed with { HourShapePercent = [] }));
    }

    [Fact] public void A_shift_without_time_is_refused_at_start()
    {
        Assert.Throws<ArgumentException>(() => Solo(TestTuning.Fixed with { TicksPerGameMinute = 0 }));
        Assert.Throws<ArgumentException>(() => Solo(TestTuning.Fixed with { ShiftGameMinutes = 0 }));
    }

    [Fact] public void Error_rate_counts_failures_against_requests_handled()
    {   // hour 0 builds a backlog; in hour 1 only 10 arrive but 250 are handled and 42 of them find no connection
        var g = Solo(TestTuning.Fixed with { TicksPerGameMinute = 1, HourShapePercent = [300, 10, 10, 10, 10, 10], ApiInstancesStart = 5, BudgetPermille = 1000 });
        Run(g, 61); Assert.Equal(10, g.View(0).Traffic!.RequestsPerTick); Assert.Equal(168, g.View(0).Api!.ErrorPermille);
    }

    [Fact] public void Tuning_hash_changes_when_a_number_changes() =>
        Assert.NotEqual(TestTuning.Fixed.Hash(), (TestTuning.Fixed with { BaseLatencyMs = 81 }).Hash());

    [Fact] public void Tuning_hash_covers_every_command_number()
    {
        var t = TestTuning.Fixed; ulong hash = t.Hash();
        Assert.NotEqual(hash, (t with { RestartTicks = 11 }).Hash());
        Assert.NotEqual(hash, (t with { ScaleTicks = 21 }).Hash());
        Assert.NotEqual(hash, (t with { LogRotateTicks = 11 }).Hash());
        Assert.NotEqual(hash, (t with { LogRotateFreesPercent = 81 }).Hash());
    }
}
