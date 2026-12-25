using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ktlo.Engine;

/// <summary>Line 1 of a replay. Everything is nullable because the file may be damaged.</summary>
internal sealed record ReplayHeader(ulong? Seed, string? EngineVersion, string? TuningHash, IReadOnlyList<Role>? Players, IReadOnlyList<ReplayFault?>? Faults);

internal sealed record ReplayFault(string? Id, int? Start);

/// <summary>Any later line: a command (<see cref="Seat"/> and <see cref="Cmd"/>), an event or a hash.</summary>
internal sealed record ReplayLine(int? T, int? Seat = null, string? Cmd = null, JsonElement? Ev = null, string? Hash = null);

/// <summary>An event line as it is written.</summary>
internal sealed record ReplayEventLine(int T, GameEvent Ev);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ReplayHeader))]
[JsonSerializable(typeof(ReplayLine))]
[JsonSerializable(typeof(ReplayEventLine))]
internal sealed partial class ReplayJson : JsonSerializerContext
{
    public static string Event(GameEvent e) => JsonSerializer.Serialize(new ReplayEventLine(e.Tick, e), Default.ReplayEventLine);

    public static string Command(int tick, int seat, string text) => $"{{\"t\":{tick},\"seat\":{seat},\"cmd\":{JsonSerializer.Serialize(text, Default.String)}}}";

    public static string Hash(int tick, ulong hash) => $"{{\"t\":{tick},\"hash\":\"{Hex(hash)}\"}}";

    public static string Hex(ulong hash) => hash.ToString("x16");
}
