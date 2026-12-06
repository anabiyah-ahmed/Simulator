using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace QueuingModelCalculator;

// The left-hand "Model Setup" inputs of the simulator. It scrolls when the window is
// small, and the fields adapt to the choices made (M or G, distribution, input basis).
public sealed class SimulatorSetupPanel : UserControl
{
    public event EventHandler? InputChanged;

    private static readonly Color Primary = Color.FromArgb(31, 78, 121);

    private readonly TableLayoutPanel grid = new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        ColumnCount = 2,
        Padding = new Padding(0, 0, 4, 0)
    };
    private int nextRow;
    private bool refreshing;

    private readonly ComboBox simType = DistributionInputControl.Choice(
        "Cumulative based (Poisson CDF)", "Fixed number of customers");
    private readonly NumericUpDown customers = new()
    {
        Minimum = 1, Maximum = SimulationEngine.MaxCustomers, Value = 100
    };
    private readonly ComboBox discipline = DistributionInputControl.Choice("FIFO", "Priority-based (preemptive)");
    private readonly ComboBox unit = DistributionInputControl.Choice("Second", "Minute", "Hour");
    private readonly NumericUpDown servers = new()
    {
        Minimum = 1, Maximum = SimulationEngine.MaxServers, Value = 1
    };

    private readonly TextBox clockTime = new();

    private readonly Field customersField;
    private readonly Field clockField;
    private readonly DistributionGroup arrival;
    private readonly DistributionGroup service;

    public SimulatorSetupPanel()
    {
        AutoScroll = true;
        BackColor = Color.White;

        AddHeader("Simulation");
        AddField("Simulation type", simType);
        customersField = AddField("No. of customers", customers);
        clockField = AddField("", clockTime);          // label text is set by UpdateClockLabel()
        AddField("Queueing discipline", discipline);
        AddField("Time unit", unit);
        AddField("No. of Servers", servers);

        AddHeader("Arrival process");
        arrival = new DistributionGroup(this, isArrival: true);

        AddHeader("Service process");
        service = new DistributionGroup(this, isArrival: false);

        Controls.Add(grid);

        simType.SelectedIndexChanged += (_, _) => RaiseChanged();
        discipline.SelectedIndexChanged += (_, _) => RaiseChanged();
        servers.ValueChanged += (_, _) => RaiseChanged();
        customers.ValueChanged += (_, _) => RaiseChanged();
        clockTime.TextChanged += (_, _) => RaiseChanged();
        simType.DropDownWidth = 320;                   // the option texts are longer than the box
        unit.SelectedIndexChanged += (_, _) =>
        {
            arrival.UpdateFields();
            service.UpdateFields();
            UpdateClockLabel();
            RaiseChanged();
        };

        unit.SelectedIndex = 1;          // minutes by default
        RefreshAvailability();
    }

    private string UnitText => unit.Text.ToLowerInvariant();

    // ---------------------------------------------------------------
    // Layout helpers
    // ---------------------------------------------------------------
    private sealed class Field
    {
        public Label Label { get; }
        public Control Control { get; }
        public Field(Label label, Control control) { Label = label; Control = control; }
        public bool Visible
        {
            get => Control.Visible;
            set { Label.Visible = value; Control.Visible = value; }
        }
    }

    private Field AddField(string label, Control control)
    {
        var text = new Label
        {
            Text = label,
            AutoSize = true,
            MaximumSize = new Size(150, 0),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 8, 6, 8)
        };
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(3, 4, 3, 4);

        int row = nextRow++;
        grid.RowCount = nextRow;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(text, 0, row);
        grid.Controls.Add(control, 1, row);
        return new Field(text, control);
    }

    private void AddHeader(string text)
    {
        var header = new Label
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = Primary,
            Margin = new Padding(3, 14, 3, 4)
        };
        int row = nextRow++;
        grid.RowCount = nextRow;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(header, 0, row);
        grid.SetColumnSpan(header, 2);
    }

    private void RaiseChanged()
    {
        RefreshAvailability();
        InputChanged?.Invoke(this, EventArgs.Empty);
    }

    // The simulation-type list depends on the arrival type:
    //   M (Poisson) arrivals : "Cumulative based (Poisson CDF)" or "Fixed number of customers"
    //   G arrivals           : "Simulation clock (stop arrivals at time T)" or "Fixed number of customers"
    // The first entry is the special one, the second is the fixed number of customers. The
    // chosen position is kept when the arrival type changes. The customer count shows only for
    // the fixed option, and the clock time only for the clock option.
    private void RefreshAvailability()
    {
        if (refreshing) return;
        refreshing = true;
        try
        {
            bool poisson = arrival.IsPoisson;
            string special = poisson
                ? "Cumulative based (Poisson CDF)"
                : "Simulation clock (stop arrivals at time T)";
            if ((string)simType.Items[0] != special)
            {
                int keep = simType.SelectedIndex;
                simType.Items[0] = special;
                simType.SelectedIndex = keep < 0 ? 0 : keep;
            }
            simType.Enabled = true;

            bool fixedCount = simType.SelectedIndex == 1;
            customersField.Visible = fixedCount;
            clockField.Visible = !fixedCount && !poisson;
        }
        finally { refreshing = false; }
    }

    private void UpdateClockLabel()
    {
        clockField.Label.Text = $"Time ({UnitText}, max {SimulationEngine.MaxClockTime})";
    }

    // ---------------------------------------------------------------
    // Public API
    // ---------------------------------------------------------------
    public void ClearInputs()
    {
        arrival.ClearText();
        service.ClearText();
        clockTime.Clear();
    }

    // Throws ArgumentException with a readable message when an input is missing or invalid.
    public SimulationSettings GetSettings()
    {
        DistributionSpec arrivalSpec = arrival.Build();
        DistributionSpec serviceSpec = service.Build();

        // No seed is passed: the generator picks its own from the system clock on every run.
        // Position 0 is the CDF option for Poisson arrivals and the clock option for G arrivals.
        SimulationType type = simType.SelectedIndex != 0 ? SimulationType.FixedCustomers
            : arrivalSpec.IsPoisson ? SimulationType.Cumulative
            : SimulationType.Clock;

        double clock = 0;
        if (type == SimulationType.Clock)
        {
            if (!double.TryParse(clockTime.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out clock)
                || !double.IsFinite(clock))
            {
                clockTime.Focus();
                throw new ArgumentException("Enter a finite numeric value for the simulation clock time T.");
            }
            if (clock <= 0 || clock > SimulationEngine.MaxClockTime)
            {
                clockTime.Focus();
                throw new ArgumentException(
                    $"Simulation clock time T must be greater than 0 and at most {SimulationEngine.MaxClockTime}.");
            }
        }

        return new SimulationSettings
        {
            Type = type,
            ClockTime = clock,
            CustomerCount = (int)customers.Value,
            Discipline = discipline.SelectedIndex == 1 ? QueueDiscipline.Priority : QueueDiscipline.Fifo,
            Unit = (TimeUnit)unit.SelectedIndex,
            Servers = (int)servers.Value,
            Arrival = arrivalSpec,
            Service = serviceSpec
        };
    }

    // ---------------------------------------------------------------
    // One block of inputs for either the arrival or the service process
    // ---------------------------------------------------------------
    private sealed class DistributionGroup
    {
        private readonly SimulatorSetupPanel owner;
        private readonly bool isArrival;

        private readonly ComboBox type = DistributionInputControl.Choice("M — Markovian", "G — General");
        private readonly ComboBox distribution = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox basis = DistributionInputControl.Choice("Mean time", "Rate");
        private readonly TextBox value = new();
        private readonly TextBox parameter = new();

        private readonly Field basisField;
        private readonly Field valueField;
        private readonly Field parameterField;
        private bool updating;

        public DistributionGroup(SimulatorSetupPanel owner, bool isArrival)
        {
            this.owner = owner;
            this.isArrival = isArrival;
            string who = isArrival ? "Arrival" : "Service";

            owner.AddField(who + " type", type);
            owner.AddField("Distribution", distribution);
            basisField = owner.AddField("Input basis", basis);
            valueField = owner.AddField("", value);
            parameterField = owner.AddField("", parameter);

            type.SelectedIndexChanged += (_, _) =>
            {
                FillDistributions();
                ClearText();
                UpdateFields();
                owner.RaiseChanged();
            };
            distribution.SelectedIndexChanged += (_, _) =>
            {
                if (updating) return;
                ClearText();
                UpdateFields();
                owner.RaiseChanged();
            };
            basis.SelectedIndexChanged += (_, _) =>
            {
                value.Clear();
                UpdateFields();
                owner.RaiseChanged();
            };
            value.TextChanged += (_, _) => owner.RaiseChanged();
            parameter.TextChanged += (_, _) => owner.RaiseChanged();

            FillDistributions();
            UpdateFields();
        }

        // Only M arrivals with the "Poisson" distribution use the Poisson lookup table.
        // M arrivals with "Exponential" are treated like the G cases (clock / fixed customers).
        public bool IsPoisson => isArrival && type.SelectedIndex == 0 && distribution.Text == "Poisson";
        
        public void ClearText()
        {
            value.Clear();
            parameter.Clear();
        }

        private void FillDistributions()
        {
            updating = true;
            try
            {
                distribution.Items.Clear();
                if (type.SelectedIndex == 0)
                {
                    if (isArrival)
                    {
                        // M arrivals: Poisson (default) or Exponential
                        distribution.Items.AddRange(new object[] { "Poisson", "Exponential" });
                        distribution.Enabled = true;
                    }
                    else
                    {
                        distribution.Items.Add("Exponential");
                        distribution.Enabled = false;  // M service is always Exponential
                    }
                }
                else
                {
                    distribution.Items.AddRange(new object[] { "Gamma", "Uniform", "Normal" });
                    distribution.Enabled = true;
                }
                distribution.SelectedIndex = 0;
            }
            finally { updating = false; }
        }

        public void UpdateFields()
        {
            string time = owner.UnitText;
            string name = distribution.Text;
            bool uniform = name == "Uniform";
            string meanSymbol = isArrival ? "E[A]" : "E[S]";
            string rateSymbol = isArrival ? "λ" : "μ";

            basisField.Visible = !uniform;
            valueField.Label.Text = uniform
                ? $"Minimum ({time})"
                : basis.SelectedIndex == 0
                    ? $"Mean {meanSymbol} ({time})"
                    : $"Rate {rateSymbol} (customers/{time})";

            parameterField.Visible = name is "Gamma" or "Uniform" or "Normal";
            parameterField.Label.Text = name switch
            {
                "Gamma" => "Shape k (> 0)",
                "Uniform" => $"Maximum ({time})",
                "Normal" => $"Std. deviation σ ({time})",
                _ => ""
            };
        }

        public DistributionSpec Build()
        {
            string who = isArrival ? "Arrival" : "Service";
            string name = distribution.Text;

            if (name == "Uniform")
            {
                double a = Read(value, $"{who} minimum a");
                double b = Read(parameter, $"{who} maximum b");
                DistributionCalculations.NonNegative(a, $"{who} minimum time");
                DistributionCalculations.Positive(b, $"{who} maximum time");
                if (b <= a)
                    throw new ArgumentException($"{who} maximum time must exceed the minimum time.");
                return new DistributionSpec(DistributionKind.Uniform, Mean: (a + b) / 2, Minimum: a, Maximum: b);
            }

            bool isRate = basis.SelectedIndex == 1;
            string valueName = isRate ? $"{who} rate" : $"{who} mean time";
            double entered = Read(value, valueName);
            DistributionCalculations.Positive(entered, valueName);
            double mean = isRate ? 1 / entered : entered;      // rate and mean are reciprocals

            switch (name)
            {
                case "Poisson":
                    return new DistributionSpec(DistributionKind.Exponential, Mean: mean, IsPoisson: true);
                case "Exponential":
                    return new DistributionSpec(DistributionKind.Exponential, Mean: mean);
                case "Gamma":
                {
                    double k = Read(parameter, $"{who} gamma shape k");
                    if (k <= 0 || k > 1000)
{
    parameter.Focus();
    throw new ArgumentException(
        "Gamma shape k must be greater than 0 and at most 1000.");
}
                    return new DistributionSpec(DistributionKind.Gamma, Mean: mean, Shape: k);
                }
                case "Normal":
                {
                    double sd = Read(parameter, $"{who} standard deviation");
                    DistributionCalculations.NonNegative(sd, $"{who} standard deviation");
                    return new DistributionSpec(DistributionKind.Normal, Mean: mean, StdDev: sd);
                }
                default:
                    throw new InvalidOperationException("Unknown distribution.");
            }
        }

        private static double Read(TextBox box, string name)
        {
            if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double number)
                || !double.IsFinite(number))
            {
                box.Focus();
                throw new ArgumentException($"Enter a finite numeric value for {name}.");
            }
            return number;
        }
    }
}