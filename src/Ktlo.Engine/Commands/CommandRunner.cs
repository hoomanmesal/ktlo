namespace Ktlo.Engine;

/// <summary>Applies submitted commands: one <see cref="CommandResult"/> per input.</summary>
internal static class CommandRunner
{
    /// <summary>Applies the inputs submitted since the last tick, in seat order, then in the order submitted.</summary>
    public static void ApplyPending(World w, int seatCount, List<GameEvent> events)
    {
        for (int seat = 0; seat < seatCount; seat++)
            foreach (var p in w.Pending)
                if (p.Seat == seat) Apply(w, seat, p.Text, events);
        w.Pending.Clear();
    }

    private static void Apply(World w, int seat, string text, List<GameEvent> events)
    {
        var (intent, hint) = CommandParser.Parse(text);
        IReadOnlyList<string> output = hint is null ? [] : [hint];
        events.Add(new CommandResult(text, intent is not null, output)
        {
            Id = w.NextEventId++, Tick = w.Tick, Visibility = Visibility.SeatOnly, District = intent?.District ?? District.Overview, Seat = seat,
        });
    }
}
