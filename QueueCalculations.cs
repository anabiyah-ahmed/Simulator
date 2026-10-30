using System;

namespace QueuingModelCalculator
{
    public static class QueueCalculations
    {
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
}