using Ktlo.Engine;

/// <summary>Helpers every test file uses (<c>using static TestGames;</c>). Later tasks add to it.</summary>
static class TestGames
{
    public static Game Solo(Tuning? t = null) => Game.Start(new GameConfig(1, [Role.All], t ?? TestTuning.Fixed, Scenario.None));
    public static List<GameEvent> Run(Game g, int ticks) { var all = new List<GameEvent>(); for (int i = 0; i < ticks; i++) all.AddRange(g.Step()); return all; }
}
