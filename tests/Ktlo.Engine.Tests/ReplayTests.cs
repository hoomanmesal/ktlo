using Ktlo.Engine;
using static TestGames;

public class ReplayTests
{
    [Fact] public void A_recorded_shift_verifies() => Assert.True(Replay.Verify(new StringReader(Record(42, Script)), TestTuning.Fixed).Matches);
    [Fact] public void An_edited_command_is_caught()
    {
        var r = Replay.Verify(new StringReader(Record(42, Script).Replace("scale api 4", "scale api 5")), TestTuning.Fixed);
        Assert.False(r.Matches); Assert.InRange(r.MismatchTick!.Value, 900, 1000);
    }
    [Fact] public void A_truncated_log_is_reported()
    {
        var firstLines = string.Join('\n', Record(42, Script).Split('\n').Take(20));
        Assert.Equal("truncated", Replay.Verify(new StringReader(firstLines), TestTuning.Fixed).Reason);
    }
    [Fact] public void Different_tuning_is_reported() => Assert.Equal("tuning", Replay.Verify(new StringReader(Record(42, Script)), TestTuning.Fixed with { BaseLatencyMs = 81 }).Reason);
    [Fact] public void Another_engine_version_is_reported() => Assert.Equal("engine version", Replay.Verify(new StringReader(Record(42, Script).Replace("\"0.1.0\"", "\"9.9.9\"")), TestTuning.Fixed).Reason);
    [Fact] public void A_garbage_line_is_reported_not_thrown()
    {
        var lines = Record(42, Script).Split('\n').ToList(); lines.Insert(10, "{not json");
        Assert.Equal("unreadable line 11", Replay.Verify(new StringReader(string.Join('\n', lines)), TestTuning.Fixed).Reason);
    }
    [Fact] public void An_empty_file_is_reported() => Assert.Equal("truncated", Replay.Verify(new StringReader(""), TestTuning.Fixed).Reason);

    // Beyond the plan.

    [Fact] public void The_log_has_the_documented_format()
    {
        var lines = Lines();
        Assert.Equal($$"""{"seed":42,"engineVersion":"0.1.0","tuningHash":"{{TestTuning.Fixed.Hash():x16}}","players":["All"],"faults":[{"id":"disk-filling","start":1200},{"id":"traffic-spike","start":3000}]}""", lines[0]);
        Assert.Contains("""{"t":300,"seat":0,"cmd":"df -h"}""", lines);
        Assert.Contains(lines, l => l.StartsWith("""{"t":301,"ev":{"type":"CommandResult","id":1,"cause":null,"seat":0,""", StringComparison.Ordinal));
        Assert.Matches("""^\{"t":200,"hash":"[0-9a-f]{16}"\}$""", lines[1]);
    }

    [Fact] public void Hash_lines_come_every_200_ticks_and_once_at_the_end()
    {
        var sw = new StringWriter();
        var rg = new RecordedGame(new GameConfig(1, [Role.All], TestTuning.Fixed with { ShiftGameMinutes = 30 }, Scenario.None), sw);
        while (rg.Game.Status == GameStatus.Running) rg.Step();
        rg.Step(); // after the end: writes nothing
        rg.Submit(0, "status");
        var ticks = sw.ToString().Split('\n').Where(l => l.Contains("\"hash\"")).Select(l => l[..l.IndexOf(',')]);
        Assert.Equal(["{\"t\":200", "{\"t\":400", "{\"t\":600"], ticks);
        Assert.Equal(new ReplayResult(true, null, null), Replay.Verify(new StringReader(sw.ToString()), TestTuning.Fixed with { ShiftGameMinutes = 30 }));
    }

    [Fact] public void A_generated_team_shift_with_odd_input_verifies()
    {
        string[] odd = ["", "   ", "scale api ۴", "a\u0001b\n\"\\", "lone \uD800 half", new string('x', 10000), new string('x', 200) + "\U0001F600", "restart api", "df -h", "tail api"];
        var sw = new StringWriter();
        var rg = new RecordedGame(new GameConfig(7, [Role.App, Role.Data, Role.Network, Role.Runbook], TestTuning.Fixed, Scenario.Generate(7, TestTuning.Fixed, 4)), sw);
        for (int i = 0; rg.Game.Status == GameStatus.Running; i++)
        {
            if (i % 5 == 0) { rg.Submit(3 - i / 5 % 4, odd[i / 5 % odd.Length]); rg.Submit(0, "status"); }
            rg.Step();
        }
        Assert.Equal(new ReplayResult(true, null, null), Replay.Verify(new StringReader(sw.ToString()), TestTuning.Fixed));
    }

    [Fact] public void Every_event_type_can_be_written()
    {
        var known = typeof(GameEvent).GetCustomAttributes(false).OfType<System.Text.Json.Serialization.JsonDerivedTypeAttribute>().Select(a => a.DerivedType.Name);
        var all = typeof(GameEvent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(GameEvent))).Select(t => t.Name);
        Assert.Equal(all.Order(StringComparer.Ordinal), known.Order(StringComparer.Ordinal));
    }

    [Fact] public void A_command_for_a_missing_seat_is_refused_and_not_recorded()
    {
        var sw = new StringWriter();
        var rg = new RecordedGame(new GameConfig(1, [Role.All], TestTuning.Fixed, Scenario.None), sw);
        var before = sw.ToString();
        Assert.Throws<ArgumentOutOfRangeException>(() => rg.Submit(1, "status"));
        Assert.Equal(before, sw.ToString());
    }

    [Fact] public void An_edited_event_is_reported_with_its_tick()
    {
        var r = VerifyText(Record(42, Script).Replace("scaling api to 4", "scaling api to 9"));
        Assert.Equal(new ReplayResult(false, 901, "events differ"), r);
    }

    [Fact] public void An_edited_hash_is_reported_with_its_tick()
    {
        var lines = Lines();
        lines[1] = """{"t":200,"hash":"0000000000000000"}""";
        Assert.Equal(new ReplayResult(false, 200, "hash differs"), VerifyLines(lines));
    }

    [Fact] public void Every_cut_after_a_whole_line_is_truncated()
    {
        var lines = Lines();
        for (int n = 0; n < lines.Count; n++) Assert.Equal("truncated", VerifyLines(lines.Take(n)).Reason);
        Assert.True(VerifyLines(lines).Matches);
    }

    [Fact] public void Removing_repeating_or_moving_any_line_never_matches()
    {
        var lines = Lines();
        for (int i = 1; i < lines.Count; i++)
        {
            Assert.False(VerifyLines(lines.Where((_, n) => n != i)).Matches, $"removed line {i + 1}");
            Assert.False(VerifyLines([.. lines[..(i + 1)], lines[i], .. lines[(i + 1)..]]).Matches, $"repeated line {i + 1}");
            Assert.False(VerifyLines([.. lines, lines[i]]).Matches, $"line {i + 1} again after the end");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("7")]
    [InlineData("{}")]
    [InlineData("\uD800")]
    [InlineData("{\"t\":1}")]
    [InlineData("{\"seat\":0,\"cmd\":\"df -h\"}")]
    [InlineData("{\"t\":1,\"cmd\":\"df -h\"}")]
    [InlineData("{\"t\":1,\"seat\":0,\"cmd\":null}")]
    [InlineData("{\"t\":1,\"seat\":0,\"cmd\":\"\\uD800\"}")]
    [InlineData("{\"t\":1,\"seat\":5,\"cmd\":\"df -h\"}")]
    [InlineData("{\"t\":1,\"seat\":-1,\"cmd\":\"df -h\"}")]
    [InlineData("{\"t\":99999999999,\"hash\":\"00\"}")]
    [InlineData("{\"t\":1,\"ev\":7}")]
    [InlineData("{\"t\":1,\"seat\":0,\"cmd\":\"df -h\",\"hash\":\"00\"}")]
    public void A_line_that_is_no_replay_line_is_unreadable(string bad)
    {
        var lines = Lines();
        lines.Insert(1, bad);
        Assert.Equal(new ReplayResult(false, null, "unreadable line 2"), VerifyLines(lines));
    }

    [Theory]
    [InlineData("\"players\":[\"All\"]", "\"players\":[]")]
    [InlineData("\"players\":[\"All\"]", "\"players\":null")]
    [InlineData("\"players\":[\"All\"]", "\"players\":[\"Boss\"]")]
    [InlineData("\"players\":[\"All\"]", "\"players\":[99]")]
    [InlineData("\"seed\":42", "\"seed\":-1")]
    [InlineData("\"seed\":42,", "")]
    [InlineData("\"engineVersion\":\"0.1.0\",", "")]
    [InlineData("\"tuningHash\"", "\"other\"")]
    [InlineData("\"faults\"", "\"other\"")]
    [InlineData("{\"id\":\"disk-filling\",\"start\":1200}", "null")]
    [InlineData("\"id\":\"disk-filling\"", "\"id\":null")]
    [InlineData("\"id\":\"disk-filling\"", "\"id\":\"no-such-fault\"")]
    [InlineData("\"start\":1200", "\"start\":0")]
    public void A_header_that_starts_no_game_is_unreadable(string from, string to)
    {
        var lines = Lines();
        Assert.Contains(from, lines[0]);
        lines[0] = lines[0].Replace(from, to);
        Assert.Equal(new ReplayResult(false, null, "unreadable line 1"), VerifyLines(lines));
    }

    [Fact] public void Cutting_or_damaging_any_character_never_throws()
    {
        var text = Record(42, (5, "df -h"));
        for (int i = 0; i < text.Length - 1; i += 7) // without the final newline the log is still whole
        {
            Assert.False(VerifyText(text[..i]).Matches);
            VerifyText(text[..i] + "\0" + text[(i + 1)..]);
            VerifyText(text.Remove(i, 1));
        }
    }

    static List<string> Lines() => [.. Record(42, Script).TrimEnd('\n').Split('\n')];
    static ReplayResult VerifyLines(IEnumerable<string> lines) => VerifyText(string.Concat(lines.Select(l => l + "\n")));
    static ReplayResult VerifyText(string text) => Replay.Verify(new StringReader(text), TestTuning.Fixed);
}
