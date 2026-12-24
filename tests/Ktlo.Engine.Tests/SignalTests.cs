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
}
