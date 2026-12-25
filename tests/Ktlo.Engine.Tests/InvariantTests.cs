using Ktlo.Engine;

public class InvariantTests
{
    public static TheoryData<ulong> Seeds => [.. Enumerable.Range(1, 200).Select(i => (ulong)i)];

    [Theory] [MemberData(nameof(Seeds))]
    public void Random_commands_never_break_the_engine(ulong seed)
    {
        var tuning = TestTuning.Fixed;
        var g = Game.Start(new GameConfig(seed, [Role.All], tuning, Scenario.Generate(seed, tuning, 1)));
        var rng = new Rng(seed);
        for (int i = 0; i < 3000; i++)
        {
            if (rng.NextInt(10) == 0) g.Submit(0, RandomLine(rng));
            g.Step();

            var v = g.View(0);
            Assert.InRange(v.Db!.ConnsInUse, 0, v.Db.PoolSize);
            Assert.InRange(v.Api!.Queue, 0, int.MaxValue);
            Assert.InRange(v.Disk!.UsedPercent, 0, 100);
            Assert.InRange(v.Api.InstancesTotal, 0, 8);
            Assert.InRange(v.Api.InstancesUp, 0, v.Api.InstancesTotal);
            Assert.InRange(v.UptimePermyriad, 0, 10000);
            Assert.InRange(v.Api.ErrorPermille, 0, 1000);
        }
    }

    static string RandomLine(Rng rng)
    {
        int n = rng.NextInt(-5, 21), pid = rng.NextInt(10000);
        string[] lines =
        [
            "help", "status", "df", "df -h", "du /var/log", "du -sh /var/log", "du -sh /var/log/*", "top",
            "tail /var/log/api.log", "tail -f /var/log/api.log", $"tail -n {n} /var/log/api.log",
            "select * from pg_stat_activity;", $"select pg_terminate_backend({pid});",
            "logrotate", "logrotate -f /etc/logrotate.conf", "loglevel api info", "loglevel api debug",
            "restart api", $"scale api {n}",
            "", "   ", "ls -la", "scale api ۴", new string('x', 300),
        ];
        return lines[rng.NextInt(lines.Length)];
    }
}
