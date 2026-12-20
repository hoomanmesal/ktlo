using Ktlo.Engine;

public class RngTests
{
    [Fact] public void Splitmix64_matches_reference_values_for_seed_0()
    {
        var r = new Rng(0);
        Assert.Equal(0xE220A8397B1DCDAFUL, r.NextU64());
        Assert.Equal(0x6E789E6AA1B965F4UL, r.NextU64());
        Assert.Equal(0x06C45D188009454FUL, r.NextU64());
    }

    [Fact] public void NextInt_stays_in_range() { var r = new Rng(7); for (int i = 0; i < 10_000; i++) Assert.InRange(r.NextInt(3, 9), 3, 8); }

    [Fact] public void NextInt_rejects_zero_or_negative_max() => Assert.Throws<ArgumentOutOfRangeException>(() => new Rng(1).NextInt(0));
}
