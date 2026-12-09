# QueueSim Studio

QueueSim Studio is a Windows desktop application (C#, WinForms, .NET 8) for analyzing and simulating queuing systems. It has two modules, reachable from the home screen:

- **Queuing Model Calculator**: analytical (formula-based) results.
- **Discrete Event Simulator**: customer-by-customer simulation with tables, charts and Excel export.

---

## Features

### 1. Queuing Model Calculator

Calculates steady-state performance measures from the arrival and service parameters you enter.

**Supported models**
- M/M/1, M/G/1, G/G/1 (single server)
- M/M/c, M/G/c, G/G/c (multi-server, up to 500 servers)

**Key points**
- Arrival and service inputs with independent time-unit selection.
- Normal, Gamma and Uniform distributions for general (G) arrivals/service.
- Single-server formulas: M/M/1 exact, M/G/1 (Pollaczek–Khinchine), G/G/1 (Kingman approximation).
- Multi-server: M/M/c is exact (Erlang C); M/G/c and G/G/c use the Allen–Cunneen (GGC) approximation.
- Results shown with mathematical notation:
  - Server utilization (ρ)
  - Average queue length (Lq)
  - Average number in system (Ls)
  - Average waiting time in queue (Wq)
  - Average time in system (Ws)

### 2. Discrete Event Simulator

Simulates a queue with 1–20 servers and shows every customer's journey.

**Arrival process**
- **M (Markovian)** with a choice of distribution:
  - **Poisson**: interarrival times come from a Poisson CDF lookup table.
  - **Exponential**: interarrival = −Mean · ln(R); arrival = previous arrival + interarrival.
- **G (General)**: Gamma, Uniform or Normal.
- Mean or Rate input (rate is converted to mean as 1/rate).

**Service process**
- **M**: Exponential service times.
- **G**: Gamma, Uniform or Normal.
- Mean or Rate input.

**Simulation type**
| Arrival | Options |
|---|---|
| M – Poisson | Cumulative based (Poisson CDF) or Fixed number of customers |
| M – Exponential | Simulation clock (time T) or Fixed number of customers |
| G (any distribution) | Simulation clock (time T) or Fixed number of customers |

- **Cumulative based (Poisson CDF)**: the number of customers equals the number of rows in the Poisson lookup table.
- **Fixed number of customers**: up to 10,000 customers.
- **Simulation clock**: arrivals are generated until time T (0 < T ≤ 1000; an arrival exactly at T is allowed). Customers already in the system finish their service, and the simulation ends at the last departure.

**Queue discipline**
- **FIFO**: first come, first served.
- **Priority-based (preemptive-resume)**: priorities 1 (highest), 2 and 3 (lowest), generated with a linear congruential generator (priority = 1 + X mod 3). A higher-priority arrival can preempt a lower-priority customer, who later resumes with the remaining service time.
- Customers always take the lowest-numbered idle server.

**Other rules**
- Time unit selectable: second, minute or hour.
- Interarrival, arrival and service times are whole numbers. Service time is at least 1. A zero interarrival is allowed.
- Non-positive random values are discarded and regenerated.
- Random numbers are drawn fresh on every run (no seed input).

### 3. Simulation Results

**Simulation Table**
Customer ID, arrival time, service time, priority (priority mode only), service start time, service end time, turnaround time, waiting time and response time. The Poisson lookup table is shown below it for Poisson arrivals.

**Performance Measures** (three sub-tables)
- **Overall Performance**: average turnaround, waiting, response, interarrival and service times, overall probability of waiting, total service time and total server utilization.
- **Priority-wise Performance** (priority mode only): customers and average turnaround, waiting and response time for priorities 1, 2 and 3.
- **Server-wise Performance**: customers served, busy time, utilization and probability of waiting for each server.

Server utilization = busy time of the server ÷ total service time of all customers. Total utilization is the sum of the per-server values.

**Gantt Chart**
Server timelines showing which customer is served and when, including preempted segments.

**Performance Graphs**
- Queue length vs. time
- Server utilization vs. time (per server and total)

**Customer Graphs**
- Turnaround time vs. customers
- Waiting time vs. customers
- Response time vs. customers
- Interarrival time vs. customers

### 4. Export to Excel

After a simulation has been run, the **Export to Excel** button (top right of the results area) saves an `.xlsx` file with two sheets:
- **Simulated Data**: the full simulation table.
- **Results**: the performance-measure tables, the Gantt chart and the performance graphs (charts are inserted as pictures).

Excel does not need to be installed to create the file.

### 5. Application Interface

The application starts at the QueueSim Studio home screen, where you choose the Queuing Model Calculator or the Discrete Event Simulator. Each module has its own input panel, and the simulator shows its results in four tabs.

---

## Requirements

- Windows operating system
- .NET 8 SDK
- Visual Studio or Visual Studio Code (optional)
- Internet connection for the first build (to download the ClosedXML package)

## Libraries

The Excel export uses [ClosedXML](https://github.com/ClosedXML/ClosedXML) (MIT licence, free to use). Install it once with:

```bash
dotnet add package ClosedXML
```

## Installation and Execution

1. Clone or download the repository.
2. Open the project directory in a terminal.
3. Install the required library (only needed if it is not already listed in the project file):

```bash
dotnet add package ClosedXML
```

4. Build the application:

```bash
dotnet build
```

5. Run the application:

```bash
dotnet run
```

Alternatively, open `QueuingModelCalculator.csproj` in Visual Studio and run the application.

## Limits

| Item | Limit |
|---|---|
| Servers (calculator) | up to 500 |
| Servers (simulator) | 1 to 20 |
| Customers (simulator) | up to 10,000 |
| Simulation clock time T | greater than 0, up to 1000 |
| Gamma shape k | greater than 0, up to 1000 |
