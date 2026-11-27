Imports System.Drawing
Imports System.Windows.Forms

Public Class LoginForm
    Inherits Form

    Private ReadOnly txtUser As TextBox
    Private ReadOnly txtPass As TextBox
    Private ReadOnly lblMsg As Label
    Private attempts As Integer

    Public Sub New()
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        Text = Ui.AppTitle & " - Login"
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        StartPosition = FormStartPosition.CenterScreen
        ClientSize = New Size(380, 220) ' 96-DPI size; Ui.ScaleForDpi scales it
        BackColor = Theme.AppBack

        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar(Settings.ShopName, t, r)
        r.Width = 0
        Controls.Add(header)

        Ui.Lbl(Me, "User name", 40, 66)
        txtUser = Ui.Txt(Me, 130, 63, 200)
        Ui.Lbl(Me, "Password", 40, 102)
        txtPass = Ui.Txt(Me, 130, 99, 200)
        txtPass.UseSystemPasswordChar = True

        Dim btnOk = Ui.Btn(Me, "Login", 130, 140, 95)
        Dim btnExit = Ui.Btn(Me, "Exit", 235, 140, 95)
        lblMsg = Ui.Lbl(Me, "", 40, 185, Theme.MoneyRed)

        AcceptButton = btnOk
        CancelButton = btnExit
        AddHandler btnOk.Click, AddressOf DoLogin
        AddHandler btnExit.Click, Sub() DialogResult = DialogResult.Cancel
        AddHandler Shown, Sub() txtUser.Focus()
        Ui.ScaleForDpi(Me)
    End Sub

    Private Sub DoLogin(sender As Object, e As EventArgs)
        If txtUser.Text.Trim() = "" Then
            lblMsg.Text = "Enter your user name."
            txtUser.Focus()
            Return
        End If

        Try
            If Db.ValidateLogin(txtUser.Text.Trim(), txtPass.Text) Then
                DialogResult = DialogResult.OK
                Return
            End If
        Catch ex As Exception
            Ui.Fail("Login failed: " & ex.Message)
            Return
        End Try

        attempts += 1
        lblMsg.Text = "Wrong user name or password."
        txtPass.Clear()
        txtPass.Focus()
        If attempts >= 5 Then
            Ui.Warn("Too many failed attempts. The application will close.")
            DialogResult = DialogResult.Cancel
        End If
    End Sub

End Class
