Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Credit sale: the customer's details. Only the name is needed (so the amount can be collected later); mobile,
''' address and the date the customer will pay by are optional. A pay-by date becomes a Promise when the bill is saved.
''' </summary>
Public Class CreditCustomerDialog
    Inherits Form

    Private ReadOnly cboName As ComboBox
    Private ReadOnly txtPhone As TextBox
    Private ReadOnly txtAddress As TextBox
    Private ReadOnly chkPayBy As CheckBox
    Private ReadOnly dtpPayBy As DateTimePicker
    Private ReadOnly lblBalance As Label
    Private ReadOnly customers As List(Of CustomerInfo)

    Public ReadOnly Property CustomerName As String
        Get
            Return cboName.Text.Trim()
        End Get
    End Property
    Public ReadOnly Property Phone As String
        Get
            Return txtPhone.Text.Trim()
        End Get
    End Property
    Public ReadOnly Property Address As String
        Get
            Return txtAddress.Text.Trim()
        End Get
    End Property
    Public ReadOnly Property PayBy As Date?
        Get
            Return If(chkPayBy.Checked, dtpPayBy.Value.Date, New Date?())
        End Get
    End Property

    Public Sub New(customers As List(Of CustomerInfo), name As String, phone As String, address As String, payBy As Date?)
        Me.customers = customers
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        BackColor = Theme.AppBack
        Text = "Credit customer details"
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        ClientSize = New Size(470, 262)
        KeyPreview = True

        Ui.Lbl(Me, "Only the name is needed. Mobile, address and pay-by date are optional.", 14, 10, Theme.GroupText)
        Ui.Lbl(Me, "Customer name *", 14, 40, bold:=True)
        cboName = Ui.Combo(Me, 140, 37, 310, dropDownList:=False)
        cboName.Items.AddRange(customers.Cast(Of Object)().ToArray())
        lblBalance = Ui.Lbl(Me, "", 140, 63, Theme.MoneyRed)
        Ui.Lbl(Me, "Mobile number", 14, 88)
        txtPhone = Ui.Txt(Me, 140, 85, 180)
        AddHandler txtPhone.KeyPress,
            Sub(s As Object, e As KeyPressEventArgs)
                If Not (Char.IsControl(e.KeyChar) OrElse Char.IsDigit(e.KeyChar) OrElse "+- ".Contains(e.KeyChar)) Then e.Handled = True
            End Sub
        Ui.Lbl(Me, "Address", 14, 120)
        txtAddress = Ui.Txt(Me, 140, 117, 310)
        chkPayBy = New CheckBox With {.Text = "Will pay by", .Location = New Point(14, 153), .AutoSize = True}
        Ui.Add(Me, chkPayBy)
        dtpPayBy = New DateTimePicker With {.Location = New Point(140, 150), .Width = 120, .Format = DateTimePickerFormat.Custom,
                                            .CustomFormat = "dd-MM-yyyy", .Value = Date.Today.AddDays(7), .Enabled = False}
        Ui.Add(Me, dtpPayBy)
        Ui.Lbl(Me, "(a Promise is made for this bill)", 268, 153, Theme.GroupText)
        AddHandler chkPayBy.CheckedChanged, Sub() dtpPayBy.Enabled = chkPayBy.Checked

        Dim btnOk = Ui.Btn(Me, "OK (Enter)", 230, 215, 105)
        Dim btnCancel = Ui.Btn(Me, "Cancel (Esc)", 345, 215, 105)
        btnCancel.DialogResult = DialogResult.Cancel
        CancelButton = btnCancel
        AddHandler btnOk.Click, Sub() Accept()

        cboName.Text = If(name, "")
        txtPhone.Text = If(phone, "")
        txtAddress.Text = If(address, "")
        If payBy.HasValue Then
            chkPayBy.Checked = True
            dtpPayBy.Value = payBy.Value
        End If
        AddHandler cboName.SelectionChangeCommitted, Sub() BeginInvoke(New MethodInvoker(AddressOf NameChanged))
        AddHandler cboName.Leave, Sub() NameChanged()
        NameChanged()
        Ui.ScaleForDpi(Me)
    End Sub

    ''' <summary>An existing customer: show their balance and fill the mobile / address saved before.</summary>
    Private Sub NameChanged()
        Dim c = customers.FirstOrDefault(Function(x) String.Equals(x.Title, CustomerName, StringComparison.OrdinalIgnoreCase))
        If c Is Nothing Then
            lblBalance.Text = If(CustomerName = "", "", "New customer: an account will be made for this name.")
            lblBalance.ForeColor = Theme.GroupText
            Return
        End If
        Try
            lblBalance.Text = $"Existing customer. Balance due now: {Ui.Money(Db.CustomerBalance(c.Id))}"
        Catch
            lblBalance.Text = "Existing customer."
        End Try
        lblBalance.ForeColor = Theme.MoneyRed
        If txtPhone.Text.Trim() = "" Then txtPhone.Text = c.Phone
        If txtAddress.Text.Trim() = "" Then txtAddress.Text = c.Address
    End Sub

    Private Sub Accept()
        If CustomerName = "" Then
            Ui.Warn("Type the customer's name. It is needed to collect the credit amount later.")
            cboName.Focus()
            Return
        End If
        If chkPayBy.Checked AndAlso dtpPayBy.Value.Date < Date.Today Then
            Ui.Warn("The pay-by date is in the past.")
            dtpPayBy.Focus()
            Return
        End If
        DialogResult = DialogResult.OK
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = Keys.Enter Then
            Dim combo = TryCast(ActiveControl, ComboBox)
            If combo IsNot Nothing AndAlso combo.DroppedDown Then Return MyBase.ProcessCmdKey(msg, keyData)
            If TypeOf ActiveControl Is Button Then Return MyBase.ProcessCmdKey(msg, keyData)
            ' Enter moves on; on "Will pay by" (not ticked) or on the date it is OK. Space ticks the box.
            If ActiveControl Is dtpPayBy OrElse (ActiveControl Is chkPayBy AndAlso Not chkPayBy.Checked) Then
                Accept()
            Else
                If ActiveControl Is cboName Then NameChanged()
                SelectNextControl(ActiveControl, True, True, True, True)
            End If
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

End Class
