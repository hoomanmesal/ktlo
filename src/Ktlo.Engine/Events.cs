using System.Text.Json.Serialization;

namespace Ktlo.Engine;

/// <summary>Everything that happens in a shift. Ids start at 1 and rise by 1. The attributes shape its line in a replay file.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ShiftEnded), nameof(ShiftEnded))]
[JsonDerivedType(typeof(FaultStarted), nameof(FaultStarted))]
[JsonDerivedType(typeof(FaultEnded), nameof(FaultEnded))]
[JsonDerivedType(typeof(CommandResult), nameof(CommandResult))]
[JsonDerivedType(typeof(ActionCompleted), nameof(ActionCompleted))]
[JsonDerivedType(typeof(AlertRaised), nameof(AlertRaised))]
[JsonDerivedType(typeof(AlertCleared), nameof(AlertCleared))]
[JsonDerivedType(typeof(DbReadOnlyChanged), nameof(DbReadOnlyChanged))]
[JsonDerivedType(typeof(IncidentOpened), nameof(IncidentOpened))]
[JsonDerivedType(typeof(IncidentClosed), nameof(IncidentClosed))]
public abstract record GameEvent
{
    [JsonPropertyOrder(-5)] public long Id { get; init; }
    [JsonIgnore] public int Tick { get; init; } // the line's own "t"
    [JsonPropertyOrder(-4), JsonPropertyName("cause")] public long? CauseId { get; init; }
    [JsonPropertyOrder(-2)] public Visibility Visibility { get; init; }
    [JsonPropertyOrder(-1)] public District District { get; init; }
    [JsonPropertyOrder(-3)] public int? Seat { get; init; }
}

/// <summary>The shift is over, won at 06:00 or lost when the budget ran out.</summary>
public sealed record ShiftEnded(GameStatus Outcome) : GameEvent;

/// <summary>A scheduled fault became active. Truth only; players see its symptoms.</summary>
public sealed record FaultStarted(string FaultId) : GameEvent;

/// <summary>A fault stopped being active. Truth only.</summary>
public sealed record FaultEnded(string FaultId) : GameEvent;

/// <summary>The one answer to one submitted command. Only the seat that typed it sees it.</summary>
public sealed record CommandResult(string Input, bool Accepted, IReadOnlyList<string> Output) : GameEvent;

/// <summary>An action that takes time has finished. <see cref="GameEvent.Seat"/> is who ran it.</summary>
public sealed record ActionCompleted(IntentKind Kind, string Summary) : GameEvent;

/// <summary>Something is observably wrong. <see cref="Value"/> is the measurement on the tick it was raised.</summary>
public sealed record AlertRaised(AlertKind Kind, int Value) : GameEvent;

/// <summary>An alert's condition has been false for <see cref="Tuning.AlertClearTicks"/> ticks in a row.</summary>
public sealed record AlertCleared(AlertKind Kind) : GameEvent;

/// <summary>The database stopped or resumed accepting writes.</summary>
public sealed record DbReadOnlyChanged(bool ReadOnly) : GameEvent;

/// <summary>The budget started burning. Numbers start at 1 in each shift.</summary>
public sealed record IncidentOpened(int Number) : GameEvent;

/// <summary>
/// The budget has not burned for <see cref="Tuning.IncidentQuietTicks"/> ticks in a row.
/// <see cref="DurationTicks"/> runs from opening to the last bad tick, inclusive.
/// </summary>
public sealed record IncidentClosed(int Number, int DurationTicks, long BadRequests) : GameEvent;
