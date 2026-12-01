using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QueuingModelCalculator;

// Small helpers shared by the chart and the Gantt chart.
public static class ChartMath
{
    // A "nice" step (1, 2, 5 or 10 times a power of ten) that is at least range / targetTicks.
    public static double NiceStep(double range, int targetTicks)
    {
        if (!double.IsFinite(range) || range <= 0) return 1;
        double raw = range / Math.Max(1, targetTicks);
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double normalized = raw / magnitude;
        double nice = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10;
        return nice * magnitude;
    }

    // Axis label with just enough decimals for the tick step.
    public static string FormatTick(double value, double step)
    {
        int decimals = step >= 1 ? 0 : Math.Min(6, (int)Math.Ceiling(-Math.Log10(step) - 1e-9));
        return value.ToString("F" + decimals, CultureInfo.CurrentCulture);
    }
}

public sealed class ChartSeries
{
    public string Name { get; init; } = "";
    public Color Color { get; init; } = Color.SteelBlue;
    public List<(double X, double Y)> Points { get; init; } = new();
    // Step series hold each value until the next point (used for queue length).
    public bool Step { get; init; }
    public bool Dashed { get; init; }
}

// A simple line / step chart drawn with GDI+ (no extra packages needed).
public sealed class LineChartControl : Control
{
    private static readonly Color AxisColor = Color.FromArgb(120, 128, 136);
    private static readonly Color GridColor = Color.FromArgb(228, 232, 237);

    private List<ChartSeries> series = new();

    public string Title { get; set; } = "";
    public string XLabel { get; set; } = "";
    public string YLabel { get; set; } = "";
    // Whole-number ticks on the Y axis (queue length).
    public bool IntegerYTicks { get; set; }
    // Fixed top of the Y axis (for example 1.0 for utilization); null = fit the data.
    public double? YMaxFixed { get; set; }
    public Func<double, string>? YFormat { get; set; }

    public LineChartControl()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        MinimumSize = new Size(200, 140);
    }

    public void SetSeries(IEnumerable<ChartSeries> newSeries)
    {
        series = newSeries.ToList();
        Invalidate();
    }

    public void Clear()
    {
        series = new List<ChartSeries>();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using var titleFont = new Font(Font.FontFamily, Font.Size + 1, FontStyle.Bold);
        using var textBrush = new SolidBrush(Color.FromArgb(45, 52, 60));
        using var mutedBrush = new SolidBrush(Color.DimGray);

        // ----- spacing (follows the display scaling and the real text height) -----
        float dpi = g.DpiX / 96f;
        int pad = (int)Math.Round(10 * dpi);        // empty space around the whole chart
        int gap = (int)Math.Round(4 * dpi);         // space between neighbouring items
        int lineHeight = (int)Math.Ceiling(Font.GetHeight(g)) + 2;
        int titleHeight = (int)Math.Ceiling(titleFont.GetHeight(g)) + 2;

        g.DrawString(Title, titleFont, textBrush, pad, pad);

        var data = series.Where(s => s.Points.Count > 0).ToList();
        if (data.Count == 0)
        {
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Run a simulation to see this chart.", Font, mutedBrush,
                new RectangleF(0, 0, Width, Height), center);
            return;
        }

        // ----- legend (only when there is more than one line) -----
        int swatch = (int)Math.Round(22 * dpi);
        int legendTop = pad + titleHeight + gap;
        var legend = new List<(int X, int Y, ChartSeries S)>();
        int legendLines = 0;
        if (data.Count > 1)
        {
            int x = pad;
            legendLines = 1;
            foreach (var s in data)
            {
                int itemWidth = swatch + gap + (int)Math.Ceiling(g.MeasureString(s.Name, Font).Width) + 3 * gap;
                if (x + itemWidth > Width - pad && x > pad) { x = pad; legendLines++; }
                legend.Add((x, legendTop + (legendLines - 1) * lineHeight, s));
                x += itemWidth;
            }
        }

        // ----- vertical layout -----
        // Half a line is kept above the plot for the top Y tick label.
        int top = legendTop + legendLines * lineHeight + gap + lineHeight / 2;
        // Below the plot: X tick labels, then the X axis title, then the outer padding.
        int bottomSpace = gap + lineHeight + gap + lineHeight + pad;
        int plotHeight = Height - top - bottomSpace;
        if (plotHeight < 30) return;

        // ----- data ranges -----
        double xMax = data.Max(s => s.Points.Max(p => p.X));
        if (!(xMax > 0)) xMax = 1;
        double yMax = YMaxFixed ?? data.Max(s => s.Points.Max(p => p.Y));
        if (!(yMax > 0)) yMax = 1;

        // Use fewer Y ticks on a short chart so the labels do not overlap.
        int yTargetTicks = Math.Clamp(plotHeight / lineHeight, 2, 5);
        double yStep = ChartMath.NiceStep(yMax, yTargetTicks);
        if (IntegerYTicks) yStep = Math.Max(1, Math.Ceiling(yStep));
        double yTop = YMaxFixed ?? Math.Ceiling(yMax / yStep - 1e-9) * yStep;

        var yTicks = new List<(double Value, string Label)>();
        for (int i = 0; i <= 200; i++)
        {
            double y = i * yStep;
            if (y > yTop + yStep * 1e-9) break;
            yTicks.Add((y, YFormat != null ? YFormat(y) : ChartMath.FormatTick(y, yStep)));
        }

        // ----- horizontal layout -----
        using var centerAlign = new StringFormat { Alignment = StringAlignment.Center };
        int yTickWidth = (int)Math.Ceiling(yTicks.Max(t => g.MeasureString(t.Label, Font).Width));
        // A long Y title wraps onto more lines; measure how thick it becomes.
        int yTitleThickness = (int)Math.Ceiling(g.MeasureString(YLabel, Font, plotHeight, centerAlign).Height) + 2;
        int left = pad + yTitleThickness + gap + yTickWidth + gap;

        // Room on the right so the last X tick label is never cut off.
        double xStep = ChartMath.NiceStep(xMax, 8);
        int xTickWidth = (int)Math.Ceiling(g.MeasureString(ChartMath.FormatTick(xMax, xStep), Font).Width);
        int rightSpace = pad + Math.Max((int)Math.Round(12 * dpi), xTickWidth / 2);

        var plot = new Rectangle(left, top, Width - left - rightSpace, plotHeight);
        if (plot.Width < 40) return;

        float SX(double x) => (float)(plot.Left + x / xMax * plot.Width);
        float SY(double y) => (float)(plot.Bottom - y / yTop * plot.Height);

        // ----- grid and tick labels -----
        // Labels are drawn from an anchor point, so no fixed-size box can cut them.
        using var gridPen = new Pen(GridColor);
        using var axisPen = new Pen(AxisColor);
        using var rightAlign = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };

        foreach (var (value, label) in yTicks)
        {
            float py = SY(value);
            g.DrawLine(gridPen, plot.Left, py, plot.Right, py);
            g.DrawString(label, Font, mutedBrush, new PointF(plot.Left - gap, py), rightAlign);
        }
        for (int i = 0; i <= 200; i++)
        {
            double x = i * xStep;
            if (x > xMax + xStep * 1e-9) break;
            float px = SX(x);
            g.DrawLine(gridPen, px, plot.Top, px, plot.Bottom);
            g.DrawString(ChartMath.FormatTick(x, xStep), Font, mutedBrush,
                new PointF(px, plot.Bottom + gap), centerAlign);
        }
        g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);
        g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);

        // ----- axis titles -----
        g.DrawString(XLabel, Font, textBrush,
            new PointF(plot.Left + plot.Width / 2f, plot.Bottom + gap + lineHeight + gap), centerAlign);
        var state = g.Save();
        g.TranslateTransform(pad, plot.Top + plot.Height / 2f);
        g.RotateTransform(-90);
        g.DrawString(YLabel, Font, textBrush,
            new RectangleF(-plot.Height / 2f, 0, plot.Height, yTitleThickness), centerAlign);
        g.Restore(state);

        // ----- lines -----
        g.SetClip(plot);
        foreach (var s in data)
        {
            var points = new List<PointF>(s.Points.Count * (s.Step ? 2 : 1) + 1);
            for (int i = 0; i < s.Points.Count; i++)
            {
                var (x, y) = s.Points[i];
                if (!double.IsFinite(x) || !double.IsFinite(y)) continue;
                if (s.Step && points.Count > 0)
                    points.Add(new PointF(SX(x), points[points.Count - 1].Y));   // hold the previous value
                points.Add(new PointF(SX(x), SY(y)));
            }
            if (s.Step && points.Count > 0 && points[points.Count - 1].X < SX(xMax))
                points.Add(new PointF(SX(xMax), points[points.Count - 1].Y));    // hold to the end

            using var pen = new Pen(s.Color, 2f) { LineJoin = LineJoin.Round };
            if (s.Dashed) pen.DashStyle = DashStyle.Dash;
            if (points.Count >= 2) g.DrawLines(pen, points.ToArray());
            else if (points.Count == 1)
            {
                using var dot = new SolidBrush(s.Color);
                g.FillEllipse(dot, points[0].X - 3, points[0].Y - 3, 6, 6);
            }
        }
        g.ResetClip();

        // ----- legend entries -----
        foreach (var (lx, ly, s) in legend)
        {
            using var pen = new Pen(s.Color, 2.5f);
            if (s.Dashed) pen.DashStyle = DashStyle.Dash;
            g.DrawLine(pen, lx, ly + lineHeight / 2f, lx + swatch, ly + lineHeight / 2f);
            g.DrawString(s.Name, Font, textBrush, lx + swatch + gap, ly);
        }
    }
}