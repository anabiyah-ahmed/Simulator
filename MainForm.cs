using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace QueuingModelCalculator;

public sealed class MainForm : Form
{
    // Model indexes: 0 M/M/1, 1 M/G/1, 2 G/G/1, 3 M/M/c, 4 M/G/c, 5 G/G/c
    private readonly ComboBox model = DistributionInputControl.Choice("M/M/1", "M/G/1", "G/G/1", "M/M/c", "M/G/c", "G/G/c");
    private readonly ComboBox outputUnit = DistributionInputControl.Choice("Second", "Minute", "Hour");
    private readonly NumericUpDown servers = new() { Minimum = 1, Maximum = QueueCalculations.MaxServers, Value = 2, Dock = DockStyle.Fill };
    private readonly Label serversLabel = new() { Text = "Number of servers (c)", AutoSize = true, Margin = new Padding(3, 0, 3, 6), Visible = false };
    private readonly TableLayoutPanel choices = new()
    {
        Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 2,
        Margin = new Padding(0, 0, 0, 12)
    };
    private readonly FlowLayoutPanel inputs = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly DataGridView results = new PassiveResultsGrid() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White, BorderStyle = BorderStyle.None };
    private readonly Label status = new() { Dock = DockStyle.Fill, Text = "Waiting for calculation", AutoSize = true, ForeColor = Color.DimGray };
    private DistributionInputControl arrival = null!;
    private DistributionInputControl service = null!;
    private readonly Color primary = Color.FromArgb(31, 78, 121);

    public MainForm()
    {
        AutoScaleMode = AutoScaleMode.Font;
        Text = "Queuing Model Calculator"; StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1180, 820); MinimumSize = new Size(1000, 680);
        Font = new Font("Segoe UI", 10); BackColor = Color.FromArgb(245, 247, 250);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label { Text = "Queuing Model Calculator", AutoSize = true, Margin = new Padding(0, 0, 0, 12), Dock = DockStyle.Fill, Font = new Font("Segoe UI", 24, FontStyle.Bold), ForeColor = primary }, 0, 0);

        // Third column holds the server count; it collapses to zero width for single-server models.
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 0));
        choices.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        choices.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        choices.Controls.Add(new Label { Text = "Queuing model", AutoSize = true, Margin = new Padding(3, 0, 3, 6) }, 0, 0);
        choices.Controls.Add(new Label { Text = "Results time unit", AutoSize = true, Margin = new Padding(3, 0, 3, 6) }, 1, 0);
        choices.Controls.Add(serversLabel, 2, 0);
        choices.Controls.Add(model, 0, 1); choices.Controls.Add(outputUnit, 1, 1);
        servers.Visible = false;
        choices.Controls.Add(servers, 2, 1);
        root.Controls.Add(choices, 0, 1);
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        var left = new GroupBox { Text = "Input Parameters", Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = Color.White };
        left.Controls.Add(inputs); body.Controls.Add(left, 0, 0);
        var right = new GroupBox { Text = "Calculated Parameters", Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = Color.White };
        var resultLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        results.Columns.Add("Parameter", "Parameter"); results.Columns.Add("Value", "Value");
        foreach (DataGridViewColumn column in results.Columns)
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
        results.Columns[0].FillWeight = 65; results.Columns[1].FillWeight = 35;
        results.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        results.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        resultLayout.Controls.Add(results, 0, 0); resultLayout.Controls.Add(status, 0, 1);
        right.Controls.Add(resultLayout); body.Controls.Add(right, 1, 0); root.Controls.Add(body, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(0, 8, 0, 0), Margin = new Padding(0) };
        void Button(string text, Action action)
        {
            var button = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(110, 40), Padding = new Padding(16, 8, 16, 8), Margin = new Padding(0, 0, 8, 0), BackColor = primary, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };










            //changes
            // Round all four buttons with a 4-pixel corner radius.
void UpdateRoundedCorners()
{
    const int radius = 4;
    int diameter = radius * 2;

    using var path = new GraphicsPath();

    path.AddArc(0, 0, diameter, diameter, 180, 90);
    path.AddArc(button.Width - diameter, 0,
        diameter, diameter, 270, 90);
    path.AddArc(button.Width - diameter, button.Height - diameter,
        diameter, diameter, 0, 90);
    path.AddArc(0, button.Height - diameter,
        diameter, diameter, 90, 90);

    path.CloseFigure();

    var oldRegion = button.Region;
    button.Region = new Region(path);
    oldRegion?.Dispose();
}

button.FlatAppearance.BorderSize = 0;
button.SizeChanged += (_, _) => UpdateRoundedCorners();
UpdateRoundedCorners();





            button.Click += (_, _) => action(); buttons.Controls.Add(button);
        }
        Button("Calculate", Calculate); Button("Clear", () => { arrival.ClearInputs(); service.ClearInputs(); InvalidateResults(); }); Button("Back to Home", Close); Button("Exit", Application.Exit);
        root.Controls.Add(buttons, 0, 3); Controls.Add(root);
        outputUnit.SelectedIndex = 1;
        model.SelectedIndexChanged += (_, _) => BuildInputs();
        outputUnit.SelectedIndexChanged += (_, _) => InvalidateResults();
        servers.ValueChanged += (_, _) => InvalidateResults();
        inputs.SizeChanged += (_, _) => ResizeInputs(); BuildInputs();
    }

    private void ResizeInputs()
    {
        int width = Math.Max(200, inputs.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - inputs.Padding.Horizontal - 10);
        if (arrival != null) arrival.Width = width;
        if (service != null) service.Width = width;
    }
    private void BuildInputs()
    {
        inputs.SuspendLayout();
        while (inputs.Controls.Count > 0) { var control = inputs.Controls[0]; inputs.Controls.Remove(control); control.Dispose(); }

        int m = model.SelectedIndex;
        bool multi = m >= 3;
        bool generalArrival = m == 2 || m == 5;                       // G/G/1, G/G/c
        bool generalService = m == 1 || m == 2 || m == 4 || m == 5;   // everything except M/M/*

        // Show the server count only for multi-server models.
        serversLabel.Visible = servers.Visible = multi;
        choices.ColumnStyles[0].Width = multi ? 40 : 50;
        choices.ColumnStyles[1].Width = multi ? 30 : 50;
        choices.ColumnStyles[2].Width = multi ? 30 : 0;

        arrival = new DistributionInputControl("Arrival — time between customers", generalArrival, isArrival: true);
        service = new DistributionInputControl("Service — time per customer", generalService);
        arrival.InputChanged += (_, _) => InvalidateResults(); service.InputChanged += (_, _) => InvalidateResults();
        inputs.Controls.Add(arrival); inputs.Controls.Add(service); ResizeInputs(); inputs.ResumeLayout(true); InvalidateResults();
    }
    private void InvalidateResults() { results.Rows.Clear(); status.Text = "Waiting for calculation"; status.ForeColor = Color.DimGray; }
    private void Add(string name, double value, string units = "")
    {
        if (!double.IsFinite(value)) throw new ArithmeticException("Inputs produce results outside the supported numeric range.");
        results.Rows.Add(name, value.ToString("G8") + (units.Length == 0 ? "" : " " + units));
    }
    private void Calculate()
    {
        InvalidateResults();
        try
        {
            var a = arrival.GetMoments(); var s = service.GetMoments();
            double factor = DistributionCalculations.SecondsPerUnit((TimeUnit)outputUnit.SelectedIndex);
            string time = outputUnit.Text.ToLowerInvariant();
            double rho, lq, wq, l, w;
            string rhoName = "Utilization ρ";
            if (model.SelectedIndex == 0)
            {
                var r = QueueCalculations.CalculateMM1(a.Rate, s.Rate);
                (rho, lq, wq, l, w) = (r.Utilization, r.AverageQueueLength, r.AverageWaitingTime, r.AverageSystemLength, r.AverageSystemTime);
                Add("P₀", r.ProbabilityZero);
            }
            else if (model.SelectedIndex == 1)
            {
                var r = QueueCalculations.CalculateMG1(a.Rate, s.Mean, s.Variance);
                (rho, lq, wq, l, w) = (r.Utilization, r.AverageQueueLength, r.AverageWaitingTime, r.AverageSystemLength, r.AverageSystemTime);
                Add("P₀", 1 - rho);
            }
            else if (model.SelectedIndex == 2)
            {
                var r = QueueCalculations.CalculateGG1(a.Rate, s.Rate, a.Variance, s.Variance);
                (rho, lq, wq, l, w) = (r.Utilization, r.AverageQueueLength, r.AverageWaitingTime, r.AverageSystemLength, r.AverageSystemTime);
                Add("Arrival CV (Ca)", r.Ca); Add("Service CV (Cs)", r.Cs);
            }
            else
            {
                // Multi-server: M/M/c (exact), M/G/c and G/G/c (Allen-Cunneen approximation)
                int c = (int)servers.Value;
                MultiServerResult r = model.SelectedIndex switch
                {
                    3 => QueueCalculations.CalculateMMC(c, a.Rate, s.Rate),
                    4 => QueueCalculations.CalculateMGC(c, a.Rate, s.Mean, s.Variance),
                    _ => QueueCalculations.CalculateGGC(c, a.Rate, s.Rate, a.Variance, s.Variance)
                };
                (rho, lq, wq, l, w) = (r.Utilization, r.AverageQueueLength, r.AverageWaitingTime, r.AverageSystemLength, r.AverageSystemTime);
                rhoName = "Server utilization ρ";
                bool exact = model.SelectedIndex == 3;
                string basis = exact ? "" : " (M/M/c base)";
                Add("Number of servers c", c);
                Add("Offered load a = λ/μ", r.OfferedLoad, "erlangs");
                Add("P₀" + basis, r.ProbabilityZero);
                Add("P(wait) — Erlang C" + basis, r.ProbabilityWait);
                if (!exact) { Add("Arrival CV (Ca)", r.Ca); Add("Service CV (Cs)", r.Cs); }
            }

            Add(rhoName, rho); Add(rhoName + " (%)", rho * 100, "%");
            Add("Lq — mean customers waiting", lq, "customers"); Add("Wq — mean waiting time", wq / factor, time);
            Add("L — mean customers in system", l, "customers"); Add("W — mean time in system", w / factor, time);
            bool normal = arrival.Kind == DistributionKind.Normal || service.Kind == DistributionKind.Normal;
            status.Text = "Stable (ρ < 1)." + (model.SelectedIndex == 2 ? " G/G/1: Kingman approximation." : "")
                + (model.SelectedIndex == 3 ? " M/M/c: exact." : "")
                + (model.SelectedIndex >= 4 ? " " + model.Text + ": G/G/c (Allen–Cunneen) approximation." : "")
                + (normal ? " Normal inputs use moments only; negative-time support means these results are an approximation." : "");
            results.ClearSelection(); results.CurrentCell = null;
            status.ForeColor = normal ? Color.DarkGoldenrod : Color.DarkGreen;
        }
        catch (Exception ex)
        {
            results.Rows.Clear(); status.Text = "Calculation not completed."; status.ForeColor = Color.Firebrick;
            MessageBox.Show(this, ex.Message, "Input or calculation error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
