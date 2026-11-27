Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms
Imports Microsoft.Data.SqlClient

''' <summary>
''' Generic grid editor for a single table (Salesmen, Products, Barcodes, Customers).
''' Edits are made in the grid and written back with SqlDataAdapter + SqlCommandBuilder.
''' </summary>
Public Class MasterEditorForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly selectSql As String
    Private ReadOnly headers As Dictionary(Of String, String)
    Private ReadOnly defaults As Dictionary(Of String, Object)
    Private ReadOnly grid As New DataGridView()
    Private adapter As SqlDataAdapter
    Private builder As SqlCommandBuilder
    Private data As DataTable

    Public Sub New(title As String, selectSql As String, headers As Dictionary(Of String, String),
                   defaults As Dictionary(Of String, Object), Optional allowAdd As Boolean = True)
        Me.selectSql = selectSql
        Me.headers = If(headers, New Dictionary(Of String, String)())
        Me.defaults = If(defaults, New Dictionary(Of String, Object)())
        Text = title

        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar(title, t, r)
        r.Text = "Edit in the grid, then Save (Ctrl+S)"

        Dim bar As New Panel With {.Dock = DockStyle.Bottom, .Height = 44}
        Dim btnSave = Ui.Btn(bar, "Save", 10, 9, 90)
        Dim btnReload = Ui.Btn(bar, "Reload", 105, 9, 90)
        Dim btnDelete = Ui.Btn(bar, "Delete Row", 200, 9, 100)
        Dim btnClose = Ui.Btn(bar, "Close", 305, 9, 90)
        btnSave.Font = Theme.UiBold
        BindButton(Keys.Control Or Keys.S, btnSave)
        BindButton(Keys.F5, btnReload)
        BindButton(Keys.Control Or Keys.W, btnClose)

        grid.Dock = DockStyle.Fill
        Ui.StyleGrid(grid)
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect
        grid.AutoGenerateColumns = False
        grid.AllowUserToAddRows = allowAdd
        grid.AllowUserToDeleteRows = allowAdd
        btnDelete.Enabled = allowAdd

        Controls.Add(grid)
        Controls.Add(bar)
        Controls.Add(header)

        AddHandler btnSave.Click, Sub() SaveChanges()
        AddHandler btnReload.Click, Sub() Reload()
        AddHandler btnDelete.Click, Sub() DeleteCurrentRow()
        AddHandler btnClose.Click, Sub() Close()
        AddHandler grid.DataError,
            Sub(s As Object, e As DataGridViewDataErrorEventArgs)
                e.ThrowException = False
                Ui.Warn("Invalid value: " & e.Exception.Message)
            End Sub

        RefreshData()
    End Sub

    Private Function HasChanges() As Boolean
        If data Is Nothing Then Return False
        grid.EndEdit()
        BindingContext(data).EndCurrentEdit()
        Return data.GetChanges() IsNot Nothing
    End Function

    ''' <summary>Reloads from the database unless there are unsaved edits.</summary>
    Public Sub RefreshData() Implements IRefreshable.RefreshData
        If HasChanges() Then Return
        LoadData()
    End Sub

    Private Sub Reload()
        If HasChanges() AndAlso Not Ui.Confirm("Discard unsaved changes and reload?") Then Return
        LoadData()
    End Sub

    Private Sub LoadData()
        Try
            Dim cn As New SqlConnection(Settings.ConnectionString)
            adapter = New SqlDataAdapter(selectSql, cn) With {.MissingSchemaAction = MissingSchemaAction.AddWithKey}
            builder = New SqlCommandBuilder(adapter)
            Dim dt As New DataTable()
            adapter.Fill(dt)
            For Each col As DataColumn In dt.Columns
                Dim dv As Object = Nothing
                If defaults.TryGetValue(col.ColumnName, dv) Then col.DefaultValue = dv
            Next
            data = dt
            BuildColumns()
            grid.DataSource = data
        Catch ex As Exception
            Ui.Fail("Could not load data: " & ex.Message)
        End Try
    End Sub

    Private Sub BuildColumns()
        grid.Columns.Clear()
        Dim units As List(Of String) = Nothing

        For Each col As DataColumn In data.Columns
            Dim c As DataGridViewColumn
            If col.ColumnName = "Unit" Then
                If units Is Nothing Then units = Db.LoadUnits()
                Dim combo As New DataGridViewComboBoxColumn With {.FlatStyle = FlatStyle.Flat}
                For Each u In units
                    combo.Items.Add(u)
                Next
                c = combo
            ElseIf col.DataType Is GetType(Boolean) Then
                c = New DataGridViewCheckBoxColumn()
            Else
                c = New DataGridViewTextBoxColumn()
            End If

            c.Name = col.ColumnName
            c.DataPropertyName = col.ColumnName
            Dim h As String = Nothing
            c.HeaderText = If(headers.TryGetValue(col.ColumnName, h), h, col.ColumnName)
            c.Width = Ui.Px(110)

            If col.AutoIncrement Then
                c.ReadOnly = True
                c.Width = Ui.Px(60)
                c.DefaultCellStyle.ForeColor = Color.Gray
            End If
            If col.DataType Is GetType(Decimal) Then
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                c.DefaultCellStyle.Format = "#,0.##"
            End If
            If {"Description", "Title", "Name", "Address"}.Contains(col.ColumnName) Then
                c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
                c.MinimumWidth = Ui.Px(150)
            End If
            grid.Columns.Add(c)
        Next
    End Sub

    Private Sub DeleteCurrentRow()
        Dim row = grid.CurrentRow
        If row Is Nothing OrElse row.IsNewRow Then Return
        If Ui.Confirm("Delete the selected row? (It is removed from the database when you press Save.)") Then
            grid.Rows.Remove(row)
        End If
    End Sub

    Private Sub SaveChanges()
        If Not HasChanges() Then
            Ui.Info("Nothing to save.")
            Return
        End If
        Try
            Dim n = adapter.Update(data)
            LoadData() ' picks up identity values and defaults
            Ui.Info($"{n} row(s) saved.")
        Catch ex As Exception
            Ui.Fail("Could not save: " & ex.Message)
        End Try
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If HasChanges() AndAlso Not Ui.Confirm("You have unsaved changes. Close anyway?") Then e.Cancel = True
        MyBase.OnFormClosing(e)
    End Sub

End Class
