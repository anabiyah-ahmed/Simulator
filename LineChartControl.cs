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
        g.DrawString(Title, titleFont, textBrush, 8, 6);

        var data = series.Where(s => s.Points.Count > 0).ToList();
        if (data.Count == 0)
        {
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Run a simulation to see this chart.", Font, mutedBrush,
                new RectangleF(0, 0, Width, Height), center);
            return;
        }

        // ----- legend (only when there is more than one line) -----
        var legend = new List<(int X, int Y, ChartSeries S)>();
        int legendLines = 0;
        if (data.Count > 1)
        {
            int x = 8;
            legendLines = 1;
            foreach (var s in data)
            {
                int itemWidth = 30 + (int)g.MeasureString(s.Name, Font).Width + 12;
                if (x + itemWidth > Width - 8 && x > 8) { x = 8; legendLines++; }
                legend.Add((x, 34 + (legendLines - 1) * 20, s));
                x += itemWidth;
            }
        }

        int top = 38 + legendLines * 20 + 6;
        var plot = new Rectangle(66, top, Width - 66 - 18, Height - top - 48);
        if (plot.Width < 40 || plot.Height < 40) return;

        // ----- data ranges -----
        double xMax = data.Max(s => s.Points.Max(p => p.X));
        if (!(xMax > 0)) xMax = 1;
        double yMax = YMaxFixed ?? data.Max(s => s.Points.Max(p => p.Y));
        if (!(yMax > 0)) yMax = 1;

        double yStep = ChartMath.NiceStep(yMax, 5);
        if (IntegerYTicks) yStep = Math.Max(1, Math.Ceiling(yStep));
        double yTop = YMaxFixed ?? Math.Ceiling(yMax / yStep - 1e-9) * yStep;
        double xStep = ChartMath.NiceStep(xMax, 8);

        float SX(double x) => (float)(plot.Left + x / xMax * plot.Width);
        float SY(double y) => (float)(plot.Bottom - y / yTop * plot.Height);

        // ----- grid and tick labels -----
        using var gridPen = new Pen(GridColor);
        using var axisPen = new Pen(AxisColor);
        using var rightAlign = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using var centerAlign = new StringFormat { Alignment = StringAlignment.Center };

        for (int i = 0; i <= 200; i++)
        {
            double y = i * yStep;
            if (y > yTop + yStep * 1e-9) break;
            float py = SY(y);
            g.DrawLine(gridPen, plot.Left, py, plot.Right, py);
            string label = YFormat != null ? YFormat(y) : ChartMath.FormatTick(y, yStep);
            g.DrawString(label, Font, mutedBrush, new RectangleF(0, py - 10, plot.Left - 6, 20), rightAlign);
        }
        for (int i = 0; i <= 200; i++)
        {
            double x = i * xStep;
            if (x > xMax + xStep * 1e-9) break;
            float px = SX(x);
            g.DrawLine(gridPen, px, plot.Top, px, plot.Bottom);
            g.DrawString(ChartMath.FormatTick(x, xStep), Font, mutedBrush,
                new RectangleF(px - 40, plot.Bottom + 4, 80, 20), centerAlign);
        }
        g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);
        g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);

        // ----- axis titles -----
        g.DrawString(XLabel, Font, textBrush,
            new RectangleF(plot.Left, Height - 24, plot.Width, 20), centerAlign);
        var state = g.Save();
        g.TranslateTransform(14, plot.Top + plot.Height / 2f);
        g.RotateTransform(-90);
        g.DrawString(YLabel, Font, textBrush, new RectangleF(-plot.Height / 2f, -10, plot.Height, 20), centerAlign);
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
            g.DrawLine(pen, lx, ly + 9, lx + 22, ly + 9);
            g.DrawString(s.Name, Font, textBrush, lx + 28, ly);
        }
    }
}