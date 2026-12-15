using Ktlo.Engine;

public class CommandParserTests
{
    [Theory]
    [InlineData("help", IntentKind.Help, District.Overview, true, null)]
    [InlineData("HELP", IntentKind.Help, District.Overview, true, null)]
    [InlineData("status", IntentKind.Status, District.Overview, true, null)]
    [InlineData("df", IntentKind.DiskFree, District.Data, true, null)]
    [InlineData("df -h", IntentKind.DiskFree, District.Data, true, null)]
    [InlineData("  DF   -H ", IntentKind.DiskFree, District.Data, true, null)]
    [InlineData("du /var/log", IntentKind.DiskUsage, District.Data, true, null)]
    [InlineData("du -sh /var/log", IntentKind.DiskUsage, District.Data, true, null)]
    [InlineData("du -sh /var/log/*", IntentKind.DiskUsage, District.Data, true, null)]
    [InlineData("top", IntentKind.Top, District.App, true, null)]
    [InlineData("tail /var/log/api.log", IntentKind.TailLog, District.App, true, null)]
    [InlineData("tail -f /var/log/api.log", IntentKind.TailLog, District.App, true, null)]
    [InlineData("tail -n 50 /var/log/api.log", IntentKind.TailLog, District.App, true, 50)]
    [InlineData("tail -f -n 20 /var/log/api.log", IntentKind.TailLog, District.App, true, 20)]
    [InlineData("select * from pg_stat_activity", IntentKind.DbActivity, District.Data, true, null)]
    [InlineData("select * from pg_stat_activity;", IntentKind.DbActivity, District.Data, true, null)]
    [InlineData("SELECT pid, state FROM pg_stat_activity;", IntentKind.DbActivity, District.Data, true, null)]
    [InlineData("select pg_terminate_backend(4312)", IntentKind.DbTerminate, District.Data, false, 4312)]
    [InlineData("select pg_terminate_backend( 4312 );", IntentKind.DbTerminate, District.Data, false, 4312)]
    [InlineData("logrotate", IntentKind.LogRotate, District.Data, false, null)]
    [InlineData("logrotate -f /etc/logrotate.conf", IntentKind.LogRotate, District.Data, false, null)]
    [InlineData("loglevel api debug", IntentKind.SetLogLevel, District.App, false, null)]
    [InlineData("LogLevel API Info", IntentKind.SetLogLevel, District.App, false, null)]
    [InlineData("restart api", IntentKind.Restart, District.App, false, null)]
    [InlineData("scale api 3", IntentKind.Scale, District.App, false, 3)]
    [InlineData("scale api -1", IntentKind.Scale, District.App, false, -1)]
    [InlineData("scale api 0", IntentKind.Scale, District.App, false, 0)]
    public void Patterns_parse_to_intents(string text, IntentKind kind, District district, bool readsOnly, int? number)
    {
        var r = CommandParser.Parse(text);
        Assert.Null(r.Hint);
        Assert.NotNull(r.Intent);
        Assert.Equal(kind, r.Intent.Kind);
        Assert.Equal(district, r.Intent.District);
        Assert.Equal(readsOnly, r.Intent.ReadsOnly);
        Assert.Equal(number, r.Intent.Number);
    }

    [Fact]
    public void Service_and_level_are_set()
    {
        var i = CommandParser.Parse("loglevel API Debug").Intent!;
        Assert.Equal("api", i.Service);
        Assert.Equal(LogLevel.Debug, i.Level);
        Assert.Equal("api", CommandParser.Parse("restart api").Intent!.Service);
        Assert.Equal("api", CommandParser.Parse("scale api 2").Intent!.Service);
    }

    [Theory]
    [InlineData("", "Type `help` to see what you can run.")]
    [InlineData("   ", "Type `help` to see what you can run.")]
    [InlineData("ls", "command not found: ls. Type `help`.")]
    [InlineData("abcdefghijklmnopqrstuvwxyz", "command not found: abcdefghijklmnopqrst. Type `help`.")]
    [InlineData("scale api", "usage: scale <service> <count>")]
    [InlineData("scale api ۴", "usage: scale <service> <count>")]
    [InlineData("scale api 99999999999", "usage: scale <service> <count>")]
    [InlineData("scale api 1234567890", "usage: scale <service> <count>")]
    [InlineData("scale api 1x", "usage: scale <service> <count>")]
    [InlineData("scale api -", "usage: scale <service> <count>")]
    [InlineData("restart db", "unknown service `db`. Services: api")]
    [InlineData("scale web 2", "unknown service `web`. Services: api")]
    [InlineData("loglevel db info", "unknown service `db`. Services: api")]
    [InlineData("restart", "usage: restart <service>")]
    [InlineData("loglevel api trace", "usage: loglevel <service> <info|debug>")]
    [InlineData("df -x", "usage: df [-h]")]
    [InlineData("help me", "usage: help")]
    [InlineData("select pg_terminate_backend(۴)", "usage: select * from pg_stat_activity; or select pg_terminate_backend(<pid>);")]
    [InlineData("select 1", "usage: select * from pg_stat_activity; or select pg_terminate_backend(<pid>);")]
    [InlineData("tail -n /var/log/api.log", "usage: tail [-f] [-n <lines>] /var/log/api.log")]
    [InlineData("df -h;", "usage: df [-h]")]
    public void Bad_input_gets_a_hint(string text, string hint)
    {
        var r = CommandParser.Parse(text);
        Assert.Null(r.Intent);
        Assert.Equal(hint, r.Hint);
    }

    [Fact] public void Very_long_input_is_refused() => Assert.Equal("Command too long.", CommandParser.Parse(new string('x', 10_000)).Hint);

    [Fact] public void Input_at_max_length_is_not_refused_for_length() =>
        Assert.NotEqual("Command too long.", CommandParser.Parse(new string('x', CommandParser.MaxLength)).Hint);

    [Fact] public void Control_characters_do_not_throw() => Assert.NotNull(CommandParser.Parse("df\0 -h\u001b[2J").Hint);

    [Fact] public void Control_characters_are_not_echoed_in_hints()
    {
        var hint = CommandParser.Parse("\u001b[2Jls").Hint!;
        Assert.DoesNotContain('\u001b', hint);
    }
}
