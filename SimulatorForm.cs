using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QueuingModelCalculator;

// The simulator window: model setup and buttons on the left third, results (four tabs)
// on the right two thirds. Styled like the queuing model calculator.
public sealed class SimulatorForm : Form
{
    private static readonly Color[] ServerColors =
    {
        Color.FromArgb(31, 119, 180), Color.FromArgb(255, 127, 14), Color.FromArgb(44, 160, 44),
        Color.FromArgb(214, 39, 40), Color.FromArgb(148, 103, 189), Color.FromArgb(140, 86, 75),
        Color.FromArgb(227, 119, 194), Color.FromArgb(23, 190, 207)
    };

    private readonly Color primary = Color.FromArgb(31, 78, 121);

    private readonly SimulatorSetupPanel setup = new() { Dock = DockStyle.Fill };
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill, Multiline = true };

    private readonly DataGridView tableGrid = CreateGrid();
    private readonly DataGridView lookupGrid = CreateGrid();
    private readonly GroupBox lookupBox = new() { Text = "Poisson arrival lookup table", Dock = DockStyle.Fill, Padding = new Padding(8) };
    private readonly TableLayoutPanel tablePanel = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };

    // Performance Measures tab: three sub-tables, stacked and scrollable.
    private readonly Panel measuresPanel = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
    private readonly DataGridView overallGrid = CreateGrid();
    private readonly DataGridView priorityGrid = CreateGrid();
    private readonly DataGridView serverGrid = CreateGrid();
    private readonly GroupBox overallBox = new() { Text = "Overall Performance" };
    private readonly GroupBox priorityBox = new() { Text = "Priority-wise Performance" };
    private readonly GroupBox serverBox = new() { Text = "Server-wise Performance" };
    private readonly GanttChartControl gantt = new() { Dock = DockStyle.Fill };
    private readonly LineChartControl queueChart = new() { Dock = DockStyle.Fill };
    private readonly LineChartControl utilizationChart = new() { Dock = DockStyle.Fill };
    private readonly BarChartControl turnaroundChart = new() { Dock = DockStyle.Fill };
    private readonly BarChartControl waitingChart = new() { Dock = DockStyle.Fill };
    private readonly BarChartControl responseChart = new() { Dock = DockStyle.Fill };
    private readonly BarChartControl interarrivalChart = new() { Dock = DockStyle.Fill };
    private readonly Label status = new()
    {
        Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
        Text = "Waiting for simulation", ForeColor = Color.DimGray
    };

    private List<SimCustomer> shownCustomers = new();
    
    private SimulationResult? lastResult;
    private SimulationMeasures? lastMeasures;
    private Button exportButton = null!;

    public SimulatorForm()
    {
        AutoScaleMode = AutoScaleMode.Font;
        Text = "Queuing Model Simulator";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1180, 820);
        MinimumSize = new Size(1000, 680);
        Font = new Font("Segoe UI", 10);
        BackColor = Color.FromArgb(245, 247, 250);

        BuildTableGrid();
        BuildMeasureTables();
        BuildLookupGrid();

        // ----- root: title + body -----
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(new Label
        {
            Text = "Queuing Model Simulator", AutoSize = true, Margin = new Padding(0, 0, 0, 12), Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 24, FontStyle.Bold), ForeColor = primary
        }, 0, 0);

        // ----- body: one third setup, two thirds results -----
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3f));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 200f / 3f));

        // left: setup panel + buttons
        var left = new GroupBox { Text = "Model Setup", Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = Color.White };
        var leftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = true,
            Padding = new Padding(0, 8, 0, 0), Margin = new Padding(0)
        };
        AddButton(buttons, "Run", RunSimulation);
        AddButton(buttons, "Clear", () => { setup.ClearInputs(); ClearResults(); });
        AddButton(buttons, "Home", Close);
        AddButton(buttons, "Exit", Application.Exit);
        leftLayout.Controls.Add(setup, 0, 0);
        leftLayout.Controls.Add(buttons, 0, 1);
        left.Controls.Add(leftLayout);
        body.Controls.Add(left, 0, 0);

        // right: four result tabs + status line
        var right = new GroupBox { Text = "", Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = Color.White };
        var rightLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // heading + export button
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));      // tabs
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));      // status line

        var resultsHeader = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1 };
        resultsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        resultsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        resultsHeader.Controls.Add(new Label
        {
            Text = "Simulation Results", AutoSize = true, Anchor = AnchorStyles.Left,
            Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = primary
        }, 0, 0);
        var exportPanel = new FlowLayoutPanel
        {
            AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0)
        };
        AddButton(exportPanel, "Export to Excel", ExportToExcel);
        exportButton = (Button)exportPanel.Controls[0];
        SetExportReady(false);
        resultsHeader.Controls.Add(exportPanel, 1, 0);

        tablePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tablePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 0));
        lookupBox.Controls.Add(lookupGrid);
        lookupBox.Visible = false;
        tablePanel.Controls.Add(tableGrid, 0, 0);
        tablePanel.Controls.Add(lookupBox, 0, 1);

        var graphs = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        graphs.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        graphs.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        graphs.Controls.Add(queueChart, 0, 0);
        graphs.Controls.Add(utilizationChart, 0, 1);

        // Customer Graphs tab: four full-width graphs stacked vertically; the tab scrolls.
const int customerChartHeight = 320;                 // about the same as the queue / utilization graphs
var customerGraphs = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
var customerLayout = new TableLayoutPanel
{
    Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
    ColumnCount = 1, BackColor = Color.White
};
customerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
var customerCharts = new[] { turnaroundChart, waitingChart, responseChart, interarrivalChart };
foreach (var chart in customerCharts)
{
    customerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, customerChartHeight));
    customerLayout.Controls.Add(chart, 0, customerLayout.RowStyles.Count - 1);
    chart.MouseEnter += (_, _) => customerGraphs.Focus();      // so the mouse wheel scrolls the tab
}
customerGraphs.Controls.Add(customerLayout);
customerGraphs.MouseEnter += (_, _) => customerGraphs.Focus();

        AddTab("Simulation Table", tablePanel);
        AddTab("Performance Measures", measuresPanel);
        AddTab("Gantt Chart", gantt);
        AddTab("Performance Graphs", graphs);
        AddTab("Customer Graphs", customerGraphs);

        rightLayout.Controls.Add(resultsHeader, 0, 0);
        rightLayout.Controls.Add(tabs, 0, 1);
        rightLayout.Controls.Add(status, 0, 2);
        right.Controls.Add(rightLayout);
        body.Controls.Add(right, 1, 0);

        root.Controls.Add(body, 0, 1);
        Controls.Add(root);

        setup.InputChanged += (_, _) => ClearResults();
        ClearResults();
    }

    // ---------------------------------------------------------------
    // Building the controls
    // ---------------------------------------------------------------
    private static DataGridView CreateGrid()
    {
        var grid = new PassiveResultsGrid
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White, BorderStyle = BorderStyle.None
        };
        grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        return grid;
    }

    private void AddTab(string title, Control content)
    {
        var page = new TabPage(title) { Padding = new Padding(8), BackColor = Color.White, UseVisualStyleBackColor = false };
        content.Dock = DockStyle.Fill;
        page.Controls.Add(content);
        tabs.TabPages.Add(page);
    }

    private void BuildTableGrid()
    {
        // The table can hold thousands of rows, so it reads values on demand (virtual mode).
        string[] names = { "Id", "Arrival", "Service", "Priority", "Start", "End", "Turnaround", "Waiting", "Response" };
        string[] headers = { "Customer ID", "Arrival time", "Service time", "Priority", "Service start time",
            "Service end time", "Turnaround time", "Waiting time", "Response time" };
        for (int i = 0; i < names.Length; i++)
        {
            tableGrid.Columns.Add(names[i], headers[i]);
            tableGrid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
        }
        tableGrid.VirtualMode = true;
        tableGrid.CellValueNeeded += TableCellValueNeeded;
    }

    // Overall: Measure | Value
    // Priority-wise: Priority | Customers | Avg. turnaround | Avg. waiting | Avg. response
    // Server-wise: Server | Customers served | Busy time | Utilization | Probability of waiting
    private void BuildMeasureTables()
    {
        void Columns(DataGridView grid, params string[] headers)
        {
            foreach (string header in headers)
            {
                int index = grid.Columns.Add(header, header);
                grid.Columns[index].SortMode = DataGridViewColumnSortMode.NotSortable;
            }
        }

        Columns(overallGrid, "Measure", "Value");
        overallGrid.Columns[0].FillWeight = 65;
        overallGrid.Columns[1].FillWeight = 35;
        overallGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        overallGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

        Columns(priorityGrid, "Priority", "Customers", "Avg. turnaround", "Avg. waiting", "Avg. response");
        Columns(serverGrid, "Server", "Customers served", "Busy time", "Utilization", "Probability of waiting");

        // Each sub-table sits in a titled box; the boxes are stacked and the panel scrolls
        // when they do not all fit (for example with many servers).
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, BackColor = Color.White
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void Place(GroupBox box, DataGridView grid)
        {
            box.Padding = new Padding(8);
            box.Margin = new Padding(0, 0, 0, 12);
            box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            box.Visible = false;                       // shown only when it has results
            grid.Dock = DockStyle.Fill;
            box.Controls.Add(grid);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(box, 0, layout.RowStyles.Count - 1);
        }
        Place(overallBox, overallGrid);
        Place(priorityBox, priorityGrid);
        Place(serverBox, serverGrid);
        measuresPanel.Controls.Add(layout);
    }

    // Makes a box just tall enough for its table, so there is no empty space below the rows.
    private void SizeMeasureBox(GroupBox box, DataGridView grid, int headerLines)
    {
        int header = Math.Max(grid.ColumnHeadersHeight, Font.Height * headerLines + 14);
        int rows = grid.Rows.GetRowsHeight(DataGridViewElementStates.Visible);
        box.Height = header + rows + 6 + box.Padding.Vertical + Font.Height + 8;
    }

    private void ClearMeasureTables()
    {
        overallGrid.Rows.Clear();
        priorityGrid.Rows.Clear();
        serverGrid.Rows.Clear();
        overallBox.Visible = priorityBox.Visible = serverBox.Visible = false;
    }

    private void BuildLookupGrid()
    {
        string[] headers = { "Cust #", "Cdf", "Cumm. Prob Lookup", "Time b/w arrivals" };
        foreach (string header in headers)
        {
            int index = lookupGrid.Columns.Add(header, header);
            lookupGrid.Columns[index].SortMode = DataGridViewColumnSortMode.NotSortable;
        }
    }

    private void AddButton(FlowLayoutPanel panel, string text, Action action)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(110, 40), Padding = new Padding(16, 8, 16, 8), Margin = new Padding(0, 0, 8, 8),
            BackColor = primary, ForeColor = Color.White, FlatStyle = FlatStyle.Flat
        };
        button.FlatAppearance.BorderSize = 0;

        // Same 4-pixel rounded corners as the calculator's buttons.
        void UpdateRoundedCorners()
        {
            const int radius = 4;
            int diameter = radius * 2;
            using var path = new GraphicsPath();
            path.AddArc(0, 0, diameter, diameter, 180, 90);
            path.AddArc(button.Width - diameter, 0, diameter, diameter, 270, 90);
            path.AddArc(button.Width - diameter, button.Height - diameter, diameter, diameter, 0, 90);
            path.AddArc(0, button.Height - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            var oldRegion = button.Region;
            button.Region = new Region(path);
            oldRegion?.Dispose();
        }
        button.SizeChanged += (_, _) => UpdateRoundedCorners();
        UpdateRoundedCorners();

        button.Click += (_, _) => action();
        panel.Controls.Add(button);
    }

    // ---------------------------------------------------------------
    // Running a simulation
    // ---------------------------------------------------------------
    private void RunSimulation()
    {
        ClearResults();
        try
        {
            Cursor = Cursors.WaitCursor;
            SimulationSettings settings = setup.GetSettings();
            SimulationResult result = SimulationEngine.Run(settings);
            SimulationMeasures measures = SimulationStatistics.Calculate(result);
            ShowResults(result, measures);
        }
        catch (Exception ex)
        {
            ClearResults();
            status.Text = "Simulation not completed.";
            status.ForeColor = Color.Firebrick;
            MessageBox.Show(this, ex.Message, "Input or simulation error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void ClearResults()
    {
        lastResult = null;
        lastMeasures = null;
        if (exportButton != null) SetExportReady(false);

        shownCustomers = new List<SimCustomer>();
        tableGrid.RowCount = 0;
        lookupGrid.Rows.Clear();
        ShowLookup(false);
        ClearMeasureTables();
        gantt.Clear();
        queueChart.Clear();
        utilizationChart.Clear();
        turnaroundChart.Clear();
        waitingChart.Clear();
        responseChart.Clear();
        interarrivalChart.Clear();
        status.Text = "Waiting for simulation";
        status.ForeColor = Color.DimGray;
    }

    private void ShowLookup(bool visible)
    {
        tablePanel.RowStyles[0] = new RowStyle(SizeType.Percent, visible ? 62 : 100);
        tablePanel.RowStyles[1] = new RowStyle(SizeType.Percent, visible ? 38 : 0);
        lookupBox.Visible = visible;
    }

    private static string Fmt(double value) => value.ToString("0.####", CultureInfo.CurrentCulture);
    private static string Prob(double value) =>
        value.ToString("0.0000", CultureInfo.CurrentCulture) + " (" + (value * 100).ToString("0.##", CultureInfo.CurrentCulture) + "%)";

    private void ShowResults(SimulationResult result, SimulationMeasures m)
    {
        lastResult = result;
        lastMeasures = m;
        SetExportReady(true);

        SimulationSettings settings = result.Settings;
        string unit = settings.Unit.ToString().ToLowerInvariant();
        bool priority = settings.Discipline == QueueDiscipline.Priority;

        // ----- simulation table -----
        shownCustomers = result.Customers;
        tableGrid.Columns["Arrival"].HeaderText = $"Arrival time ({unit})";
        tableGrid.Columns["Service"].HeaderText = $"Service time ({unit})";
        tableGrid.Columns["Start"].HeaderText = $"Service start time ({unit})";
        tableGrid.Columns["End"].HeaderText = $"Service end time ({unit})";
        tableGrid.Columns["Turnaround"].HeaderText = $"Turnaround time ({unit})";
        tableGrid.Columns["Waiting"].HeaderText = $"Waiting time ({unit})";
        tableGrid.Columns["Response"].HeaderText = $"Response time ({unit})";
        tableGrid.Columns["Priority"].Visible = priority;          // only shown for priority-based queues
        tableGrid.RowCount = 0;
        tableGrid.RowCount = shownCustomers.Count;

        // ----- Poisson lookup table (only for Poisson arrivals) -----
        lookupGrid.Rows.Clear();
        if (result.PoissonLookup != null)
        {
            foreach (var row in result.PoissonLookup)
                lookupGrid.Rows.Add(row.CustomerNumber,
                    row.Cdf.ToString("0.0000", CultureInfo.CurrentCulture),
                    row.LookupLow.ToString("0.0000", CultureInfo.CurrentCulture),
                    row.MinutesBetweenArrivals);
            ShowLookup(true);
        }

        // ----- performance measures -----
        FillMeasures(m, unit, priority);

        // ----- Gantt chart -----
        gantt.SetData(result);

        // ----- performance graphs -----
        queueChart.Title = "Queue length vs. time";
        queueChart.XLabel = $"Time ({unit})";
        queueChart.YLabel = "Customers waiting";
        queueChart.IntegerYTicks = true;
        queueChart.YMaxFixed = null;
        queueChart.YFormat = null;
        queueChart.SetSeries(new[]
        {
            new ChartSeries
            {
                Name = "Queue length", Color = primary, Step = true,
                Points = result.QueueSeries.Select(p => (X: p.Time, Y: (double)p.Length)).ToList()
            }
        });

        var perServer = SimulationStatistics.BuildUtilizationSeries(result, out var total);
        var lines = new List<ChartSeries>();
        for (int s = 0; s < perServer.Length; s++)
            lines.Add(new ChartSeries
            {
                Name = $"Server {s + 1}",
                Color = ServerColors[s % ServerColors.Length],
                Points = perServer[s]
            });
        if (perServer.Length > 1)
            lines.Add(new ChartSeries { Name = "Total (sum of servers)", Color = Color.Black, Dashed = true, Points = total });
        utilizationChart.Title = "Server utilization vs. time";
        utilizationChart.XLabel = $"Time ({unit})";
        utilizationChart.YLabel = "Utilization";
        utilizationChart.IntegerYTicks = false;
        utilizationChart.YMaxFixed = 1.0;
        utilizationChart.YFormat = v => (v * 100).ToString("0", CultureInfo.CurrentCulture) + "%";
        utilizationChart.SetSeries(lines);
        
        FillCustomerCharts(turnaroundChart, waitingChart, responseChart, interarrivalChart, result, unit);
        
        // ----- status line -----
        status.Text = $"Simulated {m.CustomerCount} customers on {m.Servers} server(s) with "
            + (priority ? "preemptive priority" : "FIFO") + " queueing. The last customer finished at "
            + $"{Fmt(m.EndTime)} {unit}."
            + (settings.Type == SimulationType.Clock
                ? $" Arrivals stopped at the simulation clock time T = {Fmt(settings.ClockTime)} {unit}; customers already in the system finished their service."
                : "");
        status.ForeColor = Color.DarkGreen;
    }

    private void FillMeasures(SimulationMeasures m, string unit, bool priority)
    {
        ClearMeasureTables();
        string Optional(double? v) => v.HasValue ? Fmt(v.Value) : "N/A";
        string OptionalProb(double? v) => v.HasValue ? Prob(v.Value) : "N/A";

        // ----- 1. Overall performance -----
        overallGrid.Rows.Add($"Average turnaround time ({unit})", Fmt(m.AvgTurnaround));
        overallGrid.Rows.Add($"Average waiting time ({unit})", Fmt(m.AvgWaiting));
        overallGrid.Rows.Add($"Average response time ({unit})", Fmt(m.AvgResponse));
        overallGrid.Rows.Add($"Average interarrival time ({unit})", Fmt(m.AvgInterarrival));
        overallGrid.Rows.Add($"Average service time ({unit})", Fmt(m.AvgService));
        overallGrid.Rows.Add("Probability of waiting (overall)", Prob(m.WaitProbability));
        overallGrid.Rows.Add($"Total service time ({unit})", Fmt(m.TotalServiceTime));
        overallGrid.Rows.Add("Total server utilization", Prob(m.TotalUtilization));

        // ----- 2. Priority-wise performance (priority-based queueing only) -----
        if (priority)
        {
            priorityGrid.Columns[2].HeaderText = $"Avg. turnaround ({unit})";
            priorityGrid.Columns[3].HeaderText = $"Avg. waiting ({unit})";
            priorityGrid.Columns[4].HeaderText = $"Avg. response ({unit})";
            for (int p = 0; p < 3; p++)
                priorityGrid.Rows.Add(p + 1, m.PriorityCustomerCount[p],
                    Optional(m.PriorityAvgTurnaround[p]),
                    Optional(m.PriorityAvgWaiting[p]),
                    Optional(m.PriorityAvgResponse[p]));
        }

        // ----- 3. Server-wise performance -----
        // "Customers served" = customers whose service first started on that server.
        serverGrid.Columns[2].HeaderText = $"Busy time ({unit})";
        for (int s = 0; s < m.Servers; s++)
            serverGrid.Rows.Add(s + 1, m.ServerCustomerCount[s], Fmt(m.ServerBusyTime[s]),
                Prob(m.ServerUtilization[s]), OptionalProb(m.ServerWaitProbability[s]));

        overallBox.Visible = true;
        priorityBox.Visible = priority;                 // no priority table for FIFO
        serverBox.Visible = true;
        SizeMeasureBox(overallBox, overallGrid, 1);
        SizeMeasureBox(priorityBox, priorityGrid, 2);
        SizeMeasureBox(serverBox, serverGrid, 2);

        foreach (var grid in new[] { overallGrid, priorityGrid, serverGrid })
        {
            grid.ClearSelection();
            grid.CurrentCell = null;
        }
    }

// The button stays enabled (a disabled button always draws its text in black/gray).
// Before a simulation is run it is shown in a lighter blue instead; the text is always white.
private void SetExportReady(bool ready)
{
    exportButton.BackColor = ready ? primary : Color.FromArgb(143, 166, 190);
    exportButton.ForeColor = Color.White;
    exportButton.Cursor = ready ? Cursors.Hand : Cursors.Default;
}

// Sets up the four customer bar graphs (X = customer number, Y = time).
// Used for the on-screen tab and for the Excel export.
private void FillCustomerCharts(BarChartControl turnaround, BarChartControl waiting,
    BarChartControl response, BarChartControl interarrival, SimulationResult result, string unit)
{
    void Setup(BarChartControl chart, string title, string measure, Color color)
    {
        chart.Title = title;
        chart.XLabel = "Customer number";
        chart.YLabel = $"{measure} ({unit})";
        chart.BarColor = color;
        chart.BarWidthX = 0.8;
        chart.IntegerXTicks = true;
        chart.IntegerYTicks = true;        // all times in the simulator are whole numbers
        chart.ShowValueLabels = false;
        chart.YFormat = null;
    }

    Color waitingBlue = Color.FromArgb(46, 117, 182);

    // Turnaround = waiting (blue) + service (red), stacked.
    Setup(turnaround, "Turnaround time per customer", "Turnaround time", Color.FromArgb(31, 78, 121));
    turnaround.SetBars(SimulationStatistics.BuildCustomerBars(result, c => c.Turnaround));

    Setup(waiting, "Waiting time per customer", "Waiting time", waitingBlue);
    waiting.SetBars(SimulationStatistics.BuildCustomerBars(result, c => c.Waiting));

    Setup(response, "Response time per customer", "Response time", Color.FromArgb(91, 155, 213));
    response.SetBars(SimulationStatistics.BuildCustomerBars(result, c => c.Response));

    Setup(interarrival, "Interarrival time per customer", "Interarrival time", Color.FromArgb(22, 140, 176));
    interarrival.SetBars(SimulationStatistics.BuildCustomerBars(result, c => c.Interarrival));

    // ----- information tags shown when the mouse is over a bar -----
    bool priority = result.Settings.Discipline == QueueDiscipline.Priority;

    SimCustomer? Find(double x)
    {
        int index = (int)Math.Round(x) - 1;               // customer numbers start at 1
        return index >= 0 && index < result.Customers.Count ? result.Customers[index] : null;
    }

    Func<double, string> Tip(Func<SimCustomer, string[]> lines) => x =>
    {
        SimCustomer? c = Find(x);
        if (c == null) return "";
        var text = new List<string> { $"Customer {c.Id}" };
        if (priority) text.Add($"Priority: {c.Priority}");
        text.AddRange(lines(c));
        return string.Join(Environment.NewLine, text);
    };

    turnaround.TooltipFor = Tip(c => new[]
    {
        $"Arrival time: {Fmt(c.Arrival)} {unit}",
        $"Waiting time: {Fmt(c.Waiting)} {unit}",
        $"Service time: {Fmt(c.ServiceTime)} {unit}",
        $"Turnaround time: {Fmt(c.Turnaround)} {unit}"
    });
    waiting.TooltipFor = Tip(c => new[]
    {
        $"Arrival time: {Fmt(c.Arrival)} {unit}",
        $"Service start time: {Fmt(c.Start)} {unit}",
        $"Waiting time: {Fmt(c.Waiting)} {unit}"
    });
    response.TooltipFor = Tip(c => new[]
    {
        $"Arrival time: {Fmt(c.Arrival)} {unit}",
        $"Service start time: {Fmt(c.Start)} {unit}",
        $"Response time: {Fmt(c.Response)} {unit}"
    });
    interarrival.TooltipFor = Tip(c => new[]
    {
        $"Interarrival time: {Fmt(c.Interarrival)} {unit}",
        $"Arrival time: {Fmt(c.Arrival)} {unit}"
    });
}

// ---------------------------------------------------------------
// Export to Excel
// ---------------------------------------------------------------
private void ExportToExcel()
{
    if (lastResult == null || lastMeasures == null)
    {
        MessageBox.Show(this, "Run a simulation first, then export the results.", "Export to Excel",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
    }

    using var dialog = new SaveFileDialog
    {
        Title = "Export simulation to Excel",
        Filter = "Excel Workbook (*.xlsx)|*.xlsx",
        FileName = $"Simulation_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx",
        OverwritePrompt = true
    };
    if (dialog.ShowDialog(this) != DialogResult.OK) return;

    try
    {
        Cursor = Cursors.WaitCursor;
        SimulationResult result = lastResult;
        string unit = result.Settings.Unit.ToString().ToLowerInvariant();

        using var ganttExport = new GanttChartControl();
        ganttExport.SetData(result);
        using Bitmap ganttImage = RenderControl(ganttExport, 1300, Math.Max(360, 90 + 44 * result.Settings.Servers));

        using LineChartControl queueExport = BuildQueueChartForExport(result, unit);
        using Bitmap queueImage = RenderControl(queueExport, 1300, 420);

        using LineChartControl utilizationExport = BuildUtilizationChartForExport(result, unit);
        using Bitmap utilizationImage = RenderControl(utilizationExport, 1300, 420);

        using var turnaroundExport = new BarChartControl();
        using var waitingExport = new BarChartControl();
        using var responseExport = new BarChartControl();
        using var interarrivalExport = new BarChartControl();
        FillCustomerCharts(turnaroundExport, waitingExport, responseExport, interarrivalExport, result, unit);
        using Bitmap turnaroundImage = RenderControl(turnaroundExport, 1300, 420);
        using Bitmap waitingImage = RenderControl(waitingExport, 1300, 420);
        using Bitmap responseImage = RenderControl(responseExport, 1300, 420);
        using Bitmap interarrivalImage = RenderControl(interarrivalExport, 1300, 420);

        ExcelExporter.Export(dialog.FileName, result, lastMeasures, ganttImage, queueImage, utilizationImage,
            turnaroundImage, waitingImage, responseImage, interarrivalImage);

        MessageBox.Show(this, "The simulation was exported successfully.", "Export to Excel",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
    catch (IOException)
    {
        MessageBox.Show(this, "The file could not be written. If it is open in Excel, close it and try again.",
            "Export to Excel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    catch (Exception ex)
    {
        MessageBox.Show(this, ex.Message, "Export to Excel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    finally
    {
        Cursor = Cursors.Default;
    }
}

// Draws a control off-screen at the given size (fresh copies are used, so the tabs on screen
// do not need to be visible and the on-screen charts are not disturbed).
private Bitmap RenderControl(Control control, int width, int height)
{
    control.Dock = DockStyle.None;
    control.Font = Font;
    control.Size = new Size(width, height);
    _ = control.Handle;                      // make sure the window handle exists
    control.PerformLayout();

    var bitmap = new Bitmap(width, height);
    using (var g = Graphics.FromImage(bitmap)) g.Clear(Color.White);
    control.DrawToBitmap(bitmap, new Rectangle(0, 0, width, height));
    return bitmap;
}

// Same settings as the on-screen charts in ShowResults.
private LineChartControl BuildQueueChartForExport(SimulationResult result, string unit)
{
    var chart = new LineChartControl
    {
        Title = "Queue length vs. time",
        XLabel = $"Time ({unit})",
        YLabel = "Customers waiting",
        IntegerYTicks = true,
        YMaxFixed = null,
        YFormat = null
    };
    chart.SetSeries(new[]
    {
        new ChartSeries
        {
            Name = "Queue length", Color = primary, Step = true,
            Points = result.QueueSeries.Select(p => (X: p.Time, Y: (double)p.Length)).ToList()
        }
    });
    return chart;
}

private LineChartControl BuildUtilizationChartForExport(SimulationResult result, string unit)
{
    var perServer = SimulationStatistics.BuildUtilizationSeries(result, out var total);
    var lines = new List<ChartSeries>();
    for (int s = 0; s < perServer.Length; s++)
        lines.Add(new ChartSeries
        {
            Name = $"Server {s + 1}",
            Color = ServerColors[s % ServerColors.Length],
            Points = perServer[s]
        });
    if (perServer.Length > 1)
        lines.Add(new ChartSeries { Name = "Total (sum of servers)", Color = Color.Black, Dashed = true, Points = total });

    var chart = new LineChartControl
    {
        Title = "Server utilization vs. time",
        XLabel = $"Time ({unit})",
        YLabel = "Utilization",
        IntegerYTicks = false,
        YMaxFixed = 1.0,
        YFormat = v => (v * 100).ToString("0", CultureInfo.CurrentCulture) + "%"
    };
    chart.SetSeries(lines);
    return chart;
}

    private void TableCellValueNeeded(object? sender, DataGridViewCellValueEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= shownCustomers.Count) return;
        SimCustomer c = shownCustomers[e.RowIndex];
        e.Value = e.ColumnIndex switch
        {
            0 => c.Id.ToString(CultureInfo.CurrentCulture),
            1 => Fmt(c.Arrival),
            2 => Fmt(c.ServiceTime),
            3 => c.Priority.ToString(CultureInfo.CurrentCulture),
            4 => Fmt(c.Start),
            5 => Fmt(c.End),
            6 => Fmt(c.Turnaround),
            7 => Fmt(c.Waiting),
            8 => Fmt(c.Response),
            _ => ""
        };
    }
}