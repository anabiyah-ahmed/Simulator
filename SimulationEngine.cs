using System;
using System.Collections.Generic;

namespace QueuingModelCalculator;

// Discrete-event simulation of a queue with c servers.
//   * Customers are generated first (interarrival -> arrival, service time, priority).
//   * A customer always takes the lowest-numbered idle server (server 1 is preferred).
//   * FIFO: first come, first served, no preemption.
//   * Priority-based: preemptive-resume. 1 is the highest priority, 3 the lowest.
//     A customer who arrives while every server is busy takes over the server running
//     the worst-priority customer, but only if the newcomer's priority is strictly
//     better. If several are equally bad, the one that started most recently is
//     preempted. The preempted customer returns to the queue (ahead of later arrivals
//     of its own priority) and later resumes with its remaining service time.
//   * Every customer leaves only after finishing its full service time.
public static class SimulationEngine
{
    public const int MaxCustomers = 10000;
    public const int MaxServers = 20;
    public const double MaxClockTime = 100;      // largest simulation clock time T (in the chosen time unit)

    public static SimulationResult Run(SimulationSettings settings)
    {
        Validate(settings);
        var gen = new RandomVariateGenerator(settings.Seed);
        bool priorityMode = settings.Discipline == QueueDiscipline.Priority;
        bool clockMode = settings.Type == SimulationType.Clock;

        // ---------- 1. Generate the customers ----------
        List<PoissonLookupRow>? lookup = null;
        int n;
        if (settings.Arrival.IsPoisson)
        {
            // lookup = RandomVariateGenerator.BuildPoissonLookup(settings.Arrival.Mean);
            // Poisson lookup parameter: Mean option => 1/value, Rate option => value
lookup = RandomVariateGenerator.BuildPoissonLookup(1.0 / settings.Arrival.Mean);
            n = settings.Type == SimulationType.Cumulative ? lookup.Count : settings.CustomerCount;
        }
        else
        {
            // In clock mode the number of customers is only known once arrivals stop.
            n = clockMode ? 0 : settings.CustomerCount;
        }

        var customers = new List<SimCustomer>(clockMode ? 256 : n);
        double previousArrival = 0;
        for (int i = 0; clockMode || i < n; i++)
        {
            // The first interarrival and the first arrival are always 0.
            double interarrival = i == 0 ? 0
                : settings.Arrival.IsPoisson ? gen.NextPoissonInterarrival(lookup!)
                : gen.NextInterarrival(settings.Arrival);
            double arrival = previousArrival + interarrival;

            if (clockMode)
            {
                // An arrival after the clock time is discarded and arrivals stop.
                // An arrival exactly at the clock time is still allowed.
                if (arrival > settings.ClockTime) break;
                if (customers.Count >= MaxCustomers)
                    throw new ArgumentException(
                        $"The simulation clock would generate more than {MaxCustomers} customers. " +
                        "Use a smaller clock time or a larger mean interarrival time.");
            }
            // Service times are whole numbers of at least 1 (zero is discarded and redrawn).
            double service = gen.NextServiceTime(settings.Service);

            customers.Add(new SimCustomer
            {
                Id = i + 1,
                Interarrival = interarrival,
                Arrival = arrival,
                ServiceTime = service,
                Priority = priorityMode ? gen.NextPriority() : 1,
                Remaining = service
            });
            previousArrival = arrival;
        }
        n = customers.Count;

        // ---------- 2. Run the simulation ----------
        int c = settings.Servers;
        var segments = new List<GanttSegment>(n * 2);
        var queueSeries = new List<QueuePoint> { new(0, 0) };
        var running = new SimCustomer?[c];
        var segmentStart = new double[c];
        // Waiting customers, best first: (priority, arrival time, id). In FIFO mode the
        // priority part is the same for everyone, so the order is plain arrival order.
        var queue = new PriorityQueue<SimCustomer, (int, double, int)>();

        (int, double, int) Key(SimCustomer x) => (priorityMode ? x.Priority : 0, x.Arrival, x.Id);

        int FirstIdle()
        {
            for (int i = 0; i < c; i++) if (running[i] == null) return i;
            return -1;
        }

        void Begin(int server, SimCustomer customer, double time)
        {
            running[server] = customer;
            segmentStart[server] = time;
            if (!customer.Started)
            {
                customer.Started = true;
                customer.Start = time;
                customer.FirstServer = server + 1;
            }
        }

        void Dispatch(double time)
        {
            int idle;
            while (queue.Count > 0 && (idle = FirstIdle()) >= 0)
                Begin(idle, queue.Dequeue(), time);
        }

        bool TryPreempt(SimCustomer incoming, double time)
        {
            int victim = -1;
            for (int i = 0; i < c; i++)
            {
                var r = running[i]!;
                if (victim < 0
                    || r.Priority > running[victim]!.Priority
                    || (r.Priority == running[victim]!.Priority && segmentStart[i] > segmentStart[victim]))
                    victim = i;
            }
            var v = running[victim]!;
            if (v.Priority <= incoming.Priority) return false;

            double ran = time - segmentStart[victim];
            if (ran > 0)
            {
                segments.Add(new GanttSegment(victim + 1, v.Id, v.Priority, segmentStart[victim], time));
                v.Remaining -= ran;
                v.SegmentsRun++;
            }
            else if (v.SegmentsRun == 0)
            {
                // It was given the server at this same instant and never actually ran,
                // so its real first start is still to come.
                v.Started = false;
                v.FirstServer = 0;
            }
            running[victim] = null;
            queue.Enqueue(v, Key(v));
            Begin(victim, incoming, time);
            return true;
        }

        void RecordQueue(double time)
        {
            int length = queue.Count;
            var last = queueSeries[queueSeries.Count - 1];
            if (last.Time == time) queueSeries[queueSeries.Count - 1] = new QueuePoint(time, length);
            else if (last.Length != length) queueSeries.Add(new QueuePoint(time, length));
        }

        int finished = 0, next = 0;
        double now = 0;
        while (finished < n)
        {
            // Earliest completion among busy servers (ties go to the lower server number).
            int completingServer = -1;
            double completionTime = double.PositiveInfinity;
            for (int i = 0; i < c; i++)
            {
                var r = running[i];
                if (r == null) continue;
                double f = segmentStart[i] + r.Remaining;
                if (f < completionTime) { completionTime = f; completingServer = i; }
            }
            double arrivalTime = next < n ? customers[next].Arrival : double.PositiveInfinity;

            if (completingServer < 0 && double.IsPositiveInfinity(arrivalTime))
                throw new InvalidOperationException("The simulation stopped unexpectedly.");

            if (completingServer >= 0 && completionTime <= arrivalTime)
            {
                // A completion at the same instant as an arrival is handled first,
                // so the arriving customer can use the freed server.
                now = completionTime;
                var done = running[completingServer]!;
                segments.Add(new GanttSegment(completingServer + 1, done.Id, done.Priority,
                    segmentStart[completingServer], now));
                done.SegmentsRun++;
                done.End = now;
                done.Remaining = 0;
                running[completingServer] = null;
                finished++;
                Dispatch(now);
            }
            else
            {
                now = arrivalTime;
                var arriving = customers[next++];
                int idle = FirstIdle();
                if (idle >= 0) Begin(idle, arriving, now);
                else if (!(priorityMode && TryPreempt(arriving, now)))
                    queue.Enqueue(arriving, Key(arriving));
            }
            RecordQueue(now);
        }

        // Close the queue-length series at the end of the run.
        var lastPoint = queueSeries[queueSeries.Count - 1];
        if (lastPoint.Time < now) queueSeries.Add(new QueuePoint(now, queue.Count));

        return new SimulationResult
        {
            Settings = settings,
            Customers = customers,
            Segments = segments,
            QueueSeries = queueSeries,
            PoissonLookup = lookup,
            EndTime = now
        };
    }

    // ---------------------------------------------------------------
    // Input checks
    // ---------------------------------------------------------------
    private static void Validate(SimulationSettings s)
    {
        if (s.Arrival == null || s.Service == null)
            throw new ArgumentException("Arrival and service settings are required.");
        if (s.Servers < 1 || s.Servers > MaxServers)
            throw new ArgumentException($"Number of servers must be between 1 and {MaxServers}.");
        if (s.Service.IsPoisson)
            throw new ArgumentException("Service times cannot use the Poisson lookup.");
        if (s.Type == SimulationType.Cumulative && !s.Arrival.IsPoisson)
            throw new ArgumentException("Cumulative-based simulation is only available for Poisson arrivals.");
        if (s.Type == SimulationType.Clock)
        {
            if (s.Arrival.IsPoisson)
                throw new ArgumentException("The simulation clock option is only available for G arrivals.");
            if (!double.IsFinite(s.ClockTime) || s.ClockTime <= 0 || s.ClockTime > MaxClockTime)
                throw new ArgumentException($"Simulation clock time must be greater than 0 and at most {MaxClockTime}.");
        }
        if (s.Type == SimulationType.FixedCustomers && (s.CustomerCount < 1 || s.CustomerCount > MaxCustomers))
            throw new ArgumentException($"Number of customers must be between 1 and {MaxCustomers}.");

        CheckSpec(s.Arrival, "Arrival");
        CheckSpec(s.Service, "Service");
    }

    private static void CheckSpec(DistributionSpec spec, string who)
    {
        if (spec.IsPoisson)
        {
            DistributionCalculations.Positive(spec.Mean, who + " mean time");
            return;
        }
        switch (spec.Kind)
        {
            case DistributionKind.Exponential:
                DistributionCalculations.Positive(spec.Mean, who + " mean time");
                break;
            case DistributionKind.Gamma:
                DistributionCalculations.Positive(spec.Mean, who + " mean time");
                if (!double.IsFinite(spec.Shape) || spec.Shape < 1 || spec.Shape > 1000
                    || spec.Shape != Math.Floor(spec.Shape))
                    throw new ArgumentException("Gamma shape k must be a whole number between 1 and 1000.");
                break;
            case DistributionKind.Normal:
                DistributionCalculations.Positive(spec.Mean, who + " mean time");
                DistributionCalculations.NonNegative(spec.StdDev, who + " standard deviation");
                break;
            case DistributionKind.Uniform:
                DistributionCalculations.NonNegative(spec.Minimum, who + " minimum time");
                DistributionCalculations.Positive(spec.Maximum, who + " maximum time");
                if (spec.Maximum <= spec.Minimum)
                    throw new ArgumentException(who + " maximum time must exceed the minimum time.");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(spec));
        }
    }
}