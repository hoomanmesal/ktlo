namespace Ktlo.Engine;

/// <summary>A fault as data: which modifier it sets, by how much, for how long, and which command ends it.</summary>
public sealed record FaultDefinition(string Id, District District, Modifier Modifier, int Value, int? DurationTicks, IntentKind? EndedBy);

/// <summary>A fault from <see cref="Tuning.Faults"/> that starts at the beginning of <see cref="StartTick"/>.</summary>
public sealed record ScheduledFault(string FaultId, int StartTick);

/// <summary>The faults a shift schedules, either fixed or generated from a seed.</summary>
public sealed record Scenario(IReadOnlyList<ScheduledFault> Faults)
{
    public static Scenario None { get; } = new([]);

    public static Scenario Fixed(params ScheduledFault[] faults) => new([.. faults]);

    /// <summary>
    /// <c>3 + seatCount</c> faults, one per equal window between 00:10 and 20 game minutes before the end.
    /// Each window picks a tick, then a definition, from one <see cref="Rng"/> seeded with <paramref name="seed"/>.
    /// </summary>
    public static Scenario Generate(ulong seed, Tuning tuning, int seatCount)
    {
        if (tuning.Faults.Count == 0) return None;
        var rng = new Rng(seed);
        int count = 3 + seatCount;
        int from = 10 * tuning.TicksPerGameMinute;
        int to = tuning.ShiftGameMinutes * tuning.TicksPerGameMinute - 20 * tuning.TicksPerGameMinute;
        int window = (to - from) / count;
        if (window < 1) throw new ArgumentException("The shift is too short to place the scenario's faults.", nameof(tuning));
        var faults = new List<ScheduledFault>(count);
        for (int i = 0; i < count; i++)
        {
            int tick = from + i * window + rng.NextInt(window);
            var def = tuning.Faults[rng.NextInt(tuning.Faults.Count)];
            faults.Add(new ScheduledFault(def.Id, tick));
        }
        return new Scenario(faults);
    }

    public bool Equals(Scenario? other) => other is not null && Faults.SequenceEqual(other.Faults);

    /// <summary>Integer-only hash, the same in every process.</summary>
    public override int GetHashCode()
    {
        unchecked
        {
            int h = 17;
            foreach (var f in Faults)
            {
                int s = 17;
                foreach (char c in f.FaultId) s = s * 31 + c;
                h = (h * 31 + s) * 31 + f.StartTick;
            }
            return h;
        }
    }
}

/// <summary>Starts and ends scheduled faults, and turns the active ones into modifier totals. Behaviour comes only from a fault's modifier and value; its id is used only to skip a start while the same fault is already active.</summary>
internal static class FaultStep
{
    public static void Run(World w, Tuning t, Scenario scenario, List<GameEvent> events)
    {
        for (int i = w.ActiveFaults.Count - 1; i >= 0; i--)
        {
            var (def, start) = w.ActiveFaults[i];
            if (def.DurationTicks is int d && w.Tick == start + d) End(w, i, null, events);
        }

        foreach (var s in scenario.Faults)
        {
            if (s.StartTick != w.Tick || IsActive(w, s.FaultId)) continue;
            var def = t.Fault(s.FaultId);
            w.ActiveFaults.Add((def, w.Tick));
            if (def.Modifier == Modifier.LogGrowthPercent) w.ApiLogLevel = LogLevel.Debug;
            if (def.Modifier == Modifier.DbBlockedConnsPer100Ticks) w.DbBlockerPid ??= 1000 + w.Rng.NextInt(9000);
            long id = w.NextEventId++;
            Signals.Mark(w, ComponentOf(def.Modifier), id);
            events.Add(new FaultStarted(def.Id) { Id = id, Tick = w.Tick, Visibility = Visibility.Truth, District = def.District });
        }

        // Percent modifiers replace 100; the largest active value wins.
        int? traffic = null, logGrowth = null;
        foreach (var (def, _) in w.ActiveFaults)
        {
            switch (def.Modifier)
            {
                case Modifier.TrafficPercent: traffic = Math.Max(traffic ?? def.Value, def.Value); break;
                case Modifier.LogGrowthPercent: logGrowth = Math.Max(logGrowth ?? def.Value, def.Value); break;
                case Modifier.DbBlockedConnsPer100Ticks:
                    w.BlockedCounter += def.Value;
                    while (w.BlockedCounter >= 100) { w.BlockedCounter -= 100; w.HeldConns = Math.Min(t.DbPoolSize, w.HeldConns + 1); }
                    break;
            }
        }
        w.TrafficPercent = traffic ?? 100;
        w.LogGrowthPercent = logGrowth ?? 100;
    }

    /// <summary>Ends every active fault that sets <paramref name="modifier"/> and is ended by <paramref name="command"/>. <paramref name="causeId"/> is that command's result.</summary>
    public static void EndByCommand(World w, IntentKind command, Modifier modifier, long causeId, List<GameEvent> events)
    {
        for (int i = w.ActiveFaults.Count - 1; i >= 0; i--)
        {
            var def = w.ActiveFaults[i].Def;
            if (def.EndedBy == command && def.Modifier == modifier) End(w, i, causeId, events);
        }
    }

    /// <summary>Removes one active fault, and undoes its side effects unless another active fault has the same modifier.</summary>
    private static void End(World w, int index, long? causeId, List<GameEvent> events)
    {
        var def = w.ActiveFaults[index].Def;
        w.ActiveFaults.RemoveAt(index);
        if (!AnyActive(w, def.Modifier))
        {
            if (def.Modifier == Modifier.DbBlockedConnsPer100Ticks) { w.HeldConns = 0; w.BlockedCounter = 0; w.DbBlockerPid = null; }
            if (def.Modifier == Modifier.LogGrowthPercent) w.ApiLogLevel = LogLevel.Info;
        }
        events.Add(new FaultEnded(def.Id) { Id = w.NextEventId++, Tick = w.Tick, CauseId = causeId, Visibility = Visibility.Truth, District = def.District });
    }

    private static Component ComponentOf(Modifier m) => m switch
    {
        Modifier.TrafficPercent => Component.Traffic,
        Modifier.LogGrowthPercent => Component.Disk,
        _ => Component.Db,
    };

    private static bool AnyActive(World w, Modifier m)
    {
        foreach (var (def, _) in w.ActiveFaults) if (def.Modifier == m) return true;
        return false;
    }

    private static bool IsActive(World w, string id)
    {
        foreach (var (def, _) in w.ActiveFaults) if (def.Id == id) return true;
        return false;
    }
}
