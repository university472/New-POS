Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Printing
Imports System.Windows.Forms

''' <summary>
''' Code 128 barcodes (what every counter scanner reads). Numbers use code set C (two digits per symbol: short bars, easy
''' to scan on a small label; an odd last digit switches to set B); anything with letters uses code set B.
''' </summary>
Public Module Code128

    ' Bar / space widths of the 107 symbols (each symbol: bar, space, bar, space, bar, space; the stop has one more bar).
    Private ReadOnly Patterns As String() = {
        "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
        "221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
        "221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
        "212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
        "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
        "231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
        "314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
        "112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
        "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
        "214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
        "114131", "311141", "411131", "211412", "211214", "211232", "2331112"}

    Private Const StartB As Integer = 104
    Private Const StartC As Integer = 105
    Private Const StopCode As Integer = 106
    ''' <summary>In code set C: switch to code set B.</summary>
    Private Const CodeB As Integer = 100

    ''' <summary>The symbol values of a barcode: start, data, check symbol, stop.</summary>
    Public Function Symbols(text As String) As List(Of Integer)
        If String.IsNullOrEmpty(text) Then Throw New ArgumentException("No barcode number.")
        Dim codes As New List(Of Integer)()
        Dim allDigits = text.All(Function(c) c >= "0"c AndAlso c <= "9"c)
        If allDigits AndAlso (text.Length Mod 2 = 0 OrElse text.Length >= 5) Then
            ' Digits in pairs; an odd last digit is written after a switch to code set B (keeps a 13-digit number narrow)
            codes.Add(StartC)
            Dim pairs = text.Length - (text.Length Mod 2)
            For i = 0 To pairs - 1 Step 2
                codes.Add(CInt(text.Substring(i, 2)))
            Next
            If pairs < text.Length Then
                codes.Add(CodeB)
                codes.Add(AscW(text(text.Length - 1)) - 32)
            End If
        Else
            codes.Add(StartB)
            For Each c In text
                Dim v = AscW(c) - 32
                If v < 0 OrElse v > 95 Then Throw New ArgumentException($"The barcode ""{text}"" has a character that cannot be printed.")
                codes.Add(v)
            Next
        End If
        Dim check = codes(0)
        For i = 1 To codes.Count - 1
            check += codes(i) * i
        Next
        codes.Add(check Mod 103)
        codes.Add(StopCode)
        Return codes
    End Function

    ''' <summary>Widths (in modules) of bar, space, bar, space … from the first bar to the last.</summary>
    Public Function Widths(text As String) As List(Of Integer)
        Dim list As New List(Of Integer)()
        For Each s In Symbols(text)
            list.AddRange(Patterns(s).Select(Function(ch) AscW(ch) - AscW("0"c)))
        Next
        Return list
    End Function

    ''' <summary>
    ''' Draws the bars centred in the rectangle (page units, 1/100 inch) with a quiet zone of 10 modules on both sides.
    ''' Each module is a whole number of printer dots, so all bars of a width come out the same (the scanner needs that).
    ''' </summary>
    Public Sub Draw(g As Graphics, text As String, area As RectangleF)
        Dim w = Widths(text)
        Dim modules = w.Sum() + 20
        ' printer dots per page unit (page unit = 1/100 inch)
        Dim dots = g.DpiX / 100.0F
        Dim moduleDots = Math.Max(1, CInt(Math.Floor(area.Width * dots / modules)))
        Dim moduleUnits = moduleDots / dots
        Dim barsWidth = moduleUnits * (modules - 20)
        Dim x = area.X + (area.Width - barsWidth) / 2
        x = CSng(Math.Round(x * dots) / dots)
        Dim oldSmoothing = g.SmoothingMode
        g.SmoothingMode = SmoothingMode.None
        Dim bar = True
        For Each width In w
            Dim ww = width * moduleUnits
            If bar Then g.FillRectangle(Brushes.Black, x, area.Y, ww, area.Height)
            x += ww
            bar = Not bar
        Next
        g.SmoothingMode = oldSmoothing
    End Sub

End Module

''' <summary>A label size on the Barcode Labels screen. Sizes are in 1/100 inch.</summary>
Public Class LabelSizeInfo
    Public Property Name As String
    Public Property Width As Integer
    Public Property Height As Integer
    ''' <summary>Labels on an A4 sheet (columns × rows), or one label per page on a label printer (0).</summary>
    Public Property Columns As Integer
    Public Property Rows As Integer

    Public ReadOnly Property IsSheet As Boolean
        Get
            Return Columns > 0
        End Get
    End Property

    Public Overrides Function ToString() As String
        Return Name
    End Function

    Public Shared ReadOnly All As LabelSizeInfo() = {
        New LabelSizeInfo With {.Name = "38 x 25 mm  (label printer)", .Width = 150, .Height = 98},
        New LabelSizeInfo With {.Name = "50 x 25 mm  (label printer)", .Width = 197, .Height = 98},
        New LabelSizeInfo With {.Name = "50 x 30 mm  (label printer)", .Width = 197, .Height = 118},
        New LabelSizeInfo With {.Name = "A4 sheet, 3 x 8 labels (70 x 37 mm)", .Width = 275, .Height = 146, .Columns = 3, .Rows = 8}}
End Class

''' <summary>One label to print.</summary>
Public Class LabelItem
    Public Property Barcode As String = ""
    Public Property Description As String = ""
    Public Property Rate As Decimal
    Public Property Unit As String = ""
End Class

''' <summary>Prints barcode labels: shop name, product name, the bars, the number and the price.</summary>
Public NotInheritable Class LabelPrinter

    Private ReadOnly items As List(Of LabelItem)
    Private ReadOnly size As LabelSizeInfo
    Private index As Integer

    Private Sub New(items As List(Of LabelItem), size As LabelSizeInfo)
        Me.items = items
        Me.size = size
    End Sub

    Private Function CreateDocument(printerName As String) As PrintDocument
        Dim pd As New PrintDocument() With {.DocumentName = "Barcode labels"}
        If Not String.IsNullOrWhiteSpace(printerName) Then pd.PrinterSettings.PrinterName = printerName
        pd.OriginAtMargins = False
        If size.IsSheet Then
            Dim a4 = pd.PrinterSettings.PaperSizes.Cast(Of PaperSize)().FirstOrDefault(Function(ps) ps.Kind = PaperKind.A4)
            pd.DefaultPageSettings.PaperSize = If(a4, New PaperSize("A4", 827, 1169))
            pd.DefaultPageSettings.Margins = New Margins(0, 0, 0, 0)
        Else
            pd.DefaultPageSettings.PaperSize = New PaperSize("Label", size.Width, size.Height)
            pd.DefaultPageSettings.Margins = New Margins(0, 0, 0, 0)
            pd.DefaultPageSettings.Landscape = False
        End If
        AddHandler pd.BeginPrint, Sub() index = 0
        AddHandler pd.PrintPage, AddressOf PrintPage
        Return pd
    End Function

    Private Sub PrintPage(sender As Object, e As PrintPageEventArgs)
        Dim g = e.Graphics
        g.PageUnit = GraphicsUnit.Inch
        g.PageScale = 0.01F
        g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAliasGridFit
        ' On paper the drawing starts where the printer can print (its hard margin), in preview at the paper edge:
        ' move back by the hard margin when printing, so the labels land in the same place on the sheet.
        Dim isPreview = CType(sender, PrintDocument).PrintController.IsPreview
        Dim hx = If(isPreview, 0.0F, e.PageSettings.HardMarginX), hy = If(isPreview, 0.0F, e.PageSettings.HardMarginY)
        If size.IsSheet Then
            Dim left = (827 - size.Columns * size.Width) / 2.0F - hx
            Dim top = (1169 - size.Rows * size.Height) / 2.0F - hy
            For r = 0 To size.Rows - 1
                For c = 0 To size.Columns - 1
                    If index >= items.Count Then Exit For
                    DrawLabel(g, items(index), New RectangleF(left + c * size.Width, top + r * size.Height, size.Width, size.Height))
                    index += 1
                Next
            Next
        Else
            DrawLabel(g, items(index), New RectangleF(-hx, -hy, size.Width, size.Height))
            index += 1
        End If
        e.HasMorePages = index < items.Count
    End Sub

    ''' <summary>Draws one label in the rectangle (1/100 inch).</summary>
    Public Shared Sub DrawLabel(g As Graphics, item As LabelItem, rc As RectangleF)
        Dim pad = Math.Max(5.0F, rc.Width * 0.05F)
        Dim inner = RectangleF.Inflate(rc, -pad, -Math.Max(4.0F, rc.Height * 0.05F))
        Dim small = rc.Height < 110
        Using fShop As New Font("Arial", If(small, 5.5F, 6.5F), FontStyle.Bold),
              fName As New Font("Arial", If(small, 6.5F, 7.5F), FontStyle.Bold),
              fNum As New Font("Arial", If(small, 6.5F, 7.5F)),
              fPrice As New Font("Arial", If(small, 7.5F, 9.0F), FontStyle.Bold)
            Dim center As New StringFormat With {.Alignment = StringAlignment.Center, .Trimming = StringTrimming.EllipsisCharacter,
                                                 .FormatFlags = StringFormatFlags.NoWrap}
            Dim leftFmt As New StringFormat With {.Alignment = StringAlignment.Near, .FormatFlags = StringFormatFlags.NoWrap}
            Dim rightFmt As New StringFormat With {.Alignment = StringAlignment.Far, .FormatFlags = StringFormatFlags.NoWrap}
            Dim y = inner.Y
            Dim hShop = fShop.GetHeight(g), hName = fName.GetHeight(g), hNum = Math.Max(fNum.GetHeight(g), fPrice.GetHeight(g))

            g.DrawString(ShopProfile.ShopName, fShop, Brushes.Black, New RectangleF(inner.X, y, inner.Width, hShop), center)
            y += hShop
            g.DrawString(item.Description, fName, Brushes.Black, New RectangleF(inner.X, y, inner.Width, hName), center)
            y += hName + 1
            Dim barH = inner.Bottom - hNum - y
            If barH > 8 AndAlso item.Barcode <> "" Then Code128.Draw(g, item.Barcode, New RectangleF(inner.X, y, inner.Width, barH))
            y += barH
            Dim priceText = "Rs " & item.Rate.ToString("#,0.##") &
                            If(item.Unit <> "" AndAlso Not String.Equals(item.Unit, "PCS", StringComparison.OrdinalIgnoreCase), "/" & item.Unit, "")
            g.DrawString(item.Barcode, fNum, Brushes.Black, New RectangleF(inner.X, y, inner.Width, hNum), leftFmt)
            g.DrawString(priceText, fPrice, Brushes.Black, New RectangleF(inner.X, y - 1, inner.Width, hNum + 2), rightFmt)
        End Using
    End Sub

    ''' <summary>Shows the labels in print preview (or prints them straight away when preview is off in appsettings.json).</summary>
    Public Shared Function Print(items As List(Of LabelItem), size As LabelSizeInfo, printerName As String, owner As IWin32Window) As Boolean
        If items.Count = 0 Then Return False
        Try
            Dim lp As New LabelPrinter(items, size)
            Using pd = lp.CreateDocument(printerName)
                If Not pd.PrinterSettings.IsValid Then
                    Ui.Fail($"Printer ""{pd.PrinterSettings.PrinterName}"" was not found. Choose the label printer on this screen.")
                    Return False
                End If
                If Settings.PrintPreview Then
                    Using dlg As New PrintPreviewDialog With {.Document = pd, .UseAntiAlias = True, .WindowState = FormWindowState.Maximized,
                                                              .Text = "Print preview - barcode labels"}
                        dlg.ShowDialog(owner)
                    End Using
                Else
                    pd.Print()
                End If
            End Using
            Return True
        Catch ex As Exception
            Ui.Fail("Printing failed: " & ex.Message)
            Return False
        End Try
    End Function

    ''' <summary>The pages as images, without a window or the printer (tests).</summary>
    Public Shared Function RenderPages(items As List(Of LabelItem), size As LabelSizeInfo, Optional printerName As String = Nothing) As List(Of Image)
        Dim lp As New LabelPrinter(items, size)
        Using pd = lp.CreateDocument(printerName)
            Dim controller As New PreviewPrintController()
            pd.PrintController = controller
            pd.Print()
            Return controller.GetPreviewPageInfo().Select(Function(pi) pi.Image).ToList()
        End Using
    End Function

End Class
