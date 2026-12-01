using System;
using System.Collections.Generic;

namespace QueuingModelCalculator;

// Produces every random value the simulator needs:
//   Exponential : -Mean * ln(R)
//   Uniform     : a + (b - a) * R
//   Gamma       : -θ * ln(R1 * R2 * ... * Rk)      (k whole number, θ = Mean / k)
//   Normal      : μ + σZ                           (Z standard normal, Box-Muller)
//   Poisson     : interarrival picked from a CDF lookup table
//   Priority    : LCG, then 1 + (X mod 3)
// Times that come out zero or negative are ignored and drawn again. Service times are
// additionally rounded to whole numbers (see NextServiceTime).
public sealed class RandomVariateGenerator
{
    // Linear congruential generator for priorities:  X(n+1) = (a * X(n) + c) mod m
    private const ulong LcgA = 1103515245UL;
    private const ulong LcgC = 12345UL;
    private const ulong LcgM = 2147483648UL;      // 2^31

    private const int MaxRedraws = 100000;

    private readonly Random rng;
    private ulong lcgState;                        // X0 is the seed (or random if none)

    public RandomVariateGenerator(int? seed)
    {
        rng = seed.HasValue ? new Random(seed.Value) : new Random();
        lcgState = seed.HasValue ? (ulong)(uint)seed.Value % LcgM : (ulong)rng.Next();
    }

    // Uniform random number R in (0, 1]; never zero, so ln(R) is always defined.
    private double NextR() => 1.0 - rng.NextDouble();

    // Priority 1 (highest), 2 or 3 (lowest).
    public int NextPriority()
    {
        lcgState = (LcgA * lcgState + LcgC) % LcgM;
        return 1 + (int)(lcgState % 3);
    }

    // One random time from a non-Poisson distribution. Non-positive values are re-drawn.
    public double NextTime(DistributionSpec spec)
    {
        for (int attempt = 0; attempt < MaxRedraws; attempt++)
        {
            double value = Raw(spec);
            if (double.IsFinite(value) && value > 0) return value;
        }
        throw new InvalidOperationException(
            "The distribution parameters almost never give a positive time. Check the mean and spread.");
    }

    // One random SERVICE time as a whole number: the drawn value is rounded to the nearest
    // integer (0.5 rounds up). A result of 0 or less is not allowed, so it is discarded and
    // a new value is drawn. Works the same for Exponential, Uniform, Gamma and Normal.
    public double NextServiceTime(DistributionSpec spec)
    {
        for (int attempt = 0; attempt < MaxRedraws; attempt++)
        {
            double value = Math.Round(Raw(spec), MidpointRounding.AwayFromZero);
            if (double.IsFinite(value) && value >= 1) return value;
        }
        throw new InvalidOperationException(
            "Service times are whole numbers of at least 1, but these parameters almost never give one. " +
            "Increase the mean service time.");
    }

    // One random INTERARRIVAL time for G arrivals as a whole number (rounded to the nearest
    // integer, 0.5 rounds up). 0 is allowed (two customers arrive at the same time), like in
    // the Poisson table. Non-positive raw draws are discarded and redrawn by NextTime.
    public double NextInterarrival(DistributionSpec spec) =>
        Math.Round(NextTime(spec), MidpointRounding.AwayFromZero);






private double SampleGamma(double shape)
{
    // For shape values below 1, use the Gamma(shape + 1) transformation.
    if (shape < 1.0)
    {
        double gamma = SampleGamma(shape + 1.0);
        return gamma * Math.Pow(NextR(), 1.0 / shape);
    }

    // Marsaglia-Tsang algorithm for shape >= 1.
    double d = shape - 1.0 / 3.0;
    double c = 1.0 / Math.Sqrt(9.0 * d);

    while (true)
    {
        double z = Math.Sqrt(-2.0 * Math.Log(NextR()))
                   * Math.Cos(2.0 * Math.PI * rng.NextDouble());

        double v = 1.0 + c * z;

        if (v <= 0)
            continue;

        v = v * v * v;

        double u = NextR();

        if (u < 1.0 - 0.0331 * z * z * z * z)
            return d * v;

        if (Math.Log(u) < 0.5 * z * z + d * (1.0 - v + Math.Log(v)))
            return d * v;
    }
}








    private double Raw(DistributionSpec spec)
    {
        switch (spec.Kind)
        {
            case DistributionKind.Exponential:
                return -spec.Mean * Math.Log(NextR());

            case DistributionKind.Uniform:
                return spec.Minimum + (spec.Maximum - spec.Minimum) * NextR();

            case DistributionKind.Gamma:
{
    double shape = spec.Shape;
    double scale = spec.Mean / shape;

    return scale * SampleGamma(shape);
}

            case DistributionKind.Normal:
            {
                double z = Math.Sqrt(-2.0 * Math.Log(NextR())) * Math.Cos(2.0 * Math.PI * rng.NextDouble());
                return spec.Mean + spec.StdDev * z;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(spec));
        }
    }

    // ---------------------------------------------------------------
    // Poisson arrivals
    // ---------------------------------------------------------------

    // Builds the lookup table:
    //   * Poisson CDF for 0, 1, 2, ... rounded to 4 decimals, stopping at the first
    //     value where the CDF reaches 0.9999 (or 1).
    //   * Lookup column: 0.0000 for the first row, then previous CDF + 0.0001.
    //   * Row n stands for an interarrival of n - 1.
    // "mean" is the mean interarrival time (the reciprocal of the arrival rate).
    public static List<PoissonLookupRow> BuildPoissonLookup(double mean)
    {
        if (!double.IsFinite(mean) || mean <= 0)
            throw new ArgumentException("Poisson mean must be a finite number greater than zero.");
        if (mean > 500)
            throw new ArgumentException("Poisson mean must not exceed 500.");

        var rows = new List<PoissonLookupRow>();
        double pmf = Math.Exp(-mean);
        double cumulative = 0;
        double previousCdf = 0;

        for (int n = 0; n < 5000; n++)
        {
            if (n > 0) pmf *= mean / n;
            cumulative += pmf;

            double cdf = Math.Min(1.0, Math.Round(cumulative, 4, MidpointRounding.AwayFromZero));
            double lookup = n == 0 ? 0.0 : Math.Round(previousCdf + 0.0001, 4, MidpointRounding.AwayFromZero);
            rows.Add(new PoissonLookupRow(n + 1, cdf, lookup, n));

            previousCdf = cdf;
            if (cdf >= 0.9999) break;
        }
        return rows;
    }

    // Draws R and returns the interarrival of the bin it falls in: the first row whose
    // CDF is at least R. An R in the tiny gap between two bins goes to the next bin up,
    // and an R above the last CDF goes to the last bin.
    public int NextPoissonInterarrival(IReadOnlyList<PoissonLookupRow> lookup)
    {
        double r = rng.NextDouble();
        foreach (var row in lookup)
            if (r <= row.Cdf) return row.MinutesBetweenArrivals;
        return lookup[lookup.Count - 1].MinutesBetweenArrivals;
    }
}
