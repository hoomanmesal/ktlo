using Ktlo.Engine;
using static TestGames;

public class SignalTests
{
    [Fact] public void Tuning_hash_covers_every_signal_number()
    {
        var t = TestTuning.Fixed; ulong hash = t.Hash();
        Assert.NotEqual(hash, (t with { DiskAlertPercent = 91 }).Hash());
        Assert.NotEqual(hash, (t with { ErrorAlertPermille = 21 }).Hash());
        Assert.NotEqual(hash, (t with { ConnAlertPercent = 99 }).Hash());
        Assert.NotEqual(hash, (t with { AlertClearTicks = 21 }).Hash());
        Assert.NotEqual(hash, (t with { IncidentQuietTicks = 41 }).Hash());
    }
}
