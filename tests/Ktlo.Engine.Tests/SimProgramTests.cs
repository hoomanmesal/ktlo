using System.Diagnostics;
using Ktlo.Engine;

/// <summary>Runs the built console host as its own process, for what only shows there: exit codes, stdin and Ctrl-C.</summary>
public sealed class SimProgramTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("ktlo-").FullName;
    private string ReplayFile => Path.Combine(_dir, "shift.jsonl");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact] public void Bad_arguments_print_the_usage_and_exit_2()
    {
        var (exit, _, error) = Finish(Start("dance"));
        Assert.Equal(2, exit);
        Assert.Contains("unknown command 'dance'", error);
        Assert.Contains("Usage:", error);
    }

    [Fact] public void A_replay_file_that_is_not_there_exits_2()
    {
        var (exit, _, error) = Finish(Start("replay", ReplayFile));
        Assert.Equal(2, exit);
        Assert.Contains(ReplayFile, error);
    }

    [Fact] public void A_file_that_cannot_be_written_exits_2() => Assert.Equal(2, Finish(Start("play", "--out", _dir)).Exit);

    [Fact] public void Play_goes_on_after_input_closes_and_replay_checks_the_file()
    {
        var play = Start("play", "--seed", "3", "--speed", "1000", "--out", ReplayFile);
        play.StandardInput.WriteLine("status");
        var (exit, output, _) = Finish(play);
        Assert.Equal(0, exit);
        Assert.Contains("$ status", output);
        Assert.Matches(@"shift (won|lost), uptime", output);

        var (same, matches, _) = Finish(Start("replay", ReplayFile));
        Assert.Equal((0, "replay matches"), (same, matches.Trim()));

        var lines = File.ReadAllLines(ReplayFile);
        int hash = Array.FindIndex(lines, l => l.Contains("\"hash\""));
        lines[hash] = """{"t":200,"hash":"0000000000000000"}""";
        File.WriteAllLines(ReplayFile, lines);
        var (changed, differs, _) = Finish(Start("replay", ReplayFile));
        Assert.Equal((1, "replay differs at tick 200: hash differs"), (changed, differs.Trim()));

        File.WriteAllText(ReplayFile, "");
        var (empty, reason, _) = Finish(Start("replay", ReplayFile));
        Assert.Equal((1, "replay differs: truncated"), (empty, reason.Trim()));
    }

    [Fact] public void Ctrl_C_stops_play_and_leaves_a_readable_replay()
    {
        var play = Start("play", "--out", ReplayFile);
        play.StandardInput.WriteLine("status");
        play.StandardInput.Flush();
        Assert.Contains("$ status", play.StandardOutput.ReadLine());
        using (var kill = Process.Start("kill", ["-INT", $"{play.Id}"])) kill.WaitForExit();
        var (exit, output, _) = Finish(play, closeInput: false);
        Assert.Equal(0, exit);
        Assert.Contains("shift stopped", output);
        Assert.EndsWith("\n", File.ReadAllText(ReplayFile));
        using var file = File.OpenText(ReplayFile);
        Assert.Equal("truncated", Replay.Verify(file, Tuning.Default).Reason);
    }

    [Fact] public void Bots_prints_a_summary_and_one_line_per_lost_seed_and_writes_no_file()
    {
        var (exit, output, _) = Finish(Start("bots", "--seeds", "2", "--bot", "idle"));
        Assert.Equal(0, exit);
        Assert.Matches(@"\Abot idle: 2 games, 0 wins, average uptime \d+\.\d\d%\r?\nlost: seed 1, uptime \d+\.\d\d%\r?\nlost: seed 2, uptime \d+\.\d\d%\r?\n\z", output);
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    private Process Start(params string[] args) => Process.Start(new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "Ktlo.Sim.dll"), .. args])
    {
        WorkingDirectory = _dir, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
    })!;

    private static (int Exit, string Output, string Error) Finish(Process process, bool closeInput = true)
    {
        using (process)
        {
            if (closeInput) process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(60_000)) { process.Kill(); Assert.Fail("The console host did not exit."); }
            return (process.ExitCode, output.Result, error.Result);
        }
    }
}
