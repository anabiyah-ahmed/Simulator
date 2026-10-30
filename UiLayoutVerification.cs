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

    public static void Run()
    {
        string report = Path.Combine(AppContext.BaseDirectory, "UI-layout-verification.txt");
        try
        {
            int checks = 0;
            using var form = new MainForm();
            form.Show();
            var model = Descendants(form).OfType<ComboBox>().Single(c => c.Items.Contains("M/M/1"));
            foreach (float fontSize in new[] { 10F, 12F, 14F })
            {
                form.Font = new Font("Segoe UI", fontSize);
                foreach (var size in new[] { new Size(1000, 680), new Size(1180, 820) })
                {
                    form.ClientSize = size;
                    for (int m = 0; m < 3; m++)
                    {
                        model.SelectedIndex = m;
                        for (int d = 0; d < 3; d++)
                        {
                            foreach (var box in Descendants(form).OfType<ComboBox>().Where(c => c.Items.Contains("Normal")))
                                box.SelectedIndex = d;
                            form.PerformLayout(); Application.DoEvents();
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
            File.WriteAllText(report, $"PASS: {checks} input bounds checks across models, distributions, window sizes and font sizes.\nManual visual review is still required.");
            MessageBox.Show($"Layout checks passed.\nReport: {report}", "UI verification");
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            File.WriteAllText(report, "FAIL: " + error);
            MessageBox.Show($"Layout checks failed: {error.Message}\nReport: {report}", "UI verification", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
