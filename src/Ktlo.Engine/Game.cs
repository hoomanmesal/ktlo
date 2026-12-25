namespace Ktlo.Engine;

public sealed record GameConfig(ulong Seed, IReadOnlyList<Role> Seats, Tuning Tuning, Scenario Scenario);

/// <summary>One shift. Advances one tick per <see cref="Step"/>; has no I/O and no clock of its own.</summary>
public sealed class Game
{
    private readonly Tuning _t;
    private readonly Scenario _scenario;
    private readonly World _w;
    private readonly Role[] _seats;

    private Game(GameConfig config)
    {
        _t = config.Tuning;
        _scenario = config.Scenario;
        _seats = [.. config.Seats];
        _w = new World { Rng = new Rng(config.Seed) };
        _w.ApiInstancesUp = _t.ApiInstancesStart;
        _w.ApiInstancesTotal = _t.ApiInstancesStart;
        _w.ApiLatencyMs = _t.BaseLatencyMs;
        _w.BudgetLeft = Flow.StartingBudget(_t);
        _w.DiskMilli = (long)_t.DiskStartUsedUnits * 1000;
    }

    public static Game Start(GameConfig config)
    {
        if (config.Seats.Count == 0) throw new ArgumentException("A game needs at least one seat.", nameof(config));
        if (config.Tuning.HourShapePercent.Count == 0) throw new ArgumentException("The traffic shape needs at least one hour.", nameof(config));
        if (config.Tuning.TicksPerGameMinute < 1 || config.Tuning.ShiftGameMinutes < 1) throw new ArgumentException("The shift needs at least one game minute and one tick per game minute.", nameof(config));
        int shiftTicks = config.Tuning.ShiftGameMinutes * config.Tuning.TicksPerGameMinute;
        foreach (var f in config.Scenario.Faults)
        {
            var def = config.Tuning.Fault(f.FaultId);
            if (f.StartTick < 1 || f.StartTick > shiftTicks) throw new ArgumentException($"Fault '{f.FaultId}' starts at tick {f.StartTick}, outside 1..{shiftTicks}.", nameof(config));
            if (def.DurationTicks < 1) throw new ArgumentException($"Fault '{f.FaultId}' has a duration below 1 tick.", nameof(config));
        }
        return new Game(config);
    }

    public int Tick => _w.Tick;
    public GameStatus Status => _w.Status;

    /// <summary>
    /// Stores a command; it is applied at the start of the next <see cref="Step"/>. Does nothing once the shift has ended.
    /// Throws <see cref="ArgumentOutOfRangeException"/> for a seat that does not exist.
    /// </summary>
    public void Submit(int seat, string commandText)
    {
        RoleOf(seat);
        if (_w.Status != GameStatus.Running) return;
        const int max = CommandParser.MaxLength + 1; // enough for the parser to see it is too long
        _w.Pending.Add((seat, commandText.Length > max ? commandText[..max] : commandText));
    }

    /// <summary>Advances one tick and returns every event, Truth included. Does nothing once the shift has ended.</summary>
    public IReadOnlyList<GameEvent> Step()
    {
        if (_w.Status != GameStatus.Running) return [];
        var events = new List<GameEvent>();
        _w.Tick++;

        CommandRunner.CompleteDue(_w, _t, events);
        CommandRunner.ApplyPending(_w, _t, _seats, events);
        FaultStep.Run(_w, _t, _scenario, events);
        Flow.ApiStep(_w, _t);
        Signals.Run(_w, _t, events);

        if (_w.BudgetLeft <= 0) EndShift(GameStatus.Lost, events);
        else if (_w.Tick == _t.ShiftGameMinutes * _t.TicksPerGameMinute) EndShift(GameStatus.Won, events);
        return events;
    }

    /// <summary>
    /// The shift as one seat sees it: the overview, and only the parts its role sees.
    /// Throws <see cref="ArgumentOutOfRangeException"/> for a seat that does not exist.
    /// </summary>
    public SeatView View(int seat)
    {
        var role = RoleOf(seat);
        bool app = Fog.Sees(role, District.App), data = Fog.Sees(role, District.Data), network = Fog.Sees(role, District.Network);
        var api = new ApiView(_w.ApiInstancesUp, _w.ApiInstancesTotal, _w.ApiQueue, _w.ApiLatencyMs, Flow.ErrorPermille(_w), _w.ApiLogLevel);
        var db = new DbView(_t.DbPoolSize, _w.DbConnsInUse, _w.DbReadOnly);
        var disk = new DiskView(Flow.DiskUsedPercent(_w, _t));
        var alerts = _w.Alerts.ConvertAll(a => new AlertView(a.Kind, Signals.DistrictOf(a.Kind), a.Value, a.SinceTick));
        return new SeatView(_w.Tick, Clock(_w, _t), _w.Status, UptimePermyriad(_w), _w.BudgetLeft, alerts,
            app ? api : null, data ? db : null, data ? disk : null, network ? new TrafficView(_w.Arrivals) : null);
    }

    /// <summary>
    /// The events one seat may see, in the same order. Truth events never pass.
    /// Throws <see cref="ArgumentOutOfRangeException"/> for a seat that does not exist.
    /// </summary>
    public IReadOnlyList<GameEvent> VisibleTo(int seat, IReadOnlyList<GameEvent> events)
    {
        var role = RoleOf(seat);
        return [.. events.Where(e => Fog.Shows(e, seat, role))];
    }

    /// <summary>A hash of the whole shift state. Two shifts with the same config and commands have the same hash at every tick.</summary>
    public ulong StateHash() => _w.Hash();

    private Role RoleOf(int seat) =>
        seat >= 0 && seat < _seats.Length ? _seats[seat] : throw new ArgumentOutOfRangeException(nameof(seat), seat, "There is no such seat.");

    internal static int UptimePermyriad(World w) => w.Total == 0 ? 10000 : (int)((w.Total - w.TotalBad) * 10000 / w.Total);

    internal static string Clock(World w, Tuning t)
    {
        int gameMinute = w.Tick / t.TicksPerGameMinute;
        return $"{gameMinute / 60:D2}:{gameMinute % 60:D2}";
    }

    private void EndShift(GameStatus outcome, List<GameEvent> events)
    {
        _w.Status = outcome;
        events.Add(new ShiftEnded(outcome)
        {
            Id = _w.NextEventId++, Tick = _w.Tick, Visibility = Visibility.Everyone, District = District.Overview,
        });
    }
}
