Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Cash in the drawer: cash sales, cash receipts, refunds, cash purchases, cash supplier payments and
''' manual entries (expenses, owner cash, opening cash), with a running balance, totals per type and a cash count.
''' </summary>
Public Class CashBookForm
    Inherits ScreenForm
    Implements IRefreshable

    Private lblInHand As Label
    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly txtCounted As TextBox
    Private ReadOnly lblDiff As Label

    Private ReadOnly dtpEntry As DateTimePicker
    Private ReadOnly cboDirection As ComboBox
    Private ReadOnly cboHead As ComboBox
    Private ReadOnly txtAmount As TextBox
    Private ReadOnly txtRemarks As TextBox

    Private ReadOnly gridBook As New DataGridView()
    Private ReadOnly gridSummary As New DataGridView()
    Private ReadOnly lblTotals As Label

    Private book As DataTable
    Private opening, totalIn, totalOut As Decimal

    Private ReadOnly Property CashInHand As Decimal
        Get
            Return opening + totalIn - totalOut
        End Get
    End Property

    Public Sub New()
        Text = "Cash Book"
        Dim t As Label = Nothing
        Dim header = Ui.HeaderBar("Cash Book", t, lblInHand)
        header.BackColor = Theme.TileTeal

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 118}
        ' Row 1: period, print, cash count
        Ui.Lbl(p, "From", 10, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(10, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtFrom)
        Ui.Lbl(p, "To", 130, 6)
        dtTo = New DateTimePicker With {.Location = New Point(130, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtTo)
        Dim btnShow = Ui.Btn(p, "Show", 250, 22, 65)
        Dim btnToday = Ui.Btn(p, "Today", 320, 22, 65)
        Dim btnPrint = Ui.Btn(p, "Print", 390, 22, 65)
        Dim lblCounted = Ui.Lbl(p, "Cash counted in drawer", 480, 6)
        txtCounted = Ui.NumTxt(p, 480, 24, 120)
        lblDiff = Ui.Lbl(p, "", 610, 27, bold:=True)
        BindButton(Keys.F5, btnShow)
        BindButton(Keys.Control Or Keys.T, btnToday)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        ' the buttons grew: keep the cash count after them
        Dim shift = btnPrint.Right + 20 - lblCounted.Left
        For Each c As Control In New Control() {lblCounted, txtCounted, lblDiff}
            c.Left += shift
        Next

        ' Row 2: manual entry
        Ui.Lbl(p, "Entry date", 10, 58)
        dtpEntry = New DateTimePicker With {.Location = New Point(10, 76), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                            .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtpEntry)
        Ui.Lbl(p, "Type", 130, 58)
        cboDirection = Ui.Combo(p, 130, 76, 120, dropDownList:=True)
        cboDirection.Items.AddRange(New Object() {"EXPENSE (OUT)", "CASH IN"})
        Dim lblHead = Ui.Lbl(p, "Head", 260, 58)
        cboHead = Ui.Combo(p, 260, 76, 170, dropDownList:=False)
        Dim lblAmount = Ui.Lbl(p, "Amount", 440, 58, bold:=True)
        txtAmount = Ui.NumTxt(p, 440, 76, 100)
        Ui.Lbl(p, "Remarks", 550, 58)
        txtRemarks = Ui.Txt(p, 550, 76, 230)
        Dim btnSave = Ui.Btn(p, "Save Entry", 790, 74, 85)
        btnSave.Font = Theme.UiBold
        Dim btnDelete = Ui.Btn(p, "Delete Entry", 880, 74, 95)
        btnDelete.ForeColor = Theme.ReturnRed
        BindButton(Keys.Control Or Keys.S, btnSave)
        BindField(Keys.F6, cboHead, lblHead)
        BindField(Keys.Alt Or Keys.A, txtAmount, lblAmount)

        For Each g In {gridBook, gridSummary}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.Margin = New Padding(0)
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        Next
        AddHandler gridBook.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(gridBook)
                If gridBook.Columns.Contains("Details") Then gridBook.Columns("Details").FillWeight = 230
                If gridBook.Columns.Contains("Balance") Then gridBook.Columns("Balance").DefaultCellStyle.Font = Theme.UiBold
            End Sub
        AddHandler gridSummary.DataBindingComplete, Sub() Ui.AutoFormatColumns(gridSummary)
        AddHandler gridBook.CellFormatting, AddressOf ColourRow

        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 2, .RowCount = 1}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 70))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 30))
        layout.Controls.Add(gridBook, 0, 0)
        layout.Controls.Add(gridSummary, 1, 0)

        lblTotals = New Label With {.Dock = DockStyle.Bottom, .Height = 48, .Font = Theme.UiBold,
                                    .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(layout)
        Controls.Add(lblTotals)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() LoadBook()
        AddHandler btnToday.Click,
            Sub()
                dtFrom.Value = Date.Today
                dtTo.Value = Date.Today
                LoadBook()
            End Sub
        AddHandler btnPrint.Click, Sub() PrintBook()
        AddHandler btnSave.Click, Sub() SaveEntry()
        AddHandler btnDelete.Click, Sub() DeleteEntry()
        AddHandler txtCounted.TextChanged, Sub() ShowDifference()
        AddHandler cboDirection.SelectedIndexChanged, Sub() LoadHeads()

        Try
            cboDirection.SelectedIndex = 0
            LoadBook()
        Catch ex As Exception
            Ui.Fail("Could not load the cash book: " & ex.Message)
        End Try
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = Keys.Enter Then
            Dim c = ActiveControl
            Dim combo = TryCast(c, ComboBox)
            If c IsNot Nothing AndAlso Not TypeOf c Is Button AndAlso c IsNot gridBook AndAlso c IsNot gridSummary AndAlso
               Not (combo IsNot Nothing AndAlso combo.DroppedDown) Then
                If c Is txtRemarks Then
                    SaveEntry()
                Else
                    SelectNextControl(c, True, True, True, True)
                End If
                Return True
            End If
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadBook()
    End Sub

    ''' <summary>Shows a period (Admin Dashboard → CASH card).</summary>
    Public Sub ShowPeriod(fromDate As Date, toDate As Date)
        dtFrom.Value = fromDate
        dtTo.Value = toDate
        LoadBook()
    End Sub

    Private Sub LoadHeads()
        Dim keep = cboHead.Text
        Dim heads = Db.CashHeads()
        Dim isIn = cboDirection.SelectedIndex = 1
        ' Put the heads that fit the direction first.
        Dim inHeads = {"Opening Cash", "Owner Investment", "Bank Withdrawal"}
        Dim ordered = heads.OrderBy(Function(h) If(inHeads.Contains(h) = isIn, 0, 1)).ToList()
        cboHead.Items.Clear()
        cboHead.Items.AddRange(ordered.Cast(Of Object)().ToArray())
        cboHead.Text = keep
    End Sub

    Private Sub LoadBook()
        If dtFrom.Value.Date > dtTo.Value.Date Then
            Ui.Warn("""From"" date is after ""To"" date.")
            Return
        End If
        Try
            Dim rows = Db.CashBook(dtFrom.Value.Date, dtTo.Value.Date, opening)

            book = New DataTable()
            book.Columns.Add("Date", GetType(Date))
            book.Columns.Add("Type", GetType(String))
            book.Columns.Add("No", GetType(String))
            book.Columns.Add("Details", GetType(String))
            book.Columns.Add("Cash In", GetType(Decimal))
            book.Columns.Add("Cash Out", GetType(Decimal))
            book.Columns.Add("Balance", GetType(Decimal))

            Dim running = opening
            totalIn = 0D
            totalOut = 0D
            book.Rows.Add(dtFrom.Value.Date, "OPENING", "", "Cash left in the drawer from before (brought forward automatically)",
                          DBNull.Value, DBNull.Value, running)
            For Each r As DataRow In rows.Rows
                Dim cin = CDec(r("CashIn")), cout = CDec(r("CashOut"))
                running += cin - cout
                totalIn += cin
                totalOut += cout
                book.Rows.Add(r("TxnDate"), r("TxnType"), r("DocNo").ToString(), r("Details"),
                              If(cin = 0, CObj(DBNull.Value), cin), If(cout = 0, CObj(DBNull.Value), cout), running)
            Next
            gridBook.DataSource = book
            gridSummary.DataSource = Db.CashSummary(dtFrom.Value.Date, dtTo.Value.Date)

            Dim nonCash = Db.NonCashTotals(dtFrom.Value.Date, dtTo.Value.Date)
            lblTotals.Text = $"Opening: {Ui.Money(opening)}     Cash In: {Ui.Money(totalIn)}     Cash Out: {Ui.Money(totalOut)}     " &
                             $"Closing (cash in hand): {Ui.Money(CashInHand)}" & vbCrLf &
                             $"Not in cash book — bank / cheque / online:  received {Ui.Money(nonCash.Received)},  paid {Ui.Money(nonCash.Paid)}"
            lblInHand.Text = $"Cash in hand: {Ui.Money(CashInHand)}"
            LoadHeads()
            ShowDifference()
        Catch ex As Exception
            Ui.Fail("Could not load the cash book: " & ex.Message)
        End Try
    End Sub

    Private Sub ShowDifference()
        If txtCounted.Text.Trim() = "" Then
            lblDiff.Text = ""
            Return
        End If
        Dim diff = Ui.ToDec(txtCounted) - CashInHand
        If diff = 0 Then
            lblDiff.Text = "Cash matches ✓"
            lblDiff.ForeColor = Theme.HeaderGreen
        Else
            lblDiff.Text = If(diff < 0, $"SHORT by {Ui.Money(-diff)}", $"EXCESS of {Ui.Money(diff)}")
            lblDiff.ForeColor = Theme.MoneyRed
        End If
    End Sub

    Private Sub ColourRow(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse Not gridBook.Columns.Contains("Type") Then Return
        Dim typ = TryCast(gridBook.Rows(e.RowIndex).Cells("Type").Value, String)
        If typ = "OPENING" Then
            e.CellStyle.Font = Theme.UiBold
        ElseIf gridBook.Columns(e.ColumnIndex).Name = "Cash Out" Then
            e.CellStyle.ForeColor = Theme.MoneyRed
        ElseIf gridBook.Columns(e.ColumnIndex).Name = "Cash In" Then
            e.CellStyle.ForeColor = Theme.HeaderGreen
        End If
    End Sub

    Private Sub SaveEntry()
        Dim head = cboHead.Text.Trim()
        Dim amount = Ui.ToDec(txtAmount)
        If head = "" Then
            Ui.Warn("Choose or type a head (e.g. Electricity, Salary, Opening Cash).")
            cboHead.Focus()
            Return
        End If
        If amount <= 0 Then
            Ui.Warn("Enter the amount.")
            txtAmount.Focus()
            Return
        End If
        Dim isIn = cboDirection.SelectedIndex = 1
        ' Yesterday's cash is carried forward by itself: typing it again every morning would count it twice.
        If isIn AndAlso String.Equals(head, "Opening Cash", StringComparison.OrdinalIgnoreCase) AndAlso opening <> 0 AndAlso
           Not Ui.Confirm($"The cash left from before ({Ui.Money(opening)}) is already brought forward automatically." & vbCrLf &
                          "Add ""Opening Cash"" only for new money put in the drawer (e.g. the very first day)." & vbCrLf & vbCrLf &
                          "Save this entry anyway?") Then Return
        If Not isIn AndAlso amount > CashInHand AndAlso
           Not Ui.Confirm($"This expense ({Ui.Money(amount)}) is more than the cash in hand ({Ui.Money(CashInHand)}). Save anyway?") Then
            Return
        End If
        Try
            Db.SaveCashEntry(dtpEntry.Value.Date, isIn, head, amount, txtRemarks.Text)
            txtAmount.Text = ""
            txtRemarks.Text = ""
            LoadBook()
            txtAmount.Focus()
        Catch ex As Exception
            Ui.Fail("Could not save the entry: " & ex.Message)
        End Try
    End Sub

    Private Sub DeleteEntry()
        Dim row = gridBook.CurrentRow
        Dim typ = If(row Is Nothing, Nothing, TryCast(row.Cells("Type").Value, String))
        If typ <> "EXPENSE" AndAlso typ <> "CASH IN" AndAlso typ <> "CASH TRANSFER" Then
            Ui.Info("Only manual entries (EXPENSE / CASH IN / CASH TRANSFER) can be deleted here." & vbCrLf &
                    "Sales, receipts, purchases and payments are changed from their own screens.")
            Return
        End If
        Dim no = CInt(row.Cells("No").Value)
        Dim amountCell = row.Cells(If(typ = "CASH IN", "Cash In", "Cash Out")).Value
        If Not Ui.Confirm($"Delete {typ.ToLowerInvariant()} entry {no}: {row.Cells("Details").Value}, {Ui.Money(CDec(amountCell))}?") Then Return
        Try
            Db.DeleteCashEntry(no)
            LoadBook()
        Catch ex As Exception
            Ui.Fail("Could not delete: " & ex.Message)
        End Try
    End Sub

    ''' <summary>A4: the full cash book. Thermal: a day-close summary slip.</summary>
    Private Sub PrintBook()
        If book Is Nothing Then Return
        Dim d As New PrintDoc With {.Title = "CASH BOOK"}
        d.Info("Period", If(dtFrom.Value.Date = dtTo.Value.Date, dtFrom.Value.ToString("dd-MM-yyyy"),
                                                                  $"{dtFrom.Value:dd-MM-yyyy} to {dtTo.Value:dd-MM-yyyy}"))
        d.Columns.AddRange({
            New PrintColumn("Date", 10), New PrintColumn("Type", 14), New PrintColumn("No", 5, True),
            New PrintColumn("Details", 30), New PrintColumn("Cash In", 12, True), New PrintColumn("Cash Out", 12, True),
            New PrintColumn("Balance", 13, True)})
        For Each r As DataRow In book.Rows
            d.Rows.Add({CDate(r("Date")).ToString("dd-MM-yyyy"), CStr(r("Type")), CStr(r("No")), CStr(r("Details")),
                        If(r.IsNull("Cash In"), "", Ui.Money(CDec(r("Cash In")))),
                        If(r.IsNull("Cash Out"), "", Ui.Money(CDec(r("Cash Out")))), Ui.Money(CDec(r("Balance")))})
        Next
        ' Slip: one line per type
        For Each r As DataRow In CType(gridSummary.DataSource, DataTable).Rows
            Dim cin = CDec(r("Cash In")), cout = CDec(r("Cash Out"))
            d.ThermalLine(CStr(r("Type")), If(cin <> 0, "+" & Ui.Money(cin), "-" & Ui.Money(cout)))
        Next
        d.Total("Opening", Ui.Money(opening))
        d.Total("Cash In", Ui.Money(totalIn))
        d.Total("Cash Out", Ui.Money(totalOut))
        d.Total("CASH IN HAND", Ui.Money(CashInHand), bold:=True)
        If txtCounted.Text.Trim() <> "" Then
            d.Total("Counted", Ui.Money(Ui.ToDec(txtCounted)))
            d.Total("Difference", Ui.Money(Ui.ToDec(txtCounted) - CashInHand), bold:=True)
        End If
        DocPrinter.Print(d, Me)
    End Sub

End Class
