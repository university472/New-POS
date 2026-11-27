Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Sales, returns, net sales and commission per salesman for a period, with the selected salesman's
''' invoices and returns below. Commission % is set per salesman in Define Salesman.
''' </summary>
Public Class SalesmanReportForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly gridReport As New DataGridView()
    Private ReadOnly gridDocs As New DataGridView()
    Private ReadOnly lblDocs As Label
    Private ReadOnly lblTotals As Label
    Private report As DataTable

    Public Sub New()
        Text = "Salesman Report"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Salesman Report", t, r)
        header.BackColor = Theme.TilePurple
        r.Text = "Commission % is set in Define Salesman"

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 58}
        Ui.Lbl(p, "From", 10, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(10, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = New Date(Date.Today.Year, Date.Today.Month, 1)}
        Ui.Add(p, dtFrom)
        Ui.Lbl(p, "To", 130, 6)
        dtTo = New DateTimePicker With {.Location = New Point(130, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtTo)
        Dim btnShow = Ui.Btn(p, "Show", 250, 22, 65)
        Dim btnToday = Ui.Btn(p, "Today", 320, 22, 65)
        Dim btnMonth = Ui.Btn(p, "This Month", 390, 22, 85)
        Dim btnPrint = Ui.Btn(p, "Print", 480, 22, 65)
        Dim btnExport = Ui.Btn(p, "Export CSV", 550, 22, 90)
        BindButton(Keys.F5, btnShow)
        BindButton(Keys.Control Or Keys.T, btnToday)
        BindButton(Keys.Control Or Keys.P, btnPrint)

        For Each g In {gridReport, gridDocs}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.Margin = New Padding(0)
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        Next
        AddHandler gridReport.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(gridReport)
                For Each colName In {"SM Code", "Invoices", "Returns"}
                    If gridReport.Columns.Contains(colName) Then
                        gridReport.Columns(colName).FillWeight = 55
                        gridReport.Columns(colName).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    End If
                Next
                If gridReport.Columns.Contains("Net Qty") Then gridReport.Columns("Net Qty").DefaultCellStyle.Format = "#,0.###"
                If gridReport.Columns.Contains("Comm %") Then gridReport.Columns("Comm %").DefaultCellStyle.Format = "0.##"
                If gridReport.Columns.Contains("Salesman") Then gridReport.Columns("Salesman").FillWeight = 160
                For Each colName In {"Net Sales", "Commission"}
                    If gridReport.Columns.Contains(colName) Then gridReport.Columns(colName).DefaultCellStyle.Font = Theme.UiBold
                Next
            End Sub
        AddHandler gridDocs.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(gridDocs)
                If gridDocs.Columns.Contains("Qty") Then
                    gridDocs.Columns("Qty").DefaultCellStyle.Format = "#,0.###"
                    gridDocs.Columns("Qty").DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                End If
            End Sub
        AddHandler gridReport.CellFormatting,
            Sub(s As Object, e As DataGridViewCellFormattingEventArgs)
                If e.RowIndex >= 0 AndAlso gridReport.Columns(e.ColumnIndex).Name = "SM Code" AndAlso
                   TypeOf e.Value Is Integer AndAlso CInt(e.Value) = Db.NoSalesman Then
                    e.Value = ""
                    e.FormattingApplied = True
                End If
            End Sub
        AddHandler gridDocs.CellFormatting,
            Sub(s As Object, e As DataGridViewCellFormattingEventArgs)
                If e.RowIndex >= 0 AndAlso gridDocs.Columns.Contains("Type") AndAlso
                   String.Equals(TryCast(gridDocs.Rows(e.RowIndex).Cells("Type").Value, String), "RETURN") Then
                    e.CellStyle.ForeColor = Theme.MoneyRed
                End If
            End Sub

        lblDocs = New Label With {.Text = "  Invoices and returns of the selected salesman", .AutoSize = True,
                                  .Padding = New Padding(0, 4, 0, 4), .Font = Theme.UiBold, .ForeColor = Theme.GroupText}
        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 3}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) ' full width, never wider than the screen
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 50))
        layout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 50))
        layout.Controls.Add(gridReport, 0, 0)
        layout.Controls.Add(lblDocs, 0, 1)
        layout.Controls.Add(gridDocs, 0, 2)

        lblTotals = New Label With {.Dock = DockStyle.Bottom, .Height = 30, .Font = Theme.UiBold,
                                    .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(layout)
        Controls.Add(lblTotals)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() LoadReport()
        AddHandler btnToday.Click,
            Sub()
                dtFrom.Value = Date.Today
                dtTo.Value = Date.Today
                LoadReport()
            End Sub
        AddHandler btnMonth.Click,
            Sub()
                dtFrom.Value = New Date(Date.Today.Year, Date.Today.Month, 1)
                dtTo.Value = Date.Today
                LoadReport()
            End Sub
        AddHandler btnPrint.Click, Sub() PrintReport()
        AddHandler btnExport.Click, Sub() Ui.ExportCsv(Me, report, $"Salesman_{dtFrom.Value:yyyyMMdd}_{dtTo.Value:yyyyMMdd}.csv")
        AddHandler gridReport.SelectionChanged, Sub() LoadDocs()

        LoadReport()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadReport()
    End Sub

    Private Sub LoadReport()
        If dtFrom.Value.Date > dtTo.Value.Date Then
            Ui.Warn("""From"" date is after ""To"" date.")
            Return
        End If
        Try
            report = Db.SalesmanReport(dtFrom.Value.Date, dtTo.Value.Date)
            gridReport.DataSource = report
            Dim net = 0D, comm = 0D, inv = 0
            For Each row As DataRow In report.Rows
                net += CDec(row("Net Sales"))
                comm += CDec(row("Commission"))
                inv += CInt(row("Invoices"))
            Next
            lblTotals.Text = $"Invoices: {inv}     Net Sales: {Ui.Money(net)}     Total Commission: {Ui.Money(comm)}"
            LoadDocs()
        Catch ex As Exception
            Ui.Fail("Could not load the report: " & ex.Message)
        End Try
    End Sub

    Private Sub LoadDocs()
        Dim row = gridReport.CurrentRow
        If row Is Nothing OrElse Not gridReport.Columns.Contains("SM Code") Then
            gridDocs.DataSource = Nothing
            Return
        End If
        Try
            gridDocs.DataSource = Db.SalesmanDocuments(CInt(row.Cells("SM Code").Value), dtFrom.Value.Date, dtTo.Value.Date)
            lblDocs.Text = $"  Invoices and returns of {row.Cells("Salesman").Value} from {dtFrom.Value:dd-MM-yyyy} to {dtTo.Value:dd-MM-yyyy}"
        Catch ex As Exception
            Ui.Fail("Could not load the invoices: " & ex.Message)
        End Try
    End Sub

    Private Sub PrintReport()
        If report Is Nothing OrElse report.Rows.Count = 0 Then
            Ui.Info("Nothing to print.")
            Return
        End If
        Dim d As New PrintDoc With {.Title = "SALESMAN REPORT", .ForceA4 = True}
        d.Info("Period", $"{dtFrom.Value:dd-MM-yyyy} to {dtTo.Value:dd-MM-yyyy}")
        d.Columns.AddRange({
            New PrintColumn("Code", 5, True), New PrintColumn("Salesman", 22), New PrintColumn("Inv.", 5, True),
            New PrintColumn("Sales", 12, True), New PrintColumn("Ret.", 5, True), New PrintColumn("Returns", 11, True),
            New PrintColumn("Net Sales", 12, True), New PrintColumn("Comm %", 7, True), New PrintColumn("Commission", 12, True)})
        Dim net = 0D, comm = 0D
        For Each r As DataRow In report.Rows
            Dim code = CInt(r("SM Code"))
            net += CDec(r("Net Sales"))
            comm += CDec(r("Commission"))
            d.Rows.Add({If(code = Db.NoSalesman, "", code.ToString()), CStr(r("Salesman")), CStr(r("Invoices")),
                        Ui.Money(CDec(r("Sales"))), CStr(r("Returns")), Ui.Money(CDec(r("Return Value"))),
                        Ui.Money(CDec(r("Net Sales"))), CDec(r("Comm %")).ToString("0.##"), Ui.Money(CDec(r("Commission")))})
        Next
        d.Total("Net Sales", Ui.Money(net))
        d.Total("TOTAL COMMISSION", Ui.Money(comm), bold:=True)
        DocPrinter.Print(d, Me)
    End Sub

End Class
