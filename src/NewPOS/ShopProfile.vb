Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO

''' <summary>
''' What the customer's bill shows at the top and bottom: shop name, address, phone numbers, a logo or a payment QR code,
''' and the thank-you line. Set on the Bill Setup screen; kept in the database (table ShopProfile), so it is in every backup.
''' On first use it starts from appsettings.json (ShopName, ShopAddress, ShopPhone).
''' </summary>
Public Module ShopProfile

    ''' <summary>Printed at the bottom of every bill.</summary>
    Public Const SoftwareCredit As String = "Software By: Umer Tech 03008647649"

    Public Const TopNone As String = "NONE"
    Public Const TopLogo As String = "LOGO"
    Public Const TopQr As String = "QR"

    Public Property ShopName As String = "Ahmad Variety Fabrics"
    Public Property Address As String = ""
    Public Property Phone As String = ""
    ''' <summary>NONE, LOGO (picture in the middle) or QR (caption on the left, QR code on the right).</summary>
    Public Property TopMode As String = TopNone
    Public Property QrCaption As String = "PAY BY QR"
    Public Property ThanksText As String = "*Thanks For Your Visit*"
    ''' <summary>The logo / QR picture as PNG (Nothing = none).</summary>
    Public Property TopImageBytes As Byte()
    ''' <summary>New barcodes: 4 or 6 digits (Barcode Labels screen).</summary>
    Public Property BarcodeDigits As Integer = 6
    ''' <summary>Last label size and label printer chosen on the Barcode Labels screen.</summary>
    Public Property LabelSize As String = ""
    Public Property LabelPrinter As String = ""
    ''' <summary>Not enough stock when selling: STOP, ASK or OFF (see StockGuard). Set in ADMIN → Settings.</summary>
    Public Property StockCheck As String = "ASK"

    Private cachedImage As Image

    ''' <summary>The logo / QR picture, or Nothing.</summary>
    Public ReadOnly Property TopImage As Image
        Get
            If cachedImage Is Nothing AndAlso TopImageBytes IsNot Nothing AndAlso TopImageBytes.Length > 0 Then
                Try
                    Using ms As New MemoryStream(TopImageBytes)
                        cachedImage = New Bitmap(Image.FromStream(ms))
                    End Using
                Catch
                    cachedImage = Nothing
                End Try
            End If
            Return cachedImage
        End Get
    End Property

    ''' <summary>Forget the decoded picture (after TopImageBytes was changed).</summary>
    Public Sub ResetPicture()
        cachedImage = Nothing
    End Sub

    ''' <summary>Reads the profile (first time: makes it from appsettings.json) and applies the shop name to the screens.</summary>
    Public Sub Load()
        Dim dt = Db.Table("SELECT ShopName, Address, Phone, TopMode, TopImage, QrCaption, ThanksText, BarcodeDigits, LabelSize, LabelPrinter, StockCheck
                          FROM dbo.ShopProfile WHERE Id = 1")
        If dt.Rows.Count = 0 Then
            Dim name = If(String.IsNullOrWhiteSpace(Settings.ShopName) OrElse Settings.ShopName = "MY FABRIC SHOP",
                          "Ahmad Variety Fabrics", Settings.ShopName.Trim())
            ShopName = name
            Address = If(Settings.ShopAddress = "Shop address, City", "", If(Settings.ShopAddress, "").Trim())
            Phone = If(Settings.ShopPhone = "Ph: 000-0000000", "", If(Settings.ShopPhone, "").Trim())
            Save()
        Else
            Dim r = dt.Rows(0)
            ShopName = CStr(r("ShopName"))
            Address = If(r.IsNull("Address"), "", CStr(r("Address")))
            Phone = If(r.IsNull("Phone"), "", CStr(r("Phone")))
            TopMode = If(r.IsNull("TopMode"), TopNone, CStr(r("TopMode")))
            TopImageBytes = If(r.IsNull("TopImage"), Nothing, CType(r("TopImage"), Byte()))
            QrCaption = If(r.IsNull("QrCaption"), "PAY BY QR", CStr(r("QrCaption")))
            ThanksText = If(r.IsNull("ThanksText"), "", CStr(r("ThanksText")))
            BarcodeDigits = If(CInt(r("BarcodeDigits")) = 4, 4, 6)
            LabelSize = If(r.IsNull("LabelSize"), "", CStr(r("LabelSize")))
            LabelPrinter = If(r.IsNull("LabelPrinter"), "", CStr(r("LabelPrinter")))
            StockCheck = If({"STOP", "ASK", "OFF"}.Contains(CStr(r("StockCheck"))), CStr(r("StockCheck")), "ASK")
            cachedImage = Nothing
        End If
        Apply()
    End Sub

    Public Sub Save()
        Db.Exec("IF EXISTS (SELECT 1 FROM dbo.ShopProfile WHERE Id = 1)
                     UPDATE dbo.ShopProfile SET ShopName = @n, Address = @a, Phone = @p, TopMode = @m, TopImage = @img,
                            QrCaption = @q, ThanksText = @t, BarcodeDigits = @bd, LabelSize = @ls, LabelPrinter = @lp, StockCheck = @sc,
                            UpdatedAt = SYSDATETIME() WHERE Id = 1
                 ELSE
                     INSERT INTO dbo.ShopProfile (Id, ShopName, Address, Phone, TopMode, TopImage, QrCaption, ThanksText,
                                                  BarcodeDigits, LabelSize, LabelPrinter, StockCheck)
                     VALUES (1, @n, @a, @p, @m, @img, @q, @t, @bd, @ls, @lp, @sc)",
                Db.P("@n", ShopName), Db.P("@a", Address), Db.P("@p", Phone), Db.P("@m", TopMode),
                New Microsoft.Data.SqlClient.SqlParameter("@img", SqlDbType.VarBinary, -1) With {.Value = If(CObj(TopImageBytes), DBNull.Value)},
                Db.P("@q", QrCaption), Db.P("@t", ThanksText), Db.P("@bd", BarcodeDigits),
                Db.P("@ls", If(LabelSize, "")), Db.P("@lp", If(LabelPrinter, "")), Db.P("@sc", If(StockCheck, "ASK")))
        cachedImage = Nothing
        Apply()
    End Sub

    ''' <summary>The rest of the program (title bar, login, A4 prints) uses the same shop name, address and phone.</summary>
    Private Sub Apply()
        Settings.ShopName = ShopName
        Settings.ShopAddress = Address
        Settings.ShopPhone = If(Phone = "", "", "Tel: " & Phone)
    End Sub

    ''' <summary>A picture file made ready for the bill: at most 600 px, stored as PNG (thermal printers print in black and white).</summary>
    Public Function PrepareImage(fileName As String) As Byte()
        Using src = Image.FromFile(fileName)
            Dim scale = Math.Min(1.0, 600.0 / Math.Max(src.Width, src.Height))
            Dim w = Math.Max(1, CInt(src.Width * scale)), h = Math.Max(1, CInt(src.Height * scale))
            Using bmp As New Bitmap(w, h)
                Using g = Graphics.FromImage(bmp)
                    g.Clear(Color.White) ' transparent parts print white
                    ' A QR code must stay sharp: no smoothing when it is made smaller
                    g.InterpolationMode = If(scale < 1.0, InterpolationMode.HighQualityBicubic, InterpolationMode.NearestNeighbor)
                    g.DrawImage(src, 0, 0, w, h)
                End Using
                Using ms As New MemoryStream()
                    bmp.Save(ms, ImageFormat.Png)
                    Return ms.ToArray()
                End Using
            End Using
        End Using
    End Function

End Module
