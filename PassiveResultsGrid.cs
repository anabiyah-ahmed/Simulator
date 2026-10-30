using System;
using System.Drawing;
using System.Windows.Forms;

namespace QueuingModelCalculator;

// Display-only results. Mouse-wheel and scrollbar messages remain enabled.
internal sealed class PassiveResultsGrid : DataGridView
{
    public PassiveResultsGrid()
    {
        TabStop = false;
        SetStyle(ControlStyles.Selectable, false);
        AllowUserToOrderColumns = false;
        AllowUserToResizeColumns = false;
        AllowUserToResizeRows = false;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        EnableHeadersVisualStyles = false;
        ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(218, 237, 250);
        ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(25, 63, 95);
        ColumnHeadersDefaultCellStyle.SelectionBackColor = ColumnHeadersDefaultCellStyle.BackColor;
        ColumnHeadersDefaultCellStyle.SelectionForeColor = ColumnHeadersDefaultCellStyle.ForeColor;
        DefaultCellStyle.BackColor = Color.White;
        DefaultCellStyle.ForeColor = Color.FromArgb(35, 40, 45);
        DefaultCellStyle.SelectionBackColor = DefaultCellStyle.BackColor;
        DefaultCellStyle.SelectionForeColor = DefaultCellStyle.ForeColor;
    }

    protected override void OnSelectionChanged(EventArgs e)
    {
        base.OnSelectionChanged(e);
        if (SelectedCells.Count > 0) ClearSelection();
    }

    protected override void WndProc(ref Message message)
    {
        // Ignore left/right/middle button presses, releases and double-clicks
        // on cells and headers. The scrollbar has its own child window.
        if (message.Msg >= 0x0201 && message.Msg <= 0x0209) return;
        base.WndProc(ref message);
    }
}
