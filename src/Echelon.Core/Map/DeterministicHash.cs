namespace Echelon.Core.Map;

/// <summary>
/// Platform-independent deterministic hashing and 2D fractal noise for reproducible maps & chunks.
/// </summary>
public static class DeterministicHash
{
    public static ulong Mix64(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }

    public static ulong Combine(ulong seed, int x, int z, ulong salt = 0)
    {
        ulong h = Mix64(seed ^ salt);
        h = Mix64(h ^ unchecked((uint)x));
        h = Mix64(h ^ (unchecked((ulong)(uint)z) << 32 | unchecked((uint)z)));
        return h;
    }

    public static double ToUnitDouble(ulong hash)
        => (hash >> 11) * (1.0 / (1UL << 53));

    public static double ValueNoise2D(double x, double z, ulong seed)
    {
        int x0 = (int)Math.Floor(x);
        int z0 = (int)Math.Floor(z);
        double fx = x - x0;
        double fz = z - z0;
        double ux = fx * fx * (3.0 - 2.0 * fx);
        double uz = fz * fz * (3.0 - 2.0 * fz);

        double n00 = ToUnitDouble(Combine(seed, x0, z0));
        double n10 = ToUnitDouble(Combine(seed, x0 + 1, z0));
        double n01 = ToUnitDouble(Combine(seed, x0, z0 + 1));
        double n11 = ToUnitDouble(Combine(seed, x0 + 1, z0 + 1));

        double nx0 = n00 + (n10 - n00) * ux;
        double nx1 = n01 + (n11 - n01) * ux;
        return nx0 + (nx1 - nx0) * uz;
    }

    public static double Fbm2D(double x, double z, ulong seed, int octaves = 4)
    {
        double sum = 0.0;
        double amp = 0.5;
        double freq = 1.0;
        double norm = 0.0;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * ValueNoise2D(x * freq, z * freq, seed + (ulong)i * 1013UL);
            norm += amp;
            amp *= 0.5;
            freq *= 2.03;
        }
        return sum / norm;
    }
}

public struct DeterministicRng
{
    private ulong _state;

    public DeterministicRng(ulong seed) => _state = seed == 0 ? 0xCAFEBABE12345678UL : seed;

    public ulong NextU64()
    {
        _state = DeterministicHash.Mix64(_state);
        return _state;
    }

    public double NextDouble() => DeterministicHash.ToUnitDouble(NextU64());
    public double NextRange(double min, double max) => min + (max - min) * NextDouble();
    public int NextInt(int minInclusive, int maxExclusive)
        => minInclusive + (int)(NextU64() % (ulong)(maxExclusive - minInclusive));
}
