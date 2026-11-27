Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Issues numbered tokens (numbers restart every day) for customers who collect goods later,
''' prints the token slip, and tracks which tokens have been delivered.
''' </summary>
Public Class TokenForm
    Inherits ScreenForm
    Implements IRefreshable

    Private lblNext As Label
    Private ReadOnly txtCustomer As TextBox
    Private ReadOnly txtPhone As TextBox
    Private ReadOnly txtInvoice As TextBox
    Private ReadOnly chkReady As CheckBox
    Private ReadOnly dtpReady As DateTimePicker
    Private ReadOnly txtNotes As TextBox
    Private ReadOnly btnIssue As Button
    Private ReadOnly dtpDay As DateTimePicker
    Private ReadOnly chkPending As CheckBox
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblSummary As Label

    Public Sub New()
        Text = "Token Print"
        Dim t As Label = Nothing
        Dim header = Ui.HeaderBar("Token Print", t, lblNext)
        header.BackColor = Theme.TileTeal

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 112}
        Dim lblCustomer = Ui.Lbl(p, "Customer name", 10, 6)
        txtCustomer = Ui.Txt(p, 10, 24, 260)
        Ui.Lbl(p, "Phone", 280, 6)
        txtPhone = Ui.Txt(p, 280, 24, 130)
        Ui.Lbl(p, "Invoice No.", 420, 6)
        txtInvoice = Ui.Txt(p, 420, 24, 90)
        Ui.NumericOnly(txtInvoice)
        chkReady = New CheckBox With {.Text = "Ready by", .Location = New Point(520, 5), .AutoSize = True}
        Ui.Add(p, chkReady)
        dtpReady = New DateTimePicker With {.Location = New Point(520, 24), .Width = 120, .Format = DateTimePickerFormat.Custom,
                                            .CustomFormat = "dd-MM-yyyy", .Value = Date.Today.AddDays(1), .Enabled = False}
        Ui.Add(p, dtpReady)
        Ui.Lbl(p, "Notes (items, work to be done)", 10, 56)
        txtNotes = Ui.Txt(p, 10, 74, 630)
        btnIssue = Ui.Btn(p, "Issue && Print", 650, 70, 120)
        btnIssue.Height = 32
        btnIssue.Font = Theme.UiBold
        Dim btnClear = Ui.Btn(p, "Clear", 775, 72, 70)
        BindButton(Keys.Control Or Keys.S, btnIssue)
        BindButton(Keys.Control Or Keys.N, btnClear)
        BindField(Keys.F5, txtCustomer, lblCustomer)

        Dim filter As New Panel With {.Dock = DockStyle.Top, .Height = 36}
        Ui.Lbl(filter, "Tokens of", 10, 9)
        dtpDay = New DateTimePicker With {.Location = New Point(75, 6), .Width = 120, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(filter, dtpDay)
        chkPending = New CheckBox With {.Text = "Not delivered only", .Location = New Point(210, 8), .AutoSize = True}
        Ui.Add(filter, chkPending)
        Dim btnDelivered = Ui.Btn(filter, "Mark Delivered", 380, 4, 115)
        Dim btnReprint = Ui.Btn(filter, "Reprint", 500, 4, 80)

        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        AddHandler grid.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(grid)
                If grid.Columns.Contains("ID") Then grid.Columns("ID").Visible = False
                If grid.Columns.Contains("Token") Then
                    grid.Columns("Token").DefaultCellStyle.Font = New Font("Segoe UI", 11.0F, FontStyle.Bold)
                    grid.Columns("Token").FillWeight = 50
                End If
                If grid.Columns.Contains("Notes") Then grid.Columns("Notes").FillWeight = 200
                If grid.Columns.Contains("Delivered At") Then grid.Columns("Delivered At").DefaultCellStyle.Format = "hh:mm tt"
            End Sub
        AddHandler grid.CellFormatting,
            Sub(s As Object, e As DataGridViewCellFormattingEventArgs)
                If e.RowIndex >= 0 AndAlso grid.Columns.Contains("Status") AndAlso
                   String.Equals(TryCast(grid.Rows(e.RowIndex).Cells("Status").Value, String), "DELIVERED") Then
                    e.CellStyle.ForeColor = Color.Gray
                End If
            End Sub

        lblSummary = New Label With {.Dock = DockStyle.Bottom, .Height = 28, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(grid)
        Controls.Add(lblSummary)
        Controls.Add(filter)
        Controls.Add(p)
        Controls.Add(header)
        p.TabIndex = 0

        AddHandler chkReady.CheckedChanged, Sub() dtpReady.Enabled = chkReady.Checked
        AddHandler btnIssue.Click, Sub() IssueToken()
        AddHandler btnClear.Click, Sub() ClearEntry()
        AddHandler dtpDay.ValueChanged, Sub() LoadTokens()
        AddHandler chkPending.CheckedChanged, Sub() LoadTokens()
        AddHandler btnDelivered.Click, Sub() MarkDelivered()
        AddHandler btnReprint.Click, Sub() Reprint()
        AddHandler grid.CellDoubleClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex >= 0 Then MarkDelivered()
            End Sub

        RefreshData()
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = (Keys.Control Or Keys.S) OrElse keyData = (Keys.Control Or Keys.P) Then
            IssueToken()
            Return True
        End If
        If keyData = Keys.Enter Then
            Dim c = ActiveControl
            If c IsNot Nothing AndAlso Not TypeOf c Is Button AndAlso c IsNot grid Then
                If c Is txtNotes Then
                    IssueToken()
                Else
                    SelectNextControl(c, True, True, True, True)
                End If
                Return True
            End If
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            lblNext.Text = $"Next token today: {Db.NextTokenNo(Date.Today)}"
            LoadTokens()
        Catch ex As Exception
            Ui.Fail("Could not load tokens: " & ex.Message)
        End Try
    End Sub

    Private Sub LoadTokens()
        Try
            Dim dt = Db.TokenList(dtpDay.Value.Date, chkPending.Checked)
            grid.DataSource = dt
            Dim all = Db.TokenList(dtpDay.Value.Date, False)
            Dim pending = all.AsEnumerable().Count(Function(r) CStr(r("Status")) = "ISSUED")
            lblSummary.Text = $"Tokens: {all.Rows.Count}     Waiting: {pending}     Delivered: {all.Rows.Count - pending}"
        Catch ex As Exception
            Ui.Fail("Could not load tokens: " & ex.Message)
        End Try
    End Sub

    Private Sub IssueToken()
        If txtCustomer.Text.Trim() = "" AndAlso txtPhone.Text.Trim() = "" AndAlso txtInvoice.Text.Trim() = "" Then
            Ui.Warn("Enter at least the customer name, phone or invoice number.")
            txtCustomer.Focus()
            Return
        End If
        Dim inv As Integer? = Nothing
        Dim n As Integer
        If Integer.TryParse(txtInvoice.Text.Trim(), n) Then inv = n
        Dim ready As Date? = If(chkReady.Checked, dtpReady.Value.Date, New Date?())
        Try
            Dim no = Db.IssueToken(Date.Today, txtCustomer.Text, txtPhone.Text, inv, ready, txtNotes.Text)
            DocPrinter.Print(PrintDocs.ForToken(no, DateTime.Now, txtCustomer.Text.Trim(), txtPhone.Text.Trim(),
                                                txtInvoice.Text.Trim(), ready, txtNotes.Text.Trim()), Me)
            ClearEntry()
            dtpDay.Value = Date.Today
            RefreshData()
        Catch ex As Exception
            Ui.Fail("Could not issue the token: " & ex.Message)
        End Try
    End Sub

    Private Sub ClearEntry()
        txtCustomer.Text = ""
        txtPhone.Text = ""
        txtInvoice.Text = ""
        txtNotes.Text = ""
        chkReady.Checked = False
        txtCustomer.Focus()
    End Sub

    Private Sub MarkDelivered()
        Dim row = grid.CurrentRow
        If row Is Nothing Then Return
        If CStr(row.Cells("Status").Value) <> "ISSUED" Then
            Ui.Info("This token was already delivered.")
            Return
        End If
        If Not Ui.Confirm($"Token {row.Cells("Token").Value} ({row.Cells("Customer").Value}): goods delivered?") Then Return
        Db.MarkTokenDelivered(CInt(row.Cells("ID").Value))
        LoadTokens()
    End Sub

    Private Sub Reprint()
        Dim row = grid.CurrentRow
        If row Is Nothing Then
            Ui.Info("Select a token to reprint.")
            Return
        End If
        Dim ready = row.Cells("Ready By").Value
        Dim time = If(TypeOf row.Cells("Time").Value Is TimeSpan, CType(row.Cells("Time").Value, TimeSpan), TimeSpan.Zero)
        DocPrinter.Print(PrintDocs.ForToken(CInt(row.Cells("Token").Value), dtpDay.Value.Date.Add(time),
                                            CStr(row.Cells("Customer").Value), CStr(row.Cells("Phone").Value),
                                            CStr(row.Cells("Invoice").Value),
                                            If(ready Is Nothing OrElse ready Is DBNull.Value, New Date?(), CDate(ready)),
                                            CStr(row.Cells("Notes").Value)), Me)
    End Sub

End Class
