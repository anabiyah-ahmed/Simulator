using System.Drawing;
using System.Drawing.Imaging;
using ClosedXML.Excel;

namespace QueuingModelCalculator;

// Writes the simulation to an .xlsx file with two sheets:
//   "Simulated Data" : the simulation table
//   "Results"        : performance-measure tables, Gantt chart and the two performance graphs
// The charts are inserted as pictures (they look exactly like they do on screen).
public static class ExcelExporter
{
    private static readonly XLColor Primary = XLColor.FromHtml("#1F4E79");

    // A probability cell: written as a number with 4 decimals ("N/A" when there is no value).
    private readonly record struct P(double? Value);

    public static void Export(string path, SimulationResult result, SimulationMeasures m,
        Bitmap gantt, Bitmap queueChart, Bitmap utilizationChart,
        Bitmap turnaroundChart, Bitmap waitingChart, Bitmap responseChart, Bitmap interarrivalChart)
    {
        string unit = result.Settings.Unit.ToString().ToLowerInvariant();
        bool priority = result.Settings.Discipline == QueueDiscipline.Priority;

        var keepAlive = new List<MemoryStream>();     // picture streams must stay open until saved
        try
        {
            using var workbook = new XLWorkbook();
            WriteData(workbook.Worksheets.Add("Simulated Data"), result, unit, priority);
            WriteResults(workbook.Worksheets.Add("Results"), m, unit, priority,
                gantt, queueChart, utilizationChart,
                turnaroundChart, waitingChart, responseChart, interarrivalChart, keepAlive);
            workbook.SaveAs(path);
        }
        finally
        {
            foreach (var stream in keepAlive) stream.Dispose();
        }
    }

    // ---------------------------------------------------------------
    // Sheet 1: simulation table
    // ---------------------------------------------------------------
    private static void WriteData(IXLWorksheet ws, SimulationResult result, string unit, bool priority)
    {
        SimulationSettings s = result.Settings;

        ws.Cell(1, 1).Value = "Simulated Data";
        StyleTitle(ws.Cell(1, 1));
        ws.Cell(2, 1).Value =
            $"Customers: {result.Customers.Count}   |   Servers: {s.Servers}   |   Queueing: "
            + (priority ? "Priority-based (preemptive)" : "FIFO") + $"   |   Time unit: {unit}";
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.Gray;

        var headers = new List<string>
        {
            "Customer ID", $"Arrival time ({unit})", $"Service time ({unit})"
        };
        if (priority) headers.Add("Priority");
        headers.AddRange(new[]
        {
            $"Service start time ({unit})", $"Service end time ({unit})",
            $"Turnaround time ({unit})", $"Waiting time ({unit})", $"Response time ({unit})"
        });

        const int headerRow = 4;
        for (int i = 0; i < headers.Count; i++)
            ws.Cell(headerRow, i + 1).Value = headers[i];
        StyleHeader(ws.Range(headerRow, 1, headerRow, headers.Count));
        ws.Row(headerRow).Height = 36;

        int row = headerRow + 1;
        foreach (SimCustomer c in result.Customers)
        {
            int col = 1;
            ws.Cell(row, col++).Value = c.Id;
            ws.Cell(row, col++).Value = c.Arrival;
            ws.Cell(row, col++).Value = c.ServiceTime;
            if (priority) ws.Cell(row, col++).Value = c.Priority;
            ws.Cell(row, col++).Value = c.Start;
            ws.Cell(row, col++).Value = c.End;
            ws.Cell(row, col++).Value = Math.Round(c.Turnaround, 4);
            ws.Cell(row, col++).Value = Math.Round(c.Waiting, 4);
            ws.Cell(row, col++).Value = Math.Round(c.Response, 4);
            row++;
        }

        if (result.Customers.Count > 0)
        {
            var body = ws.Range(headerRow, 1, row - 1, headers.Count);
            StyleGrid(body);
        }

        for (int i = 1; i <= headers.Count; i++) ws.Column(i).Width = 18;
        ws.SheetView.FreezeRows(headerRow);
    }

    // ---------------------------------------------------------------
    // Sheet 2: results (tables + pictures)
    // ---------------------------------------------------------------
    private static void WriteResults(IXLWorksheet ws, SimulationMeasures m, string unit, bool priority,
        Bitmap gantt, Bitmap queueChart, Bitmap utilizationChart,
        Bitmap turnaroundChart, Bitmap waitingChart, Bitmap responseChart, Bitmap interarrivalChart,
        List<MemoryStream> keepAlive)
    {
        ws.Cell(1, 1).Value = "Results";
        StyleTitle(ws.Cell(1, 1));
        int row = 3;

        // ----- Overall performance -----
        row = Table(ws, row, "Overall Performance", new[] { "Measure", "Value" },
            new List<object?[]>
            {
                new object?[] { $"Average turnaround time ({unit})", m.AvgTurnaround },
                new object?[] { $"Average waiting time ({unit})", m.AvgWaiting },
                new object?[] { $"Average response time ({unit})", m.AvgResponse },
                new object?[] { $"Average interarrival time ({unit})", m.AvgInterarrival },
                new object?[] { $"Average service time ({unit})", m.AvgService },
                new object?[] { "Probability of waiting (overall)", new P(m.WaitProbability) },
                new object?[] { $"Total service time ({unit})", m.TotalServiceTime },
                new object?[] { "Total server utilization", new P(m.TotalUtilization) }
            }, leftFirstColumn: true);

        // ----- Priority-wise performance (priority-based queueing only) -----
        if (priority)
        {
            var rows = new List<object?[]>();
            for (int p = 0; p < 3; p++)
                rows.Add(new object?[]
                {
                    p + 1, m.PriorityCustomerCount[p],
                    m.PriorityAvgTurnaround[p], m.PriorityAvgWaiting[p], m.PriorityAvgResponse[p]
                });
            row = Table(ws, row, "Priority-wise Performance",
                new[] { "Priority", "Customers", $"Avg. turnaround ({unit})",
                        $"Avg. waiting ({unit})", $"Avg. response ({unit})" },
                rows, leftFirstColumn: false);
        }

        // ----- Server-wise performance -----
        var serverRows = new List<object?[]>();
        for (int s = 0; s < m.Servers; s++)
            serverRows.Add(new object?[]
            {
                s + 1, m.ServerCustomerCount[s], m.ServerBusyTime[s],
                new P(m.ServerUtilization[s]), new P(m.ServerWaitProbability[s])
            });
        row = Table(ws, row, "Server-wise Performance",
            new[] { "Server", "Customers served", $"Busy time ({unit})", "Utilization", "Probability of waiting" },
            serverRows, leftFirstColumn: false);

        // ----- Gantt chart -----
        row = Heading(ws, row, "Gantt Chart");
        row = AddImage(ws, gantt, row, keepAlive);

        // ----- Performance graphs -----
        row = Heading(ws, row, "Performance Graphs");
        row = AddImage(ws, queueChart, row, keepAlive);
        row = AddImage(ws, utilizationChart, row, keepAlive);

        // ----- Customer graphs -----
        row = Heading(ws, row, "Customer Graphs");
        row = AddImage(ws, turnaroundChart, row, keepAlive);
        row = AddImage(ws, waitingChart, row, keepAlive);
        row = AddImage(ws, responseChart, row, keepAlive);
        AddImage(ws, interarrivalChart, row, keepAlive);

        ws.Column(1).Width = 40;
        for (int i = 2; i <= 5; i++) ws.Column(i).Width = 24;
    }

    // ---------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------
    private static int Heading(IXLWorksheet ws, int row, string text)
    {
        var cell = ws.Cell(row, 1);
        cell.Value = text;
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontSize = 13;
        cell.Style.Font.FontColor = Primary;
        return row + 1;
    }

    // Heading, header row, body rows. Returns the next free row (one blank row after the table).
    private static int Table(IXLWorksheet ws, int row, string title, string[] headers,
        List<object?[]> rows, bool leftFirstColumn)
    {
        row = Heading(ws, row, title);

        for (int i = 0; i < headers.Length; i++)
            ws.Cell(row, i + 1).Value = headers[i];
        StyleHeader(ws.Range(row, 1, row, headers.Length));
        ws.Row(row).Height = 32;
        int headerRow = row;
        row++;

        int first = row;
        foreach (object?[] data in rows)
        {
            for (int i = 0; i < headers.Length; i++)
                SetCell(ws.Cell(row, i + 1), data[i]);
            row++;
        }

        StyleGrid(ws.Range(headerRow, 1, row - 1, headers.Length));
        if (leftFirstColumn)
        {
            ws.Range(first, 1, row - 1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            ws.Cell(headerRow, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }
        return row + 1;
    }

    private static void SetCell(IXLCell cell, object? v)
    {
        switch (v)
        {
            case null:
                cell.Value = "N/A";
                break;
            case P p:
                if (p.Value.HasValue)
                {
                    cell.Value = Math.Round(p.Value.Value, 4);
                    cell.Style.NumberFormat.Format = "0.0000";
                }
                else cell.Value = "N/A";
                break;
            case double d:
                cell.Value = Math.Round(d, 4);          // e.g. 7.8968 (General format hides extra zeros)
                break;
            case int i:
                cell.Value = i;
                break;
            case long l:
                cell.Value = l;
                break;
            default:
                cell.Value = v.ToString() ?? "";
                break;
        }
    }

    // Inserts the picture at its natural size and returns the first row below it.
    private static int AddImage(IXLWorksheet ws, Bitmap bitmap, int row, List<MemoryStream> keepAlive)
    {
        var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        stream.Position = 0;
        keepAlive.Add(stream);

        ws.AddPicture(stream).MoveTo(ws.Cell(row, 1)).WithSize(bitmap.Width, bitmap.Height);
        return row + (int)Math.Ceiling(bitmap.Height / 20.0) + 2;      // a default row is 20 pixels
    }

    private static void StyleTitle(IXLCell cell)
    {
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontSize = 18;
        cell.Style.Font.FontColor = Primary;
    }

    private static void StyleHeader(IXLRange range)
    {
        range.Style.Font.Bold = true;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Fill.BackgroundColor = Primary;
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        range.Style.Alignment.WrapText = true;
    }

    private static void StyleGrid(IXLRange range)
    {
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.OutsideBorderColor = XLColor.Gray;
        range.Style.Border.InsideBorderColor = XLColor.LightGray;
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
    }
}