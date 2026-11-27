Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Product list: live search by code, barcode or name; Add New (Insert), Edit (Enter / double-click),
''' Activate / Deactivate. Adding and editing go through ProductEditDialog, which validates everything.
''' </summary>
Public Class ProductListForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly txtSearch As TextBox
    Private ReadOnly cboUnit As ComboBox
    Private ReadOnly chkInactive As CheckBox
    Private ReadOnly btnActive As Button
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblSummary As Label
    Private data As DataTable

    Public Sub New()
        Text = "Products"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Products", t, r)
        header.BackColor = Theme.TileOrange
        r.Text = "Insert = add   ·   Enter / double-click = edit"

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 58}
        Dim lblSearch = Ui.Lbl(p, "Search code / barcode / name", 10, 6)
        txtSearch = Ui.Txt(p, 10, 24, 260)
        Ui.Lbl(p, "Unit", 280, 6)
        cboUnit = Ui.Combo(p, 280, 24, 90, dropDownList:=True)
        cboUnit.Items.Add("ALL")
        cboUnit.Items.AddRange(Db.LoadUnits().Cast(Of Object)().ToArray())
        cboUnit.SelectedIndex = 0
        chkInactive = New CheckBox With {.Text = "Show inactive", .Location = New Point(380, 26), .AutoSize = True}
        Ui.Add(p, chkInactive)
        Dim btnAdd = Ui.Btn(p, "+ Add New", 500, 22, 95)
        btnAdd.Font = Theme.UiBold
        Dim btnEdit = Ui.Btn(p, "Edit", 600, 22, 70)
        btnActive = Ui.Btn(p, "Deactivate", 675, 22, 90)
        Dim btnExport = Ui.Btn(p, "Export CSV", 770, 22, 90)
        Dim btnLabel = Ui.Btn(p, "Print Barcode", 865, 22, 105)
        BindButton(Keys.Control Or Keys.N, btnAdd)
        BindButton(Keys.Control Or Keys.E, btnEdit)
        BindButton(Keys.Control Or Keys.P, btnLabel)
        BindField(Keys.F5, txtSearch, lblSearch)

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
                If grid.Columns.Contains("Description") Then grid.Columns("Description").FillWeight = 260
                For Each colName In {"THAN/MTR", "Stock Qty"}
                    If grid.Columns.Contains(colName) Then grid.Columns(colName).DefaultCellStyle.Format = "#,0.###"
                Next
                If grid.Columns.Contains("Margin %") Then grid.Columns("Margin %").DefaultCellStyle.Format = "0.#"
            End Sub
        AddHandler grid.CellFormatting,
            Sub(s As Object, e As DataGridViewCellFormattingEventArgs)
                If e.RowIndex < 0 OrElse Not grid.Columns.Contains("Active") Then Return
                Dim row = grid.Rows(e.RowIndex)
                If Not CBool(row.Cells("Active").Value) Then
                    e.CellStyle.ForeColor = Color.Gray
                ElseIf grid.Columns(e.ColumnIndex).Name = "Margin %" AndAlso TypeOf e.Value Is Decimal AndAlso CDec(e.Value) < 0 Then
                    e.CellStyle.ForeColor = Theme.MoneyRed
                End If
            End Sub

        lblSummary = New Label With {.Dock = DockStyle.Bottom, .Height = 28, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(grid)
        Controls.Add(lblSummary)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler txtSearch.TextChanged, Sub() LoadProducts()
        AddHandler cboUnit.SelectionChangeCommitted, Sub() LoadProducts()
        AddHandler chkInactive.CheckedChanged, Sub() LoadProducts()
        AddHandler btnAdd.Click, Sub() AddProduct()
        AddHandler btnEdit.Click, Sub() EditSelected()
        AddHandler btnActive.Click, Sub() ToggleActive()
        AddHandler btnExport.Click, Sub() Ui.ExportCsv(Me, data, $"Products_{Date.Today:yyyyMMdd}.csv", {"ID"})
        AddHandler btnLabel.Click,
            Sub()
                Dim id = SelectedId()
                If id = 0 Then
                    Ui.Info("Select a product first.")
                    Return
                End If
                Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()?.OpenBarcodesFor(id, CStr(grid.CurrentRow.Cells("Code").Value))
            End Sub
        AddHandler grid.CellDoubleClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex >= 0 Then EditSelected()
            End Sub
        AddHandler grid.SelectionChanged, Sub() UpdateActiveButton()

        LoadProducts()
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.Insert
                AddProduct()
                Return True
            Case Keys.Enter
                If ActiveControl Is grid OrElse ActiveControl Is txtSearch Then
                    EditSelected()
                    Return True
                End If
            Case Keys.Down
                If ActiveControl Is txtSearch AndAlso grid.Rows.Count > 0 Then
                    grid.Focus()
                    Return True
                End If
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadProducts()
    End Sub

    Private Function SelectedId() As Integer
        Dim row = grid.CurrentRow
        If row Is Nothing OrElse Not grid.Columns.Contains("ID") Then Return 0
        Return CInt(row.Cells("ID").Value)
    End Function

    Private Sub LoadProducts(Optional selectId As Integer = 0)
        Try
            If selectId = 0 Then selectId = SelectedId()
            data = Db.ProductTable(txtSearch.Text, CStr(cboUnit.SelectedItem), chkInactive.Checked)
            grid.DataSource = data
            If selectId <> 0 Then
                For Each row As DataGridViewRow In grid.Rows
                    If CInt(row.Cells("ID").Value) = selectId Then
                        grid.CurrentCell = row.Cells("Code")
                        Exit For
                    End If
                Next
            End If
            Dim inactive = data.AsEnumerable().Count(Function(r) Not CBool(r("Active")))
            lblSummary.Text = $"Products: {data.Rows.Count}" & If(inactive > 0, $"   (inactive: {inactive})", "")
            UpdateActiveButton()
        Catch ex As Exception
            Ui.Fail("Could not load products: " & ex.Message)
        End Try
    End Sub

    Private Sub UpdateActiveButton()
        Dim row = grid.CurrentRow
        btnActive.Enabled = row IsNot Nothing
        btnActive.Text = If(row IsNot Nothing AndAlso grid.Columns.Contains("Active") AndAlso Not CBool(row.Cells("Active").Value),
                            "Activate", "Deactivate")
    End Sub

    Private Sub AddProduct()
        Using dlg As New ProductEditDialog()
            dlg.ShowDialog(Me)
            If dlg.SavedCount > 0 Then
                txtSearch.Text = ""
                LoadProducts(dlg.SavedId)
            End If
        End Using
    End Sub

    Private Sub EditSelected()
        Dim id = SelectedId()
        If id = 0 Then
            Ui.Info("Select a product to edit.")
            Return
        End If
        Using dlg As New ProductEditDialog(id)
            If dlg.ShowDialog(Me) = DialogResult.OK Then LoadProducts(id)
        End Using
    End Sub

    Private Sub ToggleActive()
        Dim id = SelectedId()
        If id = 0 Then Return
        Dim row = grid.CurrentRow
        Dim active = CBool(row.Cells("Active").Value)
        Dim desc = CStr(row.Cells("Description").Value)
        If active AndAlso CDec(row.Cells("Stock Qty").Value) > 0 AndAlso
           Not Ui.Confirm($"""{desc}"" still has {Ui.Qty(CDec(row.Cells("Stock Qty").Value))} in stock. Hide it from sales and purchases anyway?") Then Return
        Db.SetProductActive(id, Not active)
        If active AndAlso Not chkInactive.Checked Then
            Ui.Info($"""{desc}"" is now inactive. Tick ""Show inactive"" to see it again.")
        End If
        LoadProducts(id)
    End Sub

End Class
