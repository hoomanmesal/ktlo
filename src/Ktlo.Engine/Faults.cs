namespace Ktlo.Engine;

/// <summary>The faults a shift schedules. Only the empty scenario exists so far.</summary>
public sealed record Scenario
{
    public static Scenario None { get; } = new();
}
