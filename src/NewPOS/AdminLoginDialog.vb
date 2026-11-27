Imports System.Drawing
Imports System.Windows.Forms

''' <summary>ADMIN tab: an admin's user name and password, asked every time the tab is opened.</summary>
Public Class AdminLoginDialog
    Inherits Form

    Private ReadOnly txtUser As TextBox
    Private ReadOnly txtPass As TextBox
    Private ReadOnly lblMsg As Label
    Private attempts As Integer

    Public Sub New()
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        Text = "Admin Login"
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        ClientSize = New Size(380, 230)
        BackColor = Theme.AppBack

        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("ADMIN  —  owner only", t, r)
        header.BackColor = Theme.TilePurple
        r.Width = 0
        Controls.Add(header)

        Ui.Lbl(Me, "Admin user name and password:", 40, 46, Theme.GroupText)
        Ui.Lbl(Me, "User name", 40, 76)
        txtUser = Ui.Txt(Me, 130, 73, 200)
        Ui.Lbl(Me, "Password", 40, 112)
        txtPass = Ui.Txt(Me, 130, 109, 200)
        txtPass.UseSystemPasswordChar = True
        If AppConfig.CurrentIsAdmin Then txtUser.Text = AppConfig.CurrentUser

        Dim btnOk = Ui.Btn(Me, "Open", 130, 150, 95)
        btnOk.Font = Theme.UiBold
        Dim btnCancel = Ui.Btn(Me, "Cancel", 235, 150, 95)
        lblMsg = Ui.Lbl(Me, "", 40, 195, Theme.MoneyRed)

        AcceptButton = btnOk
        CancelButton = btnCancel
        AddHandler btnOk.Click, AddressOf DoLogin
        AddHandler btnCancel.Click, Sub() DialogResult = DialogResult.Cancel
        AddHandler Shown, Sub() If txtUser.Text = "" Then txtUser.Focus() Else txtPass.Focus()
        Ui.ScaleForDpi(Me)
    End Sub

    Private Sub DoLogin(sender As Object, e As EventArgs)
        If txtUser.Text.Trim() = "" Then
            lblMsg.Text = "Enter the admin user name."
            txtUser.Focus()
            Return
        End If
        Try
            If Db.CheckAdmin(txtUser.Text, txtPass.Text) Then
                DialogResult = DialogResult.OK
                Return
            End If
        Catch ex As Exception
            Ui.Fail("Could not check the login: " & ex.Message)
            Return
        End Try
        attempts += 1
        lblMsg.Text = "Wrong password, or not an admin user."
        txtPass.Clear()
        txtPass.Focus()
        If attempts >= 5 Then DialogResult = DialogResult.Cancel
    End Sub

End Class
