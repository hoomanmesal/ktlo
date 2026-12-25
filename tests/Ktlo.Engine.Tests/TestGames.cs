using Ktlo.Engine;

/// <summary>Helpers every test file uses (<c>using static TestGames;</c>). Later tasks add to it.</summary>
static class TestGames
{
    public static Game Solo(Tuning? t = null) => Game.Start(new GameConfig(1, [Role.All], t ?? TestTuning.Fixed, Scenario.None));
    public static Game Two() => Game.Start(new GameConfig(1, [Role.All, Role.All], TestTuning.Fixed, Scenario.None));
    public static Game Team() => Game.Start(new GameConfig(1, [Role.App, Role.Data, Role.Network, Role.Runbook], TestTuning.Fixed, Scenario.None));
    public static CommandResult Result(IEnumerable<GameEvent> events, int seat) => events.OfType<CommandResult>().Single(r => r.Seat == seat);
    public static List<GameEvent> Run(Game g, int ticks) { var all = new List<GameEvent>(); for (int i = 0; i < ticks; i++) all.AddRange(g.Step()); return all; }
    public static Game With(params ScheduledFault[] f) => With(TestTuning.Fixed, f);
    public static Game With(Tuning t, params ScheduledFault[] f) => Game.Start(new GameConfig(1, [Role.All], t, Scenario.Fixed(f)));

    public static readonly (int, string)[] Script = [(300, "df -h"), (900, "scale api 4"), (2000, "logrotate"), (2500, "nonsense")];
    public static string Record(ulong seed, params (int tick, string cmd)[] script)
    {
        var sw = new StringWriter();
        var cfg = new GameConfig(seed, [Role.All], TestTuning.Fixed, Scenario.Fixed(new ScheduledFault("disk-filling", 1200), new ScheduledFault("traffic-spike", 3000)));
        var rg = new RecordedGame(cfg, sw);
        while (rg.Game.Status == GameStatus.Running) { foreach (var s in script) if (s.tick == rg.Game.Tick) rg.Submit(0, s.cmd); rg.Step(); }
        return sw.ToString();
    }
}
