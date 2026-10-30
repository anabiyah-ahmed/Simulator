using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace QueuingModelCalculator;

public sealed class DistributionInputControl : UserControl
{
    private readonly ComboBox distribution = Choice("Normal", "Gamma", "Uniform");
    private readonly ComboBox basis = Choice("Mean time", "Rate");
    private readonly ComboBox unit = Choice("Second", "Minute", "Hour");
    private readonly TextBox value = new() { Dock = DockStyle.Fill };
    private readonly TextBox parameter = new() { Dock = DockStyle.Fill };
    private readonly Label valueLabel = new();
    private readonly Label parameterLabel = new();
    private readonly Label hint = new() { Dock = DockStyle.Fill, AutoSize = true, ForeColor = Color.DimGray };
    private readonly bool general;
    private readonly bool isArrival;
    private TableLayoutPanel? fieldsTable;
    private bool sizing;
    public event EventHandler? InputChanged;
    public DistributionKind Kind => general ? (DistributionKind)(distribution.SelectedIndex + 1) : DistributionKind.Exponential;

    internal static ComboBox Choice(params string[] items)
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        box.Items.AddRange(items); box.SelectedIndex = 0; return box;
    }

    public DistributionInputControl(string heading, bool isGeneral, bool isArrival = false)
    {
        general = isGeneral;
        this.isArrival = isArrival;
        Dock = DockStyle.None; AutoSize = false; Width = 400;
        Padding = new Padding(0, 8, 0, 12); Margin = new Padding(0, 0, 0, 12);
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, ColumnCount = 2, RowCount = 7, Margin = new Padding(0) };
        fieldsTable = table;
        for (int row = 0; row < 7; row++)
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        void Row(int row, string label, Control control)
        {
            var text = new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoSize = false };
            table.Controls.Add(text, 0, row); table.Controls.Add(control, 1, row);
            control.Margin = new Padding(3, 5, 3, 5);
        }
        var title = new Label { Text = heading, Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 11, FontStyle.Bold), Margin = new Padding(0, 0, 0, 8) };
        table.Controls.Add(title, 0, 0); table.SetColumnSpan(title, 2);
        Row(1, "Distribution", general ? distribution : new Label { Text = "Exponential", AutoSize = true });
        Row(2, "Input basis", basis); Row(3, "Time unit", unit);
        valueLabel.Dock = parameterLabel.Dock = DockStyle.Fill;
        valueLabel.TextAlign = parameterLabel.TextAlign = ContentAlignment.MiddleLeft;
        table.Controls.Add(valueLabel, 0, 4); table.Controls.Add(value, 1, 4);
        table.Controls.Add(parameterLabel, 0, 5); table.Controls.Add(parameter, 1, 5);
        value.Margin = parameter.Margin = new Padding(3, 5, 3, 5);
        table.Controls.Add(hint, 0, 6); table.SetColumnSpan(hint, 2);
        hint.AutoSize = false; hint.Margin = new Padding(3, 8, 3, 0);
        Controls.Add(table); unit.SelectedIndex = 1;
        distribution.SelectedIndexChanged += (_, _) => { value.Clear(); parameter.Clear(); RefreshFields(); };
        basis.SelectedIndexChanged += (_, _) => { value.Clear(); RefreshFields(); };
        unit.SelectedIndexChanged += (_, _) => RefreshFields();
        value.TextChanged += (_, _) => InputChanged?.Invoke(this, EventArgs.Empty);
        parameter.TextChanged += (_, _) => InputChanged?.Invoke(this, EventArgs.Empty);
        RefreshFields();
    }

    private void RefreshFields()
    {
        string time = unit.Text.ToLowerInvariant();
        bool uniform = Kind == DistributionKind.Uniform;
        basis.Enabled = !uniform;
        string meanSymbol = isArrival ? "E[A]" : "E[S]";
        string rateSymbol = isArrival ? "λ" : "μ";
        string deviationSymbol = isArrival ? "σₐ" : "σₛ";
        valueLabel.Text = uniform ? $"Minimum a ({time})" : basis.SelectedIndex == 0
            ? $"Mean {meanSymbol} ({time})" : $"Rate {rateSymbol} (customers/{time})";
        parameterLabel.Visible = parameter.Visible = Kind != DistributionKind.Exponential;
        parameterLabel.Text = Kind switch
        {
            DistributionKind.Normal => $"Std. deviation {deviationSymbol} ({time})",
            DistributionKind.Gamma => "Shape k (dimensionless)",
            _ => $"Maximum b ({time})"
        };
        hint.Text = Kind switch
        {
            DistributionKind.Normal => "Normal is a moment-based approximation: it permits negative times. No truncation is applied. Standard deviation is a time, even when entering a rate.",
            DistributionKind.Gamma => "Scale and variance are calculated from the mean and shape.",
            DistributionKind.Uniform => "Bounds determine the mean and rate; input basis does not apply.",
            _ => "Enter the mean time or the equivalent rate."
        };
        UpdateSectionLayout();
        InputChanged?.Invoke(this, EventArgs.Empty);
    }

    // A FlowLayoutPanel must receive a concrete child height. Do not combine
    // an autosized UserControl with a docked, autosized child table: the two
    // can feed preferred sizes back into each other and hide the input rows.
    private void UpdateSectionLayout()
    {
        if (fieldsTable == null || sizing) return;
        sizing = true;
        try
        {
            int rowHeight = Math.Max(Font.Height + 20, Math.Max(unit.PreferredHeight, value.PreferredHeight) + 12);
            int headingHeight = Font.Height * 2 + 12;
            int hintWidth = Math.Max(100, ClientSize.Width - Padding.Horizontal - 12);
            int hintHeight = TextRenderer.MeasureText(hint.Text, Font,
                new Size(hintWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + 20;
            fieldsTable.RowStyles[0].Height = headingHeight;
            for (int row = 1; row <= 5; row++) fieldsTable.RowStyles[row].Height = rowHeight;
            fieldsTable.RowStyles[6].Height = hintHeight;
            Height = Padding.Vertical + headingHeight + 5 * rowHeight + hintHeight;
        }
        finally { sizing = false; }
    }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e); UpdateSectionLayout();
    }
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e); UpdateSectionLayout();
    }

    private static double Read(TextBox box, string name)
    {
        if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double number) || !double.IsFinite(number))
        { box.Focus(); throw new ArgumentException($"Enter a finite numeric value for {name}."); }
        return number;
    }
    public DistributionMoments GetMoments() => DistributionCalculations.Calculate(Kind,
        (InputBasis)basis.SelectedIndex, (TimeUnit)unit.SelectedIndex,
        Read(value, valueLabel.Text), Kind == DistributionKind.Exponential ? 0 : Read(parameter, parameterLabel.Text));
    public void ClearInputs() { value.Clear(); parameter.Clear(); }
}
