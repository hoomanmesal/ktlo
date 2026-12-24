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

    // own tests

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
}
