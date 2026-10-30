using System;

namespace QueuingModelCalculator;

public enum TimeUnit { Second, Minute, Hour }
public enum InputBasis { Mean, Rate }
public enum DistributionKind { Exponential, Normal, Gamma, Uniform }

// All moments returned by this class use seconds (variance uses seconds squared).
public sealed record DistributionMoments(double Mean, double Variance)
{
    public double Rate => 1 / Mean;
}

public static class DistributionCalculations
{
    public static double SecondsPerUnit(TimeUnit unit) => unit switch
    {
        TimeUnit.Second => 1, TimeUnit.Minute => 60, TimeUnit.Hour => 3600,
        _ => throw new ArgumentOutOfRangeException(nameof(unit))
    };

    public static void Positive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0)
            throw new ArgumentException($"{name} must be a finite number greater than zero.");
    }

    public static void NonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentException($"{name} must be a finite nonnegative number.");
    }

    public static DistributionMoments Calculate(DistributionKind kind, InputBasis basis,
        TimeUnit unit, double value, double parameter = 0)
    {
        double factor = SecondsPerUnit(unit);
        double mean, variance;
        if (kind == DistributionKind.Uniform)
        {
            NonNegative(value, "Minimum time");
            Positive(parameter, "Maximum time");
            if (parameter <= value) throw new ArgumentException("Maximum time must exceed minimum time.");
            double lower = value * factor, upper = parameter * factor;
            mean = lower / 2 + upper / 2;
            double width = upper - lower;
            variance = width * width / 12;
        }
        else
        {
            Positive(value, basis == InputBasis.Rate ? "Rate" : "Mean time");
            mean = basis switch
            {
                InputBasis.Mean => value * factor,
                InputBasis.Rate => factor / value,
                _ => throw new ArgumentOutOfRangeException(nameof(basis))
            };
            switch (kind)
            {
                case DistributionKind.Exponential: variance = mean * mean; break;
                case DistributionKind.Normal:
                    NonNegative(parameter, "Standard deviation");
                    double sd = parameter * factor;
                    variance = sd * sd;
                    break;
                case DistributionKind.Gamma:
                    Positive(parameter, "Gamma shape k");
                    variance = mean * (mean / parameter);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
        Positive(mean, "Converted mean time");
        Positive(1 / mean, "Converted rate");
        NonNegative(variance, "Calculated variance");
        if (variance == 0 && kind != DistributionKind.Normal)
            throw new ArgumentException("Parameters are too small to represent the variance reliably.");
        return new(mean, variance);
    }
}
