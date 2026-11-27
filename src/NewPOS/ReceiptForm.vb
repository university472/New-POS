Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Money received from a customer (Receipts) or, with forSupplier = True, money paid to a supplier (Supplier Payments).
''' Both reduce the account balance.
''' Keyboard: Enter = next field, Ctrl+S = save, Ctrl+P = reprint the selected entry.
''' </summary>
Public Class ReceiptForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly forSupplier As Boolean
    Private ReadOnly noCol As String

    Private lblNo As Label
    Private lblHeaderDate As Label

    Private ReadOnly dtpDate As DateTimePicker
    Private ReadOnly cboAccount As ComboBox
    Private ReadOnly txtBalance As TextBox
    Private ReadOnly txtAmount As TextBox
    Private ReadOnly cboMode As ComboBox
    Private ReadOnly txtRefNo As TextBox
    Private ReadOnly txtRemarks As TextBox
    Private ReadOnly lblAfter As Label
    Private ReadOnly btnSave As Button
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblSummary As Label

    Private parties As New List(Of CustomerInfo)()
    Private balance As Decimal

    Public Sub New(Optional forSupplier As Boolean = False)
        Me.forSupplier = forSupplier
        noCol = If(forSupplier, "Payment No", "Receipt No")
        Text = If(forSupplier, "Supplier Payments", "Receipts")
        Dim header = Ui.HeaderBar(Text, lblNo, lblHeaderDate)
        header.BackColor = If(forSupplier, Theme.PurchaseBrown, Theme.ReceiptBlue)

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 128}
        Ui.Lbl(p, "Date", 10, 6)
        dtpDate = New DateTimePicker With {.Location = New Point(10, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                           .CustomFormat = "dd-MM-yyyy"}
        Ui.Add(p, dtpDate)
        Dim lblParty = Ui.Lbl(p, If(forSupplier, "Paid to (Supplier)", "Received from (Title of A/C)"), 130, 6)
        cboAccount = Ui.Combo(p, 130, 24, 360, dropDownList:=False)
        Ui.Lbl(p, If(forSupplier, "Balance Payable", "Current Balance"), 500, 6, Theme.MoneyRed)
        txtBalance = Ui.NumTxt(p, 500, 24, 130, isReadOnly:=True)
        txtBalance.ForeColor = Theme.MoneyRed
        txtBalance.Font = Theme.UiBold

        Dim lblAmount = Ui.Lbl(p, "Amount", 10, 58, bold:=True)
        txtAmount = Ui.NumTxt(p, 10, 76, 110)
        txtAmount.Font = Theme.UiBold
        Ui.Lbl(p, "Mode", 130, 58)
        cboMode = Ui.Combo(p, 130, 76, 95, dropDownList:=True)
        cboMode.Items.AddRange(New Object() {"CASH", "BANK", "CHEQUE", "ONLINE"})
        Ui.Lbl(p, "Cheque / Ref No.", 235, 58)
        txtRefNo = Ui.Txt(p, 235, 76, 120)
        Ui.Lbl(p, "Remarks", 365, 58)
        txtRemarks = Ui.Txt(p, 365, 76, 265)
        btnSave = Ui.Btn(p, "Save", 640, 74, 75)
        Dim btnClear = Ui.Btn(p, "Clear", 720, 74, 70)
        lblAfter = Ui.Lbl(p, "", 10, 104, Theme.MoneyBlue, bold:=True)

        Dim caption As New Label With {
            .Text = $"  {If(forSupplier, "Payments", "Receipts")} (selected account, or all accounts when none is chosen)",
            .Dock = DockStyle.Top, .Height = 24, .Font = Theme.UiBold, .ForeColor = Theme.GroupText,
            .TextAlign = ContentAlignment.MiddleLeft}

        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        AddHandler grid.DataBindingComplete, Sub() Ui.AutoFormatColumns(grid)

        Dim bar As New Panel With {.Dock = DockStyle.Bottom, .Height = 40}
        Dim btnPrint = Ui.Btn(bar, "Print Selected", 10, 7, 110)
        Dim btnClose = Ui.Btn(bar, "Close", 125, 7, 80)
        lblSummary = New Label With {.Dock = DockStyle.Right, .Width = 450, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}
        bar.Controls.Add(lblSummary)

        btnSave.Font = Theme.UiBold
        BindButton(Keys.Control Or Keys.S, btnSave)
        BindButton(Keys.Control Or Keys.N, btnClear)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        BindButton(Keys.Control Or Keys.W, btnClose)
        BindField(Keys.F5, cboAccount, lblParty)
        BindField(Keys.F6, txtAmount, lblAmount)

        Controls.Add(grid)
        Controls.Add(bar)
        Controls.Add(caption)
        Controls.Add(p)
        Controls.Add(header)
        p.TabIndex = 0

        AddHandler cboAccount.SelectionChangeCommitted, Sub() BeginInvoke(New MethodInvoker(AddressOf AccountChanged))
        AddHandler cboAccount.Leave, Sub() AccountChanged()
        AddHandler txtAmount.TextChanged, Sub() ShowBalanceAfter()
        AddHandler dtpDate.ValueChanged, Sub() lblHeaderDate.Text = dtpDate.Value.ToString("dd-MMM-yyyy, dddd")
        AddHandler btnSave.Click, Sub() SaveVoucher()
        AddHandler btnClear.Click, Sub() ClearForm()
        AddHandler btnPrint.Click, Sub() PrintSelected()
        AddHandler btnClose.Click, Sub() Close()

        Try
            LoadAccounts()
            ClearForm()
        Catch ex As Exception
            Ui.Fail($"Could not load {Text.ToLowerInvariant()}: " & ex.Message)
        End Try
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.Enter
                Dim c = ActiveControl
                Dim combo = TryCast(c, ComboBox)
                If c IsNot Nothing AndAlso Not TypeOf c Is Button AndAlso c IsNot grid AndAlso
                   Not (combo IsNot Nothing AndAlso combo.DroppedDown) Then
                    If c Is txtRemarks Then
                        btnSave.Focus()
                    Else
                        SelectNextControl(c, True, True, True, True)
                    End If
                    Return True
                End If
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            LoadAccounts()
            AccountChanged()
            lblNo.Text = NumberCaption()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Function NumberCaption() As String
        Return $"{noCol}. {Db.NextVoucherNo(forSupplier)}"
    End Function

    Private Sub LoadAccounts()
        parties = Db.LoadParties(forSupplier)
        Dim keep = cboAccount.Text
        cboAccount.BeginUpdate()
        cboAccount.Items.Clear()
        cboAccount.Items.AddRange(parties.Cast(Of Object)().ToArray())
        cboAccount.EndUpdate()
        cboAccount.Text = keep
    End Sub

    Private Function SelectedAccount() As CustomerInfo
        Dim t = cboAccount.Text.Trim()
        Return parties.FirstOrDefault(Function(x) String.Equals(x.Title, t, StringComparison.OrdinalIgnoreCase))
    End Function

    Private Sub AccountChanged()
        Dim acc = SelectedAccount()
        balance = If(acc Is Nothing, 0D, Db.PartyBalance(forSupplier, acc.Id))
        txtBalance.Text = If(acc Is Nothing, "", Ui.Money(balance))
        ShowBalanceAfter()
        LoadList(acc)
    End Sub

    Private Sub ShowBalanceAfter()
        If SelectedAccount() Is Nothing OrElse Ui.ToDec(txtAmount) <= 0 Then
            lblAfter.Text = ""
        Else
            lblAfter.Text = $"Balance after this {If(forSupplier, "payment", "receipt")}: {Ui.Money(balance - Ui.ToDec(txtAmount))}"
        End If
    End Sub

    Private Sub LoadList(acc As CustomerInfo)
        Dim dt = Db.VoucherList(forSupplier, If(acc Is Nothing, 0, acc.Id))
        grid.DataSource = dt
        Dim total = If(dt.Rows.Count = 0, 0D, CDec(dt.Compute("SUM([Amount])", "")))
        lblSummary.Text = $"{If(forSupplier, "Payments", "Receipts")}: {dt.Rows.Count}      Total: {Ui.Money(total)}"
    End Sub

    Private Sub SaveVoucher()
        Dim acc = SelectedAccount()
        If acc Is Nothing Then
            Ui.Warn(If(forSupplier, "Choose the supplier the money is paid to.", "Choose the customer account the money is received from."))
            cboAccount.Focus()
            Return
        End If
        Dim amount = Ui.ToDec(txtAmount)
        If amount <= 0 Then
            Ui.Warn("Enter the amount.")
            txtAmount.Focus()
            Return
        End If
        Dim mode = CStr(cboMode.SelectedItem)
        If (mode = "CHEQUE" OrElse mode = "BANK") AndAlso txtRefNo.Text.Trim() = "" AndAlso
           Not Ui.Confirm($"No cheque / reference number entered for a {mode} entry. Save anyway?") Then
            txtRefNo.Focus()
            Return
        End If
        If forSupplier AndAlso amount > balance AndAlso balance >= 0 AndAlso
           Not Ui.Confirm($"The payment ({Ui.Money(amount)}) is more than the balance payable ({Ui.Money(balance)}). Save anyway?") Then
            txtAmount.Focus()
            Return
        End If

        Dim before = balance
        Dim no As Integer
        Try
            no = Db.SaveVoucher(forSupplier, dtpDate.Value.Date, acc.Id, amount, mode, txtRefNo.Text, txtRemarks.Text)
        Catch ex As Exception
            Ui.Fail("Could not save: " & ex.Message)
            Return
        End Try

        Dim msg = $"{noCol}. {no} saved." & vbCrLf &
                  $"{acc.Title}: {Ui.Money(amount)} {If(forSupplier, "paid", "received")}, balance now {Ui.Money(before - amount)}."
        If PrintDocs.ShouldPrintAfterSave(msg) Then
            DocPrinter.Print(BuildPrint(no, dtpDate.Value.Date, acc.Title, mode, txtRefNo.Text, txtRemarks.Text, amount, before), Me)
        End If
        ClearForm(keepAccount:=True)
    End Sub

    Private Function BuildPrint(no As Integer, d As Date, account As String, mode As String, refNo As String,
                                remarks As String, amount As Decimal, before As Decimal?) As PrintDoc
        If forSupplier Then Return PrintDocs.ForSupplierPayment(no, d, account, mode, refNo, remarks, amount, before)
        Return PrintDocs.ForReceipt(no, d, account, mode, refNo, remarks, amount, before)
    End Function

    Private Sub PrintSelected()
        Dim row = grid.CurrentRow
        If row Is Nothing OrElse Not grid.Columns.Contains(noCol) Then
            Ui.Info("Select an entry to print.")
            Return
        End If
        DocPrinter.Print(BuildPrint(
            CInt(row.Cells(noCol).Value), CDate(row.Cells("Date").Value), CStr(row.Cells("Account").Value),
            CStr(row.Cells("Mode").Value), CStr(row.Cells("Ref No").Value), CStr(row.Cells("Remarks").Value),
            CDec(row.Cells("Amount").Value), Nothing), Me)
    End Sub

    Private Sub ClearForm(Optional keepAccount As Boolean = False)
        If Not keepAccount Then cboAccount.Text = ""
        dtpDate.Value = Date.Today
        txtAmount.Text = ""
        cboMode.SelectedIndex = 0
        txtRefNo.Text = ""
        txtRemarks.Text = ""
        lblNo.Text = NumberCaption()
        lblHeaderDate.Text = dtpDate.Value.ToString("dd-MMM-yyyy, dddd")
        AccountChanged()
        If IsHandleCreated Then
            Dim target As Control = If(keepAccount, CType(txtAmount, Control), cboAccount)
            BeginInvoke(New MethodInvoker(Sub() target.Focus()))
        End If
    End Sub

End Class
