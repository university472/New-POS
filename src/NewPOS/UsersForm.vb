Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' ADMIN → Users: add the people who use the counter and set their passwords. A normal user can use every screen except
''' the ADMIN tab; tick "Admin" only for the owner. A user who left is switched off (Active unticked), not deleted.
''' </summary>
Public Class UsersForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly txtUser As TextBox
    Private ReadOnly txtFull As TextBox
    Private ReadOnly txtPass As TextBox
    Private ReadOnly txtConfirm As TextBox
    Private ReadOnly chkAdmin As CheckBox
    Private ReadOnly chkActive As CheckBox
    Private ReadOnly lblMode As Label
    Private ReadOnly btnSave As Button
    Private ReadOnly grid As New DataGridView()
    Private editId As Integer

    Public Sub New()
        Text = "Users"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Users", t, r)
        header.BackColor = Theme.TilePurple
        r.Text = "Normal user: every screen except ADMIN"

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 150}
        lblMode = Ui.Lbl(p, "", 10, 8, Theme.GroupText, bold:=True)
        Dim lblUser = Ui.Lbl(p, "User name *", 10, 36)
        txtUser = Ui.Txt(p, 10, 54, 150)
        txtUser.MaxLength = 50
        Ui.Lbl(p, "Full name", 170, 36)
        txtFull = Ui.Txt(p, 170, 54, 190)
        txtFull.MaxLength = 100
        Ui.Lbl(p, "Password", 370, 36)
        txtPass = Ui.Txt(p, 370, 54, 130)
        Ui.Lbl(p, "Confirm password", 510, 36)
        txtConfirm = Ui.Txt(p, 510, 54, 130)
        For Each tb In {txtPass, txtConfirm}
            tb.UseSystemPasswordChar = True
        Next
        chkAdmin = New CheckBox With {.Text = "Admin (owner: can open the ADMIN tab)", .Location = New Point(10, 86), .AutoSize = True}
        Ui.Add(p, chkAdmin)
        chkActive = New CheckBox With {.Text = "Active (can log in)", .Location = New Point(290, 86), .AutoSize = True, .Checked = True}
        Ui.Add(p, chkActive)
        btnSave = Ui.Btn(p, "Save User", 10, 114, 100)
        btnSave.Font = Theme.UiBold
        Dim btnNew = Ui.Btn(p, "New User", 115, 114, 90)
        Ui.Lbl(p, "Editing a user: leave the password blank to keep the old one.", 420, 118, Theme.GroupText)
        BindButton(Keys.Control Or Keys.S, btnSave)
        BindButton(Keys.Control Or Keys.N, btnNew)
        BindField(Keys.F5, txtUser, lblUser)

        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.MultiSelect = False
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        AddHandler grid.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(grid)
                If grid.Columns.Contains("ID") Then grid.Columns("ID").Visible = False
            End Sub

        Controls.Add(grid)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnSave.Click, Sub() SaveUser()
        AddHandler btnNew.Click, Sub() NewUser()
        AddHandler grid.CellClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex >= 0 Then EditRow(grid.Rows(e.RowIndex))
            End Sub

        LoadUsers()
        NewUser()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadUsers()
    End Sub

    Private Sub LoadUsers()
        Try
            grid.DataSource = Db.UserList()
            grid.ClearSelection()
        Catch ex As Exception
            Ui.Fail("Could not load the users: " & ex.Message)
        End Try
    End Sub

    Private Sub NewUser()
        editId = 0
        txtUser.Text = ""
        txtFull.Text = ""
        txtPass.Text = ""
        txtConfirm.Text = ""
        chkAdmin.Checked = False
        chkActive.Checked = True
        lblMode.Text = "New user"
        grid.ClearSelection()
        txtUser.Focus()
    End Sub

    Private Sub EditRow(row As DataGridViewRow)
        editId = CInt(row.Cells("ID").Value)
        txtUser.Text = CStr(row.Cells("User Name").Value)
        txtFull.Text = CStr(row.Cells("Full Name").Value)
        txtPass.Text = ""
        txtConfirm.Text = ""
        chkAdmin.Checked = CBool(row.Cells("Admin").Value)
        chkActive.Checked = CBool(row.Cells("Active").Value)
        lblMode.Text = $"Editing user: {txtUser.Text}"
    End Sub

    Private Sub SaveUser()
        If txtUser.Text.Trim() = "" Then
            Ui.Warn("Enter the user name (used to log in).")
            txtUser.Focus()
            Return
        End If
        If editId = 0 AndAlso txtPass.Text = "" Then
            Ui.Warn("Enter a password for the new user.")
            txtPass.Focus()
            Return
        End If
        If txtPass.Text <> "" AndAlso txtPass.Text.Length < 4 Then
            Ui.Warn("The password must be at least 4 characters.")
            txtPass.Focus()
            Return
        End If
        If txtPass.Text <> txtConfirm.Text Then
            Ui.Warn("The password and the confirmation do not match.")
            txtConfirm.Focus()
            Return
        End If
        Try
            Dim isNew = editId = 0
            Db.SaveUser(editId, txtUser.Text, txtFull.Text, txtPass.Text, chkAdmin.Checked, chkActive.Checked)
            Ui.Info(If(isNew, $"User ""{txtUser.Text.Trim()}"" added." & If(chkAdmin.Checked, "", " This user can use every screen except ADMIN."),
                              $"User ""{txtUser.Text.Trim()}"" saved."))
            LoadUsers()
            NewUser()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

End Class
