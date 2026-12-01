using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QueuingModelCalculator;

// Gantt chart with one row per server. Each bar is a customer using a server; a preempted
// customer shows up as several bars. The server names stay fixed on the left and the
// time axis stays fixed on top while the chart scrolls. Hold Ctrl and turn the mouse
// wheel to zoom in or out, and hover a bar to see its customer and times.
public sealed class GanttChartControl : Panel
{
    // Sizes follow the font height and display scaling, so text is never squeezed.
    private int Dp(int pixels) => (int)Math.Round(pixels * DeviceDpi / 96.0);
    private int gutterWidth;                               // cached: measuring text is slow
    private int Gutter => gutterWidth > 0 ? gutterWidth                  // server name column
        : gutterWidth = TextRenderer.MeasureText("Server 000", Font).Width + Dp(24);
    private int AxisHeight => Font.Height + Dp(16);        // time axis band
    private int BarHeight => Font.Height + Dp(12);
    private int RowSpacing => Dp(18);                      // empty space between two server bars
    private int RowPitch => BarHeight + RowSpacing;        // distance from one bar to the next
    private int LegendHeight => Font.Height + Dp(16);
    private int RowsTop => AxisHeight + RowSpacing;        // top of the first bar (before scrolling)

    private const int MaxContentWidth = 30000;      // keeps the scroll range safe for huge runs

    private static readonly Color[] PriorityColors =
    {
        Color.FromArgb(31, 78, 121),     // priority 1 (highest)
        Color.FromArgb(46, 134, 193),    // priority 2
        Color.FromArgb(133, 193, 233)    // priority 3 (lowest)
    };
    private static readonly Color[] CyclePalette =
    {
        Color.FromArgb(31, 119, 180), Color.FromArgb(255, 127, 14), Color.FromArgb(44, 160, 44),
        Color.FromArgb(214, 39, 40), Color.FromArgb(148, 103, 189), Color.FromArgb(140, 86, 75),
        Color.FromArgb(227, 119, 194), Color.FromArgb(23, 190, 207)
    };

    private SimulationResult? result;
    private List<GanttSegment>[] byServer = Array.Empty<List<GanttSegment>>();
    private int servers;
    private bool priorityColors;
    private double span = 1;
    private double scale = 1, minScale = 1, maxScale = 1;     // pixels per time unit
    private bool userZoomed;
    private readonly ToolTip tip = new();
    private string lastTip = "";

    public GanttChartControl()
    {
        AutoScroll = true;
        BackColor = Color.White;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
    }

    public void SetData(SimulationResult data)
    {
        result = data;
        gutterWidth = 0;
        servers = data.Settings.Servers;
        priorityColors = data.Settings.Discipline == QueueDiscipline.Priority;
        byServer = new List<GanttSegment>[servers];
        for (int s = 0; s < servers; s++) byServer[s] = new List<GanttSegment>();
        foreach (var seg in data.Segments) byServer[seg.Server - 1].Add(seg);

        span = Math.Max(data.EndTime, 1e-9);
        userZoomed = false;
        ComputeScales();
        UpdateScroll();
        AutoScrollPosition = new Point(0, 0);
        lastTip = "";
        tip.SetToolTip(this, "");
        Invalidate();
    }

    public void Clear()
    {
        result = null;
        byServer = Array.Empty<List<GanttSegment>>();
        AutoScrollMinSize = Size.Empty;
        tip.SetToolTip(this, "");
        Invalidate();
    }

    // ---------------------------------------------------------------
    // Scale and scrolling
    // ---------------------------------------------------------------
    private void ComputeScales()
    {
        if (result == null) return;
        double viewWidth = Math.Max(100, Width - SystemInformation.VerticalScrollBarWidth - Gutter - 24);
        double fit = viewWidth / span;
        double averageBar = result.Segments.Count > 0 ? result.Segments.Average(s => s.End - s.Start) : span;

        minScale = fit;
        maxScale = Math.Max(fit, MaxContentWidth / span);
        if (!userZoomed)
            scale = Math.Min(maxScale, Math.Max(fit, 28.0 / Math.Max(averageBar, 1e-12)));   // bars at least ~28 px wide
        else
            scale = Math.Clamp(scale, minScale, maxScale);
    }

    private void UpdateScroll()
    {
        if (result == null) { AutoScrollMinSize = Size.Empty; return; }
        int width = (int)Math.Ceiling(Gutter + span * scale + 24);
        int height = RowsTop + servers * RowPitch + LegendHeight;
        AutoScrollMinSize = new Size(width, height);
    }

    private void Zoom(double factor, int mouseX)
    {
        double timeUnderMouse = (mouseX - Gutter - AutoScrollPosition.X) / scale;
        double newScale = Math.Clamp(scale * factor, minScale, maxScale);
        if (newScale == scale) return;

        scale = newScale;
        userZoomed = true;
        UpdateScroll();
        int offset = (int)Math.Max(0, Gutter + timeUnderMouse * scale - mouseX);
        AutoScrollPosition = new Point(offset, -AutoScrollPosition.Y);
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (result != null)
        {
            ComputeScales();
            UpdateScroll();
        }
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        gutterWidth = 0;                                   // measure again with the new font
        if (result != null)
        {
            ComputeScales();
            UpdateScroll();
        }
        Invalidate();
    }

    protected override void OnScroll(ScrollEventArgs se)
    {
        base.OnScroll(se);
        Invalidate();          // the fixed labels must be redrawn, not scrolled
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (!Focused) Focus();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (result != null && (ModifierKeys & Keys.Control) == Keys.Control)
        {
            Zoom(e.Delta > 0 ? 1.25 : 0.8, e.X);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            return;
        }
        base.OnMouseWheel(e);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (result == null) return;
        string text = HitText(e.Location);
        if (text != lastTip)
        {
            lastTip = text;
            tip.SetToolTip(this, text);
        }
    }

    private static string Fmt(double v) => v.ToString("0.####", CultureInfo.CurrentCulture);

    private string HitText(Point p)
    {
        if (p.X < Gutter || p.Y < AxisHeight || p.Y > ClientSize.Height - LegendHeight) return "";
        int offsetY = p.Y - RowsTop - AutoScrollPosition.Y;
        if (offsetY < 0) return "";                            // space above the first bar
        int row = offsetY / RowPitch;
        if (row >= servers || offsetY % RowPitch >= BarHeight) return "";   // space between bars
        double time = (p.X - Gutter - AutoScrollPosition.X) / scale;
        foreach (var s in byServer[row])
        {
            if (time >= s.Start && time <= s.End)
                return $"Customer {s.CustomerId}" + (priorityColors ? $" (priority {s.Priority})" : "")
                    + $" on server {s.Server}\n{Fmt(s.Start)} to {Fmt(s.End)}";
        }
        return "";
    }

    // ---------------------------------------------------------------
    // Painting
    // ---------------------------------------------------------------
    private Color SegmentColor(GanttSegment seg) =>
        priorityColors
            ? PriorityColors[Math.Clamp(seg.Priority, 1, 3) - 1]
            : CyclePalette[(seg.CustomerId - 1) % CyclePalette.Length];

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Color.White);

        if (result == null)
        {
            TextRenderer.DrawText(g, "Run a simulation to see the Gantt chart.", Font, ClientRectangle,
                Color.DimGray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        int ox = AutoScrollPosition.X, oy = AutoScrollPosition.Y;
        int width = ClientSize.Width, height = ClientSize.Height;
        if (width <= Gutter || height <= AxisHeight) return;

        var headerColor = Color.FromArgb(218, 237, 250);
        var headerText = Color.FromArgb(25, 63, 95);
        double gridStep = ChartMath.NiceStep(90.0 / scale, 1);   // at least ~90 px between ticks

        // ----- row stripes, grid lines and bars (scrolling area) -----
        g.SetClip(new Rectangle(Gutter, AxisHeight, width - Gutter, height - AxisHeight));

        for (int r = 0; r < servers; r++)
        {
            int y = RowsTop + r * RowPitch + oy - RowSpacing / 2;   // stripe is centered on the bar
            if (y + RowPitch < AxisHeight || y > height) continue;
            using var stripe = new SolidBrush(r % 2 == 0 ? Color.FromArgb(247, 249, 252) : Color.White);
            g.FillRectangle(stripe, Gutter, y, width - Gutter, RowPitch);
        }

        using (var gridPen = new Pen(Color.FromArgb(225, 230, 236)))
        {
            for (double t = 0; t <= span + gridStep; t += gridStep)
            {
                int x = Gutter + (int)Math.Round(t * scale) + ox;
                if (x > width) break;
                if (x >= Gutter) g.DrawLine(gridPen, x, AxisHeight, x, height);
            }
        }

        var brushes = (priorityColors ? PriorityColors : CyclePalette).Select(c => new SolidBrush(c)).ToArray();
        using (var borderPen = new Pen(Color.White))
        {
            foreach (var seg in result.Segments)
            {
                int x1 = Gutter + (int)Math.Round(seg.Start * scale) + ox;
                int x2 = Gutter + (int)Math.Round(seg.End * scale) + ox;
                if (x2 < Gutter || x1 > width) continue;

                int y = RowsTop + (seg.Server - 1) * RowPitch + oy;
                if (y > height || y + BarHeight < AxisHeight) continue;
                var rect = new Rectangle(x1, y, Math.Max(1, x2 - x1), BarHeight);

                int index = priorityColors ? Math.Clamp(seg.Priority, 1, 3) - 1 : (seg.CustomerId - 1) % CyclePalette.Length;
                g.FillRectangle(brushes[index], rect);
                if (rect.Width > 3) g.DrawRectangle(borderPen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);

                string label = seg.CustomerId.ToString(CultureInfo.InvariantCulture);
                Size size = TextRenderer.MeasureText(g, label, Font);
                if (rect.Width >= size.Width + 6)
                {
                    Color fill = SegmentColor(seg);
                    TextRenderer.DrawText(g, label, Font, rect,
                        fill.GetBrightness() > 0.6f ? Color.Black : Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }
        foreach (var b in brushes) b.Dispose();

        // ----- fixed time axis (top) -----
        g.ResetClip();
        using (var band = new SolidBrush(headerColor))
            g.FillRectangle(band, 0, 0, width, AxisHeight);
        g.SetClip(new Rectangle(Gutter, 0, width - Gutter, AxisHeight));
        using (var tickPen = new Pen(headerText))
        {
            for (double t = 0; t <= span + gridStep; t += gridStep)
            {
                int x = Gutter + (int)Math.Round(t * scale) + ox;
                if (x > width) break;
                if (x < Gutter - Dp(60)) continue;
                g.DrawLine(tickPen, x, AxisHeight - Dp(6), x, AxisHeight);
                TextRenderer.DrawText(g, ChartMath.FormatTick(t, gridStep), Font, new Point(x + Dp(4), (AxisHeight - Font.Height) / 2), headerText,
                    TextFormatFlags.NoPadding);
            }
        }

        // ----- fixed server names (left) -----
        g.ResetClip();
        g.SetClip(new Rectangle(0, AxisHeight, Gutter, height - AxisHeight));
        g.FillRectangle(Brushes.White, 0, AxisHeight, Gutter, height - AxisHeight);
        for (int r = 0; r < servers; r++)
        {
            int y = RowsTop + r * RowPitch + oy;                  // level with the bar
            if (y + BarHeight < AxisHeight || y > height) continue;
            TextRenderer.DrawText(g, $"Server {r + 1}", Font, new Rectangle(0, y, Gutter - Dp(10), BarHeight),
                Color.FromArgb(45, 52, 60), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
        g.ResetClip();
        using (var band = new SolidBrush(headerColor))
            g.FillRectangle(band, 0, 0, Gutter, AxisHeight);
        TextRenderer.DrawText(g, "Server", Font, new Rectangle(0, 0, Gutter - Dp(10), AxisHeight), headerText,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        using (var separator = new Pen(Color.FromArgb(190, 198, 206)))
            g.DrawLine(separator, Gutter - 1, AxisHeight, Gutter - 1, height);

        // ----- fixed legend (bottom) -----
        int legendTop = height - LegendHeight;
        g.FillRectangle(Brushes.White, 0, legendTop, width, LegendHeight);
        using (var topLine = new Pen(Color.FromArgb(225, 230, 236)))
            g.DrawLine(topLine, 0, legendTop, width, legendTop);

        int textY = legendTop + (LegendHeight - Font.Height) / 2;
        int swatchSize = Dp(14);
        int lx = Dp(10);
        if (priorityColors)
        {
            string[] names = { "Priority 1 (highest)", "Priority 2", "Priority 3 (lowest)" };
            for (int i = 0; i < 3; i++)
            {
                using var swatch = new SolidBrush(PriorityColors[i]);
                g.FillRectangle(swatch, lx, legendTop + (LegendHeight - swatchSize) / 2, swatchSize, swatchSize);
                lx += swatchSize + Dp(6);
                TextRenderer.DrawText(g, names[i], Font, new Point(lx, textY), Color.FromArgb(45, 52, 60),
                    TextFormatFlags.NoPadding);
                lx += TextRenderer.MeasureText(g, names[i], Font).Width + Dp(18);
            }
        }
        else
        {
            TextRenderer.DrawText(g, "Bar colors cycle by customer", Font, new Point(lx, textY),
                Color.FromArgb(45, 52, 60), TextFormatFlags.NoPadding);
            lx += TextRenderer.MeasureText(g, "Bar colors cycle by customer", Font).Width + Dp(18);
        }
        string hint = $"Number on a bar = customer ID  |  time in {result.Settings.Unit.ToString().ToLowerInvariant()}s  |  Ctrl + mouse wheel to zoom";
        Size hintSize = TextRenderer.MeasureText(g, hint, Font);
        if (lx + hintSize.Width + Dp(10) < width)
            TextRenderer.DrawText(g, hint, Font, new Point(width - hintSize.Width - Dp(10), textY), Color.DimGray,
                TextFormatFlags.NoPadding);
    }
}