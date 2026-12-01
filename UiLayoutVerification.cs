using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QueuingModelCalculator;

// Run on Windows: dotnet run --project QueuingModelCalculator.csproj -- --verify-layout
internal static class UiLayoutVerification
{
    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void Near(double actual, double expected, string name)
    {
        if (Math.Abs(actual - expected) > 1e-9 * Math.Max(1, Math.Abs(expected)))
            throw new Exception($"Math check failed for {name}: expected {expected}, got {actual}.");
    }

    // Quick numeric sanity checks for the multi-server formulas.
    private static int VerifyMath()
    {
        int checks = 0;

        // M/M/c with c = 1 must match M/M/1.
        var one = QueueCalculations.CalculateMMC(1, 0.5, 1.0);
        var mm1 = QueueCalculations.CalculateMM1(0.5, 1.0);
        Near(one.Utilization, mm1.Utilization, "MMC(1) rho");
        Near(one.ProbabilityZero, mm1.ProbabilityZero, "MMC(1) P0");
        Near(one.AverageQueueLength, mm1.AverageQueueLength, "MMC(1) Lq");
        Near(one.AverageWaitingTime, mm1.AverageWaitingTime, "MMC(1) Wq");
        Near(one.AverageSystemLength, mm1.AverageSystemLength, "MMC(1) L");
        Near(one.AverageSystemTime, mm1.AverageSystemTime, "MMC(1) W");
        checks += 6;

        // Hand-calculated M/M/3, lambda = 2, mu = 1: a = 2, rho = 2/3, P0 = 1/9, Lq = 8/9.
        var three = QueueCalculations.CalculateMMC(3, 2, 1);
        Near(three.ProbabilityZero, 1.0 / 9, "MMC(3) P0");
        Near(three.AverageQueueLength, 8.0 / 9, "MMC(3) Lq");
        Near(three.ProbabilityWait, 4.0 / 9, "MMC(3) P(wait)");
        Near(three.AverageSystemLength, 8.0 / 9 + 2, "MMC(3) L");
        checks += 4;

        // M/G/c with exponential service (Var = mean²) must equal M/M/c.
        var mgc = QueueCalculations.CalculateMGC(3, 2, 1, 1);
        Near(mgc.AverageQueueLength, three.AverageQueueLength, "MGC = MMC when Cs = 1");
        checks++;

        // Unstable systems must be rejected.
        try { QueueCalculations.CalculateMMC(2, 2, 1); throw new Exception("Unstable M/M/c was accepted."); }
        catch (InvalidOperationException) { checks++; }

        return checks;
    }

    public static void Run()
    {
        string report = Path.Combine(AppContext.BaseDirectory, "UI-layout-verification.txt");
        try
        {
            int checks = VerifyMath();
            int mathChecks = checks;
            using var form = new MainForm();
            form.Show();
            var model = Descendants(form).OfType<ComboBox>().Single(c => c.Items.Contains("M/M/1"));
            var servers = Descendants(form).OfType<NumericUpDown>().Single();
            foreach (float fontSize in new[] { 10F, 12F, 14F })
            {
                form.Font = new Font("Segoe UI", fontSize);
                foreach (var size in new[] { new Size(1000, 680), new Size(1180, 820) })
                {
                    form.ClientSize = size;
                    for (int m = 0; m < model.Items.Count; m++)
                    {
                        model.SelectedIndex = m;
                        bool multi = m >= 3;
                        for (int d = 0; d < 3; d++)
                        {
                            foreach (var box in Descendants(form).OfType<ComboBox>().Where(c => c.Items.Contains("Normal")))
                                box.SelectedIndex = d;
                            form.PerformLayout(); Application.DoEvents();

                            // Server count input: visible and usable only for multi-server models.
                            if (servers.Visible != multi)
                                throw new Exception($"Server count visibility is wrong for model {model.Text}.");
                            if (multi)
                            {
                                var parent = servers.Parent!;
                                if (servers.Width < 40 || servers.Height < 10 || !parent.ClientRectangle.Contains(servers.Bounds))
                                    throw new Exception($"Clipped server count input in model {model.Text} at font size {fontSize}.");
                                checks++;
                            }

                            var sections = Descendants(form).OfType<DistributionInputControl>().ToArray();
                            if (sections.Length != 2) throw new Exception("Expected arrival and service sections.");
                            foreach (var section in sections)
                            {
                                var table = section.Controls.OfType<TableLayoutPanel>().Single();
                                if (section.Width < 100 || section.Height < 100)
                                    throw new Exception("An input section has collapsed.");
                                foreach (Control input in table.Controls)
                                {
                                    if (!input.Visible || (input is not TextBox && input is not ComboBox)) continue;
                                    if (input.Width < 40 || input.Height < 10 || !table.ClientRectangle.Contains(input.Bounds))
                                        throw new Exception($"Clipped {input.GetType().Name} in model {model.Text} at font size {fontSize}.");
                                    checks++;
                                }
                            }
                        }
                    }
                }
            }
            File.WriteAllText(report, $"PASS: {mathChecks} multi-server math checks and {checks - mathChecks} layout bounds checks across models, distributions, window sizes and font sizes.\nManual visual review is still required.");
            MessageBox.Show($"Layout and math checks passed.\nReport: {report}", "UI verification");
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            File.WriteAllText(report, "FAIL: " + error);
            MessageBox.Show($"Verification failed: {error.Message}\nReport: {report}", "UI verification", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}