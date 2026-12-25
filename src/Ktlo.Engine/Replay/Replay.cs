using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Ktlo.Engine;

/// <summary>
/// <see cref="Reason"/> is null on a match, else one of: <c>engine version</c>, <c>tuning</c>, <c>truncated</c>,
/// <c>unreadable line n</c>, <c>events differ</c>, <c>hash differs</c>. <see cref="MismatchTick"/> is null when no tick was compared.
/// </summary>
public sealed record ReplayResult(bool Matches, int? MismatchTick, string? Reason);

/// <summary>Plays a recorded shift again and checks that everything in it happens again.</summary>
public static class Replay
{
    private const string Truncated = "truncated", EventsDiffer = "events differ", HashDiffers = "hash differs";

    /// <summary>Never throws for bad input; the result says what is wrong with it.</summary>
    public static ReplayResult Verify(TextReader input, Tuning tuning)
    {
        if (input.ReadLine() is not { } first) return Fail(null, Truncated);
        if (Parse(first, ReplayJson.Default.ReplayHeader) is not { EngineVersion: { } version, TuningHash: { } tuningHash } header) return Unreadable(1);
        if (version != EngineInfo.Version) return Fail(null, "engine version");
        if (tuningHash != ReplayJson.Hex(tuning.Hash())) return Fail(null, "tuning");
        if (Start(header, tuning) is not { } game) return Unreadable(1);

        var lines = new List<(string Text, ReplayLine Line)>();
        while (input.ReadLine() is { } text)
        {
            if (Parse(text, ReplayJson.Default.ReplayLine) is not { } line || !IsValid(line, header.Players!.Count)) return Unreadable(lines.Count + 2);
            lines.Add((text, line));
        }
        return Compare(game, tuning, lines);
    }

    private static ReplayResult Compare(Game game, Tuning tuning, List<(string Text, ReplayLine Line)> lines)
    {
        int next = 0;
        while (game.Status == GameStatus.Running)
        {
            for (; next < lines.Count && lines[next].Line is { Cmd: { } cmd } c && c.T == game.Tick; next++) game.Submit(c.Seat!.Value, cmd);
            if (next == lines.Count) return Fail(game.Tick, Truncated);

            foreach (var e in game.Step())
            {
                if (next == lines.Count) return Fail(game.Tick, Truncated);
                if (lines[next++].Text != ReplayJson.Event(e)) return Fail(game.Tick, EventsDiffer);
            }
            if (!RecordedGame.HashDue(game, tuning)) continue;
            if (next == lines.Count) return Fail(game.Tick, Truncated);
            var (text, line) = lines[next++];
            if (text != ReplayJson.Hash(game.Tick, game.StateHash())) return Fail(game.Tick, line.Ev is null ? HashDiffers : EventsDiffer);
        }
        // Nothing may follow the end-of-shift hash.
        return next == lines.Count ? new ReplayResult(true, null, null) : Fail(game.Tick, lines[next].Line.Hash is null ? EventsDiffer : HashDiffers);
    }

    /// <summary>The recorded game at tick 0, or null when the header does not describe one.</summary>
    private static Game? Start(ReplayHeader header, Tuning tuning)
    {
        if (header is not { Seed: { } seed, Players: { } players, Faults: { } faults }) return null;
        foreach (var role in players) if (!Enum.IsDefined(role)) return null;
        var scheduled = new List<ScheduledFault>();
        foreach (var f in faults)
        {
            if (f is not { Id: { } id, Start: { } start }) return null;
            scheduled.Add(new ScheduledFault(id, start));
        }
        try { return Game.Start(new GameConfig(seed, players, tuning, new Scenario(scheduled))); }
        catch (ArgumentException) { return null; } // no players, an unknown fault or a start outside the shift
    }

    /// <summary>Exactly one of a command by an existing seat, an event and a hash, with its tick.</summary>
    private static bool IsValid(ReplayLine line, int seats) => line switch
    {
        { T: null } => false,
        { Cmd: not null, Ev: null, Hash: null } => line.Seat >= 0 && line.Seat < seats,
        { Cmd: null, Ev: { } ev, Hash: null } => ev.ValueKind == JsonValueKind.Object,
        { Cmd: null, Ev: null, Hash: not null } => true,
        _ => false,
    };

    private static T? Parse<T>(string text, JsonTypeInfo<T> type) where T : class
    {
        try { return JsonSerializer.Deserialize(text, type); }
        catch (Exception e) when (e is JsonException or ArgumentException) { return null; } // ArgumentException: text that is not valid UTF-16
    }

    private static ReplayResult Unreadable(int line) => Fail(null, $"unreadable line {line}");

    private static ReplayResult Fail(int? tick, string reason) => new(false, tick, reason);
}
