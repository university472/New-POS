Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Bills put on hold during a rush. Resume (Enter / double-click) takes the bill back into the Sales Invoice screen,
''' where items can be added or removed before saving. Delete throws a held bill away.
''' </summary>
Public Class HeldBillsDialog
    Inherits Form

    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblInfo As Label

    ''' <summary>The hold number chosen with Resume.</summary>
    Public Property ChosenHoldNo As Integer

    Public Sub New()
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        BackColor = Theme.AppBack
        Text = "Held bills"
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        ClientSize = New Size(640, 380)
        KeyPreview = True

        lblInfo = Ui.Lbl(Me, "Choose a bill and press Resume (Enter) to finish it: items can still be added or removed.", 10, 10, Theme.GroupText)
        Ui.StyleGrid(grid)
        grid.Location = New Point(10, 34)
        grid.Size = New Size(620, 290)
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        AddHandler grid.DataBindingComplete, Sub() Ui.AutoFormatColumns(grid)
        Ui.Add(Me, grid)

        Dim btnResume = Ui.Btn(Me, "Resume (Enter)", 10, 338, 130)
        btnResume.Font = Theme.UiBold
        Dim btnDelete = Ui.Btn(Me, "Delete (Del)", 150, 338, 110)
        btnDelete.ForeColor = Theme.MoneyRed
        Dim btnClose = Ui.Btn(Me, "Close (Esc)", 520, 338, 110)
        btnClose.DialogResult = DialogResult.Cancel
        CancelButton = btnClose

        AddHandler btnResume.Click, Sub() ResumeSelected()
        AddHandler btnDelete.Click, Sub() DeleteSelected()
        AddHandler grid.CellDoubleClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex >= 0 Then ResumeSelected()
            End Sub
        LoadList()
        Ui.ScaleForDpi(Me)
    End Sub

    Private Sub LoadList()
        Try
            Dim dt = Db.HeldBillList()
            grid.DataSource = dt
            If dt.Rows.Count = 0 Then lblInfo.Text = "No bills are on hold."
        Catch ex As Exception
            Ui.Fail("Could not load the held bills: " & ex.Message)
        End Try
    End Sub

    Private Function SelectedNo() As Integer?
        If grid.CurrentRow Is Nothing OrElse Not grid.Columns.Contains("Hold No") Then Return Nothing
        Return CInt(grid.CurrentRow.Cells("Hold No").Value)
    End Function

    Private Sub ResumeSelected()
        Dim no = SelectedNo()
        If Not no.HasValue Then Return
        ChosenHoldNo = no.Value
        DialogResult = DialogResult.OK
    End Sub

    Private Sub DeleteSelected()
        Dim no = SelectedNo()
        If Not no.HasValue Then Return
        Dim r = grid.CurrentRow
        If Not Ui.Confirm($"Delete held bill {no.Value} ({r.Cells("Customer").Value}, {Ui.Money(CDec(r.Cells("Amount").Value))})? It cannot be brought back.") Then Return
        Try
            Db.DeleteHeldBill(no.Value)
            LoadList()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.Enter
                ResumeSelected()
                Return True
            Case Keys.Delete
                DeleteSelected()
                Return True
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

End Class
