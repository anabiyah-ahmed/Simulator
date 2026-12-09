using System;
using System.Collections.Generic;
using System.Linq;

namespace QueuingModelCalculator;

public sealed class SimulationMeasures
{
    public int CustomerCount { get; init; }
    public int Servers { get; init; }
    public double EndTime { get; init; }
    public double TotalServiceTime { get; init; }

    public double AvgTurnaround { get; init; }
    public double AvgWaiting { get; init; }
    public double AvgResponse { get; init; }
    public double AvgInterarrival { get; init; }
    public double AvgService { get; init; }

    // Index 0..2 = priority 1..3. null means no customer had that priority.
    public int[] PriorityCustomerCount { get; init; } = new int[3];
    public double?[] PriorityAvgTurnaround { get; init; } = new double?[3];
    public double?[] PriorityAvgWaiting { get; init; } = new double?[3];
    public double?[] PriorityAvgResponse { get; init; } = new double?[3];

    // Customers who had to wait (waiting time > 0) divided by all customers.
    public double WaitProbability { get; init; }
    // Per server: of the customers whose first service was on that server, the share who waited.
    public int[] ServerCustomerCount { get; init; } = Array.Empty<int>();
    public double?[] ServerWaitProbability { get; init; } = Array.Empty<double?>();

    // Utilization = server busy time / total service time of all customers.
    public double[] ServerBusyTime { get; init; } = Array.Empty<double>();
    public double[] ServerUtilization { get; init; } = Array.Empty<double>();
    // Sum of the per-server utilizations.
    public double TotalUtilization { get; init; }
}

public static class SimulationStatistics
{
    public static SimulationMeasures Calculate(SimulationResult result)
    {
        var customers = result.Customers;
        int n = customers.Count;
        int servers = result.Settings.Servers;

        double totalTurnaround = 0, totalWaiting = 0, totalResponse = 0;
        double totalInterarrival = 0, totalService = 0;
        int waitedCount = 0;

        var priorityCount = new int[3];
        var priorityTurnaround = new double[3];
        var priorityWaiting = new double[3];
        var priorityResponse = new double[3];

        var serverCount = new int[servers];
        var serverWaited = new int[servers];

        foreach (var c in customers)
        {
            double turnaround = c.Turnaround, waiting = c.Waiting, response = c.Response;
            totalTurnaround += turnaround;
            totalWaiting += waiting;
            totalResponse += response;
            totalInterarrival += c.Interarrival;
            totalService += c.ServiceTime;
            if (c.Waited) waitedCount++;

            int p = Math.Clamp(c.Priority, 1, 3) - 1;
            priorityCount[p]++;
            priorityTurnaround[p] += turnaround;
            priorityWaiting[p] += waiting;
            priorityResponse[p] += response;

            int s = c.FirstServer - 1;
            if (s >= 0 && s < servers)
            {
                serverCount[s]++;
                if (c.Waited) serverWaited[s]++;
            }
        }

        var busy = new double[servers];
        foreach (var seg in result.Segments)
            busy[seg.Server - 1] += seg.End - seg.Start;

        var utilization = new double[servers];
        double totalUtilization = 0;
        for (int s = 0; s < servers; s++)
        {
            utilization[s] = totalService > 0 ? busy[s] / totalService : 0;
            totalUtilization += utilization[s];
        }

        double?[] Average(double[] sums) =>
            Enumerable.Range(0, 3).Select(p => priorityCount[p] > 0 ? (double?)(sums[p] / priorityCount[p]) : null).ToArray();

        return new SimulationMeasures
        {
            CustomerCount = n,
            Servers = servers,
            EndTime = result.EndTime,
            TotalServiceTime = totalService,
            AvgTurnaround = n > 0 ? totalTurnaround / n : 0,
            AvgWaiting = n > 0 ? totalWaiting / n : 0,
            AvgResponse = n > 0 ? totalResponse / n : 0,
            // Includes the first customer's interarrival of 0, like averaging the whole column.
            AvgInterarrival = n > 0 ? totalInterarrival / n : 0,
            AvgService = n > 0 ? totalService / n : 0,
            PriorityCustomerCount = priorityCount,
            PriorityAvgTurnaround = Average(priorityTurnaround),
            PriorityAvgWaiting = Average(priorityWaiting),
            PriorityAvgResponse = Average(priorityResponse),
            WaitProbability = n > 0 ? (double)waitedCount / n : 0,
            ServerCustomerCount = serverCount,
            ServerWaitProbability = Enumerable.Range(0, servers)
                .Select(s => serverCount[s] > 0 ? (double?)((double)serverWaited[s] / serverCount[s]) : null).ToArray(),
            ServerBusyTime = busy,
            ServerUtilization = utilization,
            TotalUtilization = totalUtilization
        };
    }

    // Running utilization of each server over time: busy time accumulated so far divided
    // by the total service time of all customers. The curve rises to the server's final
    // utilization. "total" is the sum of the per-server curves.
    public static List<(double X, double Y)>[] BuildUtilizationSeries(
        SimulationResult result, out List<(double X, double Y)> total)
    {
        int servers = result.Settings.Servers;
        double totalService = result.Customers.Sum(c => c.ServiceTime);

        // Every moment at which some server starts or stops working.
        var momentSet = new SortedSet<double> { 0 };
        foreach (var seg in result.Segments) { momentSet.Add(seg.Start); momentSet.Add(seg.End); }
        var moments = momentSet.ToList();

        // Keep the chart light for very long runs; the curves are straight between moments.
        if (moments.Count > 4000)
        {
            int step = (int)Math.Ceiling(moments.Count / 4000.0);
            var thinned = new List<double>();
            for (int i = 0; i < moments.Count; i += step) thinned.Add(moments[i]);
            if (thinned[thinned.Count - 1] != moments[moments.Count - 1]) thinned.Add(moments[moments.Count - 1]);
            moments = thinned;
        }

        var perServer = new List<GanttSegment>[servers];
        for (int s = 0; s < servers; s++)
            perServer[s] = result.Segments.Where(g => g.Server == s + 1).OrderBy(g => g.Start).ToList();

        var series = new List<(double X, double Y)>[servers];
        var totalSeries = moments.Select(t => (t, 0.0)).ToList();

        for (int s = 0; s < servers; s++)
        {
            series[s] = new List<(double X, double Y)>(moments.Count);
            var segs = perServer[s];
            double finished = 0;
            int j = 0;
            for (int m = 0; m < moments.Count; m++)
            {
                double t = moments[m];
                while (j < segs.Count && segs[j].End <= t)
                {
                    finished += segs[j].End - segs[j].Start;
                    j++;
                }
                double busy = finished;
                if (j < segs.Count && segs[j].Start < t) busy += t - segs[j].Start;
                double y = totalService > 0 ? busy / totalService : 0;
                series[s].Add((t, y));
                totalSeries[m] = (totalSeries[m].Item1, totalSeries[m].Item2 + y);
            }
        }

        total = totalSeries.Select(p => (p.Item1, p.Item2)).ToList();
        return series;
    }
    // One bar per customer: X = customer number, Y = the chosen value from the simulation table
// (waiting, response or interarrival time).
public static List<(double X, double Y)> BuildCustomerBars(
    SimulationResult result, Func<SimCustomer, double> measure)
{
    return result.Customers.Select(c => ((double)c.Id, measure(c))).ToList();
}

// Turnaround = waiting + service, so each bar is stacked: lower part = waiting time,
// upper part = service time.
public static List<(double X, double Lower, double Upper)> BuildTurnaroundBars(SimulationResult result)
{
    return result.Customers.Select(c => ((double)c.Id, c.Waiting, c.ServiceTime)).ToList();
}
}