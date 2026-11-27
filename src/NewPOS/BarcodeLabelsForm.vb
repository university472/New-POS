Imports System.Data
Imports System.Drawing
Imports System.Drawing.Printing
Imports System.Windows.Forms

''' <summary>
''' Barcode labels: tick the products, set how many labels of each, choose the label size and printer, print.
''' Each label has the shop name, product name, the barcode, its number and the price. The number on the label can be
''' scanned or typed in the Barcode box of the Sales Invoice. Products without a barcode get one here.
''' </summary>
Public Class BarcodeLabelsForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly txtSearch As TextBox
    Private ReadOnly cboSize As ComboBox
    Private ReadOnly cboPrinter As ComboBox
    Private ReadOnly cboDigits As ComboBox
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly picPreview As New PictureBox With {.Dock = DockStyle.Fill, .SizeMode = PictureBoxSizeMode.Zoom, .BackColor = Color.White}
    Private ReadOnly lblChosen As Label
    ''' <summary>Product id → number of labels, kept while searching.</summary>
    Private ReadOnly chosen As New Dictionary(Of Integer, Integer)()
    Private data As DataTable
    Private loading As Boolean

    Public Sub New()
        Text = "Barcode Labels"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Barcode Labels", t, r)
        header.BackColor = Theme.TileGray
        r.Text = "Tick products · set Labels · Print"

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 96}
        Dim lblSearch = Ui.Lbl(p, "Search code / barcode / name", 10, 6)
        txtSearch = Ui.Txt(p, 10, 24, 230)
        Ui.Lbl(p, "Label size", 250, 6)
        cboSize = Ui.Combo(p, 250, 24, 250, dropDownList:=True)
        cboSize.Items.AddRange(LabelSizeInfo.All.Cast(Of Object)().ToArray())
        Ui.Lbl(p, "Printer", 510, 6)
        cboPrinter = Ui.Combo(p, 510, 24, 230, dropDownList:=True)
        Ui.Lbl(p, "New barcodes", 750, 6)
        cboDigits = Ui.Combo(p, 750, 24, 95, dropDownList:=True)
        cboDigits.Items.AddRange(New Object() {"4 digits", "6 digits"})

        Dim btnPrint = Ui.Btn(p, "Print Labels", 10, 60, 110)
        btnPrint.Font = Theme.UiBold
        Dim btnAll = Ui.Btn(p, "Tick All Shown", 125, 60, 110)
        Dim btnNone = Ui.Btn(p, "Untick All", 240, 60, 90)
        Dim btnStock = Ui.Btn(p, "Labels = Stock", 335, 60, 110)
        Dim btnMissing = Ui.Btn(p, "Give Barcodes to Products Without One", 450, 60, 260)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        BindField(Keys.F5, txtSearch, lblSearch)

        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        grid.EditMode = DataGridViewEditMode.EditOnEnter
        AddHandler grid.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(grid)
                For Each c As DataGridViewColumn In grid.Columns
                    c.ReadOnly = c.Name <> "Print" AndAlso c.Name <> "Labels"
                Next
                If grid.Columns.Contains("ID") Then grid.Columns("ID").Visible = False
                If grid.Columns.Contains("Description") Then grid.Columns("Description").FillWeight = 250
                If grid.Columns.Contains("Print") Then grid.Columns("Print").FillWeight = 40
                If grid.Columns.Contains("Labels") Then
                    grid.Columns("Labels").FillWeight = 50
                    grid.Columns("Labels").DefaultCellStyle.BackColor = Theme.InputBack
                    grid.Columns("Labels").DefaultCellStyle.Font = Theme.UiBold
                End If
                If grid.Columns.Contains("Stock") Then grid.Columns("Stock").DefaultCellStyle.Format = "#,0.###"
            End Sub
        AddHandler grid.CurrentCellDirtyStateChanged,
            Sub()
                If grid.IsCurrentCellDirty AndAlso grid.CurrentCell.OwningColumn.Name = "Print" Then grid.CommitEdit(DataGridViewDataErrorContexts.Commit)
            End Sub
        AddHandler grid.CellValueChanged, Sub(s As Object, e As DataGridViewCellEventArgs) RowChanged(e.RowIndex)
        AddHandler grid.DataError, Sub(s As Object, e As DataGridViewDataErrorEventArgs) e.Cancel = True
        AddHandler grid.CurrentCellChanged, Sub() ShowPreview()

        Dim side As New Panel With {.Dock = DockStyle.Right, .Width = 300, .Padding = New Padding(8)}
        Dim lblPrev As New Label With {.Dock = DockStyle.Top, .Height = 24, .Text = "Label preview (selected product)", .Font = Theme.UiBold,
                                       .ForeColor = Theme.GroupText}
        lblChosen = New Label With {.Dock = DockStyle.Bottom, .Height = 70, .Font = Theme.UiBold, .ForeColor = Theme.HeaderGreen}
        side.Controls.Add(picPreview)
        side.Controls.Add(lblChosen)
        side.Controls.Add(lblPrev)

        Controls.Add(grid)
        Controls.Add(side)
        Controls.Add(p)
        Controls.Add(header)

        ' Printers installed on this PC; the label printer chosen last time comes first
        For Each name As String In PrinterSettings.InstalledPrinters
            cboPrinter.Items.Add(name)
        Next
        Dim defaultPrinter = New PrinterSettings().PrinterName
        Dim want = If(ShopProfile.LabelPrinter <> "" AndAlso cboPrinter.Items.Contains(ShopProfile.LabelPrinter), ShopProfile.LabelPrinter, defaultPrinter)
        loading = True
        If cboPrinter.Items.Contains(want) Then
            cboPrinter.SelectedItem = want
        ElseIf cboPrinter.Items.Count > 0 Then
            cboPrinter.SelectedIndex = 0
        End If
        cboSize.SelectedItem = If(LabelSizeInfo.All.FirstOrDefault(Function(x) x.Name = ShopProfile.LabelSize), LabelSizeInfo.All(0))
        cboDigits.SelectedIndex = If(ShopProfile.BarcodeDigits = 4, 0, 1)
        loading = False

        AddHandler txtSearch.TextChanged, Sub() LoadProducts()
        AddHandler cboSize.SelectedIndexChanged,
            Sub()
                SaveChoices()
                ShowPreview()
            End Sub
        AddHandler cboPrinter.SelectedIndexChanged, Sub() SaveChoices()
        AddHandler cboDigits.SelectedIndexChanged, Sub() SaveChoices()
        AddHandler btnPrint.Click, Sub() PrintLabels()
        AddHandler btnAll.Click, Sub() TickShown(True, useStock:=False)
        AddHandler btnNone.Click,
            Sub()
                chosen.Clear()
                LoadProducts()
            End Sub
        AddHandler btnStock.Click, Sub() TickShown(True, useStock:=True)
        AddHandler btnMissing.Click, Sub() GiveMissingBarcodes()

        LoadProducts()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadProducts()
    End Sub

    ''' <summary>Products screen → Print Barcode: this product ticked with one label.</summary>
    Public Sub ChooseProduct(productId As Integer, code As String)
        If Not chosen.ContainsKey(productId) Then chosen(productId) = 1
        txtSearch.Text = code
        LoadProducts()
    End Sub

    Private Sub SaveChoices()
        If loading Then Return
        Try
            ShopProfile.LabelSize = If(TryCast(cboSize.SelectedItem, LabelSizeInfo)?.Name, "")
            ShopProfile.LabelPrinter = If(CStr(cboPrinter.SelectedItem), "")
            ShopProfile.BarcodeDigits = If(cboDigits.SelectedIndex = 0, 4, 6)
            ShopProfile.Save()
        Catch ex As Exception
            Ui.Fail("Could not save the label settings: " & ex.Message)
        End Try
    End Sub

    Private Sub LoadProducts()
        Try
            loading = True
            Dim src = Db.ProductTable(txtSearch.Text, "ALL", False)
            data = New DataTable()
            data.Columns.Add("ID", GetType(Integer))
            data.Columns.Add("Print", GetType(Boolean))
            data.Columns.Add("Labels", GetType(Integer))
            data.Columns.Add("Code", GetType(String))
            data.Columns.Add("Barcode", GetType(String))
            data.Columns.Add("Description", GetType(String))
            data.Columns.Add("Unit", GetType(String))
            data.Columns.Add("Rate", GetType(Decimal))
            data.Columns.Add("Stock", GetType(Decimal))
            For Each r As DataRow In src.Rows
                Dim id = CInt(r("ID"))
                Dim n = 0
                chosen.TryGetValue(id, n)
                data.Rows.Add(id, n > 0, If(n > 0, n, 1), r("Code"), r("Barcode"), r("Description"), r("Unit"), r("Rate"), r("Stock Qty"))
            Next
            grid.DataSource = data
        Catch ex As Exception
            Ui.Fail("Could not load products: " & ex.Message)
        Finally
            loading = False
        End Try
        ShowChosen()
        ShowPreview()
    End Sub

    Private Sub RowChanged(rowIndex As Integer)
        If loading OrElse rowIndex < 0 Then Return
        Dim row = grid.Rows(rowIndex)
        Dim id = CInt(row.Cells("ID").Value)
        Dim n = If(TypeOf row.Cells("Labels").Value Is Integer, CInt(row.Cells("Labels").Value), 1)
        If n < 1 Then n = 1
        If n > 500 Then n = 500
        If CBool(row.Cells("Print").Value) Then chosen(id) = n Else chosen.Remove(id)
        ShowChosen()
    End Sub

    Private Sub TickShown(tick As Boolean, useStock As Boolean)
        If data Is Nothing Then Return
        For Each r As DataRow In data.Rows
            Dim n = If(useStock, CInt(Math.Max(1D, Math.Min(500D, Math.Ceiling(CDec(r("Stock")))))), CInt(r("Labels")))
            If tick Then chosen(CInt(r("ID"))) = n Else chosen.Remove(CInt(r("ID")))
        Next
        LoadProducts()
    End Sub

    Private Sub ShowChosen()
        Dim labels = chosen.Values.Sum()
        lblChosen.Text = If(chosen.Count = 0, "No product ticked yet.",
                            $"Ticked: {chosen.Count} product(s)" & vbCrLf & $"Labels to print: {labels}")
    End Sub

    Private Function CurrentSize() As LabelSizeInfo
        Return If(TryCast(cboSize.SelectedItem, LabelSizeInfo), LabelSizeInfo.All(0))
    End Function

    ''' <summary>The selected product's label, drawn at 3 × its size on screen.</summary>
    Private Sub ShowPreview()
        Dim row = grid.CurrentRow
        If row Is Nothing OrElse loading Then
            picPreview.Image = Nothing
            Return
        End If
        Dim ls = CurrentSize()
        Dim item As New LabelItem With {.Barcode = CStr(row.Cells("Barcode").Value), .Description = CStr(row.Cells("Description").Value),
                                        .Rate = CDec(row.Cells("Rate").Value), .Unit = CStr(row.Cells("Unit").Value)}
        Const zoom = 2.6F
        Dim bmp As New Bitmap(CInt(ls.Width * zoom) + 2, CInt(ls.Height * zoom) + 2)
        bmp.SetResolution(100 * zoom, 100 * zoom)
        Using g = Graphics.FromImage(bmp)
            g.Clear(Color.White)
            g.PageUnit = GraphicsUnit.Inch
            g.PageScale = 0.01F
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAliasGridFit
            If item.Barcode = "" Then
                g.DrawString("No barcode yet." & vbCrLf & "Press ""Give Barcodes…""", Theme.UiFont, Brushes.Firebrick, 6, 6)
            Else
                LabelPrinter.DrawLabel(g, item, New RectangleF(0, 0, ls.Width, ls.Height))
            End If
            g.DrawRectangle(Pens.Silver, 0, 0, ls.Width - 0.5F, ls.Height - 0.5F)
        End Using
        Dim old = picPreview.Image
        picPreview.Image = bmp
        old?.Dispose()
    End Sub

    Private Sub GiveMissingBarcodes()
        SaveChoices()
        Dim digits = ShopProfile.BarcodeDigits
        If Not Ui.Confirm($"Give a {digits}-digit barcode number to every product that has none?") Then Return
        Try
            Dim n = Db.FillMissingBarcodes(digits)
            Ui.Info(If(n = 0, "Every product already has a barcode.", $"{n} product(s) got a barcode."))
            LoadProducts()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Sub PrintLabels()
        grid.EndEdit()
        If chosen.Count = 0 Then
            Ui.Info("Tick the products to print (Print column) and set how many labels of each.")
            Return
        End If
        Try
            Dim items As New List(Of LabelItem)()
            Dim noBarcode As New List(Of String)()
            For Each kv In chosen
                Dim p = Db.GetProduct(kv.Key)
                If p Is Nothing Then Continue For
                If p.Barcode = "" Then
                    noBarcode.Add(p.Description)
                    Continue For
                End If
                For i = 1 To kv.Value
                    items.Add(New LabelItem With {.Barcode = p.Barcode, .Description = p.Description, .Rate = p.Rate, .Unit = p.Unit})
                Next
            Next
            If noBarcode.Count > 0 Then
                Ui.Warn("These products have no barcode yet, so they are left out:" & vbCrLf & String.Join(vbCrLf, noBarcode.Take(10)) &
                        vbCrLf & vbCrLf & "Press ""Give Barcodes to Products Without One"" first.")
            End If
            If items.Count = 0 Then Return
            LabelPrinter.Print(items, CurrentSize(), CStr(cboPrinter.SelectedItem), Me)
        Catch ex As Exception
            Ui.Fail("Could not print the labels: " & ex.Message)
        End Try
    End Sub

End Class
