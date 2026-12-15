using Ktlo.Engine;
using static TestGames;

public class FaultTests
{
    [Fact] public void Traffic_spike_multiplies_arrivals_for_its_duration()
    {   // 3 instances serve 150 of 250 and the budget runs out by tick 42; 300 capacity keeps the shift alive to see the end
        var g = With(TestTuning.Fixed with { ApiCapacityPerInstance = 100 }, new ScheduledFault("traffic-spike", 10)); Run(g, 9);
        Assert.Single(g.Step().OfType<FaultStarted>()); Assert.Equal(250, g.View(0).Traffic!.RequestsPerTick);
        Run(g, 599); Assert.Single(g.Step().OfType<FaultEnded>()); Assert.Equal(100, g.View(0).Traffic!.RequestsPerTick);
    }

    [Fact] public void Disk_filling_multiplies_log_growth()
    {   // 100 ticks * 100 requests * 14 * 20 = 2,800 units
        var g = With(new ScheduledFault("disk-filling", 1)); Run(g, 100);
        Assert.Equal(62, g.View(0).Disk!.UsedPercent); Assert.Equal(LogLevel.Debug, g.View(0).Api!.LogLevel);
    }

    [Fact] public void Slow_database_blocks_connections_until_requests_fail()
    {   // 14 spare connections, one blocked every 4 ticks
        var g = With(new ScheduledFault("slow-database", 1)); Run(g, 40); Assert.Equal(0, g.View(0).Api!.ErrorPermille);
        Run(g, 40); Assert.True(g.View(0).Api!.ErrorPermille > 0); Assert.Equal(50, g.View(0).Db!.ConnsInUse);
    }

    [Fact] public void A_new_fault_needs_no_engine_change()
    {
        var t = TestTuning.Fixed with { Faults = [.. TestTuning.Fixed.Faults, new("double-traffic", District.Network, Modifier.TrafficPercent, 200, 50, null)] };
        var g = Game.Start(new GameConfig(1, [Role.All], t, Scenario.Fixed(new ScheduledFault("double-traffic", 1))));
        g.Step(); Assert.Equal(200, g.View(0).Traffic!.RequestsPerTick);
    }

    [Fact] public void Generated_scenarios_repeat_for_a_seed_and_differ_between_seeds()
    {
        var a = Scenario.Generate(5, TestTuning.Fixed, 1); var b = Scenario.Generate(5, TestTuning.Fixed, 1); var c = Scenario.Generate(6, TestTuning.Fixed, 1);
        Assert.Equal(a.Faults, b.Faults); Assert.NotEqual(a.Faults, c.Faults); Assert.Equal(4, a.Faults.Count);
        Assert.All(a.Faults, f => Assert.InRange(f.StartTick, 200, 6800));
    }

    [Fact] public void Scenario_hash_is_the_same_in_every_process() =>
        Assert.Equal(35682, Scenario.Fixed(new ScheduledFault("a", 1)).GetHashCode());

    [Fact] public void An_unknown_fault_id_is_refused_at_start() =>
        Assert.Throws<ArgumentException>(() => With(new ScheduledFault("nope", 1)));
}
