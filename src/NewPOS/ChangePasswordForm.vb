Imports System.Drawing
Imports System.Windows.Forms

Public Class ChangePasswordForm
    Inherits Form

    Private ReadOnly txtOld As TextBox
    Private ReadOnly txtNew As TextBox
    Private ReadOnly txtConfirm As TextBox

    Public Sub New()
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        Text = "Change Password - " & AppConfig.CurrentUser
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        ClientSize = New Size(380, 190) ' 96-DPI size; Ui.ScaleForDpi scales it
        BackColor = Theme.AppBack

        Ui.Lbl(Me, "Current password", 25, 25)
        txtOld = Ui.Txt(Me, 150, 22, 200)
        Ui.Lbl(Me, "New password", 25, 61)
        txtNew = Ui.Txt(Me, 150, 58, 200)
        Ui.Lbl(Me, "Confirm new", 25, 97)
        txtConfirm = Ui.Txt(Me, 150, 94, 200)
        For Each t In {txtOld, txtNew, txtConfirm}
            t.UseSystemPasswordChar = True
        Next

        Dim btnOk = Ui.Btn(Me, "Change", 150, 145, 95)
        Dim btnCancel = Ui.Btn(Me, "Cancel", 255, 145, 95)
        AcceptButton = btnOk
        CancelButton = btnCancel
        AddHandler btnOk.Click, AddressOf DoChange
        AddHandler btnCancel.Click, Sub() DialogResult = DialogResult.Cancel
        Ui.ScaleForDpi(Me)
    End Sub

    Private Sub DoChange(sender As Object, e As EventArgs)
        If txtNew.Text.Length < 4 Then
            Ui.Warn("The new password must be at least 4 characters.")
            txtNew.Focus()
            Return
        End If
        If txtNew.Text <> txtConfirm.Text Then
            Ui.Warn("The new password and the confirmation do not match.")
            txtConfirm.Focus()
            Return
        End If
        Try
            If Db.ChangePassword(AppConfig.CurrentUserId, txtOld.Text, txtNew.Text) Then
                Ui.Info("Password changed.")
                DialogResult = DialogResult.OK
            Else
                Ui.Warn("The current password is not correct.")
                txtOld.Focus()
            End If
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

End Class
