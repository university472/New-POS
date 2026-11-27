Imports System.Data
Imports System.Drawing
Imports System.IO
Imports System.Text
Imports System.Windows.Forms

''' <summary>
''' Stock in hand, stock value, low / out-of-stock items and sales of each item in a period,
''' with the sales and returns of the selected item below. Print (A4) and Export CSV.
''' </summary>
Public Class StockAnalysisForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly txtSearch As TextBox
    Private ReadOnly cboUnit As ComboBox
    Private ReadOnly cboShow As ComboBox
    Private ReadOnly txtLow As TextBox
    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly gridStock As New DataGridView()
    Private ReadOnly gridMoves As New DataGridView()
    Private ReadOnly gridSuppliers As New DataGridView()
    Private ReadOnly tabsBelow As New TabControl With {.Dock = DockStyle.Fill, .Margin = New Padding(0)}
    Private ReadOnly lblMoves As Label
    Private ReadOnly lblStory As Label
    Private ReadOnly lblSummary As Label
    Private data As DataTable

    Public Sub New()
        Text = "Stock Analysis"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Stock Analysis", t, r)
        header.BackColor = Theme.TileTeal
        r.Text = "Stock value at cost price  ·  Sale value at sale rate"

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 58}
        Dim lblSearch = Ui.Lbl(p, "Code / Barcode / Description", 10, 6)
        txtSearch = Ui.Txt(p, 10, 24, 200)
        Ui.Lbl(p, "Unit", 220, 6)
        cboUnit = Ui.Combo(p, 220, 24, 80, dropDownList:=True)
        Ui.Lbl(p, "Show", 310, 6)
        cboShow = Ui.Combo(p, 310, 24, 120, dropDownList:=True)
        cboShow.Items.AddRange(New Object() {"All items", "Low stock", "Out of stock", "Negative stock"})
        cboShow.SelectedIndex = 0
        Ui.Lbl(p, "Low at ≤", 440, 6)
        txtLow = Ui.NumTxt(p, 440, 24, 60)
        txtLow.Text = "10"
        Ui.Lbl(p, "Sales from", 510, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(510, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = New Date(Date.Today.Year, Date.Today.Month, 1)}
        Ui.Add(p, dtFrom)
        Ui.Lbl(p, "To", 625, 6)
        dtTo = New DateTimePicker With {.Location = New Point(625, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtTo)
        Dim btnShow = Ui.Btn(p, "Show", 745, 22, 65)
        Dim btnPrint = Ui.Btn(p, "Print", 815, 22, 65)
        Dim btnExport = Ui.Btn(p, "Export CSV", 885, 22, 90)
        Dim btnAlert = Ui.Btn(p, "Stock Alert…", 980, 22, 100)
        BindButton(Keys.F5, btnShow)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        BindField(Keys.Control Or Keys.F, txtSearch, lblSearch)

        For Each g In {gridStock, gridMoves, gridSuppliers}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.Margin = New Padding(0)
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            AddHandler g.DataBindingComplete, Sub(s As Object, e As DataGridViewBindingCompleteEventArgs) FormatGrid(CType(s, DataGridView))
        Next
        AddHandler gridStock.CellFormatting, AddressOf ColourStockRow

        lblMoves = New Label With {.Text = "  Stock movements of the selected item (purchases, sales, returns, adjustments)", .AutoSize = True,
                                   .Padding = New Padding(0, 4, 0, 4), .Font = Theme.UiBold, .ForeColor = Theme.GroupText}
        lblStory = New Label With {.AutoSize = False, .Dock = DockStyle.Fill, .Height = 68, .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold),
                                   .ForeColor = Theme.HeaderGreen, .BackColor = Color.FromArgb(232, 245, 236), .Padding = New Padding(8, 4, 0, 4),
                                   .Margin = New Padding(0), .UseMnemonic = False}
        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 4}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) ' full width, never wider than the screen
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 55))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 68))
        layout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 45))
        layout.Controls.Add(gridStock, 0, 0)
        layout.Controls.Add(lblStory, 0, 1)
        layout.Controls.Add(lblMoves, 0, 2)
        Dim tabMoves As New TabPage("Movements (purchases, sales, returns)")
        tabMoves.Controls.Add(gridMoves)
        Dim tabSup As New TabPage("Bought from (suppliers, rates, thans in shop)")
        tabSup.Controls.Add(gridSuppliers)
        tabsBelow.TabPages.AddRange({tabMoves, tabSup})
        tabsBelow.Font = Theme.UiBold
        layout.Controls.Add(tabsBelow, 0, 3)

        lblSummary = New Label With {.Dock = DockStyle.Bottom, .Height = 30, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(layout)
        Controls.Add(lblSummary)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() LoadStock()
        AddHandler btnPrint.Click, Sub() PrintReport()
        AddHandler btnExport.Click, Sub() ExportCsv()
        AddHandler btnAlert.Click, Sub() EditAlert()
        AddHandler cboShow.SelectionChangeCommitted, Sub() LoadStock()
        AddHandler cboUnit.SelectionChangeCommitted, Sub() LoadStock()
        AddHandler txtSearch.KeyDown, AddressOf EnterLoads
        AddHandler txtLow.KeyDown, AddressOf EnterLoads
        AddHandler gridStock.SelectionChanged, Sub() LoadMovements()

        Try
            cboUnit.Items.Add("ALL")
            cboUnit.Items.AddRange(Db.LoadUnits().Cast(Of Object)().ToArray())
            cboUnit.SelectedIndex = 0
            LoadStock()
        Catch ex As Exception
            Ui.Fail("Could not load stock: " & ex.Message)
        End Try
    End Sub

    Private Sub EnterLoads(sender As Object, e As KeyEventArgs)
        If e.KeyCode = Keys.Enter Then
            LoadStock()
            e.SuppressKeyPress = True
        End If
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadStock()
    End Sub

    Private Function LowLevel() As Decimal
        Return Ui.ToDec(txtLow)
    End Function

    Private Sub LoadStock()
        If dtFrom.Value.Date > dtTo.Value.Date Then
            Ui.Warn("""Sales from"" date is after ""To"" date.")
            Return
        End If
        Try
            data = Db.StockReport(txtSearch.Text, CStr(cboUnit.SelectedItem), CType(cboShow.SelectedIndex, Db.StockFilter),
                                  LowLevel(), dtFrom.Value.Date, dtTo.Value.Date)
            gridStock.DataSource = data

            Dim value = 0D, sales = 0D, lowCount = 0, outCount = 0
            For Each row As DataRow In data.Rows
                Dim qty = CDec(row("Stock Qty"))
                value += CDec(row("Stock Value"))
                sales += CDec(row("Sales Value"))
                If qty <= 0 Then
                    outCount += 1
                ElseIf qty <= LowLevel() Then
                    lowCount += 1
                End If
            Next
            lblSummary.Text = $"Items: {data.Rows.Count}     Low: {lowCount}     Out / negative: {outCount}     " &
                              $"Stock Value: {Ui.Money(value)}     Sales in period: {Ui.Money(sales)}"
            LoadMovements()
        Catch ex As Exception
            Ui.Fail("Could not load stock: " & ex.Message)
        End Try
    End Sub

    Private Sub LoadMovements()
        Dim row = gridStock.CurrentRow
        If row Is Nothing OrElse Not gridStock.Columns.Contains("ID") Then
            gridMoves.DataSource = Nothing
            gridSuppliers.DataSource = Nothing
            lblStory.Text = "  Click a product to see how much came in, how much was sold and what is left."
            lblMoves.Text = "  Stock movements of the selected item (purchases, sales, returns, adjustments)"
            Return
        End If
        Try
            gridMoves.DataSource = Db.ProductMovements(CInt(row.Cells("ID").Value), dtFrom.Value.Date, dtTo.Value.Date)
            gridSuppliers.DataSource = Db.ProductSuppliers(CInt(row.Cells("ID").Value))
            lblStory.Text = String.Join(vbCrLf, Db.ProductStory(CInt(row.Cells("ID").Value)).Lines())
            lblMoves.Text = $"  ""{row.Cells("Description").Value}"":  movements from {dtFrom.Value:dd-MM-yyyy} to {dtTo.Value:dd-MM-yyyy}  ·  suppliers: all time"
        Catch ex As Exception
            Ui.Fail("Could not load item movements: " & ex.Message)
        End Try
    End Sub

    ''' <summary>Stock alert of the selected product: set in its product form ("Stock alert at").</summary>
    Private Sub EditAlert()
        Dim row = gridStock.CurrentRow
        If row Is Nothing OrElse Not gridStock.Columns.Contains("ID") Then
            Ui.Info("Select a product first.")
            Return
        End If
        Using dlg As New ProductEditDialog(CInt(row.Cells("ID").Value), focusAlert:=True)
            If dlg.ShowDialog(Me) = DialogResult.OK Then LoadStock()
        End Using
    End Sub

    Private Sub FormatGrid(g As DataGridView)
        Ui.AutoFormatColumns(g)
        If g.Columns.Contains("ID") Then g.Columns("ID").Visible = False
        If g.Columns.Contains("Description") Then g.Columns("Description").FillWeight = 250
        If g.Columns.Contains("Stock Qty") Then g.Columns("Stock Qty").DefaultCellStyle.Font = Theme.UiBold
        If g.Columns.Contains("Supplier") Then g.Columns("Supplier").FillWeight = 200
        For Each c In {"Qty Bought", "Qty in Shop (than)"}
            If g.Columns.Contains(c) Then g.Columns(c).DefaultCellStyle.Format = "#,0.###"
        Next
    End Sub

    ''' <summary>Red = out of / negative stock, orange = low stock.</summary>
    Private Sub ColourStockRow(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse Not gridStock.Columns.Contains("Stock Qty") Then Return
        Dim v = gridStock.Rows(e.RowIndex).Cells("Stock Qty").Value
        If v Is Nothing OrElse v Is DBNull.Value Then Return
        Dim qty = CDec(v)
        If qty <= 0 Then
            e.CellStyle.BackColor = Color.FromArgb(255, 215, 215)
            e.CellStyle.ForeColor = Theme.MoneyRed
        ElseIf qty <= LowLevel() Then
            e.CellStyle.BackColor = Color.FromArgb(255, 232, 190)
        End If
    End Sub

    Private Sub PrintReport()
        If data Is Nothing OrElse data.Rows.Count = 0 Then
            Ui.Info("Nothing to print.")
            Return
        End If
        Dim d As New PrintDoc With {.Title = "STOCK REPORT", .ForceA4 = True}
        d.Info("Showing", CStr(cboShow.SelectedItem) & If(CStr(cboUnit.SelectedItem) = "ALL", "", $" ({cboUnit.SelectedItem})"))
        d.Info("Sales period", $"{dtFrom.Value:dd-MM-yyyy} to {dtTo.Value:dd-MM-yyyy}")
        d.Info("Search", txtSearch.Text.Trim())
        d.Columns.AddRange({
            New PrintColumn("Code", 8), New PrintColumn("Description", 30), New PrintColumn("Unit", 7),
            New PrintColumn("Cost", 10, True), New PrintColumn("Stock", 10, True), New PrintColumn("Value @Cost", 13, True),
            New PrintColumn("Net Sold", 10, True), New PrintColumn("Sales", 13, True)})
        Dim value = 0D, sales = 0D
        For Each row As DataRow In data.Rows
            value += CDec(row("Stock Value"))
            sales += CDec(row("Sales Value"))
            d.Rows.Add({CStr(row("Code")), CStr(row("Description")), CStr(row("Unit")), Ui.Money(CDec(row("Cost"))),
                        Ui.Qty(CDec(row("Stock Qty"))), Ui.Money(CDec(row("Stock Value"))),
                        Ui.Qty(CDec(row("Net Sold"))), Ui.Money(CDec(row("Sales Value")))})
        Next
        d.Total("Items", data.Rows.Count.ToString())
        d.Total("Stock Value at Cost", Ui.Money(value), bold:=True)
        d.Total("Sales in Period", Ui.Money(sales))
        DocPrinter.Print(d, Me)
    End Sub

    Private Sub ExportCsv()
        Ui.ExportCsv(Me, data, $"Stock_{Date.Today:yyyyMMdd}.csv", {"ID"})
    End Sub

    Public Shared Function ToCsv(dt As DataTable) As String
        Return Ui.ToCsv(dt, {"ID"})
    End Function

End Class
