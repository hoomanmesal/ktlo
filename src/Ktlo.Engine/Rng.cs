namespace Ktlo.Engine;

/// <summary>SplitMix64: the engine's own seeded generator, stable across .NET versions.</summary>
public sealed class Rng
{
    public Rng(ulong seed) => State = seed;

    public ulong State { get; private set; }

    public ulong NextU64()
    {
        State += 0x9E3779B97F4A7C15UL;
        ulong z = State;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public int NextInt(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        return (int)(NextU64() % (ulong)maxExclusive);
    }

    public int NextInt(int min, int maxExclusive) => min + NextInt(maxExclusive - min);
}
