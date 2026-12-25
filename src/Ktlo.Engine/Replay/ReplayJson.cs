using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ktlo.Engine;

/// <summary>Line 1 of a replay. Everything is nullable because the file may be damaged.</summary>
internal sealed record ReplayHeader(ulong? Seed, string? EngineVersion, string? TuningHash, IReadOnlyList<Role>? Players, IReadOnlyList<ReplayFault?>? Faults);

internal sealed record ReplayFault(string? Id, int? Start);

/// <summary>Any later line as it is read: a command (<see cref="Seat"/> and <see cref="Cmd"/>), an event or a hash.</summary>
internal sealed record ReplayLine(int? T, int? Seat, string? Cmd, JsonElement? Ev, string? Hash);

/// <summary>The three kinds of line as they are written.</summary>
internal sealed record ReplayCommandLine(int T, int Seat, string Cmd);
internal sealed record ReplayEventLine(int T, GameEvent Ev);
internal sealed record ReplayHashLine(int T, string Hash);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ReplayHeader))]
[JsonSerializable(typeof(ReplayLine))]
[JsonSerializable(typeof(ReplayCommandLine))]
[JsonSerializable(typeof(ReplayEventLine))]
[JsonSerializable(typeof(ReplayHashLine))]
internal sealed partial class ReplayJson : JsonSerializerContext
{
    public static string Event(GameEvent e) => JsonSerializer.Serialize(new ReplayEventLine(e.Tick, e), Default.ReplayEventLine);

    public static string Command(int tick, int seat, string text) => JsonSerializer.Serialize(new ReplayCommandLine(tick, seat, text), Default.ReplayCommandLine);

    public static string Hash(int tick, ulong hash) => JsonSerializer.Serialize(new ReplayHashLine(tick, Hex(hash)), Default.ReplayHashLine);

    public static string Hex(ulong hash) => hash.ToString("x16");
}
