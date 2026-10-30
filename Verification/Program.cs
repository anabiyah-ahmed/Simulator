using QueuingModelCalculator;
int count = 0;
void Equal(double actual, double expected)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > 1e-9 * Math.Max(1, Math.Abs(expected)))
        throw new Exception($"Expected {expected}, got {actual}");
    count++;
}
void Reject(Action action)
{
    try { action(); } catch (ArgumentException) { count++; return; } catch (InvalidOperationException) { count++; return; }
    throw new Exception("Invalid input was accepted");
}
var normal = DistributionCalculations.Calculate(DistributionKind.Normal, InputBasis.Mean, TimeUnit.Minute, 6, 2);
Equal(normal.Mean, 360); Equal(normal.Variance, 14400);
var rateNormal = DistributionCalculations.Calculate(DistributionKind.Normal, InputBasis.Rate, TimeUnit.Hour, 10, 1.0 / 30);
Equal(rateNormal.Mean, normal.Mean); Equal(rateNormal.Variance, normal.Variance);
var gamma = DistributionCalculations.Calculate(DistributionKind.Gamma, InputBasis.Mean, TimeUnit.Minute, 6, 4);
Equal(gamma.Mean, 360); Equal(gamma.Variance, 32400); Equal(gamma.Variance / gamma.Mean, 90);
var uniform = DistributionCalculations.Calculate(DistributionKind.Uniform, InputBasis.Mean, TimeUnit.Minute, 2, 10);
Equal(uniform.Mean, 360); Equal(uniform.Variance, 19200);
foreach (var unit in Enum.GetValues<TimeUnit>())
{
    double f = DistributionCalculations.SecondsPerUnit(unit);
    foreach (var kind in new[] { DistributionKind.Exponential, DistributionKind.Normal, DistributionKind.Gamma })
    {
        double p = kind == DistributionKind.Normal ? 120 / f : 4;
        var mean = DistributionCalculations.Calculate(kind, InputBasis.Mean, unit, 360 / f, p);
        var rate = DistributionCalculations.Calculate(kind, InputBasis.Rate, unit, f / 360, p);
        Equal(mean.Mean, 360); Equal(mean.Mean, rate.Mean); Equal(mean.Variance, rate.Variance);
    }
}
var mm = QueueCalculations.CalculateMM1(2, 3);
Equal(mm.Utilization, 2.0 / 3); Equal(mm.AverageQueueLength, 4.0 / 3); Equal(mm.AverageWaitingTime, 2.0 / 3); Equal(mm.AverageSystemTime, 1);
// Copy shop: 6/hour arrivals, 8-minute service mean, 4-minute standard deviation.
var mg = QueueCalculations.CalculateMG1(6.0 / 60, 8, 16);
Equal(mg.Utilization, .8); Equal(mg.AverageWaitingTime, 20); Equal(mg.AverageQueueLength, 2); Equal(mg.AverageSystemTime, 28);
// Exponential moments reduce both general formulas to M/M/1.
var mgExp = QueueCalculations.CalculateMG1(2, 1.0 / 3, 1.0 / 9);
var ggExp = QueueCalculations.CalculateGG1(2, 3, .25, 1.0 / 9);
Equal(mgExp.AverageWaitingTime, mm.AverageWaitingTime); Equal(ggExp.AverageWaitingTime, mm.AverageWaitingTime);
var deterministic = QueueCalculations.CalculateGG1(2, 3, 0, 0);
Equal(deterministic.AverageWaitingTime, 0);
Reject(() => QueueCalculations.CalculateMM1(3, 3));
Reject(() => QueueCalculations.CalculateMM1(0, 3));
Reject(() => QueueCalculations.CalculateMG1(1, 1, -1));
Reject(() => QueueCalculations.CalculateGG1(1, 2, double.NaN, 1));
Reject(() => DistributionCalculations.Calculate(DistributionKind.Gamma, InputBasis.Mean, TimeUnit.Minute, 1, 0));
Reject(() => DistributionCalculations.Calculate(DistributionKind.Normal, InputBasis.Mean, TimeUnit.Minute, 1, -1));
Reject(() => DistributionCalculations.Calculate(DistributionKind.Uniform, InputBasis.Mean, TimeUnit.Minute, 2, 2));
Reject(() => DistributionCalculations.Calculate(DistributionKind.Uniform, InputBasis.Mean, TimeUnit.Minute, -1, 2));
Reject(() => DistributionCalculations.Calculate(DistributionKind.Normal, InputBasis.Mean, TimeUnit.Minute, double.PositiveInfinity, 1));
Console.WriteLine($"Passed {count} mathematical and validation checks.");
