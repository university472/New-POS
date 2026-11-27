Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Promises by customers to pay a due amount by a date.
''' Entry mode (default): record a promise for an account and see that account's promises.
''' History mode: all promises, with due-today / overdue filters, received-since amounts and Kept / Broken / Cancel.
''' </summary>
Public Class PromiseForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly historyMode As Boolean

    Private ReadOnly cboAccount As ComboBox
    Private ReadOnly txtBalance As TextBox
    Private ReadOnly txtAmount As TextBox
    Private ReadOnly dtpPromise As DateTimePicker
    Private ReadOnly dtpDue As DateTimePicker
    Private ReadOnly txtRemarks As TextBox

    Private ReadOnly cboShow As ComboBox
    Private ReadOnly txtSearch As TextBox
    ''' <summary>Entry: find the customer by a bill number. History: show the promises of a bill (and its customer).</summary>
    Private ReadOnly txtBill As TextBox
    Private ReadOnly lblBillInfo As Label
    ''' <summary>Entry: the bill the promise is for (from Bill No.), saved with the promise.</summary>
    Private promiseBill As Integer?
    Private promiseBillCustomer As String = ""
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblSummary As Label
    Private customers As New List(Of CustomerInfo)()
    Private data As DataTable

    Public Sub New(Optional historyMode As Boolean = False)
        Me.historyMode = historyMode
        Text = If(historyMode, "Promise History", "Promise Entry")
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar(Text, t, r)
        header.BackColor = Theme.TileGold
        r.Text = "Promises by customers to pay their balance"

        If Not historyMode Then
            Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 112}
            Dim lblCustomer = Ui.Lbl(p, "Customer (name or part of it)", 10, 6)
            cboAccount = Ui.Combo(p, 10, 24, 360, dropDownList:=False)
            Ui.Lbl(p, "Balance due", 380, 6, Theme.MoneyRed)
            txtBalance = Ui.NumTxt(p, 380, 24, 120, isReadOnly:=True)
            txtBalance.ForeColor = Theme.MoneyRed
            txtBalance.Font = Theme.UiBold
            Dim lblBill = Ui.Lbl(p, "or Bill No.", 510, 6, bold:=True)
            txtBill = Ui.Txt(p, 510, 24, 80)
            Ui.NumericOnly(txtBill)
            txtBill.TextAlign = HorizontalAlignment.Center
            lblBillInfo = Ui.Lbl(p, "", 600, 27, Theme.GroupText)
            BindField(Keys.F5, cboAccount, lblCustomer)
            BindField(Keys.F6, txtBill, lblBill)
            Ui.Lbl(p, "Promised amount", 10, 56, bold:=True)
            txtAmount = Ui.NumTxt(p, 10, 74, 120)
            txtAmount.Font = Theme.UiBold
            Ui.Lbl(p, "Promised on", 140, 56)
            dtpPromise = New DateTimePicker With {.Location = New Point(140, 74), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                                  .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
            Ui.Add(p, dtpPromise)
            Ui.Lbl(p, "Will pay by", 260, 56, bold:=True)
            dtpDue = New DateTimePicker With {.Location = New Point(260, 74), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                              .CustomFormat = "dd-MM-yyyy", .Value = Date.Today.AddDays(7)}
            Ui.Add(p, dtpDue)
            Ui.Lbl(p, "Remarks", 380, 56)
            txtRemarks = Ui.Txt(p, 380, 74, 300)
            Dim btnSave = Ui.Btn(p, "Save Promise", 690, 72, 100)
            BindButton(Keys.Control Or Keys.S, btnSave)
            Controls.Add(p)
            p.TabIndex = 0
            AddHandler btnSave.Click, Sub() SavePromise()
            AddHandler cboAccount.SelectionChangeCommitted, Sub() BeginInvoke(New MethodInvoker(AddressOf AccountChanged))
            AddHandler cboAccount.Leave, Sub() FindAccountByText()
        End If

        Dim filter As New Panel With {.Dock = DockStyle.Top, .Height = 36}
        Ui.Lbl(filter, "Show", 10, 9)
        cboShow = Ui.Combo(filter, 50, 6, 120, dropDownList:=True)
        cboShow.Items.AddRange(New Object() {"Open", "Due today", "Overdue", "Kept", "Broken", "Cancelled", "All"})
        cboShow.SelectedIndex = If(historyMode, 0, 6)
        Dim bx = 185
        If historyMode Then
            Dim lblSearch = Ui.Lbl(filter, "Customer / mobile", 185, 9)
            txtSearch = Ui.Txt(filter, 330, 6, 160)
            Dim lblFindBill = Ui.Lbl(filter, "Bill No.", 500, 9)
            txtBill = Ui.Txt(filter, 580, 6, 70)
            Ui.NumericOnly(txtBill)
            txtBill.TextAlign = HorizontalAlignment.Center
            BindField(Keys.F5, txtSearch, lblSearch)
            BindField(Keys.F6, txtBill, lblFindBill)
            bx = 662
        Else
            txtSearch = New TextBox() ' not shown: the entry screen lists the chosen customer's promises
        End If
        Dim btnKept = Ui.Btn(filter, "Mark Kept", bx, 4, 85)
        Dim btnBroken = Ui.Btn(filter, "Mark Broken", bx + 90, 4, 95)
        Dim btnCancel = Ui.Btn(filter, "Cancel Promise", bx + 190, 4, 105)
        Dim btnPrint = Ui.Btn(filter, "Print", bx + 300, 4, 60)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        btnBroken.ForeColor = Theme.MoneyRed

        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        AddHandler grid.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(grid)
                If grid.Columns.Contains("Closed On") Then grid.Columns("Closed On").DefaultCellStyle.Format = "dd-MM-yyyy"
                If grid.Columns.Contains("No") Then grid.Columns("No").FillWeight = 40
                If grid.Columns.Contains("Days Late") Then grid.Columns("Days Late").FillWeight = 55
                If grid.Columns.Contains("Account") Then grid.Columns("Account").FillWeight = 160
            End Sub
        AddHandler grid.CellFormatting, AddressOf ColourRow

        lblSummary = New Label With {.Dock = DockStyle.Bottom, .Height = 28, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(grid)
        Controls.Add(lblSummary)
        Controls.Add(filter)
        filter.BringToFront()
        grid.BringToFront()
        Controls.Add(header)
        header.SendToBack()

        AddHandler cboShow.SelectionChangeCommitted, Sub() LoadPromises()
        AddHandler txtSearch.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode = Keys.Enter Then
                    LoadPromises()
                    e.SuppressKeyPress = True
                End If
            End Sub
        AddHandler txtBill.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode <> Keys.Enter Then Return
                e.SuppressKeyPress = True
                If historyMode Then LoadPromises() Else FindByBill()
            End Sub
        AddHandler btnKept.Click, Sub() SetStatus("KEPT")
        AddHandler btnBroken.Click, Sub() SetStatus("BROKEN")
        AddHandler btnCancel.Click, Sub() SetStatus("CANCELLED")
        AddHandler btnPrint.Click, Sub() PrintList()

        RefreshData()
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If Not historyMode Then
            If keyData = (Keys.Control Or Keys.S) Then
                SavePromise()
                Return True
            End If
            If keyData = Keys.Enter Then
                Dim c = ActiveControl
                Dim combo = TryCast(c, ComboBox)
                If c IsNot Nothing AndAlso Not TypeOf c Is Button AndAlso c IsNot grid AndAlso
                   Not (combo IsNot Nothing AndAlso combo.DroppedDown) AndAlso c IsNot txtSearch Then
                    If c Is txtRemarks Then
                        SavePromise()
                    ElseIf c Is txtBill Then
                        FindByBill()
                    Else
                        SelectNextControl(c, True, True, True, True)
                    End If
                    Return True
                End If
            End If
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            If Not historyMode Then
                customers = Db.LoadCustomers()
                Dim keep = cboAccount.Text
                cboAccount.BeginUpdate()
                cboAccount.Items.Clear()
                cboAccount.Items.AddRange(customers.Cast(Of Object)().ToArray())
                cboAccount.EndUpdate()
                cboAccount.Text = keep
                AccountChanged()
            Else
                LoadPromises()
            End If
        Catch ex As Exception
            Ui.Fail("Could not load promises: " & ex.Message)
        End Try
    End Sub

    Private Function SelectedAccount() As CustomerInfo
        If historyMode Then Return Nothing
        Dim t = cboAccount.Text.Trim()
        Return customers.FirstOrDefault(Function(x) String.Equals(x.Title, t, StringComparison.OrdinalIgnoreCase))
    End Function

    ''' <summary>
    ''' Leaving the customer box: part of a name (or a mobile number) is enough. One match is chosen; several matches
    ''' open the list with only those names.
    ''' </summary>
    Private Sub FindAccountByText()
        Dim text = cboAccount.Text.Trim()
        ' A bill found by number belongs to its own customer: choosing someone else drops it
        If promiseBill.HasValue AndAlso Not String.Equals(text, promiseBillCustomer, StringComparison.OrdinalIgnoreCase) Then
            promiseBill = Nothing
            txtBill.Text = ""
            lblBillInfo.Text = ""
        End If
        If text <> "" AndAlso SelectedAccount() Is Nothing Then
            Dim matches = customers.Where(Function(c) c.Title.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                                                      (c.Phone <> "" AndAlso c.Phone.Replace(" ", "").Contains(text.Replace(" ", "")))).ToList()
            If matches.Count = 1 Then
                cboAccount.Text = matches(0).Title
            ElseIf matches.Count > 1 Then
                cboAccount.BeginUpdate()
                cboAccount.Items.Clear()
                cboAccount.Items.AddRange(matches.Cast(Of Object)().ToArray())
                cboAccount.EndUpdate()
                cboAccount.Text = text
                BeginInvoke(New MethodInvoker(Sub()
                                                  cboAccount.Focus()
                                                  cboAccount.DroppedDown = True
                                              End Sub))
                lblSummary.Text = $"{matches.Count} customers match ""{text}"": choose one from the list."
                Return
            End If
        End If
        If cboAccount.Items.Count <> customers.Count Then
            ' back to the full list after a filtered choice
            Dim keep = cboAccount.Text
            cboAccount.BeginUpdate()
            cboAccount.Items.Clear()
            cboAccount.Items.AddRange(customers.Cast(Of Object)().ToArray())
            cboAccount.EndUpdate()
            cboAccount.Text = keep
        End If
        AccountChanged()
    End Sub

    ''' <summary>Bill No. + Enter: chooses the customer of that bill and links the promise to the bill.</summary>
    Private Sub FindByBill()
        Dim no As Integer
        promiseBill = Nothing
        If Not Integer.TryParse(txtBill.Text.Trim(), no) Then
            lblBillInfo.Text = ""
            Return
        End If
        Try
            Dim bill = Db.InvoiceCustomer(no)
            If Not bill.HasValue Then
                lblBillInfo.Text = $"There is no bill No. {no}."
                lblBillInfo.ForeColor = Theme.MoneyRed
                Return
            End If
            Dim b = bill.Value
            If Not b.AccountId.HasValue Then
                lblBillInfo.Text = $"Bill {no} ({b.SaleType}, {Ui.Money(b.Payable)}) has no customer account."
                lblBillInfo.ForeColor = Theme.MoneyRed
                Return
            End If
            Dim acc = customers.FirstOrDefault(Function(c) c.Id = b.AccountId.Value)
            If acc Is Nothing Then Return
            cboAccount.Text = acc.Title
            promiseBill = no
            promiseBillCustomer = acc.Title
            lblBillInfo.Text = $"Bill {no} of {b.InvoiceDate:dd-MM-yyyy}: {b.SaleType} {Ui.Money(b.Payable)}"
            lblBillInfo.ForeColor = If(b.SaleType = "CREDIT", Theme.HeaderGreen, Theme.MoneyRed)
            txtAmount.Text = ""
            AccountChanged()
            If b.SaleType = "CREDIT" Then txtAmount.Text = b.Payable.ToString("0.00")
            txtAmount.Focus()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Sub AccountChanged()
        Dim acc = SelectedAccount()
        Dim bal = If(acc Is Nothing, 0D, Db.CustomerBalance(acc.Id))
        txtBalance.Text = If(acc Is Nothing, "", Ui.Money(bal))
        If acc IsNot Nothing AndAlso txtAmount.Text.Trim() = "" AndAlso bal > 0 Then txtAmount.Text = bal.ToString("0.00")
        LoadPromises()
    End Sub

    Private Sub LoadPromises()
        Try
            Dim acc = SelectedAccount()
            If Not historyMode AndAlso acc Is Nothing Then
                grid.DataSource = Nothing
                lblSummary.Text = "Choose a customer to see their promises."
                Return
            End If
            Dim billNo As Integer
            If Not historyMode OrElse Not Integer.TryParse(txtBill.Text.Trim(), billNo) Then billNo = 0
            data = Db.PromiseList(CType(cboShow.SelectedIndex, Db.PromiseFilter), txtSearch.Text, If(acc Is Nothing, 0, acc.Id), billNo)
            grid.DataSource = data
            Dim total = If(data.Rows.Count = 0, 0D, CDec(data.Compute("SUM([Amount])", "")))
            Dim due = Db.PromisesDue()
            lblSummary.Text = $"Shown: {data.Rows.Count} promises, {Ui.Money(total)}     " &
                              $"Open and due today: {due.DueToday}     Overdue: {due.Overdue}"
        Catch ex As Exception
            Ui.Fail("Could not load promises: " & ex.Message)
        End Try
    End Sub

    ''' <summary>Overdue = red, due today = orange, paid in full since the promise = green hint, closed = grey.</summary>
    Private Sub ColourRow(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse Not grid.Columns.Contains("Status") Then Return
        Dim row = grid.Rows(e.RowIndex)
        Dim status = CStr(row.Cells("Status").Value)
        If status <> "OPEN" Then
            e.CellStyle.ForeColor = If(status = "KEPT", Theme.HeaderGreen, Color.Gray)
            Return
        End If
        Dim dueDate = CDate(row.Cells("Due Date").Value)
        If CDec(row.Cells("Received Since").Value) >= CDec(row.Cells("Amount").Value) Then
            e.CellStyle.BackColor = Color.FromArgb(215, 245, 215) ' paid: ready to mark kept
        ElseIf dueDate < Date.Today Then
            e.CellStyle.BackColor = Color.FromArgb(255, 215, 215)
            e.CellStyle.ForeColor = Theme.MoneyRed
        ElseIf dueDate = Date.Today Then
            e.CellStyle.BackColor = Color.FromArgb(255, 232, 190)
        End If
    End Sub

    Private Sub SavePromise()
        Dim acc = SelectedAccount()
        If acc Is Nothing Then
            Ui.Warn("Choose the customer account.")
            cboAccount.Focus()
            Return
        End If
        Dim amount = Ui.ToDec(txtAmount)
        If amount <= 0 Then
            Ui.Warn("Enter the promised amount.")
            txtAmount.Focus()
            Return
        End If
        If dtpDue.Value.Date < dtpPromise.Value.Date Then
            Ui.Warn("The ""will pay by"" date is before the promise date.")
            dtpDue.Focus()
            Return
        End If
        Try
            ' Bill No. is kept only while it belongs to the chosen customer
            Dim bill = promiseBill
            If bill.HasValue Then
                Dim b = Db.InvoiceCustomer(bill.Value)
                If Not b.HasValue OrElse Not b.Value.AccountId.HasValue OrElse b.Value.AccountId.Value <> acc.Id Then bill = Nothing
            End If
            Dim no = Db.SavePromise(acc.Id, amount, dtpPromise.Value.Date, dtpDue.Value.Date,
                                    If(txtRemarks.Text.Trim() = "" AndAlso bill.HasValue, $"Bill No. {bill.Value}", txtRemarks.Text), bill)
            Ui.Info($"Promise No. {no} saved: {acc.Title} will pay {Ui.Money(amount)} by {dtpDue.Value:dd-MM-yyyy}.")
            txtAmount.Text = ""
            txtRemarks.Text = ""
            txtBill.Text = ""
            lblBillInfo.Text = ""
            promiseBill = Nothing
            dtpDue.Value = Date.Today.AddDays(7)
            LoadPromises()
        Catch ex As Exception
            Ui.Fail("Could not save the promise: " & ex.Message)
        End Try
    End Sub

    Private Sub SetStatus(status As String)
        Dim row = grid.CurrentRow
        If row Is Nothing OrElse Not grid.Columns.Contains("No") Then
            Ui.Info("Select a promise.")
            Return
        End If
        If CStr(row.Cells("Status").Value) <> "OPEN" Then
            Ui.Info("This promise is already closed.")
            Return
        End If
        Dim no = CInt(row.Cells("No").Value)
        Dim hint = ""
        If status = "KEPT" AndAlso CDec(row.Cells("Received Since").Value) < CDec(row.Cells("Amount").Value) Then
            hint = vbCrLf & $"Note: only {Ui.Money(CDec(row.Cells("Received Since").Value))} has been received since the promise."
        End If
        If Not Ui.Confirm($"Mark promise {no} of {row.Cells("Account").Value} ({Ui.Money(CDec(row.Cells("Amount").Value))}) as {status}?{hint}") Then Return
        Try
            Db.SetPromiseStatus(no, status)
            LoadPromises()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Sub PrintList()
        If data Is Nothing OrElse data.Rows.Count = 0 Then
            Ui.Info("Nothing to print.")
            Return
        End If
        Dim d As New PrintDoc With {.Title = "PAYMENT PROMISES", .ForceA4 = True}
        d.Info("Showing", CStr(cboShow.SelectedItem))
        d.Info("Printed for", If(historyMode, If(txtSearch.Text.Trim() = "", "All customers", txtSearch.Text.Trim()), cboAccount.Text))
        d.Columns.AddRange({
            New PrintColumn("No", 4, True), New PrintColumn("Customer", 24), New PrintColumn("Amount", 11, True),
            New PrintColumn("Promised", 10), New PrintColumn("Due", 10), New PrintColumn("Late", 5, True),
            New PrintColumn("Received", 11, True), New PrintColumn("Status", 10)})
        For Each r As DataRow In data.Rows
            d.Rows.Add({CStr(r("No")), CStr(r("Account")), Ui.Money(CDec(r("Amount"))),
                        CDate(r("Promised On")).ToString("dd-MM-yyyy"), CDate(r("Due Date")).ToString("dd-MM-yyyy"),
                        If(CInt(r("Days Late")) = 0, "", CStr(r("Days Late"))), Ui.Money(CDec(r("Received Since"))), CStr(r("Status"))})
        Next
        d.Total("Promises", data.Rows.Count.ToString())
        d.Total("Total Amount", Ui.Money(CDec(data.Compute("SUM([Amount])", ""))), bold:=True)
        DocPrinter.Print(d, Me)
    End Sub

End Class
