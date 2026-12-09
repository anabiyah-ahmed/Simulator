using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QueuingModelCalculator;

// A simple bar chart drawn with GDI+ (no extra packages needed). It uses the same look as
// LineChartControl and the ChartMath helpers from LineChartControl.cs.
//
//   * SetBars(...)        : one bar per X value (for example one bar per customer).
//   * SetStackedBars(...) : one bar per X value made of two parts, the lower part in BarColor
//                           and the upper part (stacked on top of it) in StackColor. A small
//                           legend (LowerLabel / UpperLabel) is shown under the title.
// Set BarWidthX = 0.8 so every bar is a bit narrower than one X unit. Every bar that is wide
// enough gets ONE thin darker outline around the whole bar (both parts of a stacked bar).
// TooltipFor(x) gives the text shown when the mouse is over the bar at X = x.
public sealed class BarChartControl : Control
{
    private static readonly Color AxisColor = Color.FromArgb(120, 128, 136);
    private static readonly Color GridColor = Color.FromArgb(228, 232, 237);
    private static readonly Color StackedOutline = Color.FromArgb(40, 50, 64);

    // Y = lower part (or the whole bar), Y2 = upper stacked part (0 for plain bars).
    private List<(double X, double Y, double Y2)> bars = new();

    // Filled while painting: the screen columns of the bars and the plot area, for the tooltip.
    private List<(float Left, float Right, double X)> hitColumns = new();
    private Rectangle plotArea;
    private double? hoverX;
    private readonly ToolTip tip = new() { ShowAlways = true };

    public string Title { get; set; } = "";
    public string XLabel { get; set; } = "";
    public string YLabel { get; set; } = "";
    public Color BarColor { get; set; } = Color.FromArgb(31, 78, 121);

    // Colour and legend texts of the upper part of a stacked bar.
    public Color StackColor { get; set; } = Color.FromArgb(214, 39, 40);
    public string? LowerLabel { get; set; }
    public string? UpperLabel { get; set; }          // not null = a legend is drawn

    // Whole-number ticks on the X axis (customer numbers) and on the Y axis.
    public bool IntegerXTicks { get; set; }
    public bool IntegerYTicks { get; set; }

    // Width of a bar in X-axis units (for example 0.8). null = automatic width.
    public double? BarWidthX { get; set; }

    // Writes the value above each bar (only when there are few, wide bars).
    public bool ShowValueLabels { get; set; }

    public Func<double, string>? YFormat { get; set; }

    // Text of the information tag for the bar at X = x (for example the customer number).
    public Func<double, string>? TooltipFor { get; set; }

    public BarChartControl()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        MinimumSize = new Size(200, 140);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }

    public void SetBars(IEnumerable<(double X, double Y)> newBars)
    {
        bars = newBars
            .Where(b => double.IsFinite(b.X) && double.IsFinite(b.Y) && b.Y >= 0)
            .Select(b => (b.X, b.Y, 0.0))
            .ToList();
        HideTip();
        Invalidate();
    }

    public void SetStackedBars(IEnumerable<(double X, double Lower, double Upper)> newBars)
    {
        bars = newBars
            .Where(b => double.IsFinite(b.X) && double.IsFinite(b.Lower) && double.IsFinite(b.Upper)
                        && b.Lower >= 0 && b.Upper >= 0)
            .Select(b => (b.X, b.Lower, b.Upper))
            .ToList();
        HideTip();
        Invalidate();
    }

    public void Clear()
    {
        bars = new List<(double X, double Y, double Y2)>();
        hitColumns = new List<(float Left, float Right, double X)>();
        HideTip();
        Invalidate();
    }

    // ---------------------------------------------------------------
    // Information tag (tooltip) when the mouse is over a bar
    // ---------------------------------------------------------------
    private void HideTip()
    {
        hoverX = null;
        tip.Hide(this);
    }

    // The bar whose column is under the mouse (the whole column counts, so a customer with a
    // zero value, which has no visible bar, can still be pointed at).
    private double? HitTest(Point p)
    {
        if (hitColumns.Count == 0 || p.Y < plotArea.Top || p.Y > plotArea.Bottom) return null;
        double? best = null;
        float bestDistance = float.MaxValue;
        foreach (var (left, right, x) in hitColumns)
        {
            if (p.X < left - 2 || p.X > right + 2) continue;
            float distance = Math.Abs(p.X - (left + right) / 2f);
            if (distance < bestDistance) { bestDistance = distance; best = x; }
        }
        return best;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        double? x = HitTest(e.Location);
        if (x == null) { HideTip(); return; }
        if (hoverX == x) return;                     // still on the same bar

        hoverX = x;
        string text = TooltipFor?.Invoke(x.Value) ?? "";
        if (text.Length == 0) { tip.Hide(this); return; }
        tip.Show(text, this, e.X + 16, e.Y + 16, 20000);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        HideTip();
    }

    // The outline colour of a plain bar: the bar colour, but darker.
    private static Color Darker(Color c) =>
        Color.FromArgb((int)(c.R * 0.65), (int)(c.G * 0.65), (int)(c.B * 0.65));

    // A rectangle whose two upper corners are rounded (the bottom corners stay square).
private static GraphicsPath TopRoundedRect(float x, float y, float w, float h, float r)
{
    var path = new GraphicsPath();
    float d = r * 2f;
    path.AddArc(x, y, d, d, 180, 90);              // top-left corner
    path.AddArc(x + w - d, y, d, d, 270, 90);      // top-right corner
    path.AddLine(x + w, y + r, x + w, y + h);      // right side down
    path.AddLine(x + w, y + h, x, y + h);          // bottom
    path.CloseFigure();
    return path;
}

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        hitColumns = new List<(float Left, float Right, double X)>();

        using var titleFont = new Font(Font.FontFamily, Font.Size + 1, FontStyle.Bold);
        using var textBrush = new SolidBrush(Color.FromArgb(45, 52, 60));
        using var mutedBrush = new SolidBrush(Color.DimGray);

        // ----- spacing (follows the display scaling and the real text height) -----
        float dpi = g.DpiX / 96f;
        int pad = (int)Math.Round(10 * dpi);
        int gap = (int)Math.Round(4 * dpi);
        int lineHeight = (int)Math.Ceiling(Font.GetHeight(g)) + 2;
        int titleHeight = (int)Math.Ceiling(titleFont.GetHeight(g)) + 2;

        g.DrawString(Title, titleFont, textBrush, pad, pad);

        if (bars.Count == 0)
        {
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Run a simulation to see this chart.", Font, mutedBrush,
                new RectangleF(0, 0, Width, Height), center);
            return;
        }

        // ----- legend (stacked bars only) -----
        bool legend = UpperLabel != null;
        int legendTop = pad + titleHeight + gap;
        if (legend)
        {
            int box = (int)Math.Round(12 * dpi);
            int x = pad;
            foreach (var (color, text) in new[] { (BarColor, LowerLabel ?? ""), (StackColor, UpperLabel!) })
            {
                using var brush = new SolidBrush(color);
                g.FillRectangle(brush, x, legendTop + (lineHeight - box) / 2, box, box);
                g.DrawString(text, Font, textBrush, x + box + gap, legendTop);
                x += box + gap + (int)Math.Ceiling(g.MeasureString(text, Font).Width) + 3 * gap;
            }
        }

        // ----- vertical layout -----
        int top = pad + titleHeight + gap + (legend ? lineHeight + gap : 0) + lineHeight / 2;
        int bottomSpace = gap + lineHeight + gap + lineHeight + pad;
        int plotHeight = Height - top - bottomSpace;
        if (plotHeight < 30) return;

        // ----- data ranges -----
        double barUnits = BarWidthX ?? 0;
        double minX = bars.Min(b => b.X);
        double maxX = bars.Max(b => b.X);
        double xMin, xMax;
        if (barUnits > 0)
        {
            // Bars are centred on their value; leave half a bar on each side.
            xMin = minX - barUnits / 2;
            xMax = maxX + barUnits / 2;
        }
        else if (maxX > 0)
        {
            xMin = -maxX * 0.03;
            xMax = maxX * 1.03;
        }
        else
        {
            xMin = -1;
            xMax = 1;
        }
        if (!(xMax > xMin)) xMax = xMin + 1;
        double xSpan = xMax - xMin;

        double yMax = bars.Max(b => b.Y + b.Y2);
        if (!(yMax > 0)) yMax = 1;

        int yTargetTicks = Math.Clamp(plotHeight / lineHeight, 2, 5);
        double yStep = ChartMath.NiceStep(yMax, yTargetTicks);
        if (IntegerYTicks) yStep = Math.Max(1, Math.Ceiling(yStep));
        double headroom = ShowValueLabels ? 1.12 : 1.0;
        double yTop = Math.Ceiling(yMax * headroom / yStep - 1e-9) * yStep;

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
        int yTitleThickness = (int)Math.Ceiling(g.MeasureString(YLabel, Font, plotHeight, centerAlign).Height) + 2;
        int left = pad + yTitleThickness + gap + yTickWidth + gap;

        double xStep = ChartMath.NiceStep(xSpan, 8);
        if (IntegerXTicks) xStep = Math.Max(1, Math.Ceiling(xStep));
        int xTickWidth = (int)Math.Ceiling(g.MeasureString(ChartMath.FormatTick(xMax, xStep), Font).Width);
        int rightSpace = pad + Math.Max((int)Math.Round(12 * dpi), xTickWidth / 2);

        var plot = new Rectangle(left, top, Width - left - rightSpace, plotHeight);
        if (plot.Width < 40) return;
        plotArea = plot;

        float SX(double x) => (float)(plot.Left + (x - xMin) / xSpan * plot.Width);
        float SY(double y) => (float)(plot.Bottom - y / yTop * plot.Height);

        // ----- grid and tick labels -----
        using var gridPen = new Pen(GridColor);
        using var axisPen = new Pen(AxisColor);
        using var rightAlign = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };

        foreach (var (value, label) in yTicks)
        {
            float py = SY(value);
            g.DrawLine(gridPen, plot.Left, py, plot.Right, py);
            g.DrawString(label, Font, mutedBrush, new PointF(plot.Left - gap, py), rightAlign);
        }

        var xTicks = new List<double>();
        double firstTick = Math.Ceiling(xMin / xStep - 1e-9) * xStep;
        for (int i = 0; i <= 400; i++)
        {
            double x = firstTick + i * xStep;
            if (x > xMax + xStep * 1e-9) break;
            xTicks.Add(x);
        }
        // Customer numbers start at 1: label the first customer too when there is room.
        if (IntegerXTicks && barUnits > 0 && minX >= 1 && xTicks.Count > 0 && xTicks[0] - minX >= xStep * 0.5)
            xTicks.Insert(0, minX);

        foreach (double x in xTicks)
        {
            float px = SX(x);
            g.DrawLine(axisPen, px, plot.Bottom, px, plot.Bottom + 3);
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

        // ----- bar geometry -----
        // "slot" = the width reserved for one X position.
        float slotPx;
        if (barUnits > 0)
        {
            slotPx = Math.Max(1f, (float)(barUnits * plot.Width / xSpan));
        }
        else
        {
            // Based on the closest two different X values, so neighbouring bars never overlap.
            var xs = bars.Select(b => b.X).Distinct().OrderBy(v => v).ToList();
            double minGap = double.PositiveInfinity;
            for (int i = 1; i < xs.Count; i++) minGap = Math.Min(minGap, xs[i] - xs[i - 1]);
            float gapPx = double.IsInfinity(minGap) ? plot.Width * 0.1f : (float)(minGap / xSpan * plot.Width);
            slotPx = Math.Clamp(gapPx * 0.8f, 1f, 40f);
        }

        // Bars with the same X share the slot side by side.
        var rects = new List<(float Left, float Width, double Y, double Y2, double X)>(bars.Count);
        foreach (var group in bars.GroupBy(b => b.X))
        {
            var items = group.ToList();
            float itemWidth = Math.Max(1f, slotPx / items.Count);
            float start = SX(group.Key) - slotPx / 2f;
            for (int i = 0; i < items.Count; i++)
                rects.Add((start + i * itemWidth, itemWidth, items[i].Y, items[i].Y2, group.Key));
        }
        hitColumns = rects.Select(r => (r.Left, r.Left + r.Width, r.X)).ToList();

        // ----- bars -----
        g.SetClip(plot);
        var oldSmoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;                 // crisp, thin bars
        bool stacked = UpperLabel != null;
        using (var lowerFill = new SolidBrush(BarColor))
        using (var upperFill = new SolidBrush(StackColor))
        using (var outline = new Pen(stacked ? StackedOutline : Darker(BarColor), 1f))
        {
            float baseY = SY(0);
            foreach (var (l, w, y, y2, _) in rects)
            {
                if (y + y2 <= 0) continue;

                float totalTop = SY(y + y2);                  // top edge of the whole bar
                if (baseY - totalTop < 1f) totalTop = baseY - 1f;   // a tiny value is still visible
                float lowerTop = y > 0 ? SY(y) : baseY;       // top edge of the lower part
                if (y > 0 && baseY - lowerTop < 1f) lowerTop = baseY - 1f;
                if (y2 > 0 && lowerTop - totalTop < 1f) totalTop = lowerTop - 1f;

                if (y2 == 0 && w >= 8f)
                {
                    // Plain bar: slightly rounded upper corners (4 pixels, like the buttons).
                    float barHeight = baseY - totalTop;
                    float radius = Math.Min(4f, Math.Min(w / 2f, barHeight / 2f));
                    using var path = TopRoundedRect(l + 0.5f, totalTop + 0.5f, w - 1f, barHeight - 0.5f, radius);
                    g.SmoothingMode = SmoothingMode.AntiAlias;      // smooth curves
                    g.FillPath(lowerFill, path);
                    g.DrawPath(outline, path);                      // the thin outline follows the rounded shape
                    g.SmoothingMode = SmoothingMode.None;           // back to crisp edges for the other bars
                    continue;
                }

                if (y > 0) g.FillRectangle(lowerFill, l, lowerTop, w, baseY - lowerTop);
                if (y2 > 0) g.FillRectangle(upperFill, l, totalTop, w, lowerTop - totalTop);

                // ONE thin outline around the whole bar (lower and upper part together).
                if (w >= 4f)
                    g.DrawRectangle(outline, l, totalTop, w - 1f, baseY - totalTop - 1f);
            }
        }
        g.SmoothingMode = oldSmoothing;
        g.ResetClip();

        // ----- value labels (few, wide bars only) -----
        if (ShowValueLabels && rects.Count <= 60)
        {
            using var smallFont = new Font(Font.FontFamily, Math.Max(7f, Font.Size - 1.5f));
            using var labelFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far };
            foreach (var (l, w, y, y2, _) in rects)
            {
                double total = y + y2;
                if (total <= 0 || w < 14f) continue;
                string text = YFormat != null ? YFormat(total) : total.ToString("0.####", CultureInfo.CurrentCulture);
                g.DrawString(text, smallFont, textBrush, new PointF(l + w / 2f, SY(total) - 1), labelFormat);
            }
        }
    }
}