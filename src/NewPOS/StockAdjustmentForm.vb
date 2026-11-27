Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Manual stock corrections with a reason: damaged, lost, found, physical count, etc.
''' Each line adds (+), removes (−) or sets the stock to a counted quantity; saving records stock before/after.
''' Keyboard: Enter = next field (Enter on Reason adds the line), Ctrl+S = save, Esc = close search / clear entry,
''' Delete in the grid = remove line.
''' </summary>
Public Class StockAdjustmentForm
    Inherits ScreenForm
    Implements IRefreshable

    Private Const ModeAdd = 0, ModeRemove = 1, ModeCount = 2

    Private lblNo As Label
    Private lblHeaderDate As Label
    Private ReadOnly dtpDate As DateTimePicker
    Private ReadOnly txtRemarks As TextBox
    Private ReadOnly txtProduct As TextBox
    Private ReadOnly picker As ProductPicker
    Private ReadOnly txtUnit As TextBox
    Private ReadOnly txtStock As TextBox
    Private ReadOnly cboMode As ComboBox
    Private ReadOnly txtQty As TextBox
    Private ReadOnly txtNew As TextBox
    Private ReadOnly cboReason As ComboBox
    Private ReadOnly lblMsg As Label
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblTotals As Label
    Private current As ProductInfo

    Public Sub New()
        Text = "Stock Adjustment"
        SuspendLayout()
        Dim header = Ui.HeaderBar("Stock Adjustment", lblNo, lblHeaderDate)
        header.BackColor = Theme.TileTeal

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 124}
        Ui.Lbl(p, "Date", 10, 6)
        dtpDate = New DateTimePicker With {.Location = New Point(10, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                           .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtpDate)
        Ui.Lbl(p, "Remarks (e.g. ""monthly stock count"")", 130, 6)
        txtRemarks = Ui.Txt(p, 130, 24, 520)

        Dim lblProduct = Ui.Lbl(p, "Product (code / barcode / name)", 10, 58)
        txtProduct = Ui.Txt(p, 10, 76, 320)
        Ui.Lbl(p, "Unit", 340, 58)
        txtUnit = Ui.Txt(p, 340, 76, 60, isReadOnly:=True)
        Ui.Lbl(p, "In stock", 405, 58)
        txtStock = Ui.NumTxt(p, 405, 76, 80, isReadOnly:=True)
        txtStock.Font = Theme.UiBold
        Ui.Lbl(p, "Adjust", 490, 58)
        cboMode = Ui.Combo(p, 490, 76, 125, dropDownList:=True)
        cboMode.Items.AddRange(New Object() {"Add (+)", "Remove (−)", "Set to counted qty"})
        Ui.Lbl(p, "Qty", 620, 58, bold:=True)
        txtQty = Ui.NumTxt(p, 620, 76, 75)
        Ui.Lbl(p, "New stock", 700, 58)
        txtNew = Ui.NumTxt(p, 700, 76, 80, isReadOnly:=True)
        txtNew.Font = Theme.UiBold
        Ui.Lbl(p, "Reason", 785, 58)
        cboReason = Ui.Combo(p, 785, 76, 150, dropDownList:=False)
        cboReason.Items.AddRange(Db.AdjustmentReasons.Cast(Of Object)().ToArray())
        cboReason.AutoCompleteMode = AutoCompleteMode.None
        Dim btnAdd = Ui.Btn(p, "Add", 940, 74, 55)
        btnAdd.TabStop = False
        lblMsg = Ui.Lbl(p, "", 10, 102, Theme.MoneyRed)
        lblMsg.Font = New Font("Segoe UI", 8.5F, FontStyle.Italic)

        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoGenerateColumns = False
        AddCol("No", "#", 40, Nothing)
        AddCol("ProductId", "ID", 40, Nothing).Visible = False
        AddCol("Code", "CODE", 80, Nothing)
        AddCol("Description", "DESCRIPTION", 200, Nothing).AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        AddCol("Unit", "UNIT", 60, Nothing)
        AddCol("Before", "IN STOCK", 85, "#,0.###")
        AddCol("Change", "CHANGE", 85, "+#,0.###;−#,0.###")
        AddCol("After", "NEW STOCK", 90, "#,0.###")
        AddCol("Reason", "REASON", 130, Nothing)
        AddCol("Cost", "COST", 85, "N2")
        AddCol("Value", "VALUE", 100, "+#,0.00;−#,0.00")
        AddHandler grid.CellFormatting,
            Sub(s As Object, e As DataGridViewCellFormattingEventArgs)
                If e.RowIndex < 0 Then Return
                Dim colName = grid.Columns(e.ColumnIndex).Name
                If colName = "Change" OrElse colName = "Value" Then
                    e.CellStyle.ForeColor = If(CDec(grid.Rows(e.RowIndex).Cells("Change").Value) < 0, Theme.MoneyRed, Theme.HeaderGreen)
                ElseIf colName = "After" AndAlso CDec(grid.Rows(e.RowIndex).Cells("After").Value) < 0 Then
                    e.CellStyle.ForeColor = Theme.MoneyRed
                End If
            End Sub

        Dim footer As New Panel With {.Dock = DockStyle.Bottom, .Height = 50, .Width = 1100}
        lblTotals = Ui.Lbl(footer, "", 10, 16, bold:=True)
        Dim btnSave = Ui.Btn(footer, "Save", 780, 12, 75)
        btnSave.Font = Theme.UiBold
        Dim btnClear = Ui.Btn(footer, "Clear", 860, 12, 70)
        Dim btnHistory = Ui.Btn(footer, "History", 935, 12, 75)
        Dim btnClose = Ui.Btn(footer, "Close", 1015, 12, 70)
        For Each b In {btnSave, btnClear, btnHistory, btnClose}
            b.Anchor = AnchorStyles.Top Or AnchorStyles.Right
        Next
        BindButton(Keys.Control Or Keys.S, btnSave)
        BindButton(Keys.Control Or Keys.N, btnClear)
        BindButton(Keys.Control Or Keys.H, btnHistory)
        BindButton(Keys.Control Or Keys.W, btnClose)
        BindField(Keys.F1, txtProduct, lblProduct)

        Controls.Add(grid)
        Controls.Add(footer)
        Controls.Add(p)
        Controls.Add(header)
        p.TabIndex = 0
        grid.TabIndex = 1
        footer.TabIndex = 2
        ResumeLayout(False)

        picker = New ProductPicker(txtProduct, Me) With {.ShowCost = True}
        AddHandler picker.Picked, AddressOf ProductPicked
        AddHandler txtProduct.TextChanged,
            Sub()
                If picker.Selected Is Nothing AndAlso current IsNot Nothing Then ShowProduct(Nothing)
            End Sub
        AddHandler cboMode.SelectedIndexChanged, Sub() ModeChanged()
        AddHandler txtQty.TextChanged, Sub() ShowNewStock()
        AddHandler dtpDate.ValueChanged, Sub() lblHeaderDate.Text = dtpDate.Value.ToString("dd-MMM-yyyy, dddd")
        AddHandler btnAdd.Click, Sub() AddLine()
        AddHandler btnSave.Click, Sub() SaveAdjustment()
        AddHandler btnClear.Click,
            Sub()
                If grid.Rows.Count = 0 OrElse Ui.Confirm("Discard the lines entered?") Then ClearForm()
            End Sub
        AddHandler btnHistory.Click, Sub() ShowHistory()
        AddHandler btnClose.Click, Sub() Close()
        AddHandler grid.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode = Keys.Delete AndAlso grid.CurrentRow IsNot Nothing Then
                    grid.Rows.Remove(grid.CurrentRow)
                    Renumber()
                    e.Handled = True
                End If
            End Sub

        Try
            RefreshData()
            ClearForm()
        Catch ex As Exception
            Ui.Fail("Could not load products: " & ex.Message)
        End Try
    End Sub

    Private Function AddCol(name As String, header As String, width As Integer, format As String) As DataGridViewColumn
        Dim c As New DataGridViewTextBoxColumn With {.Name = name, .HeaderText = header, .Width = Ui.Px(width),
                                                     .SortMode = DataGridViewColumnSortMode.NotSortable}
        If format IsNot Nothing Then
            c.DefaultCellStyle.Format = format
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight
        End If
        grid.Columns.Add(c)
        Return c
    End Function

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.Escape
                If picker.HandleEscape() Then Return True
                ClearEntry()
                Return True
            Case Keys.Enter
                Dim c = ActiveControl
                If c Is Nothing OrElse TypeOf c Is Button OrElse c Is grid Then Exit Select
                Dim combo = TryCast(c, ComboBox)
                If combo IsNot Nothing AndAlso combo.DroppedDown Then Exit Select
                If c Is txtProduct OrElse picker.OwnsFocus(c) Then
                    If Not picker.HandleEnter() AndAlso Not picker.ListVisible Then
                        ShowMsg(If(txtProduct.Text.Trim() = "", "Type a product code, barcode or name.", $"No product matches ""{txtProduct.Text.Trim()}""."))
                    End If
                ElseIf c Is cboReason Then
                    AddLine()
                Else
                    SelectNextControl(c, True, True, True, True)
                End If
                Return True
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    ''' <summary>Reloads products (stock changes elsewhere) and the next number.</summary>
    Public Sub RefreshData() Implements IRefreshable.RefreshData
        picker.Products = Db.LoadProducts()
        If current IsNot Nothing Then ShowProduct(picker.Products.FirstOrDefault(Function(x) x.Id = current.Id))
        If grid.Rows.Count = 0 Then lblNo.Text = $"Stock Adjustment No. {Db.NextAdjustmentNo()}"
    End Sub

    Private Sub ProductPicked(p As ProductInfo)
        ShowProduct(p)
        cboMode.Focus()
    End Sub

    Private Sub ShowProduct(p As ProductInfo)
        current = p
        txtUnit.Text = If(p Is Nothing, "", p.Unit)
        txtStock.Text = If(p Is Nothing, "", Ui.Qty(p.StockQty))
        ShowNewStock()
        ShowMsg(If(p Is Nothing, "", $"{p.Code}  ·  {p.Description}  ·  cost {Ui.Money(p.CostPrice)}"), isError:=False)
    End Sub

    Private Sub ModeChanged()
        Select Case cboMode.SelectedIndex
            Case ModeAdd : cboReason.Text = "Found"
            Case ModeRemove : cboReason.Text = "Damaged"
            Case ModeCount : cboReason.Text = "Count correction"
        End Select
        ShowNewStock()
    End Sub

    ''' <summary>The change in stock the entry row stands for (0 if incomplete).</summary>
    Private Function EntryChange() As Decimal
        If current Is Nothing Then Return 0D
        Dim qty = Ui.ToDec(txtQty)
        Select Case cboMode.SelectedIndex
            Case ModeAdd : Return qty
            Case ModeRemove : Return -qty
            Case ModeCount : Return If(txtQty.Text.Trim() = "", 0D, qty - current.StockQty)
        End Select
        Return 0D
    End Function

    Private Sub ShowNewStock()
        If current Is Nothing OrElse txtQty.Text.Trim() = "" Then
            txtNew.Text = ""
            Return
        End If
        Dim newStock = current.StockQty + EntryChange()
        txtNew.Text = Ui.Qty(newStock)
        txtNew.ForeColor = If(newStock < 0, Theme.MoneyRed, Color.Black)
    End Sub

    Private Sub AddLine()
        If current Is Nothing Then
            ShowMsg("Choose a product first.")
            txtProduct.Focus()
            Return
        End If
        Dim qty As Decimal
        If Not Decimal.TryParse(txtQty.Text.Trim(), Globalization.NumberStyles.Number, Globalization.CultureInfo.CurrentCulture, qty) OrElse
           qty < 0 OrElse (qty = 0 AndAlso cboMode.SelectedIndex <> ModeCount) Then
            ShowMsg(If(cboMode.SelectedIndex = ModeCount, "Enter the counted quantity (0 or more).", "Enter a quantity greater than 0."))
            txtQty.Focus()
            Return
        End If
        Dim change = EntryChange()
        If change = 0 Then
            ShowMsg($"The counted quantity equals the stock in hand ({Ui.Qty(current.StockQty)}): nothing to adjust.")
            txtQty.Focus()
            Return
        End If
        Dim reason = cboReason.Text.Trim()
        If reason = "" Then
            ShowMsg("Choose or type a reason.")
            cboReason.Focus()
            Return
        End If
        Dim after = current.StockQty + change
        ' Taking out more than is in stock (owner's choice in ADMIN → Settings: stop / ask / no check)
        Dim fresh = Db.GetProduct(current.Id)
        Dim inStock = If(fresh Is Nothing, current.StockQty, fresh.StockQty)
        If change < 0 AndAlso inStock + change < 0 AndAlso
           Not StockGuard.Allow(New List(Of String) From {StockGuard.Line(current.Description, current.Unit, -change, inStock)}, "remove") Then Return

        ' One line per product: a second entry replaces the first.
        For Each row As DataGridViewRow In grid.Rows
            If CInt(row.Cells("ProductId").Value) = current.Id Then
                If Not Ui.Confirm($"""{current.Description}"" is already on line {row.Cells("No").Value}. Replace that line?") Then Return
                grid.Rows.Remove(row)
                Exit For
            End If
        Next

        grid.Rows.Add(0, current.Id, current.Code, current.Description, current.Unit, current.StockQty, change, after,
                      reason, current.CostPrice, Math.Round(change * current.CostPrice, 2))
        Renumber()
        grid.FirstDisplayedScrollingRowIndex = grid.Rows.Count - 1
        ClearEntry()
    End Sub

    Private Sub Renumber()
        Dim valueIn = 0D, valueOut = 0D
        For i = 0 To grid.Rows.Count - 1
            grid.Rows(i).Cells("No").Value = i + 1
            Dim v = CDec(grid.Rows(i).Cells("Value").Value)
            If v >= 0 Then valueIn += v Else valueOut -= v
        Next
        lblTotals.Text = If(grid.Rows.Count = 0, "",
            $"Lines: {grid.Rows.Count}     Stock added: {Ui.Money(valueIn)}     Stock removed: {Ui.Money(valueOut)}     " &
            $"Net: {Ui.Money(valueIn - valueOut)}   (at cost)")
    End Sub

    Private Sub ClearEntry()
        picker.Clear()
        ShowProduct(Nothing)
        cboMode.SelectedIndex = ModeRemove
        txtQty.Text = ""
        txtNew.Text = ""
        ModeChanged()
        txtProduct.Focus()
    End Sub

    Private Sub ClearForm()
        grid.Rows.Clear()
        Renumber()
        txtRemarks.Text = ""
        dtpDate.Value = Date.Today
        lblHeaderDate.Text = dtpDate.Value.ToString("dd-MMM-yyyy, dddd")
        lblNo.Text = $"Stock Adjustment No. {Db.NextAdjustmentNo()}"
        ClearEntry()
    End Sub

    Private Sub ShowMsg(text As String, Optional isError As Boolean = True)
        lblMsg.ForeColor = If(isError, Theme.MoneyRed, Theme.GroupText)
        lblMsg.Text = text
    End Sub

    Private Sub SaveAdjustment()
        If grid.Rows.Count = 0 Then
            Ui.Warn("Add at least one product line.")
            txtProduct.Focus()
            Return
        End If
        Dim lines As New List(Of AdjustmentLine)()
        For Each row As DataGridViewRow In grid.Rows
            lines.Add(New AdjustmentLine With {
                .ProductId = CInt(row.Cells("ProductId").Value), .Code = CStr(row.Cells("Code").Value),
                .Description = CStr(row.Cells("Description").Value), .Unit = CStr(row.Cells("Unit").Value),
                .QtyChange = CDec(row.Cells("Change").Value), .Reason = CStr(row.Cells("Reason").Value)})
        Next
        If Not Ui.Confirm($"Save this adjustment? Stock of {lines.Count} product(s) will change.") Then Return
        Try
            Dim no = Db.SaveAdjustment(dtpDate.Value.Date, txtRemarks.Text, lines)
            Dim changed = String.Join(vbCrLf, lines.Take(8).Select(Function(l) $"  {l.Description}: {Ui.Qty(l.StockBefore)} → {Ui.Qty(l.StockAfter)}"))
            Ui.Info($"Stock Adjustment No. {no} saved." & vbCrLf & changed & If(lines.Count > 8, vbCrLf & "  …", ""))
            picker.Products = Db.LoadProducts()
            ClearForm()
        Catch ex As Exception
            Ui.Fail("Could not save the adjustment: " & ex.Message)
        End Try
    End Sub

    Private Sub ShowHistory()
        Using dlg As New Form With {.Text = "Stock Adjustment History", .StartPosition = FormStartPosition.CenterParent,
                                    .Size = New Size(Ui.Px(1050), Ui.Px(640)), .ShowInTaskbar = False, .MinimizeBox = False}
            Dim hist As New AdjustmentHistoryForm()
            Ui.ScaleForDpi(hist)
            hist.TopLevel = False
            hist.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None
            hist.Dock = DockStyle.Fill
            dlg.Controls.Add(hist)
            hist.Show()
            dlg.ShowDialog(Me)
        End Using
    End Sub

End Class

''' <summary>Saved stock adjustments by date, with their lines; Print gives an A4 sheet.</summary>
Public Class AdjustmentHistoryForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly gridAdj As New DataGridView()
    Private ReadOnly gridLines As New DataGridView()

    Public Sub New()
        Text = "Stock Adjustment History"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Stock Adjustment History", t, r)
        header.BackColor = Theme.TileTeal

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 40}
        Ui.Lbl(p, "From", 10, 11)
        dtFrom = New DateTimePicker With {.Location = New Point(50, 8), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = Date.Today.AddMonths(-1)}
        Ui.Add(p, dtFrom)
        Ui.Lbl(p, "To", 170, 11)
        dtTo = New DateTimePicker With {.Location = New Point(195, 8), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtTo)
        Dim btnShow = Ui.Btn(p, "Show", 315, 6, 70)
        Dim btnPrint = Ui.Btn(p, "Print", 390, 6, 70)

        For Each g In {gridAdj, gridLines}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.Margin = New Padding(0)
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            AddHandler g.DataBindingComplete,
                Sub(s As Object, e As DataGridViewBindingCompleteEventArgs)
                    Dim gg = CType(s, DataGridView)
                    Ui.AutoFormatColumns(gg)
                    For Each colName In {"Before", "Change", "After"}
                        If gg.Columns.Contains(colName) Then gg.Columns(colName).DefaultCellStyle.Format = "#,0.###"
                    Next
                    If gg.Columns.Contains("Saved At") Then gg.Columns("Saved At").DefaultCellStyle.Format = "dd-MM-yyyy hh:mm tt"
                End Sub
        Next
        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 2}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) ' full width, never wider than the screen
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 45))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 55))
        layout.Controls.Add(gridAdj, 0, 0)
        layout.Controls.Add(gridLines, 0, 1)

        Controls.Add(layout)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() RefreshData()
        AddHandler btnPrint.Click, Sub() PrintSelected()
        AddHandler gridAdj.SelectionChanged, Sub() LoadLines()
        RefreshData()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            gridAdj.DataSource = Db.AdjustmentList(dtFrom.Value.Date, dtTo.Value.Date)
            LoadLines()
        Catch ex As Exception
            Ui.Fail("Could not load adjustments: " & ex.Message)
        End Try
    End Sub

    Private Function SelectedNo() As Integer
        Dim row = gridAdj.CurrentRow
        If row Is Nothing OrElse Not gridAdj.Columns.Contains("Adj. No") Then Return 0
        Return CInt(row.Cells("Adj. No").Value)
    End Function

    Private Sub LoadLines()
        Dim no = SelectedNo()
        gridLines.DataSource = If(no = 0, Nothing, Db.AdjustmentLines(no))
    End Sub

    Private Sub PrintSelected()
        Dim no = SelectedNo()
        If no = 0 Then
            Ui.Info("Select an adjustment to print.")
            Return
        End If
        Dim row = gridAdj.CurrentRow
        Dim lines = Db.AdjustmentLines(no)
        Dim d As New PrintDoc With {.Title = "STOCK ADJUSTMENT", .ForceA4 = True, .Footer = "Checked by: ____________________"}
        d.Info("Adj. No", no.ToString())
        d.Info("Date", CDate(row.Cells("Date").Value).ToString("dd-MM-yyyy"))
        d.Info("Remarks", CStr(row.Cells("Remarks").Value))
        d.Info("Entered by", CStr(row.Cells("User").Value))
        d.Columns.AddRange({
            New PrintColumn("#", 3), New PrintColumn("Code", 8), New PrintColumn("Description", 26), New PrintColumn("Unit", 6),
            New PrintColumn("Before", 9, True), New PrintColumn("Change", 9, True), New PrintColumn("After", 9, True),
            New PrintColumn("Reason", 14), New PrintColumn("Value", 11, True)})
        For Each r As DataRow In lines.Rows
            d.Rows.Add({CStr(r("#")), CStr(r("Code")), CStr(r("Description")), CStr(r("Unit")),
                        Ui.Qty(CDec(r("Before"))), CDec(r("Change")).ToString("+0.###;-0.###"), Ui.Qty(CDec(r("After"))),
                        CStr(r("Reason")), Ui.Money(CDec(r("Value")))})
        Next
        d.Total("Value added", Ui.Money(CDec(row.Cells("Value In").Value)))
        d.Total("Value removed", Ui.Money(CDec(row.Cells("Value Out").Value)))
        DocPrinter.Print(d, Me)
    End Sub

End Class
