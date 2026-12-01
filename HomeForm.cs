using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QueuingModelCalculator;

public sealed class HomeForm : Form
{
    public HomeForm()
    {
        Text = "QueueSim Studio";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 700);

        // Match the calculator's minimum window size.
        MinimumSize = new Size(1000, 680);

        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 11);
        BackColor = Color.White;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(48, 80, 48, 30)
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 75));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 270));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        root.Controls.Add(new Label
        {
            Text = "QueueSim Studio",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 28, FontStyle.Bold),
            ForeColor = Color.FromArgb(0, 112, 166)
        }, 0, 0);

        root.Controls.Add(new Label
        {
            Text = "Please select one of the following options",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 14, FontStyle.Italic),
            ForeColor = Color.FromArgb(45, 52, 60)
        }, 0, 1);

        var options = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0)
        };

        options.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 50));
        options.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 270));
        options.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 70));
        options.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 270));
        options.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 50));

        var calculator = new HomeOptionButton
        {
            Text = "Queuing\nModel\nCalculator",
            AccessibleName = "Queuing Model Calculator",
            AccessibleDescription = "Open the queuing model calculator",
            TabIndex = 0
        };

        var simulator = new HomeOptionButton
        {
            Text = "Queuing\nModel\nSimulator",
            AccessibleName = "Queuing Model Simulator",
            AccessibleDescription = "Open the queuing model simulator",
            TabIndex = 1
        };

        calculator.Click += (_, _) => OpenChild(() => new MainForm());
        simulator.Click += (_, _) => OpenChild(() => new SimulatorForm());

        options.Controls.Add(calculator, 1, 0);
        options.Controls.Add(simulator, 3, 0);

        root.Controls.Add(options, 0, 3);
        Controls.Add(root);

        AcceptButton = calculator;
    }

    // Opens the calculator or the simulator in place of the home screen. The window
    // size, position and state carry over, and come back when the child form closes.
    private void OpenChild(Func<Form> create)
    {
        using Form child = create();

        // Preserve the normal window bounds, even when maximized.
        Rectangle normalBounds =
            WindowState == FormWindowState.Normal
                ? Bounds
                : RestoreBounds;

        FormWindowState savedState =
            WindowState == FormWindowState.Maximized
                ? FormWindowState.Maximized
                : FormWindowState.Normal;

        child.StartPosition = FormStartPosition.Manual;
        child.Bounds = normalBounds;
        child.WindowState = savedState;

        // Remember the child window's latest size, position and state.
        void CaptureWindowSettings()
        {
            if (child.IsDisposed ||
                child.WindowState == FormWindowState.Minimized)
            {
                return;
            }

            savedState = child.WindowState;

            Rectangle currentBounds =
                savedState == FormWindowState.Normal
                    ? child.Bounds
                    : child.RestoreBounds;

            if (currentBounds.Width > 0 && currentBounds.Height > 0)
            {
                normalBounds = currentBounds;
            }
        }

        child.Resize += (_, _) => CaptureWindowSettings();
        child.LocationChanged += (_, _) => CaptureWindowSettings();
        child.FormClosing += (_, _) => CaptureWindowSettings();

        Hide();

        try
        {
            child.ShowDialog();
        }
        finally
        {
            // Application.Exit may already have disposed the home form.
            if (!IsDisposed && !Disposing)
            {
                WindowState = FormWindowState.Normal;
                StartPosition = FormStartPosition.Manual;
                Bounds = normalBounds;
                WindowState = savedState;

                Show();
                Activate();
            }
        }
    }
}

internal sealed class HomeOptionButton : Button
{
    public HomeOptionButton()
    {
        Dock = DockStyle.Fill;
        Margin = new Padding(0);

        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;

        BackColor = Color.FromArgb(0, 112, 166);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 23);
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;

        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer,
            true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Color background = !Enabled
            ? Color.FromArgb(66, 101, 124)
            : ClientRectangle.Contains(PointToClient(MousePosition))
                ? Color.FromArgb(0, 92, 146)
                : BackColor;

        using var brush = new SolidBrush(background);
        e.Graphics.FillRectangle(brush, ClientRectangle);

        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            Rectangle.Inflate(ClientRectangle, -16, -16),
            Color.White,
            TextFormatFlags.HorizontalCenter |
            TextFormatFlags.VerticalCenter |
            TextFormatFlags.WordBreak);

        if (Focused && ShowFocusCues)
        {
            ControlPaint.DrawFocusRectangle(
                e.Graphics,
                Rectangle.Inflate(ClientRectangle, -12, -12),
                Color.White,
                BackColor);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);

        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        float diameter = Math.Min(70, Math.Min(Width, Height));

        using var path = new GraphicsPath();

        path.AddArc(
            0, 0, diameter, diameter, 180, 90);

        path.AddArc(
            Width - diameter, 0,
            diameter, diameter, 270, 90);

        path.AddArc(
            Width - diameter, Height - diameter,
            diameter, diameter, 0, 90);

        path.AddArc(
            0, Height - diameter,
            diameter, diameter, 90, 90);

        path.CloseFigure();

        var previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }
}