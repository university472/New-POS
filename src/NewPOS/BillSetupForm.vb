Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>
''' Bill Setup: what the customer's bill shows — shop name, address, phone numbers, a logo or a payment QR code at the
''' top, and the thank-you line. The preview on the right shows a sample bill as it will print.
''' </summary>
Public Class BillSetupForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly txtName As TextBox
    Private ReadOnly txtAddress As TextBox
    Private ReadOnly txtPhone As TextBox
    Private ReadOnly rbNone As RadioButton
    Private ReadOnly rbLogo As RadioButton
    Private ReadOnly rbQr As RadioButton
    Private ReadOnly picThumb As PictureBox
    Private ReadOnly txtCaption As TextBox
    Private ReadOnly txtThanks As TextBox
    Private ReadOnly picPreview As PictureBox
    Private ReadOnly lblSaved As Label
    Private imageBytes As Byte()
    Private loading As Boolean

    Public Sub New()
        Text = "Bill Setup"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Bill Setup — the customer's bill", t, r)
        header.BackColor = Theme.TileTeal
        r.Text = "Changes show in the preview; Save to use them"

        Dim p As New Panel With {.Dock = DockStyle.Left, .Width = 600, .AutoScroll = True}
        Ui.Lbl(p, "Shop name (big, at the top of the bill)", 14, 12, bold:=True)
        txtName = Ui.Txt(p, 14, 32, 520)
        txtName.Font = New Font("Segoe UI", 11, FontStyle.Bold)

        Ui.Lbl(p, "Address", 14, 70)
        txtAddress = Ui.Txt(p, 14, 90, 520)
        txtAddress.Multiline = True
        txtAddress.Height = 44

        Ui.Lbl(p, "Telephone / mobile numbers (printed as ""Tel: …"")", 14, 144)
        txtPhone = Ui.Txt(p, 14, 164, 520)
        Ui.Lbl(p, "e.g.  0300-1234567 - 0301-7654321", 14, 188, Theme.GroupText)

        Ui.Lbl(p, "Top of the bill", 14, 222, bold:=True)
        rbNone = New RadioButton With {.Text = "Nothing", .Location = New Point(14, 244), .AutoSize = True}
        rbLogo = New RadioButton With {.Text = "Shop logo (in the middle)", .Location = New Point(100, 244), .AutoSize = True}
        rbQr = New RadioButton With {.Text = "Payment QR code (with text on the left)", .Location = New Point(290, 244), .AutoSize = True}
        For Each rb In {rbNone, rbLogo, rbQr}
            Ui.Add(p, rb)
        Next

        Dim btnChoose = Ui.Btn(p, "Choose picture...", 14, 276, 140)
        Dim btnRemove = Ui.Btn(p, "Remove picture", 14, 308, 140)
        picThumb = New PictureBox With {.Location = New Point(165, 276), .Size = New Size(110, 110), .SizeMode = PictureBoxSizeMode.Zoom,
                                        .BorderStyle = BorderStyle.FixedSingle, .BackColor = Color.White}
        Ui.Add(p, picThumb)
        Ui.Lbl(p, "Logo: a picture file of the shop logo (PNG / JPG)." & vbLf &
                  "QR code: the payment QR picture from your bank," & vbLf &
                  "JazzCash or Easypaisa app (save it as a picture)." & vbLf &
                  "Black on white prints best.", 285, 276, Theme.GroupText)
        Ui.Lbl(p, "Text next to the QR code", 14, 398)
        txtCaption = Ui.Txt(p, 14, 418, 200)

        Ui.Lbl(p, "Thank-you line (bottom of the bill)", 14, 456)
        txtThanks = Ui.Txt(p, 14, 476, 520)
        Ui.Lbl(p, "Printed at the very bottom:  " & ShopProfile.SoftwareCredit, 14, 506, Theme.GroupText)

        Dim btnSave = Ui.Btn(p, "Save", 14, 540, 90)
        btnSave.Font = Theme.UiBold
        Dim btnPrint = Ui.Btn(p, "Print sample bill", 14, 540, 140)
        Dim btnClose = Ui.Btn(p, "Close", 14, 540, 80)
        BindButton(Keys.Control Or Keys.S, btnSave)
        BindButton(Keys.Control Or Keys.P, btnPrint)
        BindButton(Keys.Control Or Keys.W, btnClose)
        btnPrint.Left = btnSave.Right + 6
        btnClose.Left = btnPrint.Right + 6
        lblSaved = Ui.Lbl(p, "", 14, 576, Theme.HeaderGreen, bold:=True)

        ' Preview: the sample bill at about its real size
        Dim previewHost As New Panel With {.Dock = DockStyle.Fill, .AutoScroll = True, .BackColor = Color.FromArgb(200, 200, 200)}
        picPreview = New PictureBox With {.SizeMode = PictureBoxSizeMode.AutoSize, .Location = New Point(20, 12), .BackColor = Color.White}
        previewHost.Controls.Add(picPreview)

        Controls.Add(previewHost)
        Controls.Add(p)
        Controls.Add(header)

        For Each c As Control In New Control() {txtName, txtAddress, txtPhone, txtCaption, txtThanks}
            AddHandler c.TextChanged, Sub() UpdatePreview()
        Next
        For Each rb In {rbNone, rbLogo, rbQr}
            AddHandler rb.CheckedChanged, Sub() UpdatePreview()
        Next
        AddHandler btnChoose.Click, Sub() ChoosePicture()
        AddHandler btnRemove.Click,
            Sub()
                imageBytes = Nothing
                rbNone.Checked = True
                ShowThumb()
                UpdatePreview()
            End Sub
        AddHandler btnSave.Click, Sub() SaveProfile()
        AddHandler btnPrint.Click, Sub() PrintSample()
        AddHandler btnClose.Click, Sub() Close()

        RefreshData()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            ShopProfile.Load()
        Catch ex As Exception
            Ui.Fail("Could not read the bill setup: " & ex.Message)
        End Try
        loading = True
        txtName.Text = ShopProfile.ShopName
        txtAddress.Text = ShopProfile.Address
        txtPhone.Text = ShopProfile.Phone
        txtCaption.Text = ShopProfile.QrCaption
        txtThanks.Text = ShopProfile.ThanksText
        imageBytes = ShopProfile.TopImageBytes
        rbLogo.Checked = ShopProfile.TopMode = ShopProfile.TopLogo
        rbQr.Checked = ShopProfile.TopMode = ShopProfile.TopQr
        rbNone.Checked = Not rbLogo.Checked AndAlso Not rbQr.Checked
        loading = False
        lblSaved.Text = ""
        ShowThumb()
        UpdatePreview()
    End Sub

    Private Function ChosenMode() As String
        If imageBytes Is Nothing Then Return ShopProfile.TopNone
        If rbLogo.Checked Then Return ShopProfile.TopLogo
        If rbQr.Checked Then Return ShopProfile.TopQr
        Return ShopProfile.TopNone
    End Function

    Private Sub ChoosePicture()
        Using dlg As New OpenFileDialog With {.Title = "Choose the logo or QR code picture",
                                              .Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                imageBytes = ShopProfile.PrepareImage(dlg.FileName)
            Catch ex As Exception
                Ui.Fail("This picture could not be opened: " & ex.Message)
                Return
            End Try
        End Using
        ' A picture means the owner wants something at the top: logo unless QR was chosen
        If rbNone.Checked Then rbLogo.Checked = True
        ShowThumb()
        UpdatePreview()
    End Sub

    Private Sub ShowThumb()
        Dim old = picThumb.Image
        picThumb.Image = Nothing
        old?.Dispose()
        If imageBytes Is Nothing Then Return
        Using ms As New MemoryStream(imageBytes)
            picThumb.Image = New Bitmap(Image.FromStream(ms))
        End Using
    End Sub

    ''' <summary>Puts what is typed into the profile (not saved) and draws the sample bill.</summary>
    Private Sub UpdatePreview()
        If loading Then Return
        txtCaption.Enabled = rbQr.Checked
        Dim keep = (ShopProfile.ShopName, ShopProfile.Address, ShopProfile.Phone, ShopProfile.TopMode, ShopProfile.TopImageBytes,
                    ShopProfile.QrCaption, ShopProfile.ThanksText)
        Try
            ApplyTyped()
            Dim old = picPreview.Image
            picPreview.Image = ReceiptLayout.Render(SampleBill(), 110)
            old?.Dispose()
        Catch ex As Exception
            lblSaved.Text = "Preview: " & ex.Message
        Finally
            ' back to the saved profile until Save is pressed (bills printed meanwhile use the saved one)
            ShopProfile.ShopName = keep.Item1 : ShopProfile.Address = keep.Item2 : ShopProfile.Phone = keep.Item3
            ShopProfile.TopMode = keep.Item4 : ShopProfile.TopImageBytes = keep.Item5
            ShopProfile.QrCaption = keep.Item6 : ShopProfile.ThanksText = keep.Item7
            ResetImageCache()
        End Try
        lblSaved.Text = If(lblSaved.Text.StartsWith("Saved"), "", lblSaved.Text)
    End Sub

    Private Sub ApplyTyped()
        ShopProfile.ShopName = txtName.Text.Trim()
        ShopProfile.Address = txtAddress.Text.Trim().Replace(vbCrLf, " ")
        ShopProfile.Phone = txtPhone.Text.Trim()
        ShopProfile.TopMode = ChosenMode()
        ShopProfile.TopImageBytes = imageBytes
        ShopProfile.QrCaption = txtCaption.Text.Trim()
        ShopProfile.ThanksText = txtThanks.Text.Trim()
        ResetImageCache()
    End Sub

    ''' <summary>The profile keeps the decoded picture; after the bytes change it must be read again.</summary>
    Private Sub ResetImageCache()
        ShopProfile.ResetPicture()
    End Sub

    Private Sub SaveProfile()
        If txtName.Text.Trim() = "" Then
            Ui.Warn("Type the shop name.")
            txtName.Focus()
            Return
        End If
        If (rbLogo.Checked OrElse rbQr.Checked) AndAlso imageBytes Is Nothing Then
            Ui.Warn("Choose the picture first (Choose picture...), or select ""Nothing"".")
            Return
        End If
        Try
            ApplyTyped()
            ShopProfile.Save()
            lblSaved.Text = $"Saved {DateTime.Now:hh:mm tt}. New bills use it."
        Catch ex As Exception
            Ui.Fail("Could not save: " & ex.Message)
            RefreshData()
        End Try
    End Sub

    Private Sub PrintSample()
        If Not Ui.Confirm("Print a SAMPLE bill (not a real sale) on the bill printer, to check how it looks?" & vbCrLf &
                          "It uses what is typed on this screen; press Save to keep it.") Then Return
        Dim keep = (ShopProfile.ShopName, ShopProfile.Address, ShopProfile.Phone, ShopProfile.TopMode, ShopProfile.TopImageBytes,
                    ShopProfile.QrCaption, ShopProfile.ThanksText)
        Try
            ApplyTyped()
            DocPrinter.Print(SampleBill(), Me)
        Finally
            ShopProfile.ShopName = keep.Item1 : ShopProfile.Address = keep.Item2 : ShopProfile.Phone = keep.Item3
            ShopProfile.TopMode = keep.Item4 : ShopProfile.TopImageBytes = keep.Item5
            ShopProfile.QrCaption = keep.Item6 : ShopProfile.ThanksText = keep.Item7
            ResetImageCache()
        End Try
    End Sub

    ''' <summary>A made-up bill for the preview (never saved).</summary>
    Private Shared Function SampleBill() As PrintDoc
        Dim s As New SalesInvoiceData With {
            .DocNo = 1234, .InvoiceDate = Date.Today, .CreatedAt = DateTime.Now, .SaleType = "CASH",
            .AccountTitle = "Walk In Customer", .SalesmanName = "Counter", .CreatedBy = AppConfig.CurrentUser,
            .Discount = 100, .AmountReceived = 5000}
        s.Lines.Add(New SalesInvoiceLine With {.Description = "Lawn Printed 3 Pc", .Qty = 1, .Rate = 2500, .Value = 2500})
        s.Lines.Add(New SalesInvoiceLine With {.Description = "Wash & Wear Grey", .Qty = 4.5D, .Rate = 380, .Value = 1710})
        s.Lines.Add(New SalesInvoiceLine With {.Description = "Cotton White (2 than)", .Pks = 2, .Qty = 50, .Rate = 10, .DiscPct = 10, .Value = 450})
        s.GrossTotal = s.Lines.Sum(Function(l) l.Value)
        s.TotalQty = s.Lines.Sum(Function(l) l.Qty)
        s.Payable = s.GrossTotal - s.Discount
        Return PrintDocs.ForSales(s, False, Nothing)
    End Function

End Class
