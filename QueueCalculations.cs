using System;

namespace QueuingModelCalculator
{
    public static class QueueCalculations
    {
        // Largest supported number of servers. Keeps a^n/n! within double range.
        public const int MaxServers = 500;

        private static void EnsureFinite(params double[] values)
        {
            foreach (double value in values)
                if (!double.IsFinite(value) || value < 0)
                    throw new ArgumentException("Inputs exceed the supported numerical range.");
        }

        // ---------------------------------------------------------
        // M/M/1
        // ---------------------------------------------------------
        public static MM1Result CalculateMM1(
            double arrivalRate,
            double serviceRate)
        {
            DistributionCalculations.Positive(arrivalRate, "Arrival rate");
            DistributionCalculations.Positive(serviceRate, "Service rate");
            double utilization = arrivalRate / serviceRate;

            if (utilization >= 1)
                throw new InvalidOperationException(
                    "The system is unstable because ρ ≥ 1. " +
                    "The queue will not reach a steady state.");

            // P0 = 1 - ρ
            double probabilityZero = 1 - utilization;

            // Lq = ρ² / (1 - ρ)
            double averageQueueLength =
                (utilization * utilization) /
                (1 - utilization);

            // L = ρ / (1 - ρ)
            double averageSystemLength =
                utilization / (1 - utilization);

            // Wq = Lq / λ
            double averageWaitingTime =
                averageQueueLength / arrivalRate;

            // W = L / λ
            double averageSystemTime =
                averageSystemLength / arrivalRate;

            EnsureFinite(utilization, averageQueueLength, averageWaitingTime,
                averageSystemLength, averageSystemTime);

            return new MM1Result
            {
                ArrivalRate = arrivalRate,
                ServiceRate = serviceRate,
                Utilization = utilization,
                ProbabilityZero = probabilityZero,
                AverageQueueLength = averageQueueLength,
                AverageSystemLength = averageSystemLength,
                AverageWaitingTime = averageWaitingTime,
                AverageSystemTime = averageSystemTime
            };
        }


        // ---------------------------------------------------------
        // M/G/1
        // ---------------------------------------------------------
        public static MG1Result CalculateMG1(
            double arrivalRate,
            double meanServiceTime,
            double serviceVariance)
        {
            DistributionCalculations.Positive(arrivalRate, "Arrival rate");
            DistributionCalculations.Positive(meanServiceTime, "Mean service time");
            DistributionCalculations.NonNegative(serviceVariance, "Service variance");
            // μ = 1 / E[S]
            double serviceRate = 1 / meanServiceTime;

            // ρ = λ × E[S]
            double utilization =
                arrivalRate * meanServiceTime;

            if (utilization >= 1)
                throw new InvalidOperationException(
                    "The system is unstable because ρ ≥ 1. " +
                    "The queue will not reach a steady state.");

            // E[S²] = σ² + (E[S])²
            double secondMoment =
                serviceVariance +
                (meanServiceTime * meanServiceTime);

            // Lq = [λ² × E[S²]] / [2(1 - ρ)]
            double averageQueueLength =
                (arrivalRate * arrivalRate * secondMoment) /
                (2 * (1 - utilization));

            // Wq = Lq / λ
            double averageWaitingTime =
                averageQueueLength / arrivalRate;

            // L = Lq + ρ
            double averageSystemLength =
                averageQueueLength + utilization;

            // W = Wq + E[S]
            double averageSystemTime =
                averageWaitingTime + meanServiceTime;

            EnsureFinite(utilization, averageQueueLength, averageWaitingTime,
                averageSystemLength, averageSystemTime);

            return new MG1Result
            {
                ArrivalRate = arrivalRate,
                MeanServiceTime = meanServiceTime,
                ServiceVariance = serviceVariance,
                ServiceRate = serviceRate,
                Utilization = utilization,
                SecondMoment = secondMoment,
                AverageQueueLength = averageQueueLength,
                AverageWaitingTime = averageWaitingTime,
                AverageSystemLength = averageSystemLength,
                AverageSystemTime = averageSystemTime
            };
        }


        // ---------------------------------------------------------
        // G/G/1
        // ---------------------------------------------------------
        public static GG1Result CalculateGG1(
            double arrivalRate,
            double serviceRate,
            double arrivalVariance,
            double serviceVariance)
        {
            DistributionCalculations.Positive(arrivalRate, "Arrival rate");
            DistributionCalculations.Positive(serviceRate, "Service rate");
            DistributionCalculations.NonNegative(arrivalVariance, "Arrival variance");
            DistributionCalculations.NonNegative(serviceVariance, "Service variance");
            // ρ = λ / μ
            double utilization =
                arrivalRate / serviceRate;

            if (utilization >= 1)
                throw new InvalidOperationException(
                    "The system is unstable because ρ ≥ 1. " +
                    "The steady-state approximation is not applicable.");

            /*
             * Mean interarrival time:
             * E[A] = 1 / λ
             *
             * Mean service time:
             * E[S] = 1 / μ
             *
             * Ca² = Var(A) / E[A]²
             *     = Var(A) × λ²
             *
             * Cs² = Var(S) / E[S]²
             *     = Var(S) × μ²
             */

            double caSquared =
                arrivalVariance * arrivalRate * arrivalRate;

            double csSquared =
                serviceVariance * serviceRate * serviceRate;

            // Ca = √Ca²
            double coefficientOfArrivalVariation =
                Math.Sqrt(caSquared);

            // Cs = √Cs²
            double coefficientOfServiceVariation =
                Math.Sqrt(csSquared);

            /*
             * Kingman's approximation:
             *
             * Wq =
             * [ρ / (1 - ρ)]
             * × [(Ca² + Cs²) / 2]
             * × (1 / μ)
             */
            double averageWaitingTime =
                (utilization / (1 - utilization)) *
                ((caSquared + csSquared) / 2) *
                (1 / serviceRate);

            // Lq = λ × Wq
            double averageQueueLength =
                arrivalRate * averageWaitingTime;

            // W = Wq + 1/μ
            double averageSystemTime =
                averageWaitingTime + (1 / serviceRate);

            // L = λ × W
            double averageSystemLength =
                arrivalRate * averageSystemTime;

            EnsureFinite(utilization, averageQueueLength, averageWaitingTime,
                averageSystemLength, averageSystemTime);

            return new GG1Result
            {
                ArrivalRate = arrivalRate,
                ServiceRate = serviceRate,
                ArrivalVariance = arrivalVariance,
                ServiceVariance = serviceVariance,
                Utilization = utilization,
                Ca = coefficientOfArrivalVariation,
                Cs = coefficientOfServiceVariation,
                AverageWaitingTime = averageWaitingTime,
                AverageQueueLength = averageQueueLength,
                AverageSystemTime = averageSystemTime,
                AverageSystemLength = averageSystemLength
            };
        }


        // =========================================================
        // MULTI-SERVER MODELS
        // =========================================================

        // ---------------------------------------------------------
        // M/M/c  (exact)
        // Poisson arrivals, exponential service: Ca² = Cs² = 1.
        // ---------------------------------------------------------
        public static MultiServerResult CalculateMMC(
            int servers,
            double arrivalRate,
            double serviceRate)
        {
            DistributionCalculations.Positive(arrivalRate, "Arrival rate");
            DistributionCalculations.Positive(serviceRate, "Service rate");

            // Exponential: Var = mean²
            return CalculateGGC(
                servers, arrivalRate, serviceRate,
                1 / (arrivalRate * arrivalRate),
                1 / (serviceRate * serviceRate));
        }


        // ---------------------------------------------------------
        // M/G/c  (G/G/c approximation with Ca² = 1)
        // ---------------------------------------------------------
        public static MultiServerResult CalculateMGC(
            int servers,
            double arrivalRate,
            double meanServiceTime,
            double serviceVariance)
        {
            DistributionCalculations.Positive(arrivalRate, "Arrival rate");
            DistributionCalculations.Positive(meanServiceTime, "Mean service time");
            DistributionCalculations.NonNegative(serviceVariance, "Service variance");

            return CalculateGGC(
                servers, arrivalRate, 1 / meanServiceTime,
                1 / (arrivalRate * arrivalRate),
                serviceVariance);
        }


        // ---------------------------------------------------------
        // G/G/c  (Allen-Cunneen approximation)
        //
        //   a   = λ / μ                    (offered load)
        //   ρ   = a / c                    (utilization per server)
        //   P0  = [ Σ(n=0..c-1) aⁿ/n! + aᶜ / (c!(1-ρ)) ]⁻¹
        //   Lq(M/M/c) = P0 · aᶜ · ρ / ( c! (1-ρ)² )
        //   Lq(G/G/c) ≈ Lq(M/M/c) · (Ca² + Cs²) / 2
        //   Wq = Lq / λ,  W = Wq + 1/μ,  L = Lq + a
        // ---------------------------------------------------------
        public static MultiServerResult CalculateGGC(
            int servers,
            double arrivalRate,
            double serviceRate,
            double arrivalVariance,
            double serviceVariance)
        {
            if (servers < 1 || servers > MaxServers)
                throw new ArgumentException(
                    $"Number of servers must be between 1 and {MaxServers}.");
            DistributionCalculations.Positive(arrivalRate, "Arrival rate");
            DistributionCalculations.Positive(serviceRate, "Service rate");
            DistributionCalculations.NonNegative(arrivalVariance, "Arrival variance");
            DistributionCalculations.NonNegative(serviceVariance, "Service variance");

            double offeredLoad = arrivalRate / serviceRate;
            double utilization = offeredLoad / servers;

            if (utilization >= 1)
                throw new InvalidOperationException(
                    "The system is unstable because ρ = λ/(cμ) ≥ 1. " +
                    "The queue will not reach a steady state.");

            // Build aⁿ/n! iteratively to avoid overflow from powers and factorials.
            double term = 1, sum = 0;
            for (int n = 0; n < servers; n++)
            {
                sum += term;
                term *= offeredLoad / (n + 1);
            }
            // Now term = aᶜ / c!

            double probabilityZero = 1 / (sum + term / (1 - utilization));

            // Erlang C: probability an arriving customer must wait
            double probabilityWait = term / (1 - utilization) * probabilityZero;

            // Lq(M/M/c) = P0 · aᶜ · ρ / (c! (1-ρ)²)
            double lqMMc = probabilityZero * term * utilization /
                ((1 - utilization) * (1 - utilization));

            double caSquared = arrivalVariance * arrivalRate * arrivalRate;
            double csSquared = serviceVariance * serviceRate * serviceRate;

            double averageQueueLength = lqMMc * (caSquared + csSquared) / 2;
            double averageWaitingTime = averageQueueLength / arrivalRate;
            double averageSystemTime = averageWaitingTime + 1 / serviceRate;
            double averageSystemLength = averageQueueLength + offeredLoad;

            EnsureFinite(utilization, probabilityZero, probabilityWait,
                averageQueueLength, averageWaitingTime,
                averageSystemLength, averageSystemTime);

            return new MultiServerResult
            {
                Servers = servers,
                ArrivalRate = arrivalRate,
                ServiceRate = serviceRate,
                ArrivalVariance = arrivalVariance,
                ServiceVariance = serviceVariance,
                OfferedLoad = offeredLoad,
                Utilization = utilization,
                ProbabilityZero = probabilityZero,
                ProbabilityWait = probabilityWait,
                Ca = Math.Sqrt(caSquared),
                Cs = Math.Sqrt(csSquared),
                AverageQueueLength = averageQueueLength,
                AverageWaitingTime = averageWaitingTime,
                AverageSystemLength = averageSystemLength,
                AverageSystemTime = averageSystemTime
            };
        }
    }


    // =============================================================
    // Result classes
    // =============================================================

    public class MM1Result
    {
        public double ArrivalRate { get; set; }
        public double ServiceRate { get; set; }
        public double Utilization { get; set; }
        public double ProbabilityZero { get; set; }
        public double AverageQueueLength { get; set; }
        public double AverageSystemLength { get; set; }
        public double AverageWaitingTime { get; set; }
        public double AverageSystemTime { get; set; }
    }


    public class MG1Result
    {
        public double ArrivalRate { get; set; }
        public double MeanServiceTime { get; set; }
        public double ServiceVariance { get; set; }
        public double ServiceRate { get; set; }
        public double Utilization { get; set; }
        public double SecondMoment { get; set; }
        public double AverageQueueLength { get; set; }
        public double AverageWaitingTime { get; set; }
        public double AverageSystemLength { get; set; }
        public double AverageSystemTime { get; set; }
    }


    public class GG1Result
    {
        public double ArrivalRate { get; set; }
        public double ServiceRate { get; set; }
        public double ArrivalVariance { get; set; }
        public double ServiceVariance { get; set; }
        public double Utilization { get; set; }
        public double Ca { get; set; }
        public double Cs { get; set; }
        public double AverageWaitingTime { get; set; }
        public double AverageQueueLength { get; set; }
        public double AverageSystemTime { get; set; }
        public double AverageSystemLength { get; set; }
    }


    // Shared by M/M/c, M/G/c and G/G/c.
    // Utilization is per server: ρ = λ / (cμ).
    public class MultiServerResult
    {
        public int Servers { get; set; }
        public double ArrivalRate { get; set; }
        public double ServiceRate { get; set; }
        public double ArrivalVariance { get; set; }
        public double ServiceVariance { get; set; }
        public double OfferedLoad { get; set; }
        public double Utilization { get; set; }
        public double ProbabilityZero { get; set; }
        public double ProbabilityWait { get; set; }
        public double Ca { get; set; }
        public double Cs { get; set; }
        public double AverageQueueLength { get; set; }
        public double AverageWaitingTime { get; set; }
        public double AverageSystemLength { get; set; }
        public double AverageSystemTime { get; set; }
    }
}
