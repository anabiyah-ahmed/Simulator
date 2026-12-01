# QueueSim Studio

QueueSim Studio is a Windows-based application developed to analyze and simulate queuing systems. It consists of two main modules: **Queuing Model Calculator** and **Discrete Event Simulator**.

## Features

### 1. Queuing Model Calculator

The Queuing Model Calculator allows users to calculate and analyze different queuing models using their required input parameters.

**Supported Queuing Models:**
- M/M/1
- M/G/1
- G/G/1
- M/M/c
- M/G/c
- G/G/c

**Key Features:**
- Support for single-server and multi-server queuing models.
- Configurable arrival and service parameters.
- Support for Normal, Gamma, and Uniform distributions where applicable.
- Independent time-unit selection for arrival and service inputs.
- Display of calculated performance measures, including:
  - Server Utilization (ρ)
  - Average Queue Length (Lq)
  - Average System Length (Ls)
  - Average Waiting Time in Queue (Wq)
  - Average Time in System (Ws)
- Organized results display with mathematical parameter notation.

### 2. Discrete Event Simulator

The Discrete Event Simulator allows users to run queue simulations and observe customer flow, server activity, and system performance.

**Simulation Configuration:**
- **Fixed Customers:** Run a simulation for a specified number of customers.
- **Clock Time:** Run a simulation for a specified time duration.
- **Priority-Based Simulation:** Customers are served according to their assigned priorities.
- **Non-Priority Simulation:** Customers are served using the standard queue discipline.
- Support for single-server and multiple-server configurations.

**Arrival and Service Models:**
- **Markovian (M):** Exponential interarrival or service times.
- **General (G):** Configurable general distributions for interarrival and service times.
- Independent selection of arrival and service models.

### 3. Simulation Results

The simulator provides multiple result views to help users analyze the behavior and performance of the simulated queuing system.

**Simulation Table**

Displays customer-level simulation details, including:
- Customer Number
- Arrival Time
- Service Time
- Service Start Time
- Service End Time
- Waiting Time
- Response Time
- Turnaround Time

**Performance Measures**

Displays performance statistics of the simulated system, providing an overview of queue behavior, customer waiting, and server performance.

**Gantt Charts**
- Visual representation of server activity.
- Individual server timelines.
- Support for visualizing multiple-server operations.

**Performance Graphs**
- Queue Length Graph
- Server Utilization Graph

### 4. Application Interface

The application starts with the QueueSim Studio home screen, where users can select either the Queuing Model Calculator or the Discrete Event Simulator.

Both modules provide dedicated interfaces for configuring inputs and viewing their respective results.

## Requirements

- Windows operating system
- .NET 8 SDK
- Visual Studio (optional)

## Installation and Execution

1. Clone or download the repository.
2. Open the project directory in a terminal.
3. Build the application:

```bash
dotnet build
```

4. Run the application:

```bash
dotnet run
```

Alternatively, open `QueuingModelCalculator.csproj` in Visual Studio and run the application.
