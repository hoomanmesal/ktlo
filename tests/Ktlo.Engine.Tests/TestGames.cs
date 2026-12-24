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
}
