Imports System.Drawing
Imports System.Drawing.Drawing2D

''' <summary>
''' The customer's bill on the 80 mm thermal printer, laid out like a shop receipt:
''' logo or "PAY BY QR" + QR code · shop name · address · Tel · black "Sale Receipt" band · receipt no, date / time,
''' operator, sales person, customer, payment type · Description / Qty / Price / Dis / Total between dotted lines ·
''' Item(s) and Total Qty · Gross Total, Discount, Net Total Rs., Amount Received, Cash Back · thank-you line · Software By.
''' Units are 1/100 inch (the printer's units); fonts are Arial and Courier New, which every Windows PC has.
''' </summary>
Public Module ReceiptLayout

    ''' <summary>Slip length in 1/100 inch for a printable width (measured, not drawn on paper).</summary>
    Public Function Height(doc As PrintDoc, width As Single) As Integer
        Using bmp As New Bitmap(1, 1)
            bmp.SetResolution(100, 100)
            Using g = Graphics.FromImage(bmp)
                g.PageUnit = GraphicsUnit.Inch
                g.PageScale = 0.01F
                Return CInt(Math.Ceiling(Draw(g, New RectangleF(0, 0, width, 100000), doc))) + 10
            End Using
        End Using
    End Function

    ''' <summary>The bill as a picture (for the Bill Setup preview). dpi = picture resolution.</summary>
    Public Function Render(doc As PrintDoc, Optional dpi As Single = 150) As Bitmap
        Const paper = 315.0F, margin = 8.0F
        Dim h = Height(doc, paper - 2 * margin) + 2 * margin
        Dim bmp As New Bitmap(CInt(paper * dpi / 100), CInt(h * dpi / 100))
        bmp.SetResolution(dpi, dpi)
        Using g = Graphics.FromImage(bmp)
            g.Clear(Color.White)
            g.PageUnit = GraphicsUnit.Inch
            g.PageScale = 0.01F
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAliasGridFit
            Draw(g, New RectangleF(margin, margin, paper - 2 * margin, h), doc)
        End Using
        Return bmp
    End Function

    ''' <summary>Draws the bill; returns the y under the last line.</summary>
    Public Function Draw(g As Graphics, area As RectangleF, doc As PrintDoc) As Single
        Dim s = doc.Sale
        Dim isReturn = doc.SaleIsReturn
        Dim x = area.Left, w = area.Width, y = area.Top

        Using fQr As New Font("Arial", 15, FontStyle.Bold),
              fName As New Font("Arial", 15, FontStyle.Bold),
              fAddr As New Font("Arial", 8),
              fTel As New Font("Arial", 8, FontStyle.Bold),
              fBand As New Font("Arial", 9, FontStyle.Bold),
              fLabel As New Font("Arial", 8, FontStyle.Italic),
              fValue As New Font("Arial", 8.5F),
              fValueBold As New Font("Arial", 9, FontStyle.Bold),
              fHead As New Font("Arial", 8, FontStyle.Bold Or FontStyle.Italic),
              fItem As New Font("Arial", 8),
              fItemSmall As New Font("Arial", 7),
              fTotal As New Font("Arial", 8.5F, FontStyle.Bold),
              fNet As New Font("Arial", 12, FontStyle.Bold),
              fThanks As New Font("Courier New", 9),
              fSoft As New Font("Arial", 7.5F, FontStyle.Bold)

            ' ---- Logo, or "PAY BY QR" + QR code ----
            Dim img = ShopProfile.TopImage
            If img IsNot Nothing AndAlso ShopProfile.TopMode = ShopProfile.TopQr Then
                Dim side = Math.Min(105.0F, w * 0.42F)
                Dim imgW = side, imgH = side * img.Height / img.Width
                If imgH > side Then imgH = side : imgW = side * img.Width / img.Height
                Dim qrX = x + w / 2 + 2
                Dim caption = String.Join(vbLf, If(ShopProfile.QrCaption, "").Split({" "c}, StringSplitOptions.RemoveEmptyEntries))
                Using sf As New StringFormat With {.Alignment = StringAlignment.Far, .LineAlignment = StringAlignment.Center}
                    g.DrawString(caption, fQr, Brushes.Black, New RectangleF(x, y, w / 2 - 6, imgH), sf)
                End Using
                DrawPicture(g, img, qrX, y, imgW, imgH)
                y += imgH + 6
            ElseIf img IsNot Nothing AndAlso ShopProfile.TopMode = ShopProfile.TopLogo Then
                Dim maxW = w * 0.85F, maxH = 95.0F
                Dim k = Math.Min(maxW / img.Width, maxH / img.Height)
                Dim imgW = img.Width * k, imgH = img.Height * k
                DrawPicture(g, img, x + (w - imgW) / 2, y, imgW, imgH)
                y += imgH + 6
            End If

            ' ---- Shop name, address, phone ----
            y = Centered(g, ShopProfile.ShopName, fName, x, y, w)
            If ShopProfile.Address <> "" Then y = Centered(g, ShopProfile.Address, fAddr, x, y + 3, w)
            If ShopProfile.Phone <> "" Then y = Centered(g, "Tel: " & ShopProfile.Phone, fTel, x, y + 3, w)
            y += 6

            ' ---- Black band ----
            Dim title = If(isReturn, "Sale Return", If(s.SaleType = "CREDIT", "Credit Sale Receipt", "Sale Receipt"))
            Dim bandH = fBand.GetHeight(g) + 5
            g.FillRectangle(Brushes.Black, x + w * 0.06F, y, w * 0.88F, bandH)
            Using sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                g.DrawString(title, fBand, Brushes.White, New RectangleF(x, y, w, bandH), sf)
            End Using
            y += bandH + 8

            ' ---- Bill details ----
            Dim labelW = 88.0F
            Dim lineH = Math.Max(fLabel.GetHeight(g), fValueBold.GetHeight(g)) + 1
            Dim info = Sub(label As String, value As String, bold As Boolean)
                           Text(g, label, fLabel, x, y, labelW, lineH)
                           Text(g, value, If(bold, fValueBold, fValue), x + labelW, y, w - labelW, lineH)
                           y += lineH
                       End Sub
            info(If(isReturn, "Return No.", "Receipt No."), s.DocNo.ToString(), True)
            Dim at = If(s.CreatedAt, DateTime.Now)
            Text(g, "Date", fLabel, x, y, 30, lineH)
            Text(g, s.InvoiceDate.ToString("dd-MM-yyyy"), fValue, x + 30, y, w / 2 - 30, lineH)
            Text(g, "Time", fLabel, x + w * 0.58F, y, 30, lineH)
            Text(g, at.ToString("HH:mm"), fValue, x + w * 0.58F + 32, y, w * 0.42F - 32, lineH)
            y += lineH
            info("Operator Name:", If(String.IsNullOrWhiteSpace(s.CreatedBy), AppConfig.CurrentUser, s.CreatedBy), False)
            If Not String.IsNullOrWhiteSpace(s.SalesmanName) Then info("Sales Person", s.SalesmanName, False)
            info("Customer Name", If(String.IsNullOrWhiteSpace(s.AccountTitle), "Walk In Customer", s.AccountTitle), False)
            If Not String.IsNullOrWhiteSpace(s.CustomerPhone) Then info("Mobile", s.CustomerPhone, False)
            If isReturn AndAlso s.OrigInvoiceNo.HasValue Then info("Against Bill", s.OrigInvoiceNo.Value.ToString(), False)
            info("Payment Type", If(s.SaleType = "CREDIT", "Credit", "Cash"), False)
            y += 3

            ' ---- Items ----
            ' Description | Qty | Price | Dis | Total
            Dim cols = {x, x + w * 0.4F, x + w * 0.55F, x + w * 0.72F, x + w * 0.82F, x + w}
            y = Dotted(g, x, y, w)
            Dim headH = fHead.GetHeight(g) + 2
            Dim heads = {"Description", "Qty", "Price", "Dis", "Total"}
            For i = 0 To 4
                Text(g, heads(i), fHead, cols(i), y, cols(i + 1) - cols(i), headH, alignRight:=i > 0)
            Next
            y += headH
            y = Dotted(g, x, y, w)

            Dim itemH = fItem.GetHeight(g) + 1
            For Each ln In s.Lines
                Dim descW = cols(1) - cols(0) - 2
                Dim descH = g.MeasureString(ln.Description, fItem, CInt(descW)).Height
                g.DrawString(ln.Description, fItem, Brushes.Black, New RectangleF(cols(0), y, descW, descH + 1))
                Dim disc = Math.Round(ln.Qty * ln.Rate - ln.Value, 2)
                Text(g, Ui.Qty(ln.Qty), fItem, cols(1), y, cols(2) - cols(1), itemH, alignRight:=True)
                Text(g, Amount(ln.Rate), fItem, cols(2), y, cols(3) - cols(2), itemH, alignRight:=True)
                Text(g, If(disc > 0, Amount(disc), ""), fItem, cols(3), y, cols(4) - cols(3), itemH, alignRight:=True)
                Text(g, Amount(ln.Value), fItem, cols(4), y, cols(5) - cols(4), itemH, alignRight:=True)
                y += Math.Max(descH, itemH)
                ' Fabric: the thans on the line, under the name
                Dim detail = ""
                If ln.Pks > 0 Then
                    detail = $"{Ui.Qty(ln.Pks)} than" & If(Not String.IsNullOrEmpty(ln.Lengths) AndAlso FabricLengths.IsList(ln.Lengths) AndAlso
                                                          FabricLengths.Parse(ln.Lengths)?.Distinct().Count() > 1, $" ({ln.Lengths.TrimStart("+"c)})", "")
                End If
                If detail <> "" Then
                    Text(g, "  " & detail, fItemSmall, cols(0), y, w, fItemSmall.GetHeight(g) + 1)
                    y += fItemSmall.GetHeight(g) + 1
                End If
                y += 2
            Next

            y = Dotted(g, x, y, w)
            Text(g, "Item(s)", fItem, x, y, 40, itemH)
            Text(g, s.Lines.Count.ToString(), fValueBold, x + 40, y, 40, itemH)
            Text(g, "Total Qty", fItem, x + w * 0.42F, y, 55, itemH)
            Text(g, Ui.Qty(s.Lines.Sum(Function(l) l.Qty)), fValueBold, x + w * 0.42F + 55, y, 60, itemH)
            y += itemH
            y = Dotted(g, x, y, w) + 4

            ' ---- Totals ----
            Dim split = x + w * 0.63F
            Dim total = Sub(label As String, value As String, f As Font)
                            Dim h = f.GetHeight(g) + 3
                            Text(g, label, f, x, y, split - x - 8, h, alignRight:=True)
                            Text(g, value, f, split, y, x + w - split, h, alignRight:=True)
                            y += h
                        End Sub
            total("Gross Total", Ui.Money(s.GrossTotal), fTotal)
            total("Discount", Ui.Money(s.Discount), fTotal)
            If s.Expenses <> 0 Then total("Expenses", Ui.Money(s.Expenses), fTotal)
            total(If(isReturn, "Net Refund Rs.", "Net Total Rs."), Ui.Money(s.Payable), fNet)
            If s.AmountReceived > 0 AndAlso Not isReturn Then
                y += 3
                total("Amount Received", Ui.Money(s.AmountReceived), fTotal)
                total("Cash Back Rs.", Ui.Money(Math.Max(0D, s.AmountReceived - s.Payable)), fTotal)
            End If
            If doc.PrevBalance.HasValue Then
                y += 3
                total("Previous Balance", Ui.Money(doc.PrevBalance.Value), fTotal)
                total("Total Balance Rs.", Ui.Money(doc.PrevBalance.Value + If(isReturn, -s.Payable, s.Payable)), fTotal)
            End If
            If s.PayBy.HasValue AndAlso Not isReturn Then total("Will pay by", s.PayBy.Value.ToString("dd-MM-yyyy"), fTotal)
            y += 8

            ' ---- Thank you, software ----
            If Not String.IsNullOrWhiteSpace(ShopProfile.ThanksText) Then y = Centered(g, ShopProfile.ThanksText, fThanks, x, y, w) + 6
            Using pen As New Pen(Color.Black, 1.0F)
                g.DrawLine(pen, x, y, x + w, y)
            End Using
            y += 5
            y = Centered(g, ShopProfile.SoftwareCredit, fSoft, x, y, w)
        End Using
        Return y + 4
    End Function

    ''' <summary>Money without ".00" when it is a whole number (more room in the narrow columns).</summary>
    Private Function Amount(v As Decimal) As String
        Return If(v = Math.Round(v), v.ToString("#,0"), v.ToString("#,0.00"))
    End Function

    Private Sub DrawPicture(g As Graphics, img As Image, x As Single, y As Single, w As Single, h As Single)
        Dim keep = g.InterpolationMode
        ' QR codes stay sharp
        g.InterpolationMode = If(ShopProfile.TopMode = ShopProfile.TopQr, InterpolationMode.NearestNeighbor, InterpolationMode.HighQualityBicubic)
        g.DrawImage(img, x, y, w, h)
        g.InterpolationMode = keep
    End Sub

    Private Function Centered(g As Graphics, value As String, f As Font, x As Single, y As Single, w As Single) As Single
        Using sf As New StringFormat With {.Alignment = StringAlignment.Center}
            Dim h = g.MeasureString(value, f, CInt(w), sf).Height
            g.DrawString(value, f, Brushes.Black, New RectangleF(x, y, w, h + 1), sf)
            Return y + h
        End Using
    End Function

    Private Sub Text(g As Graphics, value As String, f As Font, x As Single, y As Single, w As Single, h As Single,
                     Optional alignRight As Boolean = False)
        Using sf As New StringFormat With {.Alignment = If(alignRight, StringAlignment.Far, StringAlignment.Near),
                                           .LineAlignment = StringAlignment.Center, .FormatFlags = StringFormatFlags.NoWrap,
                                           .Trimming = StringTrimming.EllipsisCharacter}
            g.DrawString(If(value, ""), f, Brushes.Black, New RectangleF(x, y, Math.Max(1, w), h), sf)
        End Using
    End Sub

    ''' <summary>Dotted separator line; returns the y under it.</summary>
    Private Function Dotted(g As Graphics, x As Single, y As Single, w As Single) As Single
        Using pen As New Pen(Color.Black, 1.0F) With {.DashStyle = DashStyle.Dot}
            g.DrawLine(pen, x, y + 2, x + w, y + 2)
        End Using
        Return y + 5
    End Function

End Module
