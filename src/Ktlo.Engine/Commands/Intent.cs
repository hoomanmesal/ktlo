namespace Ktlo.Engine;

public sealed record Intent(IntentKind Kind, District District, bool ReadsOnly, string? Service = null, int? Number = null, LogLevel? Level = null);

/// <summary>Exactly one of <see cref="Intent"/> and <see cref="Hint"/> is non-null.</summary>
public sealed record ParseResult(Intent? Intent, string? Hint);
