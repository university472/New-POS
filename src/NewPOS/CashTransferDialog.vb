Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Closing time: cash taken out of the drawer (to the bank, home …). It is saved in the cash book as "Transfer to …";
''' what is left in the drawer is carried to the next day by itself, so tomorrow's cash is added to it.
''' </summary>
Public Class CashTransferDialog
    Inherits Form

    Private ReadOnly dtp As DateTimePicker
    Private ReadOnly lblDrawer As Label
    Private ReadOnly txtAmount As TextBox
    Private ReadOnly cboPlace As ComboBox
    Private ReadOnly txtRemarks As TextBox
    Private ReadOnly lblLeft As Label
    Private drawer As Decimal

    Public Sub New()
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        Text = "Cash Transfer"
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        ClientSize = New Size(470, 330)
        BackColor = Theme.AppBack

        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Cash Transfer  (cash out of the drawer)", t, r)
        header.BackColor = Theme.TileTeal
        r.Width = 0
        Controls.Add(header)

        Const lx = 25, fx = 215
        Ui.Lbl(Me, "Date", lx, 52)
        dtp = New DateTimePicker With {.Location = New Point(fx, 49), .Width = 120, .Format = DateTimePickerFormat.Custom,
                                       .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(Me, dtp)
        Ui.Lbl(Me, "Cash in drawer now", lx, 86)
        lblDrawer = Ui.Lbl(Me, "", fx, 84, Theme.HeaderGreen, bold:=True)
        lblDrawer.Font = New Font("Segoe UI", 11.0F, FontStyle.Bold)
        Ui.Lbl(Me, "Amount to take out", lx, 122, bold:=True)
        txtAmount = Ui.NumTxt(Me, fx, 119, 120)
        txtAmount.Font = New Font("Segoe UI", 11.0F, FontStyle.Bold)
        Ui.Lbl(Me, "Send to", lx, 160)
        cboPlace = Ui.Combo(Me, fx, 157, 160, dropDownList:=False)
        cboPlace.Items.AddRange(Db.TransferPlaces.Cast(Of Object)().ToArray())
        cboPlace.SelectedIndex = 0
        Ui.Lbl(Me, "Remarks", lx, 194)
        txtRemarks = Ui.Txt(Me, fx, 191, 225)
        Ui.Lbl(Me, "Left in drawer (for tomorrow)", lx, 230)
        lblLeft = Ui.Lbl(Me, "", fx, 228, Theme.MoneyBlue, bold:=True)
        lblLeft.Font = New Font("Segoe UI", 11.0F, FontStyle.Bold)

        Dim btnSave = Ui.Btn(Me, "Save Transfer", 215, 280, 120)
        btnSave.Font = Theme.UiBold
        Dim btnCancel = Ui.Btn(Me, "Cancel", 345, 280, 95)
        AcceptButton = btnSave
        CancelButton = btnCancel
        AddHandler btnSave.Click, Sub() SaveTransfer()
        AddHandler btnCancel.Click, Sub() DialogResult = DialogResult.Cancel
        AddHandler txtAmount.TextChanged, Sub() ShowLeft()
        AddHandler dtp.ValueChanged, Sub() LoadDrawer()
        AddHandler Shown, Sub() txtAmount.Focus()
        LoadDrawer()
        Ui.ScaleForDpi(Me)
    End Sub

    Private Sub LoadDrawer()
        Try
            drawer = Db.CashInDrawer(dtp.Value.Date)
        Catch ex As Exception
            Ui.Fail("Could not read the cash book: " & ex.Message)
        End Try
        lblDrawer.Text = Ui.Money(drawer)
        ShowLeft()
    End Sub

    Private Sub ShowLeft()
        Dim left = drawer - Ui.ToDec(txtAmount)
        lblLeft.Text = Ui.Money(left)
        lblLeft.ForeColor = If(left < 0, Theme.MoneyRed, Theme.MoneyBlue)
    End Sub

    Private Sub SaveTransfer()
        Dim amount = Ui.ToDec(txtAmount)
        Dim place = cboPlace.Text.Trim()
        If amount <= 0 Then
            Ui.Warn("Enter the amount taken out of the drawer.")
            txtAmount.Focus()
            Return
        End If
        If place = "" Then
            Ui.Warn("Where does the cash go? (Bank, Home …)")
            cboPlace.Focus()
            Return
        End If
        If amount > drawer AndAlso
           Not Ui.Confirm($"This is more than the cash in the drawer ({Ui.Money(drawer)}). Save anyway?") Then Return
        Try
            Db.SaveCashTransfer(dtp.Value.Date, amount, place, txtRemarks.Text)
            Ui.Info($"Saved: {Ui.Money(amount)} to {place}." & vbCrLf &
                    $"Left in the drawer: {Ui.Money(drawer - amount)} — it is carried to the next day by itself.")
            DialogResult = DialogResult.OK
        Catch ex As Exception
            Ui.Fail("Could not save: " & ex.Message)
        End Try
    End Sub

End Class
