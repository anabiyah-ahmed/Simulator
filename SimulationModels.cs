using System;
using System.Collections.Generic;

namespace QueuingModelCalculator;

// Cumulative : stop at the end of the Poisson lookup table (Poisson arrivals only)
// FixedCustomers : generate exactly CustomerCount customers (all models)
// Clock : stop generating arrivals after ClockTime (G arrivals only). Customers already in
//         the system still finish, so the simulation ends at the last departure.
public enum SimulationType { Cumulative, FixedCustomers, Clock }
public enum QueueDiscipline { Fifo, Priority }

// Describes one random-time source (arrival or service). All values are in the
// simulation's chosen time unit, so no unit conversion happens inside the engine.
//   Exponential : Mean
//   Gamma       : Mean and Shape (k, a whole number); scale θ = Mean / k
//   Normal      : Mean and StdDev
//   Uniform     : Minimum and Maximum (Mean is (a + b) / 2)
//   IsPoisson   : arrivals only; Mean is the mean interarrival time and the
//                 interarrivals come from the Poisson CDF lookup table.
public sealed record DistributionSpec(
    DistributionKind Kind,
    double Mean = 0,
    double StdDev = 0,
    double Shape = 0,
    double Minimum = 0,
    double Maximum = 0,
    bool IsPoisson = false);

public sealed class SimulationSettings
{
    public SimulationType Type { get; init; }
    public int CustomerCount { get; init; }          // used by FixedCustomers
    public double ClockTime { get; init; }           // used by Clock: arrivals after this time are not generated
    public QueueDiscipline Discipline { get; init; }
    public TimeUnit Unit { get; init; } = TimeUnit.Minute;
    public int Servers { get; init; } = 1;
    public DistributionSpec Arrival { get; init; } = null!;
    public DistributionSpec Service { get; init; } = null!;
    public int? Seed { get; init; }                  // optional, for repeatable runs
}

// One row of the Poisson arrival lookup table.
//   CustomerNumber        : 1, 2, 3, ...
//   Cdf                   : cumulative probability, rounded to 4 decimals
//   LookupLow             : lower end of the bin (0, then previous CDF + 0.0001)
//   MinutesBetweenArrivals: the interarrival value the bin stands for (0, 1, 2, ...)
public sealed record PoissonLookupRow(
    int CustomerNumber, double Cdf, double LookupLow, int MinutesBetweenArrivals);

public sealed class SimCustomer
{
    public int Id { get; init; }
    public double Interarrival { get; init; }
    public double Arrival { get; init; }
    public double ServiceTime { get; init; }
    public int Priority { get; init; }               // 1 (highest) to 3 (lowest)

    public double Start { get; internal set; }       // first time service began
    public double End { get; internal set; }         // time service finished
    public int FirstServer { get; internal set; }    // server (1-based) of first service

    // Engine bookkeeping.
    internal bool Started;
    internal int SegmentsRun;
    internal double Remaining;

    // Turnaround = end - arrival
    public double Turnaround => Snap(End - Arrival);
    // Waiting = turnaround - service time (covers initial wait and time spent preempted)
    public double Waiting => Snap(End - Arrival - ServiceTime);
    // Response = first service start - arrival
    public double Response => Snap(Start - Arrival);
    public bool Waited => Waiting > 0;

    private static double Snap(double value) => Math.Abs(value) < 1e-9 ? 0 : value;
}

// One bar of the Gantt chart: a customer using a server during [Start, End].
// A preempted customer produces more than one segment.
public sealed record GanttSegment(int Server, int CustomerId, int Priority, double Start, double End);

// Queue length (customers waiting, not in service) from Time until the next point.
public readonly record struct QueuePoint(double Time, int Length);

public sealed class SimulationResult
{
    public SimulationSettings Settings { get; init; } = null!;
    public List<SimCustomer> Customers { get; init; } = new();
    public List<GanttSegment> Segments { get; init; } = new();
    public List<QueuePoint> QueueSeries { get; init; } = new();
    public List<PoissonLookupRow>? PoissonLookup { get; init; }
    public double EndTime { get; init; }
}