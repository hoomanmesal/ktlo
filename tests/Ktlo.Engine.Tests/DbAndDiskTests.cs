using Ktlo.Engine;
using static TestGames;

public class DbAndDiskTests
{
    [Fact] public void More_instances_than_the_pool_allows_makes_connection_errors()
    {   // 5 instances want 60 connections, the pool has 50: 100 * 50 / 60 = 83 served
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 5 }); g.Step();
        Assert.Equal(170, g.View(0).Api!.ErrorPermille); Assert.Equal(50, g.View(0).Db!.ConnsInUse);
    }

    [Fact] public void Four_instances_fit_the_pool()
    {
        var g = Solo(TestTuning.Fixed with { ApiInstancesStart = 4 }); g.Step();
        Assert.Equal(0, g.View(0).Api!.ErrorPermille); Assert.Equal(48, g.View(0).Db!.ConnsInUse);
    }

    [Fact] public void Normal_logging_fills_the_disk_slowly()
    {   // 600,000 requests * 14 milli-units = 8,400 units on top of 60,000
        var g = Solo(); while (g.Status == GameStatus.Running) g.Step();
        Assert.Equal(GameStatus.Won, g.Status); Assert.Equal(68, g.View(0).Disk!.UsedPercent);
    }

    [Fact] public void A_full_disk_turns_the_database_read_only_and_writes_fail()
    {
        var g = Solo(TestTuning.Fixed with { DiskStartUsedUnits = 100000 }); g.Step(); g.Step();
        Assert.True(g.View(0).Db!.ReadOnly); Assert.Equal(300, g.View(0).Api!.ErrorPermille);
    }
}
