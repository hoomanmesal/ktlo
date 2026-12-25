using System.Reflection;
using Ktlo.Engine;
using static TestGames;

public class DeterminismTests
{
    [Fact] public void The_same_seed_and_commands_give_the_same_log_twice() => Assert.Equal(Record(42, Script), Record(42, Script));
    [Fact] public void A_different_seed_gives_a_different_log() => Assert.NotEqual(Record(42, Script), Record(43, Script));

    [Fact] public void Generated_shifts_hash_the_same_twice()
    {
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var hashes = HashesOf(seed);
            Assert.True(hashes.Count > 1);
            Assert.Equal(hashes, HashesOf(seed));
        }
    }

    [Fact] public void Every_single_value_in_the_world_changes_the_hash()
    {
        var w = FullWorld();
        // A new collection or object in World must be added to the hash and to the tests here.
        Assert.Equal(["ActiveFaults", "Alerts", "Incident", "MarkerTicks", "Markers", "Pending", "Rng", "RunningActions"], AssertFieldsHashed(w, w));
    }

    [Fact] public void Every_value_inside_an_alert_an_incident_and_a_running_action_changes_the_hash()
    {
        var w = FullWorld();
        Assert.Empty(AssertFieldsHashed(w, w.Alerts[0]));
        Assert.Empty(AssertFieldsHashed(w, w.Incident!));
        Assert.Empty(AssertFieldsHashed(w, w.RunningActions[0]));
    }

    [Fact] public void Lists_markers_the_open_incident_and_the_generator_change_the_hash()
    {
        AssertChanges(w => w.ActiveFaults.Clear());
        AssertChanges(w => w.ActiveFaults[0] = (w.ActiveFaults[0].Def, 6));
        AssertChanges(w => w.ActiveFaults[0] = (TestTuning.Fixed.Faults[1], 5));
        AssertChanges(w => w.Alerts.Clear());
        AssertChanges(w => w.RunningActions.Clear());
        AssertChanges(w => w.Incident = null);
        AssertChanges(w => w.Rng.NextU64());
        for (int i = 0; i < 4; i++)
        {
            AssertChanges(w => w.Markers[i] = 0); // no marker is not the same as marker 0
            AssertChanges(w => w.MarkerTicks[i] = 1);
        }
    }

    static List<ulong> HashesOf(ulong seed)
    {
        var g = Game.Start(new GameConfig(seed, [Role.All], TestTuning.Fixed, Scenario.Generate(seed, TestTuning.Fixed, 1)));
        var hashes = new List<ulong>();
        while (g.Status == GameStatus.Running)
        {
            g.Step();
            if (g.Tick % 200 == 0 || g.Status != GameStatus.Running) hashes.Add(g.StateHash());
        }
        return hashes;
    }

    static World FullWorld()
    {
        var w = new World { Rng = new Rng(1), Incident = new OpenIncident { OpenedTick = 3 } };
        w.ActiveFaults.Add((TestTuning.Fixed.Faults[0], 5));
        w.Alerts.Add(new ActiveAlert { Kind = AlertKind.ApiLatencyHigh, RaisedId = 1, Value = 2, SinceTick = 3 });
        w.RunningActions.Add(new RunningAction(IntentKind.Scale, 0, District.App, 9, 4));
        return w;
    }

    static void AssertChanges(Action<World> change)
    {
        var w = FullWorld();
        var before = w.Hash();
        change(w);
        Assert.NotEqual(before, w.Hash());
    }

    /// <summary>Changes each plain field of <paramref name="target"/> in turn and expects another hash; returns the names of the other fields.</summary>
    static List<string> AssertFieldsHashed(World w, object target)
    {
        var others = new List<string>();
        foreach (var f in target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            var before = w.Hash();
            var old = f.GetValue(target);
            var type = Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType;
            object? changed =
                type == typeof(int) ? old is int i ? i + 1 : 0 :
                type == typeof(long) ? old is long l ? l + 1 : 0L :
                type == typeof(bool) ? !(bool)old! :
                type.IsEnum ? Enum.ToObject(type, Convert.ToInt32(old) + 1) : null;
            if (changed is null) { others.Add(f.Name); continue; }
            f.SetValue(target, changed);
            Assert.True(before != w.Hash(), $"{f.Name} is not in the hash");
            f.SetValue(target, old);
        }
        others.Sort(StringComparer.Ordinal);
        return others;
    }
}
