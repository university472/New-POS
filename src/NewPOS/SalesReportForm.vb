Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' ADMIN → Sales Report (also a click on the SALES / CREDIT card): for any dates, how much was sold in cash and on credit
''' each day, and the cash bills, credit bills and returns. Click a day to see only that day's bills; double-click a bill
''' to open it in Invoices.
''' </summary>
Public Class SalesReportForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly lblRight As Label
    Private ReadOnly lblTotals As Label
    Private ReadOnly gridDays As New DataGridView()
    Private ReadOnly tabs As New TabControl With {.Dock = DockStyle.Fill}
    Private ReadOnly tabCash As New TabPage("Cash Bills")
    Private ReadOnly tabCredit As New TabPage("Credit Bills")
    Private ReadOnly tabReturns As New TabPage("Returns")
    Private ReadOnly gridCash As New DataGridView()
    Private ReadOnly gridCredit As New DataGridView()
    Private ReadOnly gridReturns As New DataGridView()
    Private ReadOnly lblBills As Label
    Private ReadOnly btnAllDays As Button
    ''' <summary>The day clicked in the day list (bills of that day only), or Nothing for all days of the period.</summary>
    Private dayFilter As Date?
    Private loading As Boolean

    Public Sub New()
        Text = "Sales Report"
        Dim t As Label = Nothing
        Dim header = Ui.HeaderBar("Sales Report  —  Cash and Credit", t, lblRight)
        header.BackColor = Theme.TileBlue

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 58}
        Ui.Lbl(p, "From", 10, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(10, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtFrom)
        Ui.Lbl(p, "To", 130, 6)
        dtTo = New DateTimePicker With {.Location = New Point(130, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtTo)
        Dim btnShow = Ui.Btn(p, "Show", 250, 22, 60)
        Dim btnToday = Ui.Btn(p, "Today", 315, 22, 60)
        Dim btnMonth = Ui.Btn(p, "This Month", 380, 22, 85)
        btnAllDays = Ui.Btn(p, "All Days", 470, 22, 75)
        Dim btnExport = Ui.Btn(p, "Export CSV", 550, 22, 90)
        BindButton(Keys.F5, btnShow)
        BindButton(Keys.Control Or Keys.T, btnToday)
        BindButton(Keys.Control Or Keys.M, btnMonth)
        BindButton(Keys.Control Or Keys.A, btnAllDays)

        lblTotals = New Label With {.Dock = DockStyle.Top, .Height = 30, .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold),
                                    .TextAlign = ContentAlignment.MiddleLeft, .Padding = New Padding(10, 0, 0, 0),
                                    .BackColor = Color.FromArgb(225, 235, 250), .UseMnemonic = False}

        For Each g In {gridDays, gridCash, gridCredit, gridReturns}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            g.MultiSelect = False
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect
            AddHandler g.DataBindingComplete, Sub(s As Object, e As EventArgs) FormatGrid(CType(s, DataGridView))
        Next
        gridDays.Dock = DockStyle.Top
        gridDays.Height = 200
        Dim lblDays As New Label With {.Dock = DockStyle.Top, .Height = 24, .Font = Theme.UiBold, .ForeColor = Theme.GroupText,
                                       .Text = "  Day by day  (click a day to see its bills)", .TextAlign = ContentAlignment.MiddleLeft}
        tabCash.Controls.Add(gridCash)
        tabCredit.Controls.Add(gridCredit)
        tabReturns.Controls.Add(gridReturns)
        tabs.TabPages.AddRange({tabCash, tabCredit, tabReturns})
        tabs.Font = Theme.UiBold
        lblBills = New Label With {.Dock = DockStyle.Bottom, .Height = 28, .Font = Theme.UiBold,
                                   .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(tabs)
        Controls.Add(lblBills)
        Controls.Add(gridDays)
        Controls.Add(lblDays)
        Controls.Add(lblTotals)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() LoadReport()
        AddHandler btnToday.Click, Sub() ShowPeriod(Date.Today, Date.Today, Nothing)
        AddHandler btnMonth.Click, Sub() ShowPeriod(New Date(Date.Today.Year, Date.Today.Month, 1), Date.Today, Nothing)
        AddHandler btnAllDays.Click,
            Sub()
                dayFilter = Nothing
                LoadBills()
            End Sub
        AddHandler btnExport.Click, Sub() ExportCurrent()
        AddHandler gridDays.SelectionChanged, Sub() DayClicked()
        AddHandler tabs.SelectedIndexChanged, Sub() ShowBillTotals()
        For Each g In {gridCash, gridCredit}
            AddHandler g.CellDoubleClick,
                Sub(s As Object, e As DataGridViewCellEventArgs)
                    If e.RowIndex < 0 Then Return
                    Dim main = Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()
                    main?.OpenInvoices(CInt(CType(s, DataGridView).Rows(e.RowIndex).Cells("Bill No").Value))
                End Sub
        Next

        LoadReport()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadReport()
    End Sub

    ''' <summary>Shows a period; tab = "CASH", "CREDIT" or Nothing (keep the current tab).</summary>
    Public Sub ShowPeriod(fromDate As Date, toDate As Date, tab As String)
        dtFrom.Value = fromDate
        dtTo.Value = toDate
        If tab = "CREDIT" Then tabs.SelectedTab = tabCredit
        If tab = "CASH" Then tabs.SelectedTab = tabCash
        LoadReport()
    End Sub

    Private Sub LoadReport()
        If dtFrom.Value.Date > dtTo.Value.Date Then
            Ui.Warn("""From"" date is after ""To"" date.")
            Return
        End If
        Try
            loading = True
            Dim f = dtFrom.Value.Date, t = dtTo.Value.Date
            Dim days = Db.DailySales(f, t)
            gridDays.DataSource = days
            gridDays.ClearSelection()
            loading = False
            dayFilter = Nothing

            Dim sum = Function(col As String) days.AsEnumerable().Sum(Function(r) CDec(r(col)))
            Dim cash = sum("Cash Sale"), credit = sum("Credit Sale"), ret = sum("Returns")
            Dim cashBills = days.AsEnumerable().Sum(Function(r) CInt(r("Cash Bills")))
            Dim creditBills = days.AsEnumerable().Sum(Function(r) CInt(r("Credit Bills")))
            lblTotals.Text = $"Cash sale: {Ui.Money(cash)} ({cashBills} bills)     Credit sale: {Ui.Money(credit)} ({creditBills} bills)     " &
                             $"Total: {Ui.Money(cash + credit)}     Returns: −{Ui.Money(ret)}     Net: {Ui.Money(cash + credit - ret)}"
            lblRight.Text = If(f = t, f.ToString("dddd dd-MMM-yyyy"), $"{f:dd-MMM-yyyy}  to  {t:dd-MMM-yyyy}")
            LoadBills()
        Catch ex As Exception
            loading = False
            Ui.Fail("Could not load the sales report: " & ex.Message)
        End Try
    End Sub

    Private Sub DayClicked()
        If loading OrElse gridDays.CurrentRow Is Nothing OrElse Not gridDays.CurrentRow.Selected Then Return
        Dim d = CDate(gridDays.CurrentRow.Cells("Date").Value).Date
        If dayFilter.HasValue AndAlso dayFilter.Value = d Then Return
        dayFilter = d
        LoadBills()
    End Sub

    ''' <summary>The bills of the clicked day, or of the whole period.</summary>
    Private Sub LoadBills()
        Try
            Dim f = If(dayFilter, dtFrom.Value.Date), t = If(dayFilter, dtTo.Value.Date)
            gridCash.DataSource = Db.SalesBills(f, t, "CASH")
            gridCredit.DataSource = Db.SalesBills(f, t, "CREDIT")
            gridReturns.DataSource = Db.SalesReturnList(f, t)
            Dim which = If(dayFilter.HasValue, dayFilter.Value.ToString("dd-MMM-yyyy"), "all days")
            tabCash.Text = $"Cash Bills ({gridCash.Rows.Count})"
            tabCredit.Text = $"Credit Bills ({gridCredit.Rows.Count})"
            tabReturns.Text = $"Returns ({gridReturns.Rows.Count})"
            btnAllDays.Enabled = dayFilter.HasValue
            lblBills.Tag = which
            ShowBillTotals()
        Catch ex As Exception
            Ui.Fail("Could not load the bills: " & ex.Message)
        End Try
    End Sub

    Private Function CurrentGrid() As DataGridView
        If tabs.SelectedTab Is tabCredit Then Return gridCredit
        If tabs.SelectedTab Is tabReturns Then Return gridReturns
        Return gridCash
    End Function

    Private Sub ShowBillTotals()
        Dim dt = TryCast(CurrentGrid().DataSource, DataTable)
        If dt Is Nothing Then Return
        Dim which = CStr(If(lblBills.Tag, "all days"))
        If tabs.SelectedTab Is tabReturns Then
            lblBills.Text = $"Returns ({which}): {dt.Rows.Count}     Amount: {Ui.Money(dt.AsEnumerable().Sum(Function(r) CDec(r("Amount"))))}"
        Else
            Dim kind = If(tabs.SelectedTab Is tabCredit, "Credit", "Cash")
            lblBills.Text = $"{kind} bills ({which}): {dt.Rows.Count}     " &
                            $"Amount: {Ui.Money(dt.AsEnumerable().Sum(Function(r) CDec(r("Bill Amount"))))}     " &
                            $"Profit: {Ui.Money(dt.AsEnumerable().Sum(Function(r) If(r.IsNull("Profit"), 0D, CDec(r("Profit")))))}"
        End If
    End Sub

    Private Sub FormatGrid(g As DataGridView)
        Ui.AutoFormatColumns(g)
        For Each colName In {"Customer"}
            If g.Columns.Contains(colName) Then g.Columns(colName).FillWeight = 200
        Next
        For Each colName In {"Total Sale", "Net Sale", "Bill Amount", "Profit"}
            If g.Columns.Contains(colName) Then g.Columns(colName).DefaultCellStyle.Font = Theme.UiBold
        Next
        If g.Columns.Contains("Date") Then g.Columns("Date").DefaultCellStyle.Format = "ddd dd-MM-yyyy"
        If g.Columns.Contains("Returned") Then g.Columns("Returned").DefaultCellStyle.Format = "N2" ' money here, not a quantity
        For Each col As DataGridViewColumn In g.Columns
            If col.ValueType Is GetType(Integer) Then col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        Next
    End Sub

    Private Sub ExportCurrent()
        Dim dt = TryCast(CurrentGrid().DataSource, DataTable)
        If dt Is Nothing Then Return
        Dim name = If(tabs.SelectedTab Is tabCredit, "CreditBills", If(tabs.SelectedTab Is tabReturns, "Returns", "CashBills"))
        Ui.ExportCsv(Me, dt, $"{name}_{dtFrom.Value:yyyyMMdd}-{dtTo.Value:yyyyMMdd}.csv")
    End Sub

End Class
