Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Add or edit one product, with validation:
''' errors (must be fixed): required fields, lengths, numbers, duplicate code / barcode;
''' warnings (confirm once): same name as another product, sale rate below cost, zero sale rate.
''' Stock can only be entered as opening stock when adding; after that it moves through purchases and sales.
''' </summary>
Public Class ProductEditDialog
    Inherits Form

    Private ReadOnly productId As Integer
    Private ReadOnly original As ProductInfo
    Private ReadOnly fromPurchase As Boolean
    ''' <summary>Fabric, new product: how many thans the opening meters are (txtStock then holds their total).</summary>
    Private ReadOnly txtOpenThan As TextBox
    Private ReadOnly lblOpenThan As Label
    Private scaled As Boolean
    ''' <summary>A layout position in the form's own units (scaled once the form has been scaled for the screen).</summary>
    Private Function U(v As Integer) As Integer
        Return If(scaled, Ui.Px(v), v)
    End Function

    Private ReadOnly txtCode As TextBox
    Private ReadOnly txtBarcode As TextBox
    Private ReadOnly txtDescription As TextBox
    Private ReadOnly cboUnit As ComboBox
    Private ReadOnly txtThanMtr As TextBox
    Private ReadOnly txtCost As TextBox
    Private ReadOnly txtRate As TextBox
    Private ReadOnly lblMargin As Label
    Private ReadOnly txtStock As TextBox
    Private ReadOnly lblStockCaption As Label
    Private ReadOnly lblStockNote As Label
    Private ReadOnly chkFabric As CheckBox
    Private ReadOnly lblRolls As Label
    Private ReadOnly btnSetThans As Button
    Private ReadOnly chkActive As CheckBox
    Private ReadOnly lblErrors As Label
    Private ReadOnly btnSaveNew As Button
    Private ReadOnly errorIcons As New ErrorProvider() With {.BlinkStyle = ErrorBlinkStyle.NeverBlink}
    ''' <summary>The barcode number made for a new product (unchanged = still the automatic one).</summary>
    Private autoBarcode As String = ""
    Private ReadOnly txtAlert As TextBox
    Private ReadOnly txtAlertThan As TextBox
    Private ReadOnly lblAlertUnit As Label
    Private ReadOnly lblAlertThan As Label
    Private ReadOnly focusAlert As Boolean

    ''' <summary>Id of the product saved last (0 if nothing was saved).</summary>
    Public Property SavedId As Integer
    ''' <summary>How many products were saved while the dialog was open (Save &amp; New can save several).</summary>
    Public Property SavedCount As Integer

    ''' <param name="productId">0 = add a new product.</param>
    ''' <param name="prefill">Opened from Purchase Entry: the new product is filled from the bill line and gets no opening stock
    ''' (its stock comes from the purchase itself).</param>
    Public Sub New(Optional productId As Integer = 0, Optional prefill As ProductInfo = Nothing, Optional focusAlert As Boolean = False)
        Me.focusAlert = focusAlert
        Me.productId = productId
        fromPurchase = prefill IsNot Nothing AndAlso productId = 0
        If productId <> 0 Then original = Db.GetProduct(productId)
        Dim isNew = original Is Nothing

        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        BackColor = Theme.AppBack
        Text = If(isNew, "Add Product", $"Edit Product - {original.Code}")
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        KeyPreview = True
        ClientSize = New Size(760, 520)

        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar(If(isNew, "Add Product", "Edit Product"), t, r)
        header.BackColor = Theme.TileOrange
        r.Text = "Fields marked * are required"
        Controls.Add(header)

        Const lx = 20, fx = 150
        Ui.Lbl(Me, "Code *", lx, 55, bold:=True)
        txtCode = Ui.Txt(Me, fx, 52, 130)
        txtCode.MaxLength = 30
        Dim btnNextCode = Ui.Btn(Me, "Next free code", fx + 140, 51, 115)
        btnNextCode.TabStop = False

        Ui.Lbl(Me, "Barcode", lx, 90)
        txtBarcode = Ui.Txt(Me, fx, 87, 200)
        txtBarcode.MaxLength = 50
        Dim btnNewBarcode = Ui.Btn(Me, "New number", fx + 207, 86, 90)
        btnNewBarcode.TabStop = False
        Ui.Lbl(Me, "or scan one", fx + 302, 90, Theme.GroupText)
        AddHandler btnNewBarcode.Click,
            Sub()
                txtBarcode.Text = Db.NewBarcode(ShopProfile.BarcodeDigits, txtCode.Text)
                autoBarcode = txtBarcode.Text
            End Sub
        ' 4-digit barcodes follow the code while the barcode is still the one made automatically
        AddHandler txtCode.TextChanged,
            Sub()
                If original Is Nothing AndAlso ShopProfile.BarcodeDigits = 4 AndAlso txtBarcode.Text = autoBarcode AndAlso autoBarcode <> "" Then
                    Try
                        txtBarcode.Text = Db.NewBarcode(4, txtCode.Text)
                        autoBarcode = txtBarcode.Text
                    Catch
                    End Try
                End If
            End Sub

        Ui.Lbl(Me, "Description *", lx, 125, bold:=True)
        txtDescription = Ui.Txt(Me, fx, 122, 370)
        txtDescription.MaxLength = 200

        Ui.Lbl(Me, "Unit *", lx, 160, bold:=True)
        cboUnit = Ui.Combo(Me, fx, 157, 110, dropDownList:=True)
        cboUnit.Items.AddRange(Db.LoadUnits().Cast(Of Object)().ToArray())
        Ui.Lbl(Me, "THAN/MTR", fx + 130, 160)
        txtThanMtr = Ui.NumTxt(Me, fx + 205, 157, 80)
        Ui.Lbl(Me, "usual length of one than", fx + 292, 160, Theme.GroupText)

        chkFabric = New CheckBox With {.Text = "Fabric — kept in Than, sold by meter / gaz", .Location = New Point(fx, 187), .AutoSize = True}
        Ui.Add(Me, chkFabric)

        Ui.Lbl(Me, "Cost Price", lx, 220)
        txtCost = Ui.NumTxt(Me, fx, 217, 110)
        Ui.Lbl(Me, "Sale Rate *", fx + 130, 220, bold:=True)
        txtRate = Ui.NumTxt(Me, fx + 205, 217, 110)
        txtRate.Font = Theme.UiBold
        lblMargin = Ui.Lbl(Me, "", fx, 246, Theme.GroupText)

        lblStockCaption = Ui.Lbl(Me, If(isNew, "Opening Stock", "Stock in hand"), lx, 275)
        ' Opening stock: a quantity, or for fabric the thans in bill notation (8x28+42)
        txtStock = Ui.Txt(Me, fx, 272, 110, isReadOnly:=Not isNew)
        txtStock.TextAlign = HorizontalAlignment.Right
        AddHandler txtStock.KeyPress,
            Sub(s As Object, e As KeyPressEventArgs)
                If Not (Char.IsControl(e.KeyChar) OrElse Char.IsDigit(e.KeyChar) OrElse ".+xX*".Contains(e.KeyChar)) Then e.Handled = True
            End Sub
        lblStockNote = Ui.Lbl(Me, If(isNew, "quantity in the shop now (can be 0)", "changes through purchases, sales, returns and Stock Adjustment"),
                              fx + 120, 275, Theme.GroupText)
        ' Fabric: opening THAN (how many) + total meters, like the purchase entry
        txtOpenThan = Ui.NumTxt(Me, fx, 272, 50)
        txtOpenThan.Visible = False
        lblOpenThan = Ui.Lbl(Me, "than", fx + 54, 275)
        lblOpenThan.Visible = False
        Dim stockTab = txtStock.TabIndex
        txtOpenThan.TabIndex = stockTab
        txtStock.TabIndex = stockTab + 1
        AddHandler txtOpenThan.TextChanged, Sub() ShowOpeningThans()

        AddHandler txtThanMtr.TextChanged, Sub() ShowOpeningThans()
        ' What "opening stock" means, for a new product typed here (not from Purchase Entry)
        If isNew AndAlso Not fromPurchase Then
            Ui.Lbl(Me, "Opening Stock = goods ALREADY in the shop today (old stock). Goods you buy from now on: Purchase Entry.",
                   fx, 300, Theme.GroupText)
        End If

        lblRolls = Ui.Lbl(Me, "", fx, 300, Theme.HeaderGreen, bold:=True)
        btnSetThans = Ui.Btn(Me, "Set thans in stock…", 400, 296, 140)
        btnSetThans.TabStop = False
        btnSetThans.Visible = False

        Ui.Lbl(Me, "Stock alert at", lx, 348)
        txtAlert = Ui.NumTxt(Me, fx, 345, 80)
        lblAlertUnit = Ui.Lbl(Me, "m", fx + 85, 348)
        lblAlertThan = Ui.Lbl(Me, "or", fx + 130, 348)
        txtAlertThan = Ui.NumTxt(Me, fx + 155, 345, 50)
        Ui.Lbl(Me, "than", fx + 210, 348)
        Ui.Lbl(Me, "fill one or both · blank = no alert", fx + 250, 348, Theme.GroupText)
        chkActive = New CheckBox With {.Text = "Active (shown in sales and purchases)", .Location = New Point(fx, 378), .AutoSize = True, .Checked = True}
        Ui.Add(Me, chkActive)

        lblErrors = New Label With {.Location = New Point(lx, 404), .Size = New Size(720, 62), .ForeColor = Theme.MoneyRed, .UseMnemonic = False,
                                    .Font = New Font("Segoe UI", 8.75F)}
        Ui.Add(Me, lblErrors)

        btnSaveNew = Ui.Btn(Me, "Save && New", 400, 470, 110)
        Dim btnSave = Ui.Btn(Me, "Save", 515, 470, 110)
        btnSave.Font = Theme.UiBold
        Dim btnCancel = Ui.Btn(Me, "Cancel", 630, 470, 110)
        btnSaveNew.Visible = isNew
        CancelButton = btnCancel

        AddHandler btnNextCode.Click, Sub() txtCode.Text = Db.NextProductCode()
        AddHandler cboUnit.SelectedIndexChanged, Sub() UnitChanged()
        AddHandler chkFabric.CheckedChanged, Sub() FabricChanged()
        AddHandler txtStock.TextChanged, Sub() ShowOpeningThans()
        AddHandler btnSetThans.Click, Sub() SetThansInStock()
        AddHandler txtCost.TextChanged, Sub() ShowMargin()
        AddHandler txtRate.TextChanged, Sub() ShowMargin()
        AddHandler btnSave.Click, Sub() TrySave(closeAfter:=True)
        AddHandler btnSaveNew.Click, Sub() TrySave(closeAfter:=False)
        AddHandler btnCancel.Click, Sub() DialogResult = If(SavedCount > 0, DialogResult.OK, DialogResult.Cancel)

        If isNew Then
            ClearForNew()
            If fromPurchase Then
                txtDescription.Text = prefill.Description
                If cboUnit.Items.Contains(prefill.Unit) Then cboUnit.SelectedItem = prefill.Unit
                chkFabric.Checked = prefill.TrackRolls
                txtCost.Text = prefill.CostPrice.ToString("0.00")
                txtRate.Text = prefill.Rate.ToString("0.00")
                btnSaveNew.Visible = False
            End If
        Else
            txtCode.Text = original.Code
            txtBarcode.Text = original.Barcode
            txtDescription.Text = original.Description
            cboUnit.SelectedItem = If(cboUnit.Items.Contains(original.Unit), original.Unit, Nothing)
            txtThanMtr.Text = Ui.Qty(original.ThanMtr)
            txtCost.Text = original.CostPrice.ToString("0.00")
            txtRate.Text = original.Rate.ToString("0.00")
            txtStock.Text = Ui.Qty(original.StockQty)
            chkActive.Checked = original.IsActive
            txtAlert.Text = If(original.AlertQty.HasValue, Ui.Qty(original.AlertQty.Value), "")
            txtAlertThan.Text = If(original.AlertThans.HasValue, original.AlertThans.Value.ToString(), "")
            chkFabric.Checked = original.TrackRolls
            ShowRolls()
        End If
        FabricChanged()
        If fromPurchase Then
            ' After FabricChanged, which may reset THAN/MTR for a fabric product
            If prefill.ThanMtr > 0 AndAlso txtThanMtr.Enabled Then txtThanMtr.Text = Ui.Qty(prefill.ThanMtr)
            txtStock.Text = ""
            txtStock.ReadOnly = True
            txtStock.TabStop = False
            lblStockCaption.Text = "Opening Stock"
            lblStockNote.Text = "none — the stock comes from this purchase"
            lblStockNote.ForeColor = Theme.HeaderGreen
            Text = "Add Product (from Purchase Entry)"
        End If

        Ui.ScaleForDpi(Me)
        scaled = True
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.Control Or Keys.S
                TrySave(closeAfter:=True)
                Return True
            Case Keys.Enter
                Dim c = ActiveControl
                If c IsNot Nothing AndAlso Not TypeOf c Is Button Then
                    If c Is txtStock OrElse (c Is txtRate AndAlso (original IsNot Nothing OrElse fromPurchase)) Then
                        TrySave(closeAfter:=Not btnSaveNew.Visible)
                    Else
                        SelectNextControl(c, True, True, True, True)
                    End If
                    Return True
                End If
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        If focusAlert Then
            txtAlert.Focus()
            txtAlert.SelectAll()
        ElseIf fromPurchase Then
            txtDescription.Focus()
            txtDescription.SelectAll()
        ElseIf original Is Nothing Then
            txtBarcode.Focus()
            txtBarcode.SelectAll()
        Else
            txtDescription.Focus()
        End If
    End Sub

    Private Sub ClearForNew()
        autoBarcode = ""
        txtAlert.Text = ""
        txtAlertThan.Text = ""
        txtCode.Text = Db.NextProductCode()
        ' Every new product gets a barcode number for its label; a scanned maker's barcode replaces it
        Try
            txtBarcode.Text = Db.NewBarcode(ShopProfile.BarcodeDigits, txtCode.Text)
        Catch
            txtBarcode.Text = ""
        End Try
        autoBarcode = txtBarcode.Text
        txtDescription.Text = ""
        If cboUnit.SelectedItem Is Nothing Then cboUnit.SelectedItem = If(cboUnit.Items.Contains("MTR"), "MTR", Nothing)
        txtThanMtr.Text = If(String.Equals(CStr(cboUnit.SelectedItem), "THAN"), txtThanMtr.Text, "1")
        txtCost.Text = "0.00"
        txtRate.Text = "0.00"
        txtStock.Text = If(chkFabric.Checked, "", "0")
        txtOpenThan.Text = ""
        chkActive.Checked = True
        ClearErrors()
    End Sub

    ''' <summary>THAN/MTR only matters for fabric (and the old THAN unit); other products always use 1.</summary>
    Private Sub UnitChanged()
        Dim usesThan = String.Equals(CStr(cboUnit.SelectedItem), "THAN") OrElse chkFabric.Checked
        txtThanMtr.Enabled = usesThan
        If txtAlertThan IsNot Nothing Then
            ' Alert by thans only for fabric; the quantity alert is in the product's unit (m / gaz / PCS …)
            txtAlertThan.Enabled = chkFabric.Checked
            lblAlertUnit.Text = If(chkFabric.Checked, If(CStr(cboUnit.SelectedItem) = "GAZ", "gaz", "m"), If(CStr(cboUnit.SelectedItem), ""))
        End If
        If Not usesThan Then
            txtThanMtr.Text = "1"
        ElseIf Ui.ToDec(txtThanMtr) <= 1 Then
            txtThanMtr.Text = "25"
        End If
    End Sub

    Private Shared ReadOnly LengthUnits As String() = {"MTR", "GAZ", "THAN"}

    ''' <summary>Fabric: unit becomes MTR (or GAZ), opening stock is entered as thans.</summary>
    Private Sub FabricChanged()
        If chkFabric.Checked AndAlso Not LengthUnits.Contains(CStr(cboUnit.SelectedItem)) AndAlso cboUnit.Items.Contains("MTR") Then
            cboUnit.SelectedItem = "MTR"
        End If
        UnitChanged()
        If original Is Nothing AndAlso Not fromPurchase Then
            Dim fabric = chkFabric.Checked
            lblStockCaption.Text = "Opening Stock"
            txtOpenThan.Visible = fabric
            lblOpenThan.Visible = fabric
            ' Fabric: [THAN] than  [total meters / 8x28+42] ; others: [quantity]
            txtStock.Left = U(If(fabric, 150 + 95, 150))
            txtStock.Width = U(If(fabric, 130, 110))
            lblStockNote.Left = txtStock.Right + U(10)
            If fabric AndAlso txtStock.Text.Trim() = "0" Then txtStock.Text = ""
            ShowOpeningThans()
        End If
        ShowRolls()
    End Sub

    ''' <summary>
    ''' New fabric product, opening stock: THAN box = how many thans, the other box = their total meters (172) or each
    ''' than as on the bill (8x28+42). Gives the thans (bill notation) and the meters not in thans, or an error.
    ''' </summary>
    Private Function OpeningFabric() As (Thans As String, Loose As Decimal, Problem As String)
        Dim text = txtStock.Text.Trim()
        Dim thanText = txtOpenThan.Text.Trim()
        Dim count As Decimal
        If thanText <> "" AndAlso (Not Decimal.TryParse(thanText, count) OrElse count < 0 OrElse count <> Math.Floor(count) OrElse count > 1000) Then
            Return (Nothing, 0D, "Opening THAN must be a whole number of thans.")
        End If
        If FabricLengths.IsList(text) Then
            Dim list = FabricLengths.Parse(text)
            If list Is Nothing Then Return (Nothing, 0D, "Opening thans not understood. Example: 8x28+42")
            If count > 0 AndAlso count <> list.Count Then Return (Nothing, 0D, $"THAN is {count} but {list.Count} thans are listed.")
            Return (FabricLengths.Format(list), 0D, Nothing)
        End If
        Dim total As Decimal
        If text = "" Then
            If count = 0 Then Return (Nothing, 0D, Nothing)
            ' Only the number of thans: each than is the usual length (THAN/MTR)
            Dim usual As Decimal
            If Decimal.TryParse(txtThanMtr.Text.Trim(), usual) AndAlso usual > 1 Then
                Return (FabricLengths.Format(Enumerable.Repeat(usual, CInt(count)).ToList()), 0D, Nothing)
            End If
            Return (Nothing, 0D, "Enter the total meters / gaz of the opening thans, or THAN/MTR.")
        End If
        If Not Decimal.TryParse(text, total) OrElse total < 0 Then Return (Nothing, 0D, "Opening meters must be a number, 0 or more.")
        If count = 0 Then Return (Nothing, total, Nothing)
        Dim split = FabricLengths.EvenSplit(total, CInt(count))
        If split.Count = 0 Then Return (Nothing, 0D, "The total meters are too few for that many thans.")
        Return (FabricLengths.Format(split), 0D, Nothing)
    End Function

    ''' <summary>New fabric product: what the opening thans add up to.</summary>
    Private Sub ShowOpeningThans()
        If original IsNot Nothing OrElse fromPurchase Then Return
        If Not chkFabric.Checked Then
            lblStockNote.Text = "quantity in the shop now (can be 0)"
            lblStockNote.ForeColor = Theme.GroupText
            Return
        End If
        Dim unit = If(CStr(cboUnit.SelectedItem) = "GAZ", "gaz", "m")
        Dim o = OpeningFabric()
        If txtStock.Text.Trim() = "" AndAlso txtOpenThan.Text.Trim() = "" Then
            lblStockNote.Text = $"how many than (+ total {unit} if lengths differ) — empty = none"
            lblStockNote.ForeColor = Theme.GroupText
        ElseIf o.Problem IsNot Nothing Then
            lblStockNote.Text = o.Problem
            lblStockNote.ForeColor = Theme.MoneyRed
        ElseIf o.Thans IsNot Nothing Then
            Dim list = FabricLengths.Parse(o.Thans)
            lblStockNote.Text = $"= {list.Count} than, {Ui.Qty(list.Sum())} {unit}"
            lblStockNote.ForeColor = Theme.HeaderGreen
        Else
            lblStockNote.Text = $"= {Ui.Qty(o.Loose)} {unit} not in thans (enter THAN too)"
            lblStockNote.ForeColor = Theme.GroupText
        End If
    End Sub

    ''' <summary>Editing a fabric product: the thans and cut pieces in stock.</summary>
    Private Sub ShowRolls()
        Dim show = original IsNot Nothing AndAlso chkFabric.Checked
        btnSetThans.Visible = show
        If Not show Then
            lblRolls.Text = ""
            Return
        End If
        Dim p = Db.GetProduct(productId)
        Dim rolls = Db.RollList(productId)
        txtStock.Text = Ui.Qty(p.StockQty)
        lblRolls.Text = p.StockText() &
            If(rolls.Full.Count > 0, $"{vbCrLf}Thans: {FabricLengths.Format(rolls.Full).TrimStart("+"c)}", "") &
            If(rolls.Cut.Count > 0, $"   ·   Cut: {String.Join(", ", rolls.Cut.Select(Function(x) Ui.Qty(x)))}", "")
    End Sub

    ''' <summary>
    ''' Physical count: type the thans and cut pieces now in the shop. They replace the system's list;
    ''' a change in total length is saved as a stock adjustment.
    ''' </summary>
    Private Sub SetThansInStock()
        Dim rolls = Db.RollList(productId)
        Dim thans = Microsoft.VisualBasic.Interaction.InputBox(
            "Thans in the shop (full rolls), as on a bill:" & vbCrLf & "e.g.  8x28+42   or   5x40+38+36" & vbCrLf & "(empty = none)",
            "Set thans in stock — " & txtDescription.Text, FabricLengths.Format(rolls.Full).TrimStart("+"c))
        If FabricLengths.Parse(thans) Is Nothing Then
            Ui.Warn($"""{thans}"" is not understood. Example: 8x28+42")
            Return
        End If
        Dim pieces = Microsoft.VisualBasic.Interaction.InputBox(
            "Cut pieces (opened thans / loose pieces), lengths joined with +:" & vbCrLf & "e.g.  13+7.5   (empty = none)",
            "Set thans in stock — " & txtDescription.Text, String.Join("+", rolls.Cut.Select(Function(x) x.ToString("0.###", Globalization.CultureInfo.InvariantCulture))))
        Dim pieceList = FabricLengths.Parse(If(pieces.Trim() = "", "", "+" & pieces.Trim().TrimStart("+"c)))
        If pieceList Is Nothing Then
            Ui.Warn($"""{pieces}"" is not understood. Example: 13+7.5")
            Return
        End If
        Dim full = FabricLengths.Parse(thans)
        Dim total = full.Sum() + pieceList.Sum()
        Dim current = Db.GetProduct(productId).StockQty
        If Not Ui.Confirm($"Stock will be {full.Count} than + {pieceList.Count} cut piece(s) = {Ui.Qty(total)}." & vbCrLf &
                          $"Now in the system: {Ui.Qty(current)}." &
                          If(total <> current, $"{vbCrLf}The difference ({Ui.Qty(total - current)}) is saved as a stock adjustment ""Than count"".", "") &
                          vbCrLf & vbCrLf & "Continue?") Then Return
        Try
            Dim adj = Db.SetRolls(productId, thans, If(pieces.Trim() = "", "", "+" & pieces.Trim().TrimStart("+"c)))
            SavedId = productId
            SavedCount += 1
            ShowRolls()
            If adj.HasValue Then Ui.Info($"Saved. Stock Adjustment No. {adj.Value} records the change.")
        Catch ex As Exception
            Ui.Fail("Could not set the thans: " & ex.Message)
        End Try
    End Sub

    Private Sub ShowMargin()
        Dim cost = Ui.ToDec(txtCost), rate = Ui.ToDec(txtRate)
        If cost <= 0 OrElse rate <= 0 Then
            lblMargin.Text = ""
            Return
        End If
        Dim margin = rate - cost
        lblMargin.Text = $"Margin: {Ui.Money(margin)} per unit ({margin * 100 / cost:0.#}%)"
        lblMargin.ForeColor = If(margin < 0, Theme.MoneyRed, Theme.HeaderGreen)
    End Sub

    Private Function TryNumber(t As TextBox, ByRef value As Decimal) As Boolean
        Return Decimal.TryParse(t.Text.Trim(), Globalization.NumberStyles.Number, Globalization.CultureInfo.CurrentCulture, value)
    End Function

    ''' <summary>The product as typed in the form.</summary>
    Private Function ReadProduct() As ProductInfo
        Return New ProductInfo With {
            .Id = productId, .Code = txtCode.Text.Trim(), .Barcode = txtBarcode.Text.Trim(), .Description = txtDescription.Text.Trim(),
            .Unit = CStr(cboUnit.SelectedItem), .ThanMtr = Ui.ToDec(txtThanMtr), .CostPrice = Ui.ToDec(txtCost),
            .Rate = Ui.ToDec(txtRate), .IsActive = chkActive.Checked, .TrackRolls = chkFabric.Checked,
            .AlertQty = If(txtAlert.Text.Trim() = "", New Decimal?(), Ui.ToDec(txtAlert)),
            .AlertThans = If(txtAlertThan.Text.Trim() = "" OrElse Not chkFabric.Checked, New Integer?(), CInt(Math.Floor(Ui.ToDec(txtAlertThan))))}
    End Function

    ''' <summary>Problems that block saving: (field, message).</summary>
    Friend Function CollectErrors() As List(Of KeyValuePair(Of Control, String))
        Dim list As New List(Of KeyValuePair(Of Control, String))()
        Dim add = Sub(c As Control, m As String) list.Add(New KeyValuePair(Of Control, String)(c, m))
        Dim n As Decimal

        Dim code = txtCode.Text.Trim()
        If code = "" Then
            add(txtCode, "Code is required.")
        ElseIf code.Contains(" ") Then
            add(txtCode, "Code cannot contain spaces.")
        End If
        Dim barcode = txtBarcode.Text.Trim()
        If barcode.Contains(" ") Then add(txtBarcode, "Barcode cannot contain spaces.")
        If txtDescription.Text.Trim() = "" Then
            add(txtDescription, "Description is required.")
        ElseIf txtDescription.Text.Trim().Length < 2 Then
            add(txtDescription, "Description is too short.")
        End If
        If cboUnit.SelectedItem Is Nothing Then add(cboUnit, "Choose a unit.")

        If Not TryNumber(txtThanMtr, n) OrElse n <= 0 Then
            add(txtThanMtr, "THAN/MTR must be a number greater than 0.")
        ElseIf n > 1000 Then
            add(txtThanMtr, "THAN/MTR looks too large (more than 1000 metres per roll).")
        End If
        If Not TryNumber(txtCost, n) OrElse n < 0 Then add(txtCost, "Cost price must be a number, 0 or more.")
        If Not TryNumber(txtRate, n) OrElse n < 0 Then add(txtRate, "Sale rate must be a number, 0 or more.")
        If original Is Nothing AndAlso Not fromPurchase Then
            If chkFabric.Checked Then
                Dim o = OpeningFabric()
                If o.Problem IsNot Nothing Then add(If(o.Problem.StartsWith("Opening THAN"), CType(txtOpenThan, Control), txtStock), o.Problem)
            ElseIf Not TryNumber(txtStock, n) OrElse n < 0 Then
                add(txtStock, "Opening stock must be a number, 0 or more.")
            End If
        End If
        If chkFabric.Checked AndAlso Not LengthUnits.Contains(CStr(cboUnit.SelectedItem)) Then
            add(cboUnit, "A fabric product is measured in MTR or GAZ.")
        End If

        ' Uniqueness against the other products (only when the fields themselves are fine)
        If code <> "" AndAlso Not list.Any(Function(e) e.Key Is txtCode OrElse e.Key Is txtBarcode) Then
            For Each msg In Db.ProductConflicts(productId, code, barcode, txtDescription.Text).Errors
                add(If(msg.StartsWith("Barcode"), CType(txtBarcode, Control), txtCode), msg)
            Next
        End If
        Return list
    End Function

    ''' <summary>Things that may be intended: the user confirms them once.</summary>
    Friend Function CollectWarnings() As List(Of String)
        Dim list As New List(Of String)(Db.ProductConflicts(productId, txtCode.Text, txtBarcode.Text, txtDescription.Text).Warnings)
        Dim cost = Ui.ToDec(txtCost), rate = Ui.ToDec(txtRate)
        If rate = 0 Then list.Add("The sale rate is 0.")
        If rate > 0 AndAlso cost > 0 AndAlso rate < cost Then list.Add($"The sale rate ({Ui.Money(rate)}) is below the cost price ({Ui.Money(cost)}).")
        If original IsNot Nothing AndAlso original.IsActive AndAlso Not chkActive.Checked AndAlso original.StockQty > 0 Then
            list.Add($"The product still has {Ui.Qty(original.StockQty)} in stock but will be hidden from sales.")
        End If
        Return list
    End Function

    Private Sub ClearErrors()
        For Each c As Control In Controls
            errorIcons.SetError(c, "")
        Next
        lblErrors.ForeColor = Theme.MoneyRed
        lblErrors.Text = ""
    End Sub

    Private Sub TrySave(closeAfter As Boolean)
        ClearErrors()
        Dim errors = CollectErrors()
        If errors.Count > 0 Then
            For Each e In errors
                If errorIcons.GetError(e.Key) = "" Then errorIcons.SetError(e.Key, e.Value)
            Next
            lblErrors.Text = "Please correct:" & vbCrLf & String.Join(vbCrLf, errors.Select(Function(e) "• " & e.Value).Distinct().Take(5))
            errors(0).Key.Focus()
            Return
        End If
        Dim warnings = CollectWarnings()
        If warnings.Count > 0 AndAlso Not Ui.Confirm(String.Join(vbCrLf, warnings) & vbCrLf & vbCrLf & "Save anyway?") Then Return

        Try
            Dim p = ReadProduct()
            ' New fabric product: "8x28+42" = opening thans; a plain number = length not in thans; other products = quantity.
            ' New fabric product: THAN + total (or 8x28+42) = opening thans; meters without THAN = not in thans.
            Dim openingThans As String = Nothing
            Dim openingQty = 0D
            If original Is Nothing AndAlso Not fromPurchase Then
                If p.TrackRolls Then
                    Dim o = OpeningFabric()
                    openingThans = o.Thans
                    openingQty = o.Loose
                Else
                    openingQty = Ui.ToDec(txtStock)
                End If
            End If
            SavedId = Db.SaveProduct(p, openingQty, openingThans)
            SavedCount += 1
        Catch ex As InvalidOperationException
            lblErrors.Text = ex.Message
            Return
        Catch ex As Exception
            Ui.Fail("Could not save the product: " & ex.Message)
            Return
        End Try

        If closeAfter Then
            DialogResult = DialogResult.OK
        Else
            Dim saved = txtDescription.Text.Trim()
            ClearForNew()
            lblErrors.ForeColor = Theme.HeaderGreen
            lblErrors.Text = $"Saved ""{saved}"". Enter the next product."
            AddHandler txtBarcode.TextChanged, AddressOf ResetMessageColour
            txtBarcode.Focus()
        End If
    End Sub

    Private Sub ResetMessageColour(sender As Object, e As EventArgs)
        RemoveHandler txtBarcode.TextChanged, AddressOf ResetMessageColour
        lblErrors.ForeColor = Theme.MoneyRed
        lblErrors.Text = ""
    End Sub

End Class
