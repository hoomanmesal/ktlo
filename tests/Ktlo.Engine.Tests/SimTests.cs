using Ktlo.Engine;
using Ktlo.Sim;

public class SimTests
{
    [Fact] public void Play_arguments_have_defaults()
    {
        var a = SimArgs.Parse(["play"], out _)!; Assert.Equal(1UL, a.Seed); Assert.Equal(1, a.Speed);
    }
    [Theory] [InlineData("play", "--seed", "x")] [InlineData("dance")] [InlineData("replay")] [InlineData("play", "--speed", "0")]
    public void Bad_arguments_are_refused(params string[] args) { Assert.Null(SimArgs.Parse(args, out var e)); Assert.NotEmpty(e); }

    [Fact] public void A_scripted_shift_plays_to_the_end_and_its_replay_verifies()
    {
        var cfg = new GameConfig(1, [Role.All], TestTuning.Fixed with { ShiftGameMinutes = 30 }, Scenario.None);
        var output = new StringWriter(); var replay = new StringWriter();
        var status = new LinePlayer(cfg, new StringReader("df -h\nstatus\n"), output, replay).RunToEnd(() => true);
        Assert.Equal(GameStatus.Won, status); Assert.Contains("Filesystem", output.ToString());
        Assert.True(Replay.Verify(new StringReader(replay.ToString()), cfg.Tuning).Matches);
    }
    [Fact] public void Stopping_early_still_leaves_a_readable_replay()
    {
        var cfg = new GameConfig(1, [Role.All], TestTuning.Fixed, Scenario.None); var replay = new StringWriter(); int n = 0;
        new LinePlayer(cfg, new StringReader(""), new StringWriter(), replay).RunToEnd(() => ++n < 50);
        Assert.Equal("truncated", Replay.Verify(new StringReader(replay.ToString()), cfg.Tuning).Reason);
    }

    // Beyond the plan.

    [Fact] public void Play_options_are_read()
    {
        var a = SimArgs.Parse(["play", "--out", "x.jsonl", "--speed", "50", "--seed", "18446744073709551615"], out _)!;
        Assert.Equal(("play", ulong.MaxValue, 50, "x.jsonl"), (a.Command, a.Seed, a.Speed, a.Path));
    }

    [Fact] public void The_replay_file_is_named_after_the_seed() => Assert.Equal("shift-3.jsonl", SimArgs.Parse(["play", "--seed", "3"], out _)!.Path);

    [Fact] public void Replay_takes_a_file() => Assert.Equal("x.jsonl", SimArgs.Parse(["replay", "x.jsonl"], out _)!.Path);

    [Theory]
    [InlineData]
    [InlineData("play", "--seed")]
    [InlineData("play", "--seed", "-1")]
    [InlineData("play", "--speed", "99999999999")]
    [InlineData("play", "--out", "")]
    [InlineData("play", "--colour", "red")]
    [InlineData("play", "extra")]
    [InlineData("replay", "a", "b")]
    [InlineData("replay", "")]
    [InlineData("replay", "--seed")]
    public void Other_bad_arguments_are_refused(params string[] args) { Assert.Null(SimArgs.Parse(args, out var e)); Assert.NotEmpty(e); }

    [Fact] public void Bots_options_have_defaults_and_are_read()
    {
        var a = SimArgs.Parse(["bots"], out _)!; Assert.Equal(("bots", 50, "ideal"), (a.Command, a.Seeds, a.Bot));
        var b = SimArgs.Parse(["bots", "--seeds", "10", "--bot", "idle"], out _)!; Assert.Equal((10, "idle"), (b.Seeds, b.Bot));
    }

    [Theory]
    [InlineData("--bot", "lazy")]
    [InlineData("--bot")]
    [InlineData("--seeds", "0")]
    [InlineData("--seeds", "x")]
    [InlineData("--seeds")]
    [InlineData("--seed", "3")]
    [InlineData("extra")]
    public void Bad_bots_options_are_refused_by_name(params string[] options)
    {
        Assert.Null(SimArgs.Parse(["bots", .. options], out var e)); Assert.Contains(options[0], e);
    }

    [Fact] public void Play_prints_commands_with_their_output_and_the_result()
    {
        var (_, lines) = Play(TestTuning.Fixed with { ShiftGameMinutes = 30 }, Scenario.None, "status");
        Assert.Equal(["00:00 $ status", "time    00:00"], lines[..2]);
        Assert.Equal("00:30 shift won, uptime 100.00%", lines[^1]);
    }

    [Fact] public void A_status_line_comes_every_game_hour()
    {
        var (_, lines) = Play(TestTuning.Fixed, Scenario.None);
        Assert.Equal(["01:00", "02:00", "03:00", "04:00", "05:00"], lines.Where(l => l.Contains(" status: ")).Select(l => l[..5]));
    }

    [Fact] public void A_lost_shift_prints_what_went_wrong_but_not_the_hidden_faults()
    {
        var (status, lines) = Play(TestTuning.Fixed, Scenario.Fixed(new ScheduledFault("slow-database", 100)));
        Assert.Equal(GameStatus.Lost, status);
        Assert.Contains(lines, l => l.Contains(" alert: database connections high"));
        Assert.Contains(lines, l => l.Contains(" incident 1 opened"));
        Assert.Contains(" shift lost, uptime ", lines[^1]);
        Assert.DoesNotContain(lines, l => l.Contains("slow-database"));
        Assert.All(lines, l => Assert.Matches(@"^\d\d:\d\d ", l));
    }

    static (GameStatus Status, string[] Lines) Play(Tuning tuning, Scenario scenario, string input = "")
    {
        var output = new StringWriter { NewLine = "\n" };
        var status = new LinePlayer(new GameConfig(1, [Role.All], tuning, scenario), new StringReader(input), output, new StringWriter()).RunToEnd(() => true);
        return (status, output.ToString().TrimEnd('\n').Split('\n'));
    }
}
