using Ktlo.Engine;
using static TestGames;

public class SignalTests
{
    [Fact] public void Tuning_hash_covers_every_signal_number()
    {
        var t = TestTuning.Fixed; ulong hash = t.Hash();
        Assert.NotEqual(hash, (t with { DiskAlertPercent = 91 }).Hash());
        Assert.NotEqual(hash, (t with { ErrorAlertPermille = 21 }).Hash());
        Assert.NotEqual(hash, (t with { ConnAlertPercent = 99 }).Hash());
        Assert.NotEqual(hash, (t with { AlertClearTicks = 21 }).Hash());
        Assert.NotEqual(hash, (t with { IncidentQuietTicks = 41 }).Hash());
    }

    [Fact] public void An_alert_is_raised_once_and_cleared_after_a_quiet_spell()
    {
        var g = Solo(); g.Submit(0, "scale api 5"); var up = Run(g, 30);
        Assert.Single(up.OfType<AlertRaised>(), a => a.Kind == AlertKind.ErrorRateHigh);
        g.Submit(0, "scale api 4"); var down = Run(g, 60);
        Assert.Single(down.OfType<AlertCleared>(), a => a.Kind == AlertKind.ErrorRateHigh); Assert.Empty(g.View(0).Alerts);
    }

    [Fact] public void The_view_lists_active_alerts_in_the_order_raised()
    {   // the disk reaches 90% on tick 36 and is full on tick 393, so writes fail from tick 394
        var g = With(TestTuning.Fixed with { DiskStartUsedUnits = 89000 }, new ScheduledFault("disk-filling", 1)); Run(g, 400);
        Assert.Equal([new AlertView(AlertKind.DiskAlmostFull, District.Data, 90, 36), new AlertView(AlertKind.ErrorRateHigh, District.App, 300, 394)], g.View(0).Alerts);
    }

    [Fact] public void A_short_quiet_spell_neither_clears_nor_raises_again()
    {
        var g = Solo(TestTuning.Fixed with { ScaleTicks = 5 }); g.Submit(0, "scale api 5"); var ev = Run(g, 10);
        g.Submit(0, "scale api 4"); ev.AddRange(Run(g, 5)); g.Submit(0, "scale api 5"); ev.AddRange(Run(g, 25));
        Assert.Single(ev.OfType<AlertRaised>(), a => a.Kind == AlertKind.ErrorRateHigh); Assert.Empty(ev.OfType<AlertCleared>());
        Assert.Contains(g.View(0).Alerts, a => a.Kind == AlertKind.ErrorRateHigh);
    }

    [Fact] public void Alerts_are_for_everyone_and_tagged_with_their_district()
    {
        var ev = Solo(TestTuning.Fixed with { ApiInstancesStart = 5 }).Step().OfType<AlertRaised>().ToList();
        Assert.Equal([(AlertKind.ErrorRateHigh, District.App, 170), (AlertKind.DbConnectionsHigh, District.Data, 100)], ev.Select(a => (a.Kind, a.District, a.Value)));
        Assert.All(ev, a => { Assert.Equal(Visibility.Everyone, a.Visibility); Assert.Equal(1, a.Tick); Assert.Null(a.CauseId); });
    }

    [Fact] public void An_alert_points_at_the_command_that_caused_it()
    {
        var g = Solo(); g.Submit(0, "scale api 5"); var ev = Run(g, 30);
        var done = ev.OfType<ActionCompleted>().Single();
        Assert.Equal(done.Id, ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.ErrorRateHigh).CauseId);
    }

    [Fact] public void Clearing_points_at_the_action_that_ended_the_condition()
    {
        var g = Solo(); g.Submit(0, "scale api 5"); Run(g, 30); g.Submit(0, "scale api 4"); var ev = Run(g, 60);
        var fix = ev.OfType<ActionCompleted>().Single();
        Assert.Equal(2, ev.OfType<AlertCleared>().Count()); Assert.All(ev.OfType<AlertCleared>(), c => Assert.Equal(fix.Id, c.CauseId));
    }

    [Fact] public void A_clear_that_no_action_brought_about_has_no_cause()
    {
        var t = TestTuning.Fixed with { Faults = [new("lock", District.Data, Modifier.DbBlockedConnsPer100Ticks, 100, 20, null)] };
        var ev = Run(With(t, new ScheduledFault("lock", 1)), 60);
        Assert.Null(ev.OfType<FaultEnded>().Single().CauseId);
        Assert.NotEmpty(ev.OfType<AlertCleared>()); Assert.All(ev.OfType<AlertCleared>(), c => Assert.Null(c.CauseId));
        Assert.Equal(ev.OfType<FaultStarted>().Single().Id, ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.DbConnectionsHigh).CauseId);
    }

    [Fact] public void Slow_responses_under_a_traffic_spike_point_at_the_spike()
    {   // 250 arrive and 150 are served, so the queue grows by 100 a tick: 80 + 1400 * 100 / 150 ms on tick 14
        var ev = Run(With(new ScheduledFault("traffic-spike", 1)), 16);
        var slow = ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.ApiLatencyHigh);
        Assert.Equal(ev.OfType<FaultStarted>().Single().Id, slow.CauseId); Assert.Equal(14, slow.Tick); Assert.Equal(1013, slow.Value);
    }

    [Fact] public void An_outage_from_a_restart_points_at_the_restart()
    {
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 2, ApiCapacityPerInstance = 25 }); var before = Run(g, 5);
        g.Submit(0, "restart api"); var ev = g.Step(); Assert.Empty(before);
        Assert.Equal(Result(ev, 0).Id, ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.ErrorRateHigh).CauseId);
    }

    [Fact] public void A_fault_ended_by_a_command_points_at_that_command()
    {
        var g = With(new ScheduledFault("disk-filling", 1)); Run(g, 5); g.Submit(0, "loglevel api info"); var ev = g.Step();
        Assert.Equal(Result(ev, 0).Id, ev.OfType<FaultEnded>().Single().CauseId);
    }

    [Fact] public void Terminating_the_wrong_pid_is_not_blamed_for_a_full_pool()
    {
        var g = With(new ScheduledFault("slow-database", 1)); var ev = Run(g, 1);
        g.Submit(0, "select pg_terminate_backend(1);"); ev.AddRange(Run(g, 59));
        Assert.Equal(ev.OfType<FaultStarted>().Single().Id, ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.DbConnectionsHigh).CauseId);
    }

    [Fact] public void Terminating_the_blocker_is_what_cleared_the_full_pool()
    {
        var g = With(new ScheduledFault("slow-database", 1)); Run(g, 60);
        g.Submit(0, "select * from pg_stat_activity;"); var pid = Result(g.Step(), 0).Output[2].Split('|')[0].Trim();
        g.Submit(0, $"select pg_terminate_backend({pid});"); var ev = g.Step().ToList(); ev.AddRange(Run(g, 25));
        Assert.Equal(Result(ev, 0).Id, ev.OfType<AlertCleared>().Single(c => c.Kind == AlertKind.DbConnectionsHigh).CauseId);
    }

    [Fact] public void A_log_level_change_is_the_latest_cause_for_the_disk()
    {
        var g = Solo(TestTuning.Fixed with { DiskStartUsedUnits = 89999 }); g.Submit(0, "loglevel api debug"); var ev = g.Step();
        Assert.Equal(Result(ev, 0).Id, ev.OfType<AlertRaised>().Single().CauseId);
    }

    [Fact] public void Write_failures_that_stop_after_a_log_rotation_point_at_it()
    {   // the rotation ends read-only within its tick, so writes work again from the next one
        var g = Solo(TestTuning.Fixed with { DiskStartUsedUnits = 100000 }); Run(g, 1); g.Submit(0, "logrotate"); var ev = Run(g, 40);
        Assert.Equal(ev.OfType<ActionCompleted>().Single().Id, ev.OfType<AlertCleared>().Single(c => c.Kind == AlertKind.ErrorRateHigh).CauseId);
    }

    [Fact] public void Read_only_traces_back_to_the_disk_fault()
    {
        var g = With(TestTuning.Fixed with { DiskStartUsedUnits = 89000 }, new ScheduledFault("disk-filling", 1)); var ev = Run(g, 500);
        var fault = ev.OfType<FaultStarted>().Single(); var disk = ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.DiskAlmostFull);
        var ro = ev.OfType<DbReadOnlyChanged>().Single(x => x.ReadOnly);
        Assert.Equal(fault.Id, disk.CauseId); Assert.Equal(disk.Id, ro.CauseId);
    }

    [Fact] public void Read_only_ends_for_the_data_district_and_points_at_the_log_rotation()
    {
        var g = Solo(TestTuning.Fixed with { DiskStartUsedUnits = 100000 }); var ev = Run(g, 1); g.Submit(0, "logrotate"); ev.AddRange(Run(g, 12));
        var on = ev.OfType<DbReadOnlyChanged>().Single(x => x.ReadOnly); var off = ev.OfType<DbReadOnlyChanged>().Single(x => !x.ReadOnly);
        Assert.Equal(ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.DiskAlmostFull).Id, on.CauseId);
        Assert.Equal(on.Id, ev.OfType<AlertRaised>().Single(a => a.Kind == AlertKind.ErrorRateHigh).CauseId);
        Assert.Equal(ev.OfType<ActionCompleted>().Single().Id, off.CauseId);
        Assert.All(new[] { on, off }, e => { Assert.Equal(Visibility.DistrictOnly, e.Visibility); Assert.Equal(District.Data, e.District); });
    }

    [Fact] public void A_self_inflicted_outage_is_an_incident_with_no_fault()
    {
        var g = Solo(); g.Submit(0, "scale api 5"); var ev = Run(g, 25); Assert.Single(ev.OfType<IncidentOpened>());
        g.Submit(0, "scale api 4"); ev = Run(g, 80); var closed = ev.OfType<IncidentClosed>().Single();
        Assert.True(closed.BadRequests > 0); Assert.InRange(closed.DurationTicks, 20, 30);
    }

    [Fact] public void A_healthy_shift_raises_nothing()
    {
        var g = Solo(); var ev = Run(g, 7200); Assert.Empty(ev.OfType<AlertRaised>()); Assert.Empty(ev.OfType<IncidentOpened>());
    }

    [Fact] public void An_incident_points_at_what_started_it_and_what_ended_it()
    {   // 17 of 100 requests fail on each tick from 21 to 45
        var g = Solo(); g.Submit(0, "scale api 5"); var ev = Run(g, 25); g.Submit(0, "scale api 4"); ev.AddRange(Run(g, 80));
        var done = ev.OfType<ActionCompleted>().ToList(); var opened = ev.OfType<IncidentOpened>().Single(); var closed = ev.OfType<IncidentClosed>().Single();
        Assert.Equal(1, opened.Number); Assert.Equal(21, opened.Tick); Assert.Equal(done[0].Id, opened.CauseId);
        Assert.Equal(1, closed.Number); Assert.Equal(85, closed.Tick); Assert.Equal(done[1].Id, closed.CauseId);
        Assert.Equal(25, closed.DurationTicks); Assert.Equal(425L, closed.BadRequests);
        Assert.All(new GameEvent[] { opened, closed }, e => { Assert.Equal(Visibility.Everyone, e.Visibility); Assert.Equal(District.Overview, e.District); });
    }

    [Fact] public void A_later_outage_is_a_new_incident()
    {
        var g = Solo(); g.Submit(0, "scale api 5"); var ev = Run(g, 25); g.Submit(0, "scale api 4"); ev.AddRange(Run(g, 80));
        g.Submit(0, "scale api 5"); ev.AddRange(Run(g, 25));
        Assert.Equal([1, 2], ev.OfType<IncidentOpened>().Select(i => i.Number));
    }

    [Fact] public void A_short_quiet_spell_keeps_the_incident_open()
    {
        var g = Solo(TestTuning.Fixed with { ScaleTicks = 5 }); g.Submit(0, "scale api 5"); var ev = Run(g, 10);
        g.Submit(0, "scale api 4"); ev.AddRange(Run(g, 5)); g.Submit(0, "scale api 5"); ev.AddRange(Run(g, 25));
        Assert.Single(ev.OfType<IncidentOpened>()); Assert.Empty(ev.OfType<IncidentClosed>());
    }
}
