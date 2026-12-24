using Ktlo.Engine;
using static TestGames;

public class ViewTests
{
    [Fact] public void Each_role_sees_only_its_district()
    {
        var g = Team(); g.Step();
        Assert.NotNull(g.View(0).Api); Assert.Null(g.View(0).Db); Assert.Null(g.View(0).Disk); Assert.Null(g.View(0).Traffic);
        Assert.NotNull(g.View(1).Db); Assert.NotNull(g.View(1).Disk); Assert.Null(g.View(1).Api);
        Assert.NotNull(g.View(2).Traffic); Assert.Null(g.View(2).Api);
        var rb = g.View(3); Assert.Null(rb.Api); Assert.Null(rb.Db); Assert.Null(rb.Disk); Assert.Null(rb.Traffic); Assert.Equal("00:00", rb.Clock);
    }

    [Fact] public void Reading_outside_your_district_is_refused_and_names_the_role()
    {
        var g = Team(); g.Submit(0, "df -h"); var r = g.Step().OfType<CommandResult>().Single();
        Assert.False(r.Accepted); Assert.Equal(["df: permission denied: disk belongs to the Data role"], r.Output);
    }

    [Fact] public void Acting_outside_your_district_is_allowed()
    {
        var g = Team(); g.Submit(1, "scale api 4"); Assert.True(g.Step().OfType<CommandResult>().Single().Accepted);
    }

    [Fact] public void Events_are_filtered_per_seat()
    {
        var g = Game.Start(new GameConfig(1, [Role.App, Role.Data], TestTuning.Fixed with { DiskStartUsedUnits = 100000 }, Scenario.Fixed(new ScheduledFault("disk-filling", 1))));
        g.Submit(0, "top"); var all = g.Step().Concat(g.Step()).ToList();
        var app = g.VisibleTo(0, all); var data = g.VisibleTo(1, all);
        Assert.DoesNotContain(app, e => e is FaultStarted); Assert.DoesNotContain(data, e => e is FaultStarted);
        Assert.Contains(app, e => e is CommandResult); Assert.DoesNotContain(data, e => e is CommandResult);
        Assert.Contains(data, e => e is DbReadOnlyChanged); Assert.DoesNotContain(app, e => e is DbReadOnlyChanged);
    }

    // Beyond the plan

    [Theory]
    [InlineData("df", "df: permission denied: disk belongs to the Data role")]
    [InlineData("  DU -sh /var/log/*", "du: permission denied: disk belongs to the Data role")]
    [InlineData("select * from pg_stat_activity;", "select: permission denied: database belongs to the Data role")]
    [InlineData("top", "top: permission denied: api belongs to the App role")]
    [InlineData("tail -f /var/log/api.log", "tail: permission denied: api belongs to the App role")]
    public void The_runbook_seat_is_refused_every_district_read(string command, string refusal)
    {
        var g = Team(); g.Submit(3, command); var r = Result(g.Step(), 3);
        Assert.False(r.Accepted); Assert.Equal([refusal], r.Output);
    }

    [Theory]
    [InlineData(0, "top")]
    [InlineData(1, "df -h")]
    [InlineData(1, "select * from pg_stat_activity;")]
    [InlineData(3, "help")]
    [InlineData(3, "status")]
    public void Your_own_district_and_the_overview_can_be_read(int seat, string command)
    {
        var g = Team(); g.Submit(seat, command); Assert.True(Result(g.Step(), seat).Accepted);
    }

    [Fact] public void Even_a_seat_that_sees_everything_never_gets_truth_or_another_seats_result()
    {
        var g = Game.Start(new GameConfig(1, [Role.All, Role.App], TestTuning.Fixed with { DiskStartUsedUnits = 100000 }, Scenario.Fixed(new ScheduledFault("disk-filling", 1))));
        g.Submit(1, "top"); var all = g.Step(); var seen = g.VisibleTo(0, all);
        Assert.Contains(all, e => e is FaultStarted); Assert.DoesNotContain(seen, e => e.Visibility == Visibility.Truth);
        Assert.DoesNotContain(seen, e => e is CommandResult); Assert.Contains(seen, e => e is DbReadOnlyChanged);
    }

    [Fact] public void Viewing_from_a_seat_that_does_not_exist_is_an_error()
    {
        var g = Team();
        Assert.Throws<ArgumentOutOfRangeException>(() => g.View(4)); Assert.Throws<ArgumentOutOfRangeException>(() => g.VisibleTo(-1, []));
    }
}
