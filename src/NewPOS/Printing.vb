Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Printing
Imports System.Windows.Forms

#Region "Document model"

Public Class PrintColumn
    Public Property Header As String
    Public Property Weight As Single
    Public Property AlignRight As Boolean

    Public Sub New(header As String, weight As Single, Optional alignRight As Boolean = False)
        Me.Header = header
        Me.Weight = weight
        Me.AlignRight = alignRight
    End Sub
End Class

Public Class PrintTotal
    Public Property Label As String
    Public Property Value As String
    Public Property Bold As Boolean
End Class

''' <summary>
''' What to print. A4 uses Columns/Rows as a table; the thermal slip uses ThermalRows (text left, amount right).
''' </summary>
Public Class PrintDoc
    Public Property Title As String = ""
    ''' <summary>Printed very large under the title (e.g. a token number).</summary>
    Public Property BigText As String = ""
    Public Property InfoLines As New List(Of KeyValuePair(Of String, String))()
    Public Property Columns As New List(Of PrintColumn)()
    Public Property Rows As New List(Of String())()
    Public Property ThermalRows As New List(Of KeyValuePair(Of String, String))()
    Public Property Totals As New List(Of PrintTotal)()
    Public Property Footer As String = ""
    ''' <summary>Always print on A4 (e.g. account statements), whatever PrintFormat says.</summary>
    Public Property ForceA4 As Boolean
    ''' <summary>Sales bill / sales return: on the thermal printer it is drawn as the customer's bill (ReceiptLayout).</summary>
    Public Property Sale As SalesInvoiceData
    Public Property SaleIsReturn As Boolean
    ''' <summary>Credit bill: the customer's balance before this bill.</summary>
    Public Property PrevBalance As Decimal?

    Public Sub Info(label As String, value As String)
        If Not String.IsNullOrWhiteSpace(value) Then InfoLines.Add(New KeyValuePair(Of String, String)(label, value))
    End Sub

    Public Sub ThermalLine(text As String, Optional amount As String = "")
        ThermalRows.Add(New KeyValuePair(Of String, String)(text, amount))
    End Sub

    Public Sub Total(label As String, value As String, Optional bold As Boolean = False)
        Totals.Add(New PrintTotal With {.Label = label, .Value = value, .Bold = bold})
    End Sub
End Class

#End Region

#Region "Builders"

''' <summary>Turns invoices, returns and receipts into PrintDocs.</summary>
Public Module PrintDocs

    Public Function ForSales(doc As SalesInvoiceData, isReturn As Boolean, prevBalance As Decimal?) As PrintDoc
        Dim d As New PrintDoc With {.Title = If(isReturn, "SALES RETURN", "SALES INVOICE"), .Footer = ShopProfile.ThanksText,
                                    .Sale = doc, .SaleIsReturn = isReturn, .PrevBalance = prevBalance}
        d.Info(If(isReturn, "Return No", "Invoice No"), doc.DocNo.ToString())
        d.Info("Date", doc.InvoiceDate.ToString("dd-MM-yyyy"))
        d.Info("Type", doc.SaleType)
        d.Info("Customer", doc.AccountTitle)
        If doc.SaleType = "CREDIT" Then d.Info("Mobile", doc.CustomerPhone)
        If Not isReturn AndAlso doc.PayBy.HasValue Then d.Info("Pay by", doc.PayBy.Value.ToString("dd-MM-yyyy"))
        If isReturn AndAlso doc.OrigInvoiceNo.HasValue Then d.Info("Against Inv.", doc.OrigInvoiceNo.Value.ToString())
        If Not isReturn Then d.Info("Ref No", doc.RefNo)
        d.Info("Salesman", doc.SalesmanName)

        d.Columns.AddRange({
            New PrintColumn("#", 3), New PrintColumn("Code", 8), New PrintColumn("Description", 30),
            New PrintColumn("Unit", 7), New PrintColumn("Than", 6, True), New PrintColumn("Than Detail", 10, True),
            New PrintColumn("Qty", 8, True), New PrintColumn("Rate", 10, True), New PrintColumn("Disc%", 6, True),
            New PrintColumn("Value", 12, True)})

        Dim i = 0
        For Each ln In doc.Lines
            i += 1
            d.Rows.Add({i.ToString(), ln.Code, ln.Description, ln.Unit,
                        If(ln.Pks > 0, Ui.Qty(ln.Pks), ""),
                        If(Not String.IsNullOrEmpty(ln.Lengths), ln.Lengths, If(ln.Pks > 0, Ui.Qty(ln.QtyPerPack), "")),
                        Ui.Qty(ln.Qty), Ui.Money(ln.Rate), If(ln.DiscPct > 0, Ui.Qty(ln.DiscPct), ""), Ui.Money(ln.Value)})

            d.ThermalLine($"{i}. {ln.Description}")
            Dim detail = "    "
            If Not String.IsNullOrEmpty(ln.Lengths) AndAlso FabricLengths.Parse(ln.Lengths)?.Distinct().Count() > 1 Then
                detail &= $"{ln.Pks:0} than ({ln.Lengths}) = "
            ElseIf ln.Pks > 0 Then
                detail &= $"{Ui.Qty(ln.Pks)} than x {Ui.Qty(ln.QtyPerPack)} = "
            End If
            ' For THAN items the quantity is in metres (THAN x THAN/MTR), so don't label it "THAN".
            Dim qtyUnit = If(ln.Pks > 0 OrElse String.Equals(ln.Unit, "THAN", StringComparison.OrdinalIgnoreCase), "", " " & ln.Unit)
            detail &= $"{Ui.Qty(ln.Qty)}{qtyUnit} x {Ui.Money(ln.Rate)}"
            If ln.DiscPct > 0 Then detail &= $" -{Ui.Qty(ln.DiscPct)}%"
            d.ThermalLine(detail, Ui.Money(ln.Value))
        Next

        d.Total("Items / Qty", $"{doc.Lines.Count} / {Ui.Qty(doc.TotalQty)}")
        d.Total("Total", Ui.Money(doc.GrossTotal))
        If doc.Discount <> 0 Then d.Total("Discount", Ui.Money(doc.Discount))
        If doc.Expenses <> 0 Then d.Total("Expenses", Ui.Money(doc.Expenses))
        d.Total(If(isReturn, "REFUND", "PAYABLE"), Ui.Money(doc.Payable), bold:=True)
        If prevBalance.HasValue Then
            Dim sign = If(isReturn, -1D, 1D)
            d.Total("Previous Balance", Ui.Money(prevBalance.Value))
            d.Total("Total Balance", Ui.Money(prevBalance.Value + sign * doc.Payable), bold:=True)
        End If
        Return d
    End Function

    ''' <summary>Purchase (or purchase return) slip: same layout as an invoice, with supplier wording and no shop footer.</summary>
    Public Function ForPurchase(doc As SalesInvoiceData, prevBalance As Decimal?, Optional isReturn As Boolean = False) As PrintDoc
        Dim d = ForSales(doc, isReturn, prevBalance)
        d.Title = If(isReturn, "PURCHASE RETURN", "PURCHASE")
        d.Footer = ""
        d.Sale = Nothing ' purchases keep the plain slip, not the customer's bill
        Dim rename As New Dictionary(Of String, String) From {
            {"Invoice No", "Purchase No"}, {"Customer", "Supplier"}, {"Ref No", "Supplier Bill"},
            {"Against Inv.", "Against Pur."}}
        For i = 0 To d.InfoLines.Count - 1
            Dim kv = d.InfoLines(i)
            Dim newKey As String = Nothing
            If rename.TryGetValue(kv.Key, newKey) Then d.InfoLines(i) = New KeyValuePair(Of String, String)(newKey, kv.Value)
        Next
        Return d
    End Function

    ''' <summary>Payment made to a supplier (voucher).</summary>
    Public Function ForSupplierPayment(no As Integer, paymentDate As Date, supplier As String, mode As String, refNo As String,
                                      remarks As String, amount As Decimal, prevBalance As Decimal?) As PrintDoc
        Dim d As New PrintDoc With {.Title = "PAYMENT VOUCHER", .Footer = "Received by: ____________________"}
        d.Info("Payment No", no.ToString())
        d.Info("Date", paymentDate.ToString("dd-MM-yyyy"))
        d.Info("Paid to", supplier)
        d.Info("Mode", mode)
        d.Info("Cheque / Ref", refNo)
        d.Info("Remarks", remarks)
        If prevBalance.HasValue Then d.Total("Balance Payable", Ui.Money(prevBalance.Value))
        d.Total("AMOUNT PAID", Ui.Money(amount), bold:=True)
        If prevBalance.HasValue Then d.Total("Balance Now", Ui.Money(prevBalance.Value - amount), bold:=True)
        Return d
    End Function

    ''' <summary>Token slip with the token number printed very large.</summary>
    Public Function ForToken(tokenNo As Integer, tokenDate As DateTime, customer As String, phone As String,
                             invoiceNo As String, readyBy As Date?, notes As String) As PrintDoc
        Dim d As New PrintDoc With {.Title = "TOKEN", .BigText = tokenNo.ToString(),
                                    .Footer = "Please bring this token when you collect your goods."}
        d.Info("Date", tokenDate.ToString("dd-MM-yyyy hh:mm tt"))
        d.Info("Customer", customer)
        d.Info("Phone", phone)
        d.Info("Invoice No", invoiceNo)
        If readyBy.HasValue Then d.Info("Ready by", readyBy.Value.ToString("dd-MM-yyyy, dddd"))
        If Not String.IsNullOrWhiteSpace(notes) Then d.ThermalLine(notes)
        Return d
    End Function

    Public Function ForReceipt(no As Integer, receiptDate As Date, account As String, mode As String, refNo As String,
                               remarks As String, amount As Decimal, prevBalance As Decimal?) As PrintDoc
        Dim d As New PrintDoc With {.Title = "PAYMENT RECEIPT", .Footer = "Thank you!"}
        d.Info("Receipt No", no.ToString())
        d.Info("Date", receiptDate.ToString("dd-MM-yyyy"))
        d.Info("Received from", account)
        d.Info("Mode", mode)
        d.Info("Cheque / Ref", refNo)
        d.Info("Remarks", remarks)
        If prevBalance.HasValue Then d.Total("Previous Balance", Ui.Money(prevBalance.Value))
        d.Total("AMOUNT RECEIVED", Ui.Money(amount), bold:=True)
        If prevBalance.HasValue Then d.Total("Balance Now", Ui.Money(prevBalance.Value - amount), bold:=True)
        Return d
    End Function

    ''' <summary>Applies the PrintOnSave setting. Returns True if the user wants the document printed.</summary>
    Public Function ShouldPrintAfterSave(savedMessage As String) As Boolean
        Select Case If(Settings.PrintOnSave, "").Trim().ToUpperInvariant()
            Case "ALWAYS"
                Return True
            Case "NEVER"
                Ui.Info(savedMessage)
                Return False
            Case Else
                Return MessageBox.Show(savedMessage & vbCrLf & vbCrLf & "Print it now?", Ui.AppTitle,
                                       MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes
        End Select
    End Function

End Module

#End Region

''' <summary>Renders a PrintDoc to the printer (or preview) as an 80 mm thermal slip or an A4 page.</summary>
Public NotInheritable Class DocPrinter
    Implements IDisposable

    Private ReadOnly doc As PrintDoc
    Private ReadOnly thermal As Boolean
    Private ReadOnly fShop As Font
    Private ReadOnly fTitle As Font
    Private ReadOnly fNormal As Font
    Private ReadOnly fBold As Font
    Private ReadOnly fSmall As Font

    ' Paging state: 0 = header, 1 = rows, 2 = totals + footer, 3 = done
    Private stage As Integer
    Private rowIndex As Integer
    Private pageNo As Integer

    Private Sub New(doc As PrintDoc, thermal As Boolean)
        Me.doc = doc
        Me.thermal = thermal
        If thermal Then
            fShop = New Font("Segoe UI", 11.0F, FontStyle.Bold)
            fTitle = New Font("Segoe UI", 9.5F, FontStyle.Bold)
            fNormal = New Font("Segoe UI", 7.5F)
            fBold = New Font("Segoe UI", 8.5F, FontStyle.Bold)
            fSmall = New Font("Segoe UI", 6.5F)
        Else
            fShop = New Font("Segoe UI", 18.0F, FontStyle.Bold)
            fTitle = New Font("Segoe UI", 13.0F, FontStyle.Bold)
            fNormal = New Font("Segoe UI", 9.0F)
            fBold = New Font("Segoe UI", 9.5F, FontStyle.Bold)
            fSmall = New Font("Segoe UI", 7.5F)
        End If
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        For Each f In {fShop, fTitle, fNormal, fBold, fSmall}
            f.Dispose()
        Next
    End Sub

    ''' <summary>Prints (or previews) the document using the settings in appsettings.json.</summary>
    Public Shared Function Print(doc As PrintDoc, owner As IWin32Window) As Boolean
        Dim thermal = Not doc.ForceA4 AndAlso String.Equals(Settings.PrintFormat, "Thermal80", StringComparison.OrdinalIgnoreCase)
        Try
            Using printer As New DocPrinter(doc, thermal)
                Using pd = printer.CreateDocument(Settings.PrinterName)
                    If Not pd.PrinterSettings.IsValid Then
                        Ui.Fail($"Printer ""{pd.PrinterSettings.PrinterName}"" was not found." & vbCrLf &
                                "Install a printer or set ""PrinterName"" in appsettings.json.")
                        Return False
                    End If

                    If Settings.PrintPreview Then
                        Using dlg As New PrintPreviewDialog With {.Document = pd, .UseAntiAlias = True,
                                                                  .WindowState = FormWindowState.Maximized,
                                                                  .Text = "Print preview - " & doc.Title}
                            dlg.ShowDialog(owner)
                        End Using
                    Else
                        pd.Print()
                    End If
                End Using
            End Using
            Return True
        Catch ex As Exception
            Ui.Fail("Printing failed: " & ex.Message)
            Return False
        End Try
    End Function

    Private Function CreateDocument(printerName As String) As PrintDocument
        Dim pd As New PrintDocument() With {.DocumentName = doc.Title}
        If Not String.IsNullOrWhiteSpace(printerName) Then pd.PrinterSettings.PrinterName = printerName
        If thermal Then
            ' 80 mm roll = 3.15 in; height is sized to the content so it prints as one slip.
            pd.DefaultPageSettings.Margins = New Margins(8, 8, 8, 8)
            Dim h = If(doc.Sale IsNot Nothing, ReceiptLayout.Height(doc, 315 - 16) + 16, ThermalHeight())
            pd.DefaultPageSettings.PaperSize = New PaperSize("Roll 80mm", 315, h)
        Else
            pd.DefaultPageSettings.Margins = New Margins(50, 50, 50, 50)
        End If
        AddHandler pd.BeginPrint, Sub() Reset()
        AddHandler pd.PrintPage, AddressOf PrintPage
        Return pd
    End Function

    ''' <summary>
    ''' Renders the pages to images without showing a window or sending anything to the printer
    ''' (for saving a slip as an image, and for tests). printerName only supplies page metrics.
    ''' </summary>
    Public Shared Function RenderPages(doc As PrintDoc, thermal As Boolean, Optional printerName As String = Nothing) As List(Of Image)
        Using printer As New DocPrinter(doc, thermal)
            Using pd = printer.CreateDocument(printerName)
                Dim controller As New PreviewPrintController()
                pd.PrintController = controller
                pd.Print()
                Return controller.GetPreviewPageInfo().Select(Function(pi) pi.Image).ToList()
            End Using
        End Using
    End Function

    Private Sub Reset()
        stage = 0
        rowIndex = 0
        pageNo = 0
    End Sub

    ''' <summary>Estimated slip length in 1/100 inch.</summary>
    Private Function ThermalHeight() As Integer
        Dim h = If(String.IsNullOrEmpty(doc.BigText), 0, 70) + 110 + 15 * doc.InfoLines.Count + 12 * doc.ThermalRows.Count + 16 * doc.Totals.Count + 60
        If Not String.IsNullOrWhiteSpace(Settings.ShopAddress) Then h += 14
        If Not String.IsNullOrWhiteSpace(Settings.ShopPhone) Then h += 14
        If Not String.IsNullOrWhiteSpace(doc.Footer) Then h += 12 * (1 + doc.Footer.Length \ 45)
        Return Math.Max(h, 250)
    End Function

#Region "Page rendering"

    Private Sub PrintPage(sender As Object, e As PrintPageEventArgs)
        pageNo += 1
        Dim g = e.Graphics
        g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAliasGridFit
        Dim area As RectangleF = e.MarginBounds
        Dim y = area.Top
        Dim bottom = area.Bottom

        If thermal AndAlso doc.Sale IsNot Nothing Then
            ' The customer's bill: one slip, as long as it needs to be
            ReceiptLayout.Draw(g, area, doc)
            e.HasMorePages = False
            Return
        End If

        If stage = 0 Then
            y = DrawHeader(g, area, y)
            stage = 1
        Else
            y = DrawText(g, $"{doc.Title}  -  page {pageNo}", fSmall, area, y, StringAlignment.Far) + 4
        End If

        If stage = 1 Then
            y = If(thermal, DrawThermalRows(g, area, y, bottom), DrawTable(g, area, y, bottom))
            If stage = 1 Then
                e.HasMorePages = True
                Return
            End If
        End If

        If stage = 2 Then
            Dim needed = TotalsHeight(g) + 3 * fSmall.GetHeight(g) + 20
            If y + needed > bottom AndAlso y > area.Top + 150 Then
                e.HasMorePages = True
                Return
            End If
            y = DrawTotals(g, area, y)
            DrawFooter(g, area, y)
            stage = 3
        End If
        e.HasMorePages = False
    End Sub

    Private Function DrawHeader(g As Graphics, area As RectangleF, y As Single) As Single
        y = DrawText(g, Settings.ShopName, fShop, area, y, StringAlignment.Center)
        If Not String.IsNullOrWhiteSpace(Settings.ShopAddress) Then y = DrawText(g, Settings.ShopAddress, fSmall, area, y, StringAlignment.Center, wrap:=True)
        If Not String.IsNullOrWhiteSpace(Settings.ShopPhone) Then y = DrawText(g, Settings.ShopPhone, fSmall, area, y, StringAlignment.Center)
        y += 4
        y = Rule(g, area, y)

        If thermal Then
            y = DrawText(g, doc.Title, fTitle, area, y, StringAlignment.Center) + 2
            If Not String.IsNullOrEmpty(doc.BigText) Then
                Using fBig As New Font("Segoe UI", 40.0F, FontStyle.Bold)
                    y = DrawText(g, doc.BigText, fBig, area, y, StringAlignment.Center) + 2
                End Using
            End If
            For Each kv In doc.InfoLines
                y = DrawPair(g, kv.Key & ":", kv.Value, fNormal, fNormal, area, y, valueRight:=False)
            Next
        Else
            ' Title in a shaded band, then info lines in two columns
            Dim band As New RectangleF(area.Left, y, area.Width, fTitle.GetHeight(g) + 8)
            g.FillRectangle(Brushes.Gainsboro, band)
            DrawText(g, doc.Title, fTitle, New RectangleF(area.Left, y + 4, area.Width, band.Height), y + 4, StringAlignment.Center)
            y += band.Height + 8
            If Not String.IsNullOrEmpty(doc.BigText) Then
                Using fBig As New Font("Segoe UI", 54.0F, FontStyle.Bold)
                    y = DrawText(g, doc.BigText, fBig, area, y, StringAlignment.Center) + 6
                End Using
            End If
            Dim half = area.Width / 2
            Dim lineH = fNormal.GetHeight(g) + 3
            For i = 0 To doc.InfoLines.Count - 1
                Dim kv = doc.InfoLines(i)
                Dim col = New RectangleF(area.Left + (i Mod 2) * half, y + (i \ 2) * lineH, half - 10, lineH)
                DrawPair(g, kv.Key & ":", kv.Value, fBold, fNormal, col, col.Top, valueRight:=False)
            Next
            y += ((doc.InfoLines.Count + 1) \ 2) * lineH + 6
        End If
        Return Rule(g, area, y)
    End Function

    Private Function DrawThermalRows(g As Graphics, area As RectangleF, y As Single, bottom As Single) As Single
        Dim lineH = fNormal.GetHeight(g) + 1
        While rowIndex < doc.ThermalRows.Count
            If y + lineH > bottom Then Return y
            Dim kv = doc.ThermalRows(rowIndex)
            y = DrawPair(g, kv.Key, kv.Value, fNormal, fNormal, area, y, valueRight:=True)
            rowIndex += 1
        End While
        stage = 2
        Return If(doc.ThermalRows.Count = 0, y, Rule(g, area, y + 2))
    End Function

    Private Function DrawTable(g As Graphics, area As RectangleF, y As Single, bottom As Single) As Single
        If doc.Columns.Count = 0 Then
            stage = 2
            Return y
        End If

        Dim totalWeight = doc.Columns.Sum(Function(c) c.Weight)
        Dim xs As New List(Of Single)()
        Dim x = area.Left
        For Each c In doc.Columns
            xs.Add(x)
            x += area.Width * c.Weight / totalWeight
        Next
        xs.Add(area.Right)

        Dim rowH = fNormal.GetHeight(g) + 6
        ' Column header
        g.FillRectangle(Brushes.Gainsboro, area.Left, y, area.Width, rowH)
        For i = 0 To doc.Columns.Count - 1
            DrawCell(g, doc.Columns(i).Header, fBold, xs(i), xs(i + 1), y, rowH, doc.Columns(i).AlignRight)
        Next
        y += rowH

        Using pen As New Pen(Color.Silver, 1)
            While rowIndex < doc.Rows.Count
                If y + rowH > bottom Then Return y
                Dim row = doc.Rows(rowIndex)
                For i = 0 To doc.Columns.Count - 1
                    DrawCell(g, If(i < row.Length, row(i), ""), fNormal, xs(i), xs(i + 1), y, rowH, doc.Columns(i).AlignRight)
                Next
                y += rowH
                g.DrawLine(pen, area.Left, y, area.Right, y)
                rowIndex += 1
            End While
        End Using
        stage = 2
        Return y + 6
    End Function

    Private Function TotalsHeight(g As Graphics) As Single
        Return doc.Totals.Count * (fBold.GetHeight(g) + 3) + 10
    End Function

    Private Function DrawTotals(g As Graphics, area As RectangleF, y As Single) As Single
        If doc.Totals.Count = 0 Then Return y
        Dim block = If(thermal, area, New RectangleF(area.Right - area.Width * 0.42F, y, area.Width * 0.42F, 0))
        For Each t In doc.Totals
            Dim f = If(t.Bold, fBold, fNormal)
            y = DrawPair(g, t.Label, t.Value, f, f, block, y, valueRight:=True) + 3
        Next
        Return Rule(g, area, y + 2)
    End Function

    Private Sub DrawFooter(g As Graphics, area As RectangleF, y As Single)
        If Not String.IsNullOrWhiteSpace(doc.Footer) Then
            y = DrawText(g, doc.Footer, fSmall, area, y + 2, StringAlignment.Center, wrap:=True)
        End If
        DrawText(g, $"Printed {DateTime.Now:dd-MM-yyyy hh:mm tt} by {AppConfig.CurrentUser}", fSmall, area, y + 4, StringAlignment.Center)
    End Sub

#End Region

#Region "Drawing helpers"

    Private Function DrawText(g As Graphics, text As String, f As Font, area As RectangleF, y As Single,
                              align As StringAlignment, Optional wrap As Boolean = False) As Single
        Using sf As New StringFormat With {.Alignment = align}
            Dim h As Single
            If wrap Then
                h = g.MeasureString(text, f, CInt(area.Width), sf).Height
            Else
                sf.FormatFlags = StringFormatFlags.NoWrap
                sf.Trimming = StringTrimming.EllipsisCharacter
                h = f.GetHeight(g)
            End If
            g.DrawString(text, f, Brushes.Black, New RectangleF(area.Left, y, area.Width, h + 2), sf)
            Return y + h
        End Using
    End Function

    ''' <summary>Label on the left, value on the right (or right after the label).</summary>
    Private Function DrawPair(g As Graphics, label As String, value As String, fLabel As Font, fValue As Font,
                              area As RectangleF, y As Single, valueRight As Boolean) As Single
        Dim h = Math.Max(fLabel.GetHeight(g), fValue.GetHeight(g))
        If valueRight Then
            Dim valueW = If(String.IsNullOrEmpty(value), 0, g.MeasureString(value, fValue).Width + 10)
            DrawCell(g, label, fLabel, area.Left, area.Right - valueW, y, h, False)
            If valueW > 0 Then DrawCell(g, value, fValue, area.Right - valueW, area.Right, y, h, True)
        Else
            Dim labelW = g.MeasureString(label, fLabel).Width + 10
            DrawCell(g, label, fLabel, area.Left, area.Left + labelW, y, h, False)
            DrawCell(g, value, fValue, area.Left + labelW, area.Right, y, h, False)
        End If
        Return y + h
    End Function

    Private Sub DrawCell(g As Graphics, text As String, f As Font, x1 As Single, x2 As Single, y As Single, h As Single, alignRight As Boolean)
        Using sf As New StringFormat With {
            .Alignment = If(alignRight, StringAlignment.Far, StringAlignment.Near),
            .LineAlignment = StringAlignment.Center,
            .FormatFlags = StringFormatFlags.NoWrap,
            .Trimming = StringTrimming.EllipsisCharacter}
            g.DrawString(text, f, Brushes.Black, New RectangleF(x1 + 2, y, Math.Max(0, x2 - x1 - 4), h), sf)
        End Using
    End Sub

    ''' <summary>Horizontal separator: dashed on slips, solid on A4.</summary>
    Private Function Rule(g As Graphics, area As RectangleF, y As Single) As Single
        Using pen As New Pen(Color.Black, If(thermal, 1.0F, 1.5F))
            If thermal Then pen.DashStyle = DashStyle.Dash
            g.DrawLine(pen, area.Left, y + 2, area.Right, y + 2)
        End Using
        Return y + 6
    End Function

#End Region

End Class
