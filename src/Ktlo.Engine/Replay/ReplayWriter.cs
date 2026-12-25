using System.Text.Json;

namespace Ktlo.Engine;

/// <summary>Writes a shift as JSON lines: a header, then commands, events and state hashes. Lines end with \n on every platform.</summary>
public sealed class ReplayWriter
{
    private readonly TextWriter _output;

    /// <summary>Writes the header line at once.</summary>
    public ReplayWriter(TextWriter output, GameConfig config)
    {
        _output = output;
        var header = new ReplayHeader(config.Seed, EngineInfo.Version, ReplayJson.Hex(config.Tuning.Hash()), config.Seats,
            [.. config.Scenario.Faults.Select(f => new ReplayFault(f.FaultId, f.StartTick))]);
        WriteLine(JsonSerializer.Serialize(header, ReplayJson.Default.ReplayHeader));
    }

    /// <summary>A command submitted while the game was at <paramref name="tick"/>; the next step applies it.</summary>
    public void Command(int tick, int seat, string text) => WriteLine(ReplayJson.Command(tick, seat, text));

    public void Events(IReadOnlyList<GameEvent> events)
    {
        foreach (var e in events) WriteLine(ReplayJson.Event(e));
    }

    public void Hash(int tick, ulong hash) => WriteLine(ReplayJson.Hash(tick, hash));

    private void WriteLine(string line)
    {
        _output.Write(line);
        _output.Write('\n');
    }
}

/// <summary>A game that writes its own replay while it is played.</summary>
public sealed class RecordedGame
{
    private readonly ReplayWriter _writer;
    private readonly Tuning _tuning;

    public RecordedGame(GameConfig config, TextWriter output)
    {
        Game = Game.Start(config);
        _tuning = config.Tuning;
        _writer = new ReplayWriter(output, config);
    }

    public Game Game { get; }

    /// <summary>As <see cref="Game.Submit"/>. A command the game ignores or refuses is not written.</summary>
    public void Submit(int seat, string text)
    {
        Game.Submit(seat, text);
        if (Game.Status == GameStatus.Running) _writer.Command(Game.Tick, seat, text);
    }

    public IReadOnlyList<GameEvent> Step()
    {
        if (Game.Status != GameStatus.Running) return [];
        var events = Game.Step();
        _writer.Events(events);
        if (HashDue(Game, _tuning)) _writer.Hash(Game.Tick, Game.StateHash());
        return events;
    }

    /// <summary>Whether a hash line follows the tick just played: every <see cref="Tuning.HashEveryTicks"/> ticks and at the end of the shift.</summary>
    internal static bool HashDue(Game game, Tuning t) =>
        game.Status != GameStatus.Running || (t.HashEveryTicks > 0 && game.Tick % t.HashEveryTicks == 0);
}
