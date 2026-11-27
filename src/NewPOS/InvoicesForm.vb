Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' All sales bills in one place. Find a bill by its number (F5) or by customer name / mobile (Ctrl+F), step through
''' bills with Previous / Next (PgUp / PgDn), and open the chosen bill to Edit it (items can be added or removed: stock,
''' the customer's balance and the cash book follow), make a Return against it, or Print it again.
''' Each bill shows what was returned against it and the net amount.
''' </summary>
Public Class InvoicesForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly txtBillNo As TextBox
    Private ReadOnly txtSearch As TextBox
    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly chkAll As CheckBox
    Private ReadOnly gridBills As New DataGridView()
    Private ReadOnly gridLines As New DataGridView()
    Private ReadOnly lblBill As Label
    Private ReadOnly lblSummary As Label
    Private currentNo As Integer?
    Private selecting As Boolean

    Public Sub New()
        Text = "Invoices"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Invoices", t, r)
        header.BackColor = Theme.TileTeal
        r.Text = "Find a bill, then Edit, Return or Print it"

        Dim filter As New Panel With {.Dock = DockStyle.Top, .Height = 96}
        Dim lblNo = Ui.Lbl(filter, "Bill No.", 10, 6, bold:=True)
        txtBillNo = Ui.Txt(filter, 10, 24, 90)
        Ui.NumericOnly(txtBillNo)
        txtBillNo.TextAlign = HorizontalAlignment.Center
        txtBillNo.Font = Theme.UiBold
        Dim lblSearch = Ui.Lbl(filter, "Customer name / mobile", 115, 6)
        txtSearch = Ui.Txt(filter, 115, 24, 230)
        Ui.Lbl(filter, "From", 360, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(360, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = Date.Today.AddDays(-30)}
        Ui.Add(filter, dtFrom)
        Ui.Lbl(filter, "To", 480, 6)
        dtTo = New DateTimePicker With {.Location = New Point(480, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(filter, dtTo)
        chkAll = New CheckBox With {.Text = "All dates", .Location = New Point(600, 26), .AutoSize = True}
        Ui.Add(filter, chkAll)
        Dim btnShow = Ui.Btn(filter, "Show", 690, 22, 70)
        Dim btnToday = Ui.Btn(filter, "Today", 765, 22, 70)

        Dim btnPrev = Ui.Btn(filter, "< Previous", 10, 60, 90)
        Dim btnNext = Ui.Btn(filter, "Next >", 10, 60, 90)
        Dim btnEdit = Ui.Btn(filter, "Edit Bill", 10, 60, 90)
        btnEdit.Font = Theme.UiBold
        btnEdit.ForeColor = Theme.HeaderGreen
        Dim btnReturn = Ui.Btn(filter, "Return", 10, 60, 80)
        btnReturn.ForeColor = Theme.ReturnRed
        Dim btnPrint = Ui.Btn(filter, "Print", 10, 60, 70)
        Dim btnNew = Ui.Btn(filter, "New Bill", 10, 60, 80)
        Dim btnClose = Ui.Btn(filter, "Close", 10, 60, 70)

        BindField(Keys.F5, txtBillNo, lblNo)
        BindField(Keys.Control Or Keys.F, txtSearch, lblSearch)
        BindButton(Keys.PageUp, btnPrev)
        BindButton(Keys.PageDown, btnNext)
        BindButton(Keys.Control Or Keys.E, btnEdit)
        BindButton(Keys.Control Or Keys.R, btnReturn)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        BindButton(Keys.Control Or Keys.N, btnNew)
        BindButton(Keys.Control Or Keys.W, btnClose)
        ' Second row: one button after the other
        Dim x = 10
        For Each b In {btnPrev, btnNext, btnEdit, btnReturn, btnPrint, btnNew, btnClose}
            b.Left = x
            x = b.Right + 6
        Next

        For Each g In {gridBills, gridLines}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.Margin = New Padding(0)
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            AddHandler g.DataBindingComplete, Sub(s As Object, e As DataGridViewBindingCompleteEventArgs) Ui.AutoFormatColumns(CType(s, DataGridView))
        Next
        AddHandler gridBills.DataBindingComplete,
            Sub()
                For Each colName In {"Bill Amount", "Return Amount", "Net Amount"}
                    If gridBills.Columns.Contains(colName) Then gridBills.Columns(colName).DefaultCellStyle.Format = "N2"
                Next
                If gridBills.Columns.Contains("Customer") Then gridBills.Columns("Customer").FillWeight = 180
                If gridBills.Columns.Contains("Net Amount") Then gridBills.Columns("Net Amount").DefaultCellStyle.Font = Theme.UiBold
            End Sub
        AddHandler gridBills.CellFormatting,
            Sub(s As Object, e As DataGridViewCellFormattingEventArgs)
                If e.RowIndex < 0 OrElse Not gridBills.Columns.Contains("Return Amount") Then Return
                If CDec(gridBills.Rows(e.RowIndex).Cells("Return Amount").Value) > 0 Then e.CellStyle.ForeColor = Theme.ReturnRed
            End Sub

        lblBill = New Label With {.AutoSize = False, .Dock = DockStyle.Fill, .Height = 30, .Padding = New Padding(6, 6, 0, 4),
                                  .TextAlign = ContentAlignment.MiddleLeft, .Font = Theme.UiBold, .ForeColor = Theme.GroupText,
                                  .UseMnemonic = False}
        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 3}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 55))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 45))
        layout.Controls.Add(gridBills, 0, 0)
        layout.Controls.Add(lblBill, 0, 1)
        layout.Controls.Add(gridLines, 0, 2)

        lblSummary = New Label With {.Dock = DockStyle.Bottom, .Height = 28, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(layout)
        Controls.Add(lblSummary)
        Controls.Add(filter)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() LoadList()
        AddHandler btnToday.Click,
            Sub()
                chkAll.Checked = False
                dtFrom.Value = Date.Today
                dtTo.Value = Date.Today
                LoadList()
            End Sub
        AddHandler chkAll.CheckedChanged,
            Sub()
                dtFrom.Enabled = Not chkAll.Checked
                dtTo.Enabled = Not chkAll.Checked
                LoadList()
            End Sub
        AddHandler btnPrev.Click, Sub() StepBill(forward:=False)
        AddHandler btnNext.Click, Sub() StepBill(forward:=True)
        AddHandler btnEdit.Click, Sub() EditBill()
        AddHandler btnReturn.Click, Sub() ReturnBill()
        AddHandler btnPrint.Click, Sub() PrintBill()
        AddHandler btnNew.Click,
            Sub()
                Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()?.OpenSalesInvoice()
            End Sub
        AddHandler btnClose.Click, Sub() Close()
        AddHandler txtBillNo.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode <> Keys.Enter Then Return
                e.SuppressKeyPress = True
                Dim no As Integer
                If Integer.TryParse(txtBillNo.Text.Trim(), no) Then ShowBill(no) Else LoadList()
            End Sub
        AddHandler txtSearch.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode = Keys.Enter Then
                    e.SuppressKeyPress = True
                    LoadList()
                End If
            End Sub
        AddHandler gridBills.SelectionChanged,
            Sub()
                If selecting Then Return
                Dim no = SelectedRowNo()
                If no.HasValue Then ShowDetails(no.Value)
            End Sub
        AddHandler gridBills.CellDoubleClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex >= 0 Then EditBill()
            End Sub
        AddHandler gridBills.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode = Keys.Enter Then
                    e.SuppressKeyPress = True
                    EditBill()
                End If
            End Sub

        LoadList()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadList()
    End Sub

    Private Sub LoadList()
        Try
            Dim keep = currentNo
            Dim dt = Db.InvoiceList(txtSearch.Text, chkAll.Checked, dtFrom.Value.Date, dtTo.Value.Date)
            dt.Columns("Returned").ColumnName = "Return Amount"
            dt.Columns("Net").ColumnName = "Net Amount"
            selecting = True
            gridBills.DataSource = dt
            selecting = False
            Dim total = 0D, returned = 0D
            For Each row As DataRow In dt.Rows
                total += CDec(row("Bill Amount"))
                returned += CDec(row("Return Amount"))
            Next
            lblSummary.Text = $"Bills: {dt.Rows.Count}      Bill amount: {Ui.Money(total)}      Returned: {Ui.Money(returned)}      Net: {Ui.Money(total - returned)}"
            If keep.HasValue Then
                ShowBill(keep.Value)
            ElseIf dt.Rows.Count > 0 Then
                ShowBill(CInt(dt.Rows(0)("Bill No")))
            Else
                ClearDetails(If(txtSearch.Text.Trim() = "", "No bills in these dates. Tick ""All dates"" to see every bill.",
                                $"No bill matches ""{txtSearch.Text.Trim()}""."))
            End If
        Catch ex As Exception
            Ui.Fail("Could not load the invoices: " & ex.Message)
        End Try
    End Sub

    Private Function SelectedRowNo() As Integer?
        Dim row = gridBills.CurrentRow
        If row Is Nothing OrElse Not gridBills.Columns.Contains("Bill No") Then Return Nothing
        Return CInt(row.Cells("Bill No").Value)
    End Function

    ''' <summary>Shows a bill: selects it in the list when it is there, and shows its items below.</summary>
    Public Sub ShowBill(no As Integer)
        selecting = True
        Dim found = False
        For Each row As DataGridViewRow In gridBills.Rows
            If CInt(row.Cells("Bill No").Value) = no Then
                gridBills.CurrentCell = row.Cells(0)
                found = True
                Exit For
            End If
        Next
        If Not found Then gridBills.ClearSelection()
        selecting = False
        ShowDetails(no)
    End Sub

    Private Sub ShowDetails(no As Integer)
        Dim doc As SalesInvoiceData
        Try
            doc = Db.LoadSalesDocument(no, isReturn:=False)
        Catch ex As Exception
            Ui.Fail("Could not load the bill: " & ex.Message)
            Return
        End Try
        If doc Is Nothing Then
            ClearDetails($"There is no bill No. {no}.")
            Return
        End If
        currentNo = no
        txtBillNo.Text = no.ToString()
        Dim returned = Db.ReturnedAgainst(no)
        lblBill.Text = $"Bill No. {no}    {doc.InvoiceDate:dd-MM-yyyy}    {doc.SaleType}" &
                       If(doc.AccountTitle <> "", $"    {doc.AccountTitle}", "") &
                       If(Not String.IsNullOrEmpty(doc.CustomerPhone), $" ({doc.CustomerPhone})", "") &
                       $"    Bill: {Ui.Money(doc.Payable)}" &
                       If(returned > 0, $"    Returned: {Ui.Money(returned)}    Net: {Ui.Money(doc.Payable - returned)}", "") &
                       If(doc.EditedAt.HasValue, $"    (edited by {doc.EditedBy} {doc.EditedAt.Value:dd-MM-yy HH:mm})", "")
        lblBill.ForeColor = If(returned > 0, Theme.ReturnRed, Theme.GroupText)
        Try
            gridLines.DataSource = Db.Table(
                "SELECT l.LineNum AS [#], ISNULL(l.Code, '') AS [Code], l.Description AS [Description], l.Unit AS [Unit],
                        l.Pks AS [Than], ISNULL(l.Lengths, '') AS [Than Detail], l.Qty AS [QTY], l.Rate AS [Rate],
                        l.DiscPct AS [Disc %], l.Value AS [Value],
                        CASE WHEN l.LineNum = (SELECT MIN(x.LineNum) FROM dbo.SalesInvoiceLines x
                                               WHERE x.InvoiceNo = l.InvoiceNo
                                                 AND (x.ProductId = l.ProductId OR (x.ProductId IS NULL AND l.ProductId IS NULL AND x.Description = l.Description)))
                             THEN ISNULL((SELECT SUM(rl.Qty) FROM dbo.SalesReturnLines rl JOIN dbo.SalesReturns r ON r.ReturnNo = rl.ReturnNo
                                          WHERE r.OrigInvoiceNo = l.InvoiceNo
                                            AND (rl.ProductId = l.ProductId OR (rl.ProductId IS NULL AND l.ProductId IS NULL AND rl.Description = l.Description))), 0)
                             ELSE 0 END AS [Returned]
                 FROM dbo.SalesInvoiceLines l WHERE l.InvoiceNo = @no ORDER BY l.LineNum", Db.P("@no", no))
        Catch ex As Exception
            Ui.Fail("Could not load the items: " & ex.Message)
        End Try
    End Sub

    Private Sub ClearDetails(message As String)
        currentNo = Nothing
        lblBill.Text = message
        lblBill.ForeColor = Theme.GroupText
        gridLines.DataSource = Nothing
    End Sub

    ''' <summary>Previous / Next bill by number (all bills, not only the ones listed).</summary>
    Private Sub StepBill(forward As Boolean)
        Try
            Dim start = If(currentNo, If(forward, 0, Integer.MaxValue))
            Dim n = Db.NeighbourInvoice(start, forward)
            If n.HasValue Then
                ShowBill(n.Value)
            Else
                System.Media.SystemSounds.Beep.Play()
                lblSummary.Text = If(forward, "This is the last bill.", "This is the first bill.")
            End If
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Function NeedBill() As Integer?
        If Not currentNo.HasValue Then Ui.Info("Choose a bill first (type its number in Bill No. and press Enter).")
        Return currentNo
    End Function

    Private Sub EditBill()
        Dim no = NeedBill()
        If Not no.HasValue Then Return
        Dim main = Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()
        main?.OpenInvoiceForEdit(no.Value)
    End Sub

    Private Sub ReturnBill()
        Dim no = NeedBill()
        If Not no.HasValue Then Return
        Dim main = Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()
        main?.OpenReturnFor(no.Value)
    End Sub

    Private Sub PrintBill()
        Dim no = NeedBill()
        If Not no.HasValue Then Return
        Try
            Dim doc = Db.LoadSalesDocument(no.Value, isReturn:=False)
            If doc IsNot Nothing Then DocPrinter.Print(PrintDocs.ForSales(doc, False, Nothing), Me)
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

End Class
