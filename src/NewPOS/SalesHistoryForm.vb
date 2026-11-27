Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Lists saved invoices (or, with isReturn = True, sales returns) for a date range,
''' with the items of the selected document below. Print reprints the selected document.
''' </summary>
Public Class SalesHistoryForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly isReturn As Boolean
    Private ReadOnly isPurchase As Boolean
    Private ReadOnly noCol As String
    Private ReadOnly amountCol As String

    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly cboType As ComboBox
    Private ReadOnly txtSearch As TextBox
    Private ReadOnly gridDocs As New DataGridView()
    Private ReadOnly gridLines As New DataGridView()
    Private ReadOnly lblSummary As Label

    Public Sub New(Optional isReturn As Boolean = False, Optional isPurchase As Boolean = False)
        Me.isReturn = isReturn
        Me.isPurchase = isPurchase
        noCol = If(isReturn, "Return No", If(isPurchase, "Purchase No", "Invoice No"))
        amountCol = If(isReturn, "Refund", "Payable")
        Dim title = If(isPurchase, If(isReturn, "Purchase Return History", "Purchase History"),
                                   If(isReturn, "Sales Return History", "Sales History"))
        Text = title

        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar(title, t, r)
        If isPurchase Then header.BackColor = Theme.PurchaseBrown
        If isReturn Then header.BackColor = Theme.ReturnRed
        r.Text = "Double-click or Print (Ctrl+P) to reprint"

        Dim filter As New Panel With {.Dock = DockStyle.Top, .Height = 58}
        Ui.Lbl(filter, "From", 10, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(10, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = Date.Today.AddDays(-30)}
        Ui.Add(filter, dtFrom)
        Ui.Lbl(filter, "To", 130, 6)
        dtTo = New DateTimePicker With {.Location = New Point(130, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(filter, dtTo)
        Ui.Lbl(filter, "Type", 250, 6)
        cboType = Ui.Combo(filter, 250, 24, 90, dropDownList:=True)
        cboType.Items.AddRange(New Object() {"ALL", "CASH", "CREDIT"})
        cboType.SelectedIndex = 0
        Dim lblSearch = Ui.Lbl(filter, $"{noCol}. / {If(isPurchase, "Supplier / Bill", "Account")}", 350, 6)
        txtSearch = Ui.Txt(filter, 350, 24, 250)
        Dim btnShow = Ui.Btn(filter, "Show", 610, 22, 75)
        Dim btnToday = Ui.Btn(filter, "Today", 690, 22, 75)
        Dim btnPrint = Ui.Btn(filter, "Print", 770, 22, 75)
        Dim btnEdit As Button = Nothing
        If Not isReturn Then
            ' Opens the selected purchase in Purchase Entry / the selected invoice in Sales Invoice to correct it
            btnEdit = Ui.Btn(filter, "Edit", 850, 22, 75)
            btnEdit.Font = Theme.UiBold
            AddHandler btnEdit.Click, Sub() EditSelected()
        End If
        BindButton(Keys.F5, btnShow)
        BindButton(Keys.Control Or Keys.T, btnToday)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        If btnEdit IsNot Nothing Then BindButton(Keys.Control Or Keys.E, btnEdit)
        BindField(Keys.Control Or Keys.F, txtSearch, lblSearch)

        For Each g In {gridDocs, gridLines}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.Margin = New Padding(0)
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            AddHandler g.DataBindingComplete, Sub(s As Object, e As DataGridViewBindingCompleteEventArgs) Ui.AutoFormatColumns(CType(s, DataGridView))
        Next

        Dim linesCaption As New Label With {.Text = "  Items of the selected " & If(isReturn, "return", If(isPurchase, "purchase", "invoice")),
                                            .AutoSize = True, .Padding = New Padding(0, 4, 0, 4),
                                            .TextAlign = ContentAlignment.MiddleLeft, .Font = Theme.UiBold,
                                            .ForeColor = Theme.GroupText}
        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 3}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) ' full width, never wider than the screen
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 60))
        layout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 40))
        layout.Controls.Add(gridDocs, 0, 0)
        layout.Controls.Add(linesCaption, 0, 1)
        layout.Controls.Add(gridLines, 0, 2)

        lblSummary = New Label With {.Dock = DockStyle.Bottom, .Height = 28, .Font = Theme.UiBold,
                                     .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(layout)
        Controls.Add(lblSummary)
        Controls.Add(filter)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() LoadDocuments()
        AddHandler btnPrint.Click, Sub() PrintSelected()
        AddHandler btnToday.Click,
            Sub()
                dtFrom.Value = Date.Today
                dtTo.Value = Date.Today
                LoadDocuments()
            End Sub
        AddHandler txtSearch.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode = Keys.Enter Then
                    LoadDocuments()
                    e.SuppressKeyPress = True
                End If
            End Sub
        AddHandler gridDocs.SelectionChanged, Sub() LoadLines()
        AddHandler gridDocs.CellDoubleClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex >= 0 Then PrintSelected()
            End Sub

        LoadDocuments()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadDocuments()
    End Sub

    Private Sub LoadDocuments()
        Dim sql As String
        If isPurchase AndAlso isReturn Then
            sql = "SELECT h.PReturnNo AS [Return No], h.ReturnDate AS [Date], h.ReturnType AS [Type],
                          ISNULL(CAST(h.OrigPurchaseNo AS NVARCHAR(20)), '') AS [Against Pur.],
                          ISNULL(h.SupplierTitle, '') AS [Supplier],
                          h.TotalQty AS [Total Qty], h.GrossTotal AS [Total], h.Discount AS [Discount],
                          h.Expenses AS [Expenses], h.Payable AS [Refund], h.CreatedBy AS [User]
                   FROM dbo.PurchaseReturns h
                   WHERE h.ReturnDate BETWEEN @from AND @to
                     AND (@type = 'ALL' OR h.ReturnType = @type)
                     AND (@q = '' OR h.SupplierTitle LIKE '%' + @q + '%' OR CAST(h.PReturnNo AS NVARCHAR(20)) = @q
                          OR CAST(h.OrigPurchaseNo AS NVARCHAR(20)) = @q)
                   ORDER BY h.PReturnNo DESC"
        ElseIf isPurchase Then
            sql = "SELECT h.PurchaseNo AS [Purchase No], h.PurchaseDate AS [Date], h.PurchaseType AS [Type],
                          ISNULL(h.SupplierTitle, '') AS [Supplier], ISNULL(h.BillNo, '') AS [Bill No],
                          h.TotalQty AS [Total Qty], h.GrossTotal AS [Total], h.Discount AS [Discount],
                          h.Expenses AS [Expenses], h.Payable AS [Payable],
                          CASE WHEN h.AddsStock = 1 THEN 'Yes' ELSE 'No (record)' END AS [Stock],
                          h.CreatedBy AS [User],
                          ISNULL(h.EditedBy + ' ' + FORMAT(h.EditedAt, 'dd-MM-yy HH:mm'), '') AS [Edited]
                   FROM dbo.Purchases h
                   WHERE h.PurchaseDate BETWEEN @from AND @to
                     AND (@type = 'ALL' OR h.PurchaseType = @type)
                     AND (@q = '' OR h.SupplierTitle LIKE '%' + @q + '%' OR h.BillNo = @q OR CAST(h.PurchaseNo AS NVARCHAR(20)) = @q)
                   ORDER BY h.PurchaseNo DESC"
        ElseIf isReturn Then
            sql = "SELECT h.ReturnNo AS [Return No], h.ReturnDate AS [Date], h.SaleType AS [Type],
                          ISNULL(CAST(h.OrigInvoiceNo AS NVARCHAR(20)), '') AS [Against Inv.],
                          ISNULL(h.AccountTitle, '') AS [Account], ISNULL(s.Name, '') AS [Salesman],
                          h.TotalQty AS [Total Qty], h.GrossTotal AS [Total], h.Discount AS [Discount],
                          h.Expenses AS [Expenses], h.Payable AS [Refund], h.CreatedBy AS [User]
                   FROM dbo.SalesReturns h
                   LEFT JOIN dbo.Salesmen s ON s.SmCode = h.SmCode
                   WHERE h.ReturnDate BETWEEN @from AND @to
                     AND (@type = 'ALL' OR h.SaleType = @type)
                     AND (@q = '' OR h.AccountTitle LIKE '%' + @q + '%' OR CAST(h.ReturnNo AS NVARCHAR(20)) = @q
                          OR CAST(h.OrigInvoiceNo AS NVARCHAR(20)) = @q)
                   ORDER BY h.ReturnNo DESC"
        Else
            sql = "SELECT h.InvoiceNo AS [Invoice No], h.InvoiceDate AS [Date], h.SaleType AS [Type],
                          ISNULL(h.AccountTitle, '') AS [Account], ISNULL(s.Name, '') AS [Salesman],
                          h.TotalQty AS [Total Qty], h.GrossTotal AS [Total], h.Discount AS [Discount],
                          h.Expenses AS [Expenses], h.Payable AS [Payable], h.CreatedBy AS [User]
                   FROM dbo.SalesInvoices h
                   LEFT JOIN dbo.Salesmen s ON s.SmCode = h.SmCode
                   WHERE h.InvoiceDate BETWEEN @from AND @to
                     AND (@type = 'ALL' OR h.SaleType = @type)
                     AND (@q = '' OR h.AccountTitle LIKE '%' + @q + '%' OR CAST(h.InvoiceNo AS NVARCHAR(20)) = @q)
                   ORDER BY h.InvoiceNo DESC"
        End If

        Try
            Dim dt = Db.Table(sql, Db.P("@from", dtFrom.Value.Date), Db.P("@to", dtTo.Value.Date),
                              Db.P("@type", CStr(cboType.SelectedItem)), Db.P("@q", txtSearch.Text.Trim()))
            gridDocs.DataSource = dt
            Dim amount = If(dt.Rows.Count = 0, 0D, CDec(dt.Compute($"SUM([{amountCol}])", "")))
            lblSummary.Text = $"{If(isReturn, "Returns", If(isPurchase, "Purchases", "Invoices"))}: {dt.Rows.Count}      Total {amountCol}: {Ui.Money(amount)}"
            LoadLines()
        Catch ex As Exception
            Ui.Fail("Could not load the list: " & ex.Message)
        End Try
    End Sub

    Private Function SelectedNo() As Integer?
        Dim row = gridDocs.CurrentRow
        If row Is Nothing OrElse Not gridDocs.Columns.Contains(noCol) Then Return Nothing
        Return CInt(row.Cells(noCol).Value)
    End Function

    Private Sub LoadLines()
        Dim no = SelectedNo()
        If Not no.HasValue Then
            gridLines.DataSource = Nothing
            Return
        End If
        Dim linesTable = If(isPurchase, If(isReturn, "dbo.PurchaseReturnLines", "dbo.PurchaseLines"),
                                        If(isReturn, "dbo.SalesReturnLines", "dbo.SalesInvoiceLines"))
        Dim keyCol = If(isPurchase, If(isReturn, "PReturnNo", "PurchaseNo"), If(isReturn, "ReturnNo", "InvoiceNo"))
        Try
            gridLines.DataSource = Db.Table(
                $"SELECT LineNum AS [#], ISNULL(Code, '') AS [Code], Description AS [Description], Unit AS [Unit],
                         Pks AS [Than], QtyPerPack AS [Q/P], ISNULL(Lengths, '') AS [Than Detail], Qty AS [QTY], Rate AS [Rate], DiscPct AS [Disc %], Value AS [Value]
                  FROM {linesTable} WHERE {keyCol} = @no ORDER BY LineNum",
                Db.P("@no", no.Value))
        Catch ex As Exception
            Ui.Fail("Could not load the items: " & ex.Message)
        End Try
    End Sub

    Private Sub EditSelected()
        Dim no = SelectedNo()
        If Not no.HasValue Then
            Ui.Info(If(isPurchase, "Select the purchase to edit.", "Select the invoice to edit."))
            Return
        End If
        Dim main = Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()
        If main Is Nothing Then Return
        If isPurchase Then main.OpenPurchaseForEdit(no.Value) Else main.OpenInvoiceForEdit(no.Value)
    End Sub

    Private Sub PrintSelected()
        Dim no = SelectedNo()
        If Not no.HasValue Then
            Ui.Info("Select a row to print.")
            Return
        End If
        Try
            If isPurchase Then
                Dim pur = If(isReturn, Db.LoadPurchaseReturn(no.Value), Db.LoadPurchase(no.Value))
                If pur IsNot Nothing Then DocPrinter.Print(PrintDocs.ForPurchase(pur, Nothing, isReturn), Me)
                Return
            End If
            Dim doc = Db.LoadSalesDocument(no.Value, isReturn)
            If doc IsNot Nothing Then DocPrinter.Print(PrintDocs.ForSales(doc, isReturn, Nothing), Me)
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

End Class
