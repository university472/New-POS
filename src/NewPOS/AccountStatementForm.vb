Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Customer ledger: opening balance, credit sales (debit), credit returns and receipts (credit), running balance.
''' </summary>
Public Class AccountStatementForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly forSupplier As Boolean
    Private ReadOnly cboAccount As ComboBox
    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblSummary As Label

    Private customers As New List(Of CustomerInfo)()
    Private current As DataTable
    Private currentAccount As CustomerInfo
    Private opening, debit, credit As Decimal

    Public Sub New(Optional forSupplier As Boolean = False)
        Me.forSupplier = forSupplier
        Text = If(forSupplier, "Supplier Statement", "A/C Statement")
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar(Text, t, r)
        header.BackColor = If(forSupplier, Theme.PurchaseBrown, Theme.ReceiptBlue)
        If forSupplier Then r.Text = "Credit = purchases on credit, Debit = payments"

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 58}
        Dim lblAccount = Ui.Lbl(p, If(forSupplier, "Supplier", "Title of A/C"), 10, 6)
        cboAccount = Ui.Combo(p, 10, 24, 360, dropDownList:=False)
        BindField(Keys.F5, cboAccount, lblAccount)
        Ui.Lbl(p, "From", 380, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(380, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = New Date(Date.Today.Year, Date.Today.Month, 1)}
        Ui.Add(p, dtFrom)
        Ui.Lbl(p, "To", 500, 6)
        dtTo = New DateTimePicker With {.Location = New Point(500, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtTo)
        Dim btnShow = Ui.Btn(p, "Show", 620, 22, 75)
        Dim btnPrint = Ui.Btn(p, "Print", 700, 22, 75)
        BindButton(Keys.Control Or Keys.P, btnPrint)

        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        AddHandler grid.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(grid)
                If grid.Columns.Contains("Balance") Then grid.Columns("Balance").DefaultCellStyle.Font = Theme.UiBold
                If grid.Columns.Contains("Details") Then grid.Columns("Details").FillWeight = 250
            End Sub

        lblSummary = New Label With {.Dock = DockStyle.Bottom, .Height = 30, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(grid)
        Controls.Add(lblSummary)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() ShowStatement()
        AddHandler btnPrint.Click, Sub() PrintStatement()
        AddHandler cboAccount.SelectionChangeCommitted, Sub() BeginInvoke(New MethodInvoker(AddressOf ShowStatement))
        AddHandler cboAccount.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode = Keys.Enter Then
                    ShowStatement()
                    e.SuppressKeyPress = True
                End If
            End Sub

        Try
            LoadAccounts()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            LoadAccounts()
            If currentAccount IsNot Nothing Then ShowStatement()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Sub LoadAccounts()
        customers = Db.LoadParties(forSupplier)
        Dim keep = cboAccount.Text
        cboAccount.BeginUpdate()
        cboAccount.Items.Clear()
        cboAccount.Items.AddRange(customers.Cast(Of Object)().ToArray())
        cboAccount.EndUpdate()
        cboAccount.Text = keep
    End Sub

    Private Sub ShowStatement()
        Dim title = cboAccount.Text.Trim()
        Dim acc = customers.FirstOrDefault(Function(x) String.Equals(x.Title, title, StringComparison.OrdinalIgnoreCase))
        If acc Is Nothing Then
            If title <> "" Then Ui.Warn($"Account ""{title}"" was not found.")
            Return
        End If
        If dtFrom.Value.Date > dtTo.Value.Date Then
            Ui.Warn("""From"" date is after ""To"" date.")
            Return
        End If

        Try
            Dim rows = If(forSupplier, Db.SupplierStatement(acc.Id, dtFrom.Value.Date, dtTo.Value.Date, opening),
                                         Db.AccountStatement(acc.Id, dtFrom.Value.Date, dtTo.Value.Date, opening))

            Dim dt As New DataTable()
            dt.Columns.Add("Date", GetType(Date))
            dt.Columns.Add("Type", GetType(String))
            dt.Columns.Add("No", GetType(String))
            dt.Columns.Add("Details", GetType(String))
            dt.Columns.Add("Debit", GetType(Decimal))
            dt.Columns.Add("Credit", GetType(Decimal))
            dt.Columns.Add("Balance", GetType(Decimal))

            Dim running = opening
            debit = 0D
            credit = 0D
            dt.Rows.Add(dtFrom.Value.Date, "OPENING", "", "Balance brought forward", DBNull.Value, DBNull.Value, running)
            For Each r As DataRow In rows.Rows
                Dim d = CDec(r("Debit")), c = CDec(r("Credit"))
                running += If(forSupplier, c - d, d - c) ' supplier: we owe more on credit
                debit += d
                credit += c
                dt.Rows.Add(r("TxnDate"), r("TxnType"), CStr(r("DocNo").ToString()), r("Details"),
                            If(d = 0, CObj(DBNull.Value), d), If(c = 0, CObj(DBNull.Value), c), running)
            Next

            current = dt
            currentAccount = acc
            grid.DataSource = dt
            lblSummary.Text = $"Opening: {Ui.Money(opening)}     Debit: {Ui.Money(debit)}     " &
                              $"Credit: {Ui.Money(credit)}     Closing Balance: {Ui.Money(running)}"
        Catch ex As Exception
            Ui.Fail("Could not load the statement: " & ex.Message)
        End Try
    End Sub

    Private Sub PrintStatement()
        If current Is Nothing OrElse currentAccount Is Nothing Then
            Ui.Info("Show a statement first.")
            Return
        End If
        Dim d As New PrintDoc With {.Title = If(forSupplier, "SUPPLIER STATEMENT", "ACCOUNT STATEMENT"), .ForceA4 = True}
        d.Info(If(forSupplier, "Supplier", "Account"), currentAccount.Title)
        d.Info("Period", $"{dtFrom.Value:dd-MM-yyyy} to {dtTo.Value:dd-MM-yyyy}")
        d.Columns.AddRange({
            New PrintColumn("Date", 10), New PrintColumn("Type", 9), New PrintColumn("No", 6, True),
            New PrintColumn("Details", 28), New PrintColumn("Debit", 12, True), New PrintColumn("Credit", 12, True),
            New PrintColumn("Balance", 13, True)})
        For Each r As DataRow In current.Rows
            d.Rows.Add({CDate(r("Date")).ToString("dd-MM-yyyy"), CStr(r("Type")), CStr(r("No")), CStr(r("Details")),
                        If(r.IsNull("Debit"), "", Ui.Money(CDec(r("Debit")))),
                        If(r.IsNull("Credit"), "", Ui.Money(CDec(r("Credit")))),
                        Ui.Money(CDec(r("Balance")))})
        Next
        Dim closing = CDec(current.Rows(current.Rows.Count - 1)("Balance"))
        d.Total("Opening Balance", Ui.Money(opening))
        d.Total("Total Debit", Ui.Money(debit))
        d.Total("Total Credit", Ui.Money(credit))
        d.Total("CLOSING BALANCE", Ui.Money(closing), bold:=True)
        DocPrinter.Print(d, Me)
    End Sub

End Class
