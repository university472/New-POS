Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Sales Invoice screen. The same screen is Sales Return (isReturn), Purchase (isPurchase) and Purchase Return (both).
''' Keyboard: Enter = next field (Enter on Disc % adds the line), F6 = CASH/CREDIT, F1 = barcode, Ctrl+F = description,
''' F5 = customer, F10 = salesman, Ctrl+D = discount, Ctrl+R = remarks, Ctrl+S = save, Ctrl+N = clear, Ctrl+W = close,
''' Esc = clear the entry row, Delete (in grid) = remove line, double-click line = edit.
''' Sales Invoice only: Ctrl+E = credit customer details, Ctrl+H = hold the bill, Ctrl+L = held bills,
''' Ctrl+I = Invoices screen; the Invoice No. box shows the next number (type another number + Enter to edit that bill).
''' Return mode: type the original invoice number in "Against Inv. No." and press Enter to load its items.
''' </summary>
Public Class SalesInvoiceForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly isReturn As Boolean
    ''' <summary>Purchase mode: the party is a supplier, rates are cost prices, stock goes up and cost price is updated.</summary>
    Private ReadOnly isPurchase As Boolean

    ' Header
    Private lblInvoiceNo As Label
    Private lblHeaderDate As Label

    ' Invoice details
    Private cboType As ComboBox
    Private cboAccount As ComboBox
    Private txtRef As TextBox
    Private dtpDate As DateTimePicker
    Private txtSmCode As TextBox
    ''' <summary>Salesman by name (choosing one fills the SM code).</summary>
    Private cboSmName As ComboBox
    Private lblBarcode As Label
    Private lblDescription As Label
    Private lblAccount As Label
    Private lblSmName As Label
    Private lblRemarks As Label
    Private lblDiscountCap As Label

    ' Sales Invoice only
    Private btnDetails As Button
    Private btnHold As Button
    Private btnHeld As Button
    Private btnInvoices As Button
    Private txtReceived As TextBox
    Private lblReceived As Label
    Private lblChange As Label
    ''' <summary>Credit customer details typed in the details box (Ctrl+E); saved with the bill.</summary>
    Private creditPhone As String = ""
    Private creditAddress As String = ""
    Private creditPayBy As Date?
    ''' <summary>Return against a bill: its bill discount as a share of its total, so the refund gets the same share.</summary>
    Private returnDiscRate As Decimal?

    ' Item entry row
    Private txtBarcode As TextBox
    ''' <summary>Type a product name (any words) or code / barcode; matches appear in lstSearch.</summary>
    Private txtProduct As TextBox
    Private ReadOnly lstSearch As New ListBox()
    Private cboUnit As ComboBox
    Private txtThan As TextBox
    Private txtThanMtr As TextBox
    Private txtLineTotal As TextBox
    Private txtQty As TextBox
    Private txtRate As TextBox
    Private txtDisc As TextBox
    Private txtNet As TextBox
    Private btnAdd As Button

    ' Purchase pricing row (Purchase Entry only)
    Private txtAvgNow As TextBox
    Private txtLastBuy As TextBox
    Private txtNewAvg As TextBox
    Private txtSaleRate As TextBox
    Private lblMargin As Label
    Private lblMsg As Label

    ' Lines
    Private ReadOnly grid As New DataGridView()

    ' Footer
    Private txtRemarks As TextBox
    Private txtTotPks As TextBox
    Private txtTotQty As TextBox
    Private lblPrevBal As Label
    Private lblThisBill As Label
    Private lblTotalPayable As Label
    Private txtTotal As TextBox
    Private txtDiscount As TextBox
    Private txtExpenses As TextBox
    Private txtPayable As TextBox
    Private btnClear As Button
    Private btnSave As Button
    Private btnClose As Button

    ' State
    Private products As New List(Of ProductInfo)()
    Private customers As New List(Of CustomerInfo)()
    Private currentProduct As ProductInfo
    Private prevBalance As Decimal
    Private suppress As Boolean

    ' Purchase Entry only
    ''' <summary>Checked = the items go into stock; unchecked = the bill is kept as a record only.</summary>
    Private chkAddStock As CheckBox
    ''' <summary>Set while a saved purchase is being corrected (Purchase History → Edit).</summary>
    Private editingNo As Integer?
    Private editOriginal As SalesInvoiceData
    ''' <summary>Ask mode: quantity of each product the user already agreed to take over the stock in this bill.</summary>
    Private ReadOnly stockApproved As New Dictionary(Of Integer, Decimal)()

    Public Sub New(Optional isReturn As Boolean = False, Optional isPurchase As Boolean = False)
        Me.isReturn = isReturn
        Me.isPurchase = isPurchase
        Text = DocTitle
        SuspendLayout()

        Dim header = Ui.HeaderBar(DocTitle, lblInvoiceNo, lblHeaderDate)
        If isPurchase Then header.BackColor = Theme.PurchaseBrown
        If isReturn Then header.BackColor = Theme.ReturnRed
        Dim pnlTop = BuildTopPanel()
        Dim pnlFooter = BuildFooter()
        BuildGrid()

        ' Dock order: grid fills what is left between the top panels and the footer.
        Controls.Add(grid)
        Controls.Add(pnlFooter)
        Controls.Add(pnlTop)
        Controls.Add(header)
        pnlTop.TabIndex = 0

        ' Product search list: floats over the grid under the Description box.
        lstSearch.Visible = False
        lstSearch.TabStop = False
        lstSearch.IntegralHeight = False
        lstSearch.BorderStyle = BorderStyle.FixedSingle
        lstSearch.DrawMode = DrawMode.OwnerDrawFixed
        lstSearch.Font = Theme.UiFont
        lstSearch.ItemHeight = TextRenderer.MeasureText("Ag", Theme.UiFont).Height + Ui.Px(8)
        Controls.Add(lstSearch)
        grid.TabIndex = 1
        pnlFooter.TabIndex = 2

        ResumeLayout(False)

        WireEvents()
        BindKeys()
        Try
            LoadLookups()
            ClearForm()
        Catch ex As Exception
            Ui.Fail("Could not load invoice data: " & ex.Message)
        End Try
    End Sub

    ''' <summary>Plain Sales Invoice (not a return, not a purchase): hold, held bills, invoices and credit details.</summary>
    Private ReadOnly Property IsSale As Boolean
        Get
            Return Not isReturn AndAlso Not isPurchase
        End Get
    End Property

    ''' <summary>Shortcut keys, shown next to the captions they belong to.</summary>
    Private Sub BindKeys()
        BindButton(Keys.Control Or Keys.S, btnSave)
        BindButton(Keys.Control Or Keys.N, btnClear)
        BindButton(Keys.Control Or Keys.W, btnClose)
        BindField(Keys.F1, txtBarcode, lblBarcode)
        BindField(Keys.Control Or Keys.F, txtProduct, lblDescription)
        BindField(Keys.F5, cboAccount, lblAccount)
        If Not isPurchase Then BindField(Keys.F10, cboSmName, lblSmName)
        BindField(Keys.Control Or Keys.R, txtRemarks, lblRemarks)
        BindField(Keys.Control Or Keys.D, txtDiscount, lblDiscountCap)
        If IsSale Then
            BindButton(Keys.Control Or Keys.H, btnHold)
            BindButton(Keys.Control Or Keys.L, btnHeld)
            BindButton(Keys.Control Or Keys.I, btnInvoices)
            BindField(Keys.Alt Or Keys.C, txtReceived, Nothing)
            btnHeld.Left = btnHold.Right + 6
            btnInvoices.Left = btnHeld.Right + 6
            ' Ctrl+E also works on a CASH bill: it makes the bill CREDIT first
            Ui.KeyCaption(btnDetails, Keys.Control Or Keys.E)
            BindKey(Keys.Control Or Keys.E, Sub() ShowCreditDetails())
        End If
    End Sub

    Private ReadOnly Property DocTitle As String
        Get
            If isPurchase Then Return If(isReturn, "Purchase Return", "Purchase")
            Return If(isReturn, "Sales Return", "Sales Invoice")
        End Get
    End Property

    Private Function NumberCaption() As String
        Dim no = If(isPurchase, If(isReturn, Db.NextPurchaseReturnNo(), Db.NextPurchaseNo()), Db.NextDocNo(isReturn))
        Return $"{DocTitle} No. {no}"
    End Function

#Region "Layout"

    Private Function BuildTopPanel() As Panel
        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 124, .BackColor = Theme.AppBack}

        ' Row 1: invoice details
        Ui.Lbl(p, "Type ( F6 )", 10, 6)
        cboType = Ui.Combo(p, 10, 24, 80, dropDownList:=True)
        cboType.Items.AddRange(New Object() {"CASH", "CREDIT"})
        cboType.ForeColor = Theme.EntryText

        lblAccount = Ui.Lbl(p, If(isPurchase, "Supplier", "Title of A/C"), 100, 6)
        cboAccount = Ui.Combo(p, 100, 24, 360, dropDownList:=False)

        Ui.Lbl(p, If(isReturn, If(isPurchase, "Against Pur. No.", "Against Inv. No."), If(isPurchase, "Supplier Bill No.", "Invoice No.")), 470, 6)
        txtRef = Ui.Txt(p, 470, 24, 90)
        If isReturn Then
            Ui.NumericOnly(txtRef)
            txtRef.ForeColor = Theme.ReturnRed
        End If
        If IsSale Then
            ' The number this bill will get; type another number and press Enter to open that bill for editing.
            Ui.NumericOnly(txtRef)
            txtRef.TextAlign = HorizontalAlignment.Center
            txtRef.Font = Theme.UiBold
            txtRef.ForeColor = Theme.HeaderGreen
            Dim refTip As New ToolTip()
            refTip.SetToolTip(txtRef, "Next bill number. Type the number of a saved bill and press Enter to edit it.")
        End If

        Ui.Lbl(p, If(isReturn, "Return Date", If(isPurchase, "Purchase Date", "Invoice Date")), 570, 6)
        dtpDate = New DateTimePicker With {.Location = New Point(570, 24), .Width = 110,
                                           .Format = DateTimePickerFormat.Custom, .CustomFormat = "dd-MM-yyyy"}
        Ui.Add(p, dtpDate)

        Dim lblSmCode = Ui.Lbl(p, "SM Code", 690, 6)
        txtSmCode = Ui.Txt(p, 690, 24, 60)
        txtSmCode.TextAlign = HorizontalAlignment.Center
        txtSmCode.ForeColor = Theme.EntryText
        Ui.NumericOnly(txtSmCode)

        lblSmName = Ui.Lbl(p, "Salesman Name", 760, 6)
        cboSmName = Ui.Combo(p, 760, 24, 220, dropDownList:=True)
        If isPurchase Then
            ' No salesman on purchases
            For Each c As Control In New Control() {lblSmCode, txtSmCode, lblSmName, cboSmName}
                c.Visible = False
            Next
        End If
        If IsSale Then
            ' Credit customer: name, mobile, address, pay-by date (only shown for CREDIT)
            btnDetails = Ui.Btn(p, "Details", 988, 23, 70)
            btnDetails.Visible = False
            btnDetails.TabStop = False
            AddHandler btnDetails.Click, Sub() ShowCreditDetails()
        End If
        If ShowPricing Then
            Ui.Lbl(p, "Stock", 690, 6)
            chkAddStock = New CheckBox With {.Text = "Add items to stock", .Location = New Point(690, 26), .AutoSize = True,
                                             .Checked = True, .Font = Theme.UiBold, .ForeColor = Theme.HeaderGreen}
            Ui.Add(p, chkAddStock)
            Dim stockTip As New ToolTip()
            stockTip.SetToolTip(chkAddStock, "Ticked: the quantities are added to stock and the average cost is updated." & vbCrLf &
                                             "Unticked: the bill is saved as a record only (supplier balance and cash book still count it).")
            AddHandler chkAddStock.CheckedChanged,
                Sub()
                    chkAddStock.ForeColor = If(chkAddStock.Checked, Theme.HeaderGreen, Theme.MoneyRed)
                    chkAddStock.Text = If(chkAddStock.Checked, "Add items to stock", "Record only - stock NOT changed")
                    RecalcPricing()
                End Sub
        End If

        ' Row 2: item entry
        lblBarcode = Ui.Lbl(p, "Barcode", 10, 58)
        txtBarcode = Ui.Txt(p, 10, 76, 80)
        txtBarcode.BackColor = Theme.BarcodeGreen
        txtBarcode.ForeColor = Color.White

        lblDescription = Ui.Lbl(p, "Description", 100, 58)
        txtProduct = Ui.Txt(p, 100, 77, 310)

        Ui.Lbl(p, "Unit", 420, 58)
        cboUnit = Ui.Combo(p, 420, 76, 75, dropDownList:=True)
        cboUnit.ForeColor = Theme.EntryText

        Ui.Lbl(p, "THAN", 500, 58)
        txtThan = Ui.NumTxt(p, 500, 76, 50)
        Ui.Lbl(p, "THAN/MTR", 555, 58)
        ' Length of ONE than ("28"), or the bill's detail of the thans ("8x28", "+20", "42+40+38").
        txtThanMtr = Ui.Txt(p, 555, 76, 70)
        txtThanMtr.TextAlign = HorizontalAlignment.Right
        AddHandler txtThanMtr.KeyPress,
            Sub(s As Object, e As KeyPressEventArgs)
                If Not (Char.IsControl(e.KeyChar) OrElse Char.IsDigit(e.KeyChar) OrElse ".+xX*".Contains(e.KeyChar)) Then e.Handled = True
            End Sub
        AddHandler txtThanMtr.Enter, Sub() txtThanMtr.BeginInvoke(New MethodInvoker(Sub() txtThanMtr.SelectAll()))
        Dim tips As New ToolTip()
        tips.SetToolTip(txtThanMtr, "Meters / gaz in ONE than (8 than x 28 = 224), or each than as on the bill: 8x28, +20, 42+40+38")
        Ui.Lbl(p, "Total", 630, 58)
        ' THAN x THAN/MTR (or the sum of the listed thans); Qty follows it
        txtLineTotal = Ui.NumTxt(p, 630, 76, 60, isReadOnly:=True)
        tips.SetToolTip(txtLineTotal, "Total meters / gaz = THAN x THAN/MTR")
        Ui.Lbl(p, "Qty", 695, 58)
        txtQty = Ui.NumTxt(p, 695, 76, 60)
        Ui.Lbl(p, If(isPurchase, "Buy Rate", "Rate"), 760, 58)
        txtRate = Ui.NumTxt(p, 760, 76, 75)
        Ui.Lbl(p, "Disc %", 840, 58)
        txtDisc = Ui.NumTxt(p, 840, 76, 55)
        Ui.Lbl(p, "Net Value", 900, 58)
        txtNet = Ui.NumTxt(p, 900, 76, 85, isReadOnly:=True)
        For Each t In {txtThan, txtThanMtr, txtLineTotal, txtQty, txtRate, txtDisc, txtNet}
            t.ForeColor = Theme.EntryText
        Next
        txtLineTotal.Font = Theme.UiBold

        btnAdd = Ui.Btn(p, "Add", 990, 75, 45)
        btnAdd.TabStop = False

        Dim msgY = 102
        If ShowPricing Then
            ' Row 3: what the item cost before, what it will cost on average after this purchase, and its new sale rate.
            p.Height = 166
            Ui.Lbl(p, "Avg cost now", 100, 104)
            txtAvgNow = Ui.NumTxt(p, 100, 122, 95, isReadOnly:=True)
            Ui.Lbl(p, "Last bought at", 205, 104)
            txtLastBuy = Ui.Txt(p, 205, 122, 245, isReadOnly:=True)
            Ui.Lbl(p, "New avg cost", 460, 104, bold:=True)
            txtNewAvg = Ui.NumTxt(p, 460, 122, 95, isReadOnly:=True)
            txtNewAvg.Font = Theme.UiBold
            Ui.Lbl(p, "Sale Rate", 565, 104, Theme.HeaderGreen, bold:=True)
            txtSaleRate = Ui.NumTxt(p, 565, 122, 95)
            txtSaleRate.Font = Theme.UiBold
            txtSaleRate.ForeColor = Theme.HeaderGreen
            lblMargin = Ui.Lbl(p, "", 670, 125, bold:=True)
            Ui.Lbl(p, "(before bill discount / freight)", 670, 104, Theme.GroupText)
            AddHandler txtSaleRate.TextChanged, Sub() RecalcPricing()
            msgY = 148
        End If

        lblMsg = Ui.Lbl(p, "", 100, msgY, Theme.MoneyRed)
        lblMsg.Font = New Font("Segoe UI", 8.5F, FontStyle.Italic)
        Return p
    End Function

    Private Sub BuildGrid()
        grid.Dock = DockStyle.Fill
        Ui.StyleGrid(grid)
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.ReadOnly = True
        grid.AutoGenerateColumns = False

        AddCol("No", "#", 40, Nothing)
        AddCol("ProductId", "ID", 40, Nothing).Visible = False
        AddCol("Code", "CODE", 90, Nothing)
        Dim desc = AddCol("Description", "DESCRIPTION", 200, Nothing)
        desc.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        AddCol("Unit", "UNIT", 70, Nothing)
        AddCol("Pks", "THAN", 70, "#,0.###")
        AddCol("QtyPerPack", "AVG/THAN", 70, "#,0.##")
        AddCol("Qty", "QTY", 85, "#,0.###")
        AddCol("Rate", "RATE", 95, "N2")
        AddCol("DiscPct", "DISC%", 65, "0.##")
        AddCol("Value", "VALUE", 120, "N2")
        ' Purchase Entry only
        AddCol("NewAvg", "AVG COST", 95, "N2").Visible = ShowPricing
        AddCol("SaleRate", "SALE RATE", 95, "N2").Visible = ShowPricing
        ' Fabric: the thans on the line in bill notation (shown after Q/P)
        Dim detail = AddCol("Lengths", "THAN DETAIL", 95, Nothing)
        detail.DisplayIndex = grid.Columns("QtyPerPack").DisplayIndex + 1
        ' Purchase: the line is the same goods as the product's opening stock (Product form), which it replaces
        AddCol("ReplacesOpening", "", 10, Nothing).Visible = False
    End Sub

    ''' <summary>Purchase Entry (not Purchase Return) shows average cost and sets the sale rate.</summary>
    Private ReadOnly Property ShowPricing As Boolean
        Get
            Return isPurchase AndAlso Not isReturn
        End Get
    End Property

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

    Private Function BuildFooter() As Panel
        ' Width is set before adding children so right-anchored controls keep their distance from the right edge.
        Dim p As New Panel With {.Dock = DockStyle.Bottom, .Height = 152, .Width = 1100, .BackColor = Theme.AppBack}

        lblRemarks = Ui.Lbl(p, "Remarks", 10, 6)
        txtRemarks = Ui.Txt(p, 10, 24, 430)
        Ui.Lbl(p, "Total Than", 455, 6)
        txtTotPks = Ui.NumTxt(p, 455, 24, 75, isReadOnly:=True)
        Ui.Lbl(p, "Total QTY", 540, 6)
        txtTotQty = Ui.NumTxt(p, 540, 24, 90, isReadOnly:=True)

        Ui.Lbl(p, "Prev. Bal :", 10, 64, Theme.MoneyRed, bold:=True)
        lblPrevBal = Ui.RightLbl(p, "0.00", 110, 61, 120, Theme.MoneyRed)
        Ui.Lbl(p, If(isReturn, "This Return :", "This Bill :"), 10, 88, Theme.MoneyBlue, bold:=True)
        lblThisBill = Ui.RightLbl(p, "0.00", 110, 85, 120, Theme.MoneyBlue)
        Ui.Lbl(p, "Total Payable :", 10, 112, Color.Black, bold:=True)
        lblTotalPayable = Ui.RightLbl(p, "0.00", 110, 109, 120, Color.Black)

        ' Right-hand totals block
        Dim capX = 805, boxX = 935, rightAnchor = AnchorStyles.Top Or AnchorStyles.Right
        Dim caps = {
            Ui.RightLbl(p, "TOTAL", capX, 4, 125, Color.Black),
            Ui.RightLbl(p, "DISCOUNT", capX, 30, 125, Theme.MoneyRed),
            Ui.RightLbl(p, "EXPENSES", capX, 56, 125, Theme.MoneyBlue),
            Ui.RightLbl(p, If(isReturn, "REFUND", "PAYABLE"), capX, 82, 125, Color.Black)}
        txtTotal = Ui.NumTxt(p, boxX, 4, 150, isReadOnly:=True)
        txtDiscount = Ui.NumTxt(p, boxX, 30, 150)
        txtDiscount.ForeColor = Theme.MoneyRed
        txtExpenses = Ui.NumTxt(p, boxX, 56, 150)
        txtExpenses.ForeColor = Theme.MoneyBlue
        txtPayable = Ui.NumTxt(p, boxX, 82, 150, isReadOnly:=True)
        txtPayable.Font = Theme.UiBold

        lblDiscountCap = caps(1)
        btnSave = Ui.Btn(p, "Save", 855, 116, 75)
        btnClear = Ui.Btn(p, "Clear", 935, 116, 70)
        btnClose = Ui.Btn(p, "Close", 1010, 116, 75)
        btnSave.Font = Theme.UiBold

        For Each c As Control In caps.Cast(Of Control)().Concat(
                New Control() {txtTotal, txtDiscount, txtExpenses, txtPayable, btnSave, btnClear, btnClose})
            c.Anchor = rightAnchor
        Next

        If IsSale Then
            ' Cash the customer hands over → change to give back (printed on the bill as Amount Received / Cash Back)
            lblReceived = Ui.Lbl(p, "Cash Received (Alt+C)", 455, 52, bold:=True)
            txtReceived = Ui.NumTxt(p, 455, 70, 100)
            txtReceived.Font = Theme.UiBold
            Ui.Lbl(p, "Cash Back", 615, 52, bold:=True)
            lblChange = Ui.RightLbl(p, "", 600, 70, 120, Theme.HeaderGreen)
            AddHandler txtReceived.TextChanged, Sub() RecalcTotals()

            ' Customer rush: put this bill aside (Hold) and finish it later (Held bills); all saved bills (Invoices)
            btnHold = Ui.Btn(p, "Hold", 250, 106, 70)
            btnHeld = Ui.Btn(p, "Held: 00", 250, 106, 70)
            btnInvoices = Ui.Btn(p, "Invoices", 250, 106, 70)
            btnInvoices.Font = Theme.UiBold
            For Each b In {btnHold, btnHeld, btnInvoices}
                b.TabStop = False
            Next
            AddHandler btnHold.Click, Sub() HoldCurrent()
            AddHandler btnHeld.Click, Sub() ShowHeld()
            AddHandler btnInvoices.Click, Sub() OpenInvoices()
        End If
        Return p
    End Function

#End Region

#Region "Events"

    Private Sub WireEvents()
        AddHandler cboType.SelectedIndexChanged, Sub() TypeChanged()
        AddHandler cboSmName.SelectionChangeCommitted,
            Sub()
                Dim sm = TryCast(cboSmName.SelectedItem, SalesmanInfo)
                txtSmCode.Text = If(sm Is Nothing, "", sm.Code.ToString())
                txtSmCode.ForeColor = Theme.EntryText
            End Sub
        If IsSale Then AddHandler txtRef.Leave, Sub() ShowBillNumber()
        AddHandler cboAccount.SelectionChangeCommitted, Sub() BeginInvoke(New MethodInvoker(AddressOf UpdateBalances))
        AddHandler cboAccount.Leave, Sub() UpdateBalances()
        AddHandler txtSmCode.Leave, Sub() LookupSalesman()
        AddHandler dtpDate.ValueChanged, Sub() lblHeaderDate.Text = dtpDate.Value.ToString("dd-MMM-yyyy, dddd")

        AddHandler txtProduct.TextChanged,
            Sub()
                If suppress Then Return
                If currentProduct IsNot Nothing AndAlso
                   Not String.Equals(txtProduct.Text, currentProduct.Description, StringComparison.OrdinalIgnoreCase) Then
                    currentProduct = Nothing
                End If
                If txtProduct.Focused Then
                    If txtProduct.Text.Trim() = "" Then HideSearch() Else ShowSearch(SearchProducts(txtProduct.Text))
                End If
            End Sub
        AddHandler txtProduct.KeyDown, AddressOf ProductKeyDown
        AddHandler txtProduct.Leave,
            Sub() BeginInvoke(New MethodInvoker(Sub()
                                                    If ActiveControl IsNot lstSearch Then HideSearch()
                                                End Sub))
        AddHandler lstSearch.MouseClick, Sub() PickSearch()
        AddHandler lstSearch.MouseMove,
            Sub(s As Object, e As MouseEventArgs)
                Dim i = lstSearch.IndexFromPoint(e.Location)
                If i >= 0 AndAlso i <> lstSearch.SelectedIndex Then lstSearch.SelectedIndex = i
            End Sub
        AddHandler lstSearch.DrawItem, AddressOf DrawSearchItem

        AddHandler txtThan.TextChanged, Sub() PackChanged()
        AddHandler txtThanMtr.TextChanged, Sub() PackChanged()
        AddHandler txtQty.TextChanged, Sub() RecalcEntry()
        AddHandler txtRate.TextChanged, Sub() RecalcEntry()
        AddHandler txtDisc.TextChanged, Sub() RecalcEntry()
        AddHandler txtDiscount.TextChanged, Sub() RecalcTotals()
        AddHandler txtExpenses.TextChanged, Sub() RecalcTotals()

        AddHandler btnAdd.Click, Sub() AddLine()
        AddHandler btnSave.Click, Sub() SaveInvoice()
        AddHandler btnClear.Click,
            Sub()
                If ConfirmDiscard() Then ClearForm()
            End Sub
        AddHandler btnClose.Click, Sub() Close()

        AddHandler grid.CellDoubleClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex >= 0 Then EditLine(e.RowIndex)
            End Sub
        AddHandler grid.KeyDown,
            Sub(s As Object, e As KeyEventArgs)
                If e.KeyCode = Keys.Delete AndAlso grid.CurrentRow IsNot Nothing Then
                    grid.Rows.Remove(grid.CurrentRow)
                    AfterLinesChanged()
                    e.Handled = True
                End If
            End Sub
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.F6
                cboType.SelectedIndex = If(cboType.SelectedIndex = 0, 1, 0)
                Return True
            Case Keys.F2
                If ShowPricing Then
                    CreateProductFromEntry()
                    Return True
                End If
            Case Keys.Escape
                If lstSearch.Visible Then
                    HideSearch() ' first Esc closes the search list
                    txtProduct.Focus()
                    Return True
                End If
                ClearEntry()
                txtBarcode.Focus()
                Return True
            Case Keys.Enter
                If HandleEnter() Then Return True
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    ''' <summary>Enter moves through the fields like the classic POS; returns False to let buttons/grid handle it.</summary>
    Private Function HandleEnter() As Boolean
        Dim c = ActiveControl
        If c Is Nothing OrElse TypeOf c Is Button OrElse c Is grid Then Return False

        Dim combo = TryCast(c, ComboBox)
        If combo IsNot Nothing AndAlso combo.DroppedDown Then Return False ' let the list commit first

        If c Is txtBarcode Then
            BarcodeEntered()
        ElseIf c Is lstSearch Then
            PickSearch()
        ElseIf c Is txtProduct Then
            ProductEntered()
        ElseIf c Is txtDisc Then
            If ShowPricing Then txtSaleRate.Focus() Else AddLine()
        ElseIf ShowPricing AndAlso c Is txtSaleRate Then
            AddLine()
        ElseIf c Is txtRef AndAlso isReturn Then
            LoadOriginalInvoice()
        ElseIf c Is txtRef AndAlso IsSale Then
            OpenBillNumber()
        ElseIf c Is txtSmCode OrElse c Is cboSmName Then
            If c Is txtSmCode Then LookupSalesman()
            txtBarcode.Focus()
        ElseIf c Is txtExpenses OrElse (txtReceived IsNot Nothing AndAlso c Is txtReceived) Then
            btnSave.Focus()
        Else
            SelectNextControl(c, True, True, True, True)
        End If
        Return True
    End Function

#End Region

#Region "Lookups"

    Private Sub LoadLookups()
        products = Db.LoadProducts()
        customers = Db.LoadParties(isPurchase)

        Dim keepUnit = cboUnit.SelectedItem
        cboUnit.Items.Clear()
        cboUnit.Items.AddRange(Db.LoadUnits().Cast(Of Object)().ToArray())
        If keepUnit IsNot Nothing AndAlso cboUnit.Items.Contains(keepUnit) Then cboUnit.SelectedItem = keepUnit

        ' The product list itself is searched live (SearchProducts); a product picked earlier is re-linked to the fresh data.
        If currentProduct IsNot Nothing Then currentProduct = products.FirstOrDefault(Function(x) x.Id = currentProduct.Id)

        suppress = True
        Dim keepAccount = cboAccount.Text
        cboAccount.BeginUpdate()
        cboAccount.Items.Clear()
        cboAccount.Items.AddRange(customers.Cast(Of Object)().ToArray())
        cboAccount.EndUpdate()
        cboAccount.Text = keepAccount

        If Not isPurchase Then
            Dim keepSm = txtSmCode.Text
            cboSmName.BeginUpdate()
            cboSmName.Items.Clear()
            cboSmName.Items.Add("") ' no salesman
            cboSmName.Items.AddRange(Db.LoadSalesmen().Cast(Of Object)().ToArray())
            cboSmName.EndUpdate()
            SelectSalesman(keepSm)
        End If
        suppress = False
    End Sub

    ''' <summary>Shows the salesman of an SM code in the name list; False when there is no such (active) salesman.</summary>
    Private Function SelectSalesman(codeText As String) As Boolean
        Dim code As Integer
        If Not Integer.TryParse(codeText.Trim(), code) Then
            If cboSmName.Items.Count > 0 Then cboSmName.SelectedIndex = 0
            Return codeText.Trim() = ""
        End If
        For i = 1 To cboSmName.Items.Count - 1
            If CType(cboSmName.Items(i), SalesmanInfo).Code = code Then
                cboSmName.SelectedIndex = i
                Return True
            End If
        Next
        If cboSmName.Items.Count > 0 Then cboSmName.SelectedIndex = 0
        Return False
    End Function

    Private Function SelectedSalesmanName() As String
        Dim sm = TryCast(cboSmName.SelectedItem, SalesmanInfo)
        Return If(sm Is Nothing, "", sm.Name)
    End Function

    ''' <summary>CASH ↔ CREDIT. Sales Invoice: CREDIT shows the Details button (name, mobile, address, pay-by date).</summary>
    Private Sub TypeChanged()
        UpdateBalances()
        If Not IsSale OrElse btnDetails Is Nothing Then Return
        btnDetails.Visible = IsCredit()
        If suppress Then Return
        If IsCredit() Then
            ShowMsg("CREDIT bill: type the customer's name in Title of A/C (F5), or press Ctrl+E to add mobile, address and pay-by date. " &
                    "Details are optional; the name is asked on Save.", isError:=False)
        Else
            ShowMsg("")
        End If
    End Sub

    ''' <summary>Called when the screen is shown again: picks up edits made in Products / Customers.</summary>
    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            LoadLookups()
            If grid.Rows.Count = 0 AndAlso Not editingNo.HasValue Then
                lblInvoiceNo.Text = NumberCaption()
                ShowBillNumber()
            End If
            UpdateHeldCaption()
            UpdateBalances()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Function FindCustomer(title As String) As CustomerInfo
        Dim t = title.Trim()
        Return customers.FirstOrDefault(Function(x) String.Equals(x.Title, t, StringComparison.OrdinalIgnoreCase))
    End Function

    Private Function IsCredit() As Boolean
        Return String.Equals(CStr(cboType.SelectedItem), "CREDIT")
    End Function

    Private Sub UpdateBalances()
        If suppress Then Return
        prevBalance = 0D
        If IsCredit() Then
            Dim acc = FindCustomer(cboAccount.Text)
            If acc IsNot Nothing Then
                Try
                    prevBalance = Db.PartyBalance(isPurchase, acc.Id)
                    ' Editing: the balance already includes this purchase as it was saved
                    If editOriginal IsNot Nothing AndAlso editOriginal.SaleType = "CREDIT" AndAlso editOriginal.AccountId = acc.Id Then
                        prevBalance -= editOriginal.Payable
                    End If
                Catch ex As Exception
                    ShowMsg("Could not read balance: " & ex.Message)
                End Try
            End If
        End If
        RecalcTotals()
    End Sub

    Private Sub LookupSalesman()
        Dim found = SelectSalesman(txtSmCode.Text)
        txtSmCode.ForeColor = If(found, Theme.EntryText, Theme.MoneyRed)
        If Not found Then ShowMsg($"No salesman with SM code {txtSmCode.Text.Trim()}. Choose one from Salesman Name (F10).")
    End Sub

#End Region

#Region "Item entry"

    Private Sub BarcodeEntered()
        Dim code = txtBarcode.Text.Trim()
        If code = "" Then
            txtProduct.Focus()
            Return
        End If
        Dim p = products.FirstOrDefault(Function(x) String.Equals(x.Barcode, code, StringComparison.OrdinalIgnoreCase) OrElse
                                                    String.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase))
        If p Is Nothing Then
            ' Not an exact code: treat it as a search (part of a code, or a name typed in the wrong box).
            Dim matches = SearchProducts(code)
            If matches.Count > 0 Then
                txtBarcode.Text = ""
                suppress = True
                txtProduct.Text = code
                suppress = False
                txtProduct.Focus()
                txtProduct.SelectionStart = txtProduct.TextLength
                ShowSearch(matches)
                ShowMsg($"No exact code ""{code}"". {matches.Count} match(es) below: choose with ↑/↓ and Enter.", isError:=False)
                Return
            End If
            System.Media.SystemSounds.Beep.Play()
            ShowMsg($"No product with barcode / code ""{code}"".")
            txtBarcode.SelectAll()
            Return
        End If
        ApplyProduct(p)
        FocusQuantity()
    End Sub

    ''' <summary>Enter in the Description box: pick the highlighted match, or an exact name / code / barcode.</summary>
    Private Sub ProductEntered()
        If lstSearch.Visible AndAlso lstSearch.SelectedItem IsNot Nothing Then
            PickSearch()
            Return
        End If
        Dim text = txtProduct.Text.Trim()
        If text = "" Then Return
        If currentProduct Is Nothing Then
            Const ic = StringComparison.OrdinalIgnoreCase
            Dim exact = products.FirstOrDefault(Function(x) String.Equals(x.Description, text, ic) OrElse
                                                            String.Equals(x.Code, text, ic) OrElse
                                                            (x.Barcode <> "" AndAlso String.Equals(x.Barcode, text, ic)))
            If exact IsNot Nothing Then
                ApplyProduct(exact)
            Else
                Dim matches = SearchProducts(text)
                If matches.Count = 1 Then
                    ApplyProduct(matches(0))
                ElseIf matches.Count > 1 Then
                    ShowSearch(matches)
                    ShowMsg($"{matches.Count} products match ""{text}"": choose one with ↑/↓ and Enter." &
                            If(ShowPricing, "  Not there? F2 = add as a new product.", ""), isError:=False)
                    Return
                ElseIf ShowPricing Then
                    ' Purchase first: show products that may be the same item, before offering to create a new one.
                    Dim similar = ProductSearch.Similar(products, text)
                    If similar.Count > 0 Then
                        ShowSearch(similar)
                        ShowMsg($"""{text}"" is not in the list. Similar products below — pick one if it is the same item, " &
                                "or press F2 to add it as a new product.")
                    ElseIf Ui.Confirm($"""{text}"" is not in the product list." & vbCrLf & vbCrLf & "Add it as a new product now?") Then
                        CreateProductFromEntry()
                    Else
                        ShowMsg($"No product matches ""{text}"". Press F2 to add it as a new product.")
                    End If
                    Return
                ElseIf isPurchase Then
                    ShowMsg($"No product matches ""{text}"". Purchase returns must use a product from the list.")
                    Return
                Else
                    ShowMsg("Item is not in the product list: it will be sold as a free-text item.")
                    cboUnit.Focus()
                    Return
                End If
            End If
        End If
        FocusQuantity()
    End Sub

#Region "Product search"

    ''' <summary>
    ''' Products matching what was typed: exact code/barcode first, then codes/barcodes starting with it,
    ''' names starting with it, then names containing every typed word (in any order). Empty text = all products.
    ''' </summary>
    Private Function SearchProducts(text As String) As List(Of ProductInfo)
        Return ProductSearch.Find(products, text)
    End Function
    Private Sub ShowSearch(matches As List(Of ProductInfo))
        If matches.Count = 0 Then
            HideSearch()
            Return
        End If
        lstSearch.BeginUpdate()
        lstSearch.Items.Clear()
        lstSearch.Items.AddRange(matches.Cast(Of Object)().ToArray())
        lstSearch.EndUpdate()
        lstSearch.SelectedIndex = 0

        ' Just under the Description box, in form coordinates, kept inside the form.
        Dim pt = PointToClient(txtProduct.Parent.PointToScreen(New Point(txtProduct.Left, txtProduct.Bottom)))
        lstSearch.Location = New Point(pt.X, pt.Y + 1)
        lstSearch.Width = Math.Min(Math.Max(txtProduct.Width, Ui.Px(640)), ClientSize.Width - pt.X - Ui.Px(6))
        lstSearch.Height = lstSearch.ItemHeight * Math.Min(matches.Count, 12) + 4
        lstSearch.Visible = True
        lstSearch.BringToFront()
    End Sub

    Private Sub HideSearch()
        lstSearch.Visible = False
    End Sub

    Private Sub PickSearch()
        Dim p = TryCast(lstSearch.SelectedItem, ProductInfo)
        HideSearch()
        If p Is Nothing Then Return
        ApplyProduct(p)
        FocusQuantity()
    End Sub

    ''' <summary>↑/↓/PgUp/PgDn move in the list; ↓ on an empty box lists all products.</summary>
    Private Sub ProductKeyDown(sender As Object, e As KeyEventArgs)
        If Not lstSearch.Visible Then
            If e.KeyCode = Keys.Down Then
                ShowSearch(SearchProducts(txtProduct.Text))
                e.Handled = True
            End If
            Return
        End If
        Dim last = lstSearch.Items.Count - 1
        Select Case e.KeyCode
            Case Keys.Down : lstSearch.SelectedIndex = Math.Min(lstSearch.SelectedIndex + 1, last)
            Case Keys.Up : lstSearch.SelectedIndex = Math.Max(lstSearch.SelectedIndex - 1, 0)
            Case Keys.PageDown : lstSearch.SelectedIndex = Math.Min(lstSearch.SelectedIndex + 10, last)
            Case Keys.PageUp : lstSearch.SelectedIndex = Math.Max(lstSearch.SelectedIndex - 10, 0)
            Case Else : Return
        End Select
        e.Handled = True
        e.SuppressKeyPress = True
    End Sub

    ''' <summary>Each match: code (bold), name, and on the right unit, rate (cost in purchase mode) and stock.</summary>
    Private Sub DrawSearchItem(sender As Object, e As DrawItemEventArgs)
        If e.Index < 0 Then Return
        Dim p = DirectCast(lstSearch.Items(e.Index), ProductInfo)
        e.DrawBackground()
        Dim selected = (e.State And DrawItemState.Selected) = DrawItemState.Selected
        Dim fore = If(selected, SystemColors.HighlightText, Color.Black)
        Dim muted = If(selected, SystemColors.HighlightText, If(p.StockQty <= 0, Theme.MoneyRed, Theme.GroupText))
        Const flags = TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix
        Dim r = e.Bounds
        Dim codeW = Ui.Px(85)
        Dim rightText = $"{p.Unit}    {Ui.Money(If(isPurchase, p.CostPrice, p.Rate))}    {p.ShortStockText()}"
        Dim rightW = TextRenderer.MeasureText(rightText, lstSearch.Font).Width + Ui.Px(10)
        TextRenderer.DrawText(e.Graphics, p.Code, Theme.UiBold, New Rectangle(r.X + Ui.Px(4), r.Y, codeW, r.Height), fore, flags)
        TextRenderer.DrawText(e.Graphics, p.Description, lstSearch.Font,
                              New Rectangle(r.X + Ui.Px(4) + codeW, r.Y, Math.Max(0, r.Width - codeW - rightW - Ui.Px(8)), r.Height), fore, flags)
        TextRenderer.DrawText(e.Graphics, rightText, lstSearch.Font, New Rectangle(r.Right - rightW, r.Y, rightW - Ui.Px(4), r.Height),
                              muted, flags Or TextFormatFlags.Right)
    End Sub

#End Region

    Private Sub ApplyProduct(p As ProductInfo)
        If p Is Nothing Then Return
        HideSearch()
        suppress = True
        currentProduct = p
        txtBarcode.Text = p.Code
        txtProduct.Text = p.Description
        If cboUnit.Items.Contains(p.Unit) Then cboUnit.SelectedItem = p.Unit
        txtThan.Text = "0"
        txtThanMtr.Text = ""
        txtLineTotal.Text = ""
        txtQty.Text = "0"
        txtRate.Text = If(isPurchase, p.CostPrice, p.Rate).ToString("0.00")
        txtDisc.Text = "0"
        Dim fromOpening = ShowPricing AndAlso Not editingNo.HasValue AndAlso p.OpeningQty > 0 AndAlso FillFromOpening(p)
        If ShowPricing Then
            txtSaleRate.Text = p.Rate.ToString("0.00")
            ShowCostHistory(p)
        End If
        suppress = False
        RecalcEntry()
        If fromOpening Then
            ShowMsg($"Filled from the opening stock entered in Products ({OpeningText(p)}). Check THAN / THAN/MTR / Qty / Buy Rate, then add the line.",
                    isError:=False)
        Else
            ShowMsg($"Code {p.Code}   ·   In stock: {p.StockText()}" &
                    If(isPurchase, $"   ·   Current cost: {Ui.Money(p.CostPrice)}   ·   Sale rate: {Ui.Money(p.Rate)}", ""), isError:=False)
        End If
    End Sub

    ''' <summary>
    ''' Purchase of a product whose opening stock (typed in the Product form) no purchase has taken over yet:
    ''' the entry row is filled with those thans / meters, so they need not be typed again.
    ''' </summary>
    Private Function FillFromOpening(p As ProductInfo) As Boolean
        Dim thans As List(Of Decimal)
        Try
            thans = Db.OpeningThans(p.Id)
        Catch
            thans = New List(Of Decimal)()
        End Try
        Dim total = p.OpeningQty
        If thans.Count > 0 AndAlso Math.Abs(thans.Sum() - total) < 0.0005D Then
            txtThan.Text = thans.Count.ToString()
            ' All thans the same length: that length; different lengths: the list as on the bill
            txtThanMtr.Text = If(thans.Distinct().Count() = 1, Ui.Qty(thans(0)), FabricLengths.Format(thans))
            txtLineTotal.Text = Ui.Qty(total)
        Else
            txtThan.Text = If(thans.Count > 0, thans.Count.ToString(), "0")
            txtThanMtr.Text = ""
            txtLineTotal.Text = ""
        End If
        txtQty.Text = Ui.Qty(total)
        Return True
    End Function

    Private Function OpeningText(p As ProductInfo) As String
        Dim n = 0
        Try
            n = Db.OpeningThans(p.Id).Count
        Catch
        End Try
        Return If(n > 0, $"{n} than, ", "") & $"{Ui.Qty(p.OpeningQty)} {If(p.TrackRolls, p.LengthUnit, p.Unit)}"
    End Function

    ''' <summary>
    ''' Purchase first: makes a product from what is typed in the entry row (name, unit, buy rate, sale rate, fabric if
    ''' thans were entered), then keeps the row as it is so the line can be added. The product gets no opening stock:
    ''' its stock comes from this purchase.
    ''' </summary>
    Private Sub CreateProductFromEntry()
        If Not ShowPricing Then Return
        HideSearch()
        If currentProduct IsNot Nothing Then
            ShowMsg($"""{currentProduct.Description}"" is already a product.", isError:=False)
            Return
        End If
        Dim name = txtProduct.Text.Trim()
        If name = "" Then
            ShowMsg("Type the product name in Description first, then press F2.")
            txtProduct.Focus()
            Return
        End If
        Dim exact = ProductSearch.Exact(products, name)
        If exact IsNot Nothing Then
            ApplyProduct(exact)
            ShowMsg($"""{exact.Description}"" already exists (code {exact.Code}) and has been selected.", isError:=False)
            FocusQuantity()
            Return
        End If

        Dim thanExpr = txtThanMtr.Text.Trim()
        Dim fabric = Ui.ToDec(txtThan) > 0 OrElse FabricLengths.IsList(thanExpr)
        Dim perThan As Decimal = 0D
        If FabricLengths.IsList(thanExpr) Then
            Dim list = FabricLengths.Parse(thanExpr)
            If list IsNot Nothing AndAlso list.Count > 0 Then perThan = list.Max()
        ElseIf Ui.ToDec(txtThan) > 0 Then
            perThan = Math.Round(Ui.ToDec(txtQty) / Ui.ToDec(txtThan), 2) ' meters of one than
        End If
        Dim prefill As New ProductInfo With {
            .Description = name, .Unit = CStr(cboUnit.SelectedItem), .TrackRolls = fabric, .ThanMtr = perThan,
            .CostPrice = Ui.ToDec(txtRate), .Rate = Ui.ToDec(txtSaleRate)}

        Dim newId As Integer
        Using dlg As New ProductEditDialog(0, prefill)
            If dlg.ShowDialog(FindForm()) <> DialogResult.OK OrElse dlg.SavedId = 0 Then
                txtProduct.Focus()
                Return
            End If
            newId = dlg.SavedId
        End Using

        ' Keep what was typed in the entry row; only link it to the new product.
        products = Db.LoadProducts()
        Dim p = products.FirstOrDefault(Function(x) x.Id = newId)
        If p Is Nothing Then Return
        suppress = True
        currentProduct = p
        txtBarcode.Text = p.Code
        txtProduct.Text = p.Description
        If cboUnit.Items.Contains(p.Unit) Then cboUnit.SelectedItem = p.Unit
        If Ui.ToDec(txtRate) = 0 Then txtRate.Text = p.CostPrice.ToString("0.00")
        txtSaleRate.Text = p.Rate.ToString("0.00")
        ShowCostHistory(p)
        suppress = False
        PackChanged()
        ShowMsg($"New product ""{p.Description}"" saved as code {p.Code}. Now enter the quantity and rate of this bill.", isError:=False)
        FocusQuantity()
    End Sub

    Private Sub FocusQuantity()
        Dim fabric = currentProduct IsNot Nothing AndAlso currentProduct.TrackRolls
        If fabric OrElse String.Equals(CStr(cboUnit.SelectedItem), "THAN") Then txtThan.Focus() Else txtQty.Focus()
    End Sub

    ''' <summary>
    ''' THAN = how many thans; THAN/MTR = meters / gaz in ONE than; Total = THAN × THAN/MTR, and Qty follows it
    ''' (8 than × 28 = 224). With no THAN, THAN/MTR is just a length (4 → 4 m cut). When THAN/MTR lists the thans as on the
    ''' bill ("8x28", "42+40+38"), THAN = how many and Total = their sum.
    ''' </summary>
    Private Sub PackChanged()
        If suppress Then Return
        Dim expr = txtThanMtr.Text.Trim()
        Dim total As Decimal? = Nothing
        If FabricLengths.IsList(expr) Then
            Dim list = FabricLengths.Parse(expr)
            If list IsNot Nothing AndAlso list.Count > 0 Then
                suppress = True
                txtThan.Text = list.Count.ToString()
                suppress = False
                total = list.Sum()
            End If
        ElseIf expr <> "" Then
            Dim per = Ui.ToDec(txtThanMtr)
            Dim n = Ui.ToDec(txtThan)
            total = If(n > 0, n * per, per)
        End If
        suppress = True
        txtLineTotal.Text = If(total.HasValue, Ui.Qty(total.Value), "")
        If total.HasValue Then txtQty.Text = Ui.Qty(total.Value)
        suppress = False
        RecalcEntry()
    End Sub

    ''' <summary>
    ''' THAN, THAN/MTR and the bill-style detail for the entry row. The detail is only kept for fabric products and
    ''' only when the thans add up to Qty (a part-than sale like 10 m has no detail). Nothing = THAN/MTR not understood.
    ''' </summary>
    Private Function EntryThans(qty As Decimal) As (Pks As Decimal, PerThan As Decimal, Lengths As String)?
        Dim pks = Ui.ToDec(txtThan), perThan = 0D
        Dim lengths As String = Nothing
        Dim expr = txtThanMtr.Text.Trim()
        Dim total As Decimal
        If FabricLengths.IsList(expr) Then
            Dim list = FabricLengths.Parse(expr)
            If list Is Nothing OrElse list.Count = 0 Then Return Nothing
            pks = list.Count
            perThan = If(list.Distinct().Count() = 1, list(0), Math.Round(list.Average(), 3))
            If list.Sum() = qty Then lengths = FabricLengths.Format(list)
        ElseIf expr <> "" AndAlso Not Decimal.TryParse(expr, Globalization.NumberStyles.Number, Globalization.CultureInfo.CurrentCulture, total) Then
            Return Nothing
        ElseIf pks > 0 AndAlso pks = Math.Floor(pks) AndAlso qty > 0 Then
            ' THAN thans that together are Qty long; their own lengths are not known, so the total is shared evenly
            perThan = Math.Round(qty / pks, 3)
            Dim split = FabricLengths.EvenSplit(qty, CInt(pks))
            If split.Count > 0 Then lengths = FabricLengths.Format(split)
        End If
        If currentProduct Is Nothing OrElse Not currentProduct.TrackRolls Then lengths = Nothing
        Return (pks, perThan, lengths)
    End Function

    Private Function EntryValue() As Decimal
        Dim disc = Math.Min(Math.Max(Ui.ToDec(txtDisc), 0D), 100D)
        Return Math.Round(Ui.ToDec(txtQty) * Ui.ToDec(txtRate) * (1D - disc / 100D), 2)
    End Function

    Private Sub RecalcEntry()
        If suppress Then Return
        txtNet.Text = Ui.Money(EntryValue())
        RecalcPricing()
    End Sub

#Region "Purchase pricing"

    ''' <summary>Average cost now and the last purchase price of the product.</summary>
    Private Sub ShowCostHistory(p As ProductInfo)
        txtAvgNow.Text = If(p.CostPrice > 0, Ui.Money(p.CostPrice), "not set")
        Try
            Dim last = Db.LastPurchase(p.Id)
            txtLastBuy.Text = If(last.HasValue,
                $"{Ui.Money(last.Value.Rate)}  on {last.Value.PurchaseDate:dd-MM-yy}" &
                If(last.Value.Supplier = "", "", $"  ({last.Value.Supplier})"),
                "never bought before")
        Catch
            txtLastBuy.Text = ""
        End Try
    End Sub

    ''' <summary>
    ''' Average cost after this purchase for the product in the entry row: stock in hand + lines of this product
    ''' already in the grid + this line. Stock with no known cost (0) is not averaged in.
    ''' </summary>
    Private Function EntryNewAverage() As Decimal?
        If currentProduct Is Nothing Then Return Nothing
        Dim qty = Ui.ToDec(txtQty)
        If qty <= 0 Then Return Nothing
        Dim p = currentProduct
        Dim addQty = qty, addValue = EntryValue()
        For Each r As DataGridViewRow In grid.Rows
            Dim pid = r.Cells("ProductId").Value
            If pid IsNot Nothing AndAlso CInt(pid) = p.Id Then
                addQty += CDec(r.Cells("Qty").Value)
                addValue += CDec(r.Cells("Value").Value)
            End If
        Next
        Dim baseQty = p.StockQty, baseValue = p.StockQty * p.CostPrice
        If p.OpeningQty > 0 AndAlso grid.Rows.Cast(Of DataGridViewRow)().Any(
               Function(r) Equals(r.Cells("ReplacesOpening").Value, True) AndAlso CInt(r.Cells("ProductId").Value) = p.Id) Then
            ' The opening stock is being replaced by this bill
            baseQty -= p.OpeningQty
            baseValue -= p.OpeningQty * p.CostPrice
        End If
        If editOriginal IsNot Nothing AndAlso editOriginal.AddsStock Then
            ' Editing: stock and cost already include this bill as it was saved
            Dim factor = If(editOriginal.GrossTotal = 0, 1D, editOriginal.Payable / editOriginal.GrossTotal)
            For Each ln In editOriginal.Lines.Where(Function(l) l.ProductId.HasValue AndAlso l.ProductId.Value = p.Id)
                baseQty -= ln.Qty
                baseValue -= ln.Value * factor
            Next
        End If
        ' Record only: nothing goes into stock, so the average cost stays as it is
        If ShowPricing AndAlso Not chkAddStock.Checked Then Return If(p.CostPrice > 0, p.CostPrice, New Decimal?())
        If baseQty > 0 AndAlso p.CostPrice > 0 AndAlso baseValue > 0 Then
            Return Math.Round((baseValue + addValue) / (baseQty + addQty), 2)
        End If
        Return Math.Round(addValue / addQty, 2)
    End Function

    Private Sub RecalcPricing()
        If Not ShowPricing OrElse suppress Then Return
        Dim avg = EntryNewAverage()
        txtNewAvg.Text = If(avg.HasValue, Ui.Money(avg.Value), "")
        Dim sale = Ui.ToDec(txtSaleRate)
        If Not avg.HasValue OrElse avg.Value <= 0 OrElse sale <= 0 Then
            lblMargin.Text = ""
            Return
        End If
        Dim margin = sale - avg.Value
        lblMargin.Text = $"Margin {Ui.Money(margin)} ({margin * 100 / avg.Value:0.#}%)"
        lblMargin.ForeColor = If(margin < 0, Theme.MoneyRed, Theme.HeaderGreen)
    End Sub

#End Region

    Private Sub AddLine()
        Dim desc = txtProduct.Text.Trim()
        If desc = "" Then
            ShowMsg("Scan a barcode or choose an item first.")
            txtBarcode.Focus()
            Return
        End If
        If cboUnit.SelectedItem Is Nothing Then
            ShowMsg("Choose a unit.")
            cboUnit.Focus()
            Return
        End If
        Dim qty = Ui.ToDec(txtQty)
        If qty <= 0 Then
            ShowMsg("Quantity must be more than zero.")
            txtQty.Focus()
            Return
        End If
        Dim disc = Ui.ToDec(txtDisc)
        If disc > 100 Then
            ShowMsg("Discount cannot be more than 100%.")
            txtDisc.Focus()
            Return
        End If
        Dim thans = EntryThans(qty)
        If Not thans.HasValue Then
            ShowMsg("THAN/MTR not understood. Examples:  28   ·   8x28   ·   +20   ·   42+40+38")
            txtThanMtr.Focus()
            Return
        End If
        If thans.Value.Lengths Is Nothing AndAlso FabricLengths.IsList(txtThanMtr.Text) Then
            ShowMsg($"Note: the thans in THAN/MTR add up to {Ui.Qty(FabricLengths.Parse(txtThanMtr.Text).Sum())}, not {Ui.Qty(qty)} — the line is kept as loose length.", isError:=False)
        End If

        If isPurchase AndAlso currentProduct Is Nothing Then
            If ShowPricing AndAlso Ui.Confirm($"""{desc}"" is not a product yet. Add it as a new product now?") Then
                CreateProductFromEntry()
                If currentProduct Is Nothing Then Return
                desc = currentProduct.Description
                thans = EntryThans(qty)
                If Not thans.HasValue Then Return
            Else
                ShowMsg(If(ShowPricing, "Choose a product from the list, or press F2 to add it as a new product.",
                           "Purchase returns must use a product from the list."))
                txtProduct.Focus()
                Return
            End If
        End If

        Dim newAvg As Object = Nothing, saleRate As Object = Nothing
        If ShowPricing Then
            Dim sale As Decimal
            If Not Decimal.TryParse(txtSaleRate.Text.Trim(), Globalization.NumberStyles.Number,
                                    Globalization.CultureInfo.CurrentCulture, sale) OrElse sale < 0 Then
                ShowMsg("Enter the sale rate (what this item will be sold for).")
                txtSaleRate.Focus()
                Return
            End If
            Dim avg = EntryNewAverage()
            If sale = 0 AndAlso Not Ui.Confirm("The sale rate is 0. Add the line anyway?") Then
                txtSaleRate.Focus()
                Return
            End If
            If avg.HasValue AndAlso sale > 0 AndAlso sale < avg.Value AndAlso
               Not Ui.Confirm($"The sale rate ({Ui.Money(sale)}) is below the new average cost ({Ui.Money(avg.Value)}). Add anyway?") Then
                txtSaleRate.Focus()
                Return
            End If
            newAvg = If(avg.HasValue, CObj(avg.Value), Nothing)
            saleRate = sale
        End If

        Dim pid As Object = Nothing
        Dim code = ""
        If currentProduct IsNot Nothing Then
            pid = currentProduct.Id
            code = currentProduct.Code
        End If

        ' Goods leaving the shop (sale, purchase return): enough stock? Counts what is already on this bill, and the
        ' stock is read fresh, so bills saved meanwhile (other counter, earlier bills) are included.
        If currentProduct IsNot Nothing AndAlso (IsSale OrElse (isPurchase AndAlso isReturn)) AndAlso StockGuard.Checking Then
            Dim need = GridQty(currentProduct.Id) + qty
            Dim shorts = StockShortages(New Dictionary(Of Integer, Decimal) From {{currentProduct.Id, need}})
            If Not StockGuard.Allow(shorts, If(IsSale, "sell", "return")) Then
                txtQty.Focus()
                txtQty.SelectAll()
                Return
            End If
            If shorts.Count > 0 Then stockApproved(currentProduct.Id) = need
        End If

        ' Opening stock typed in the Product form: is this bill for those same goods? Then it replaces them (no double stock).
        Dim replacesOpening = False
        If ShowPricing AndAlso Not editingNo.HasValue AndAlso currentProduct IsNot Nothing AndAlso currentProduct.OpeningQty > 0 AndAlso
           Not grid.Rows.Cast(Of DataGridViewRow)().Any(Function(r) CInt(r.Cells("ProductId").Value) = currentProduct.Id AndAlso
                                                                  Equals(r.Cells("ReplacesOpening").Value, True)) Then
            replacesOpening = Ui.Confirm(
                $"""{currentProduct.Description}"" already has opening stock of {OpeningText(currentProduct)}, entered in the Product form." & vbCrLf & vbCrLf &
                "Is this bill for those same goods?" & vbCrLf & vbCrLf &
                "Yes = this purchase replaces the opening stock (it is not counted twice)." & vbCrLf &
                "No = these are new goods: they are added on top of the opening stock.")
        End If

        grid.Rows.Add(0, pid, code, desc, CStr(cboUnit.SelectedItem),
                      thans.Value.Pks, thans.Value.PerThan, qty, Ui.ToDec(txtRate), disc, EntryValue(), newAvg, saleRate, thans.Value.Lengths,
                      replacesOpening)
        AfterLinesChanged()
        grid.FirstDisplayedScrollingRowIndex = grid.Rows.Count - 1

        ClearEntry()
        txtBarcode.Focus()
    End Sub

    ''' <summary>Moves a line back into the entry row for editing.</summary>
    Private Sub EditLine(index As Integer)
        Dim r = grid.Rows(index)
        Dim pidObj = r.Cells("ProductId").Value

        suppress = True
        currentProduct = If(pidObj Is Nothing, Nothing, products.FirstOrDefault(Function(x) x.Id = CInt(pidObj)))
        txtBarcode.Text = CStr(r.Cells("Code").Value)
        txtProduct.Text = CStr(r.Cells("Description").Value)
        cboUnit.SelectedItem = r.Cells("Unit").Value
        txtThan.Text = Ui.Qty(CDec(r.Cells("Pks").Value))
        ' THAN/MTR goes back as the length of one than (all the same) or the list (different lengths); Qty as saved
        Dim savedLengths = TryCast(r.Cells("Lengths").Value, String)
        Dim savedList = FabricLengths.Parse(savedLengths)
        Dim lineQty = CDec(r.Cells("Qty").Value)
        Dim hasList = FabricLengths.IsList(savedLengths) AndAlso savedList IsNot Nothing AndAlso savedList.Count > 0 AndAlso savedList.Sum() = lineQty
        If hasList AndAlso savedList.Distinct().Count() = 1 Then
            txtThanMtr.Text = Ui.Qty(savedList(0))
        ElseIf hasList Then
            txtThanMtr.Text = savedLengths
        Else
            txtThanMtr.Text = ""
        End If
        txtLineTotal.Text = If(hasList, Ui.Qty(lineQty), "")
        txtQty.Text = Ui.Qty(lineQty)
        txtRate.Text = CDec(r.Cells("Rate").Value).ToString("0.00")
        txtDisc.Text = Ui.Qty(CDec(r.Cells("DiscPct").Value))
        Dim savedSale = r.Cells("SaleRate").Value
        suppress = False

        ' Remove the line first so the new-average calculation does not count it twice.
        grid.Rows.RemoveAt(index)
        If ShowPricing AndAlso currentProduct IsNot Nothing Then
            suppress = True
            txtSaleRate.Text = If(savedSale Is Nothing OrElse savedSale Is DBNull.Value, currentProduct.Rate, CDec(savedSale)).ToString("0.00")
            suppress = False
            ShowCostHistory(currentProduct)
        End If
        RecalcEntry()
        AfterLinesChanged()
        ShowMsg("Editing line: change it and press Enter on Disc % to put it back.", isError:=False)
        txtQty.Focus()
    End Sub

    Private Sub ClearEntry()
        suppress = True
        currentProduct = Nothing
        txtBarcode.Text = ""
        txtProduct.Text = ""
        HideSearch()
        If cboUnit.Items.Count > 0 Then
            cboUnit.SelectedItem = If(cboUnit.Items.Contains("PCS"), "PCS", cboUnit.Items(0))
        End If
        txtThan.Text = "0"
        txtThanMtr.Text = ""
        txtLineTotal.Text = ""
        txtQty.Text = "0"
        txtRate.Text = "0.00"
        txtDisc.Text = "0"
        txtNet.Text = "0.00"
        If ShowPricing Then
            txtAvgNow.Text = ""
            txtLastBuy.Text = ""
            txtNewAvg.Text = ""
            txtSaleRate.Text = ""
            lblMargin.Text = ""
        End If
        suppress = False
        ShowMsg("")
    End Sub

    Private Sub ShowMsg(text As String, Optional isError As Boolean = True)
        lblMsg.ForeColor = If(isError, Theme.MoneyRed, Theme.GroupText)
        lblMsg.Text = text
    End Sub

#End Region

#Region "Totals"

    Private Sub AfterLinesChanged()
        For i = 0 To grid.Rows.Count - 1
            grid.Rows(i).Cells("No").Value = i + 1
        Next
        ' Return against a bill that had a bill discount: the refund gets the same share of it, so the customer gets
        ' back exactly what was paid for these items (and a credit balance goes down by that much).
        If isReturn AndAlso returnDiscRate.HasValue Then
            suppress = True
            txtDiscount.Text = Math.Round(GrossTotal() * returnDiscRate.Value, 2).ToString("0.00")
            suppress = False
        End If
        RecalcTotals()
    End Sub

    Private Function GrossTotal() As Decimal
        Dim total = 0D
        For Each r As DataGridViewRow In grid.Rows
            total += CDec(r.Cells("Value").Value)
        Next
        Return total
    End Function

    Private Sub RecalcTotals()
        If suppress OrElse txtPayable Is Nothing Then Return
        Dim pks = 0D, qty = 0D
        For Each r As DataGridViewRow In grid.Rows
            pks += CDec(r.Cells("Pks").Value)
            qty += CDec(r.Cells("Qty").Value)
        Next
        Dim total = GrossTotal()
        Dim payable = total - Ui.ToDec(txtDiscount) + Ui.ToDec(txtExpenses)

        txtTotPks.Text = Ui.Qty(pks)
        txtTotQty.Text = Ui.Qty(qty)
        txtTotal.Text = Ui.Money(total)
        txtPayable.Text = Ui.Money(payable)
        txtPayable.ForeColor = If(payable < 0, Theme.MoneyRed, Color.Black)

        If lblChange IsNot Nothing Then
            Dim received = Ui.ToDec(txtReceived)
            lblChange.Text = If(received <= 0, "", If(received >= payable, Ui.Money(received - payable), "Short " & Ui.Money(payable - received)))
            lblChange.ForeColor = If(received >= payable, Theme.HeaderGreen, Theme.MoneyRed)
        End If

        lblPrevBal.Text = Ui.Money(prevBalance)
        lblThisBill.Text = Ui.Money(payable)
        lblTotalPayable.Text = Ui.Money(prevBalance + If(isReturn, -payable, payable))
    End Sub

#End Region

#Region "Save / clear"

    ''' <summary>Quantity of a product already on the bill (grid).</summary>
    Private Function GridQty(productId As Integer) As Decimal
        Dim total = 0D
        For Each r As DataGridViewRow In grid.Rows
            Dim pid = r.Cells("ProductId").Value
            If pid IsNot Nothing AndAlso pid IsNot DBNull.Value AndAlso CInt(pid) = productId Then total += CDec(r.Cells("Qty").Value)
        Next
        Return total
    End Function

    ''' <summary>
    ''' Products whose stock is not enough for the quantity going out. The stock is read from the database now; when a
    ''' saved sale is being edited, what that bill already took out counts as available. skipApproved: leave out what
    ''' the user already agreed to (Ask) when the line was added.
    ''' </summary>
    Private Function StockShortages(need As Dictionary(Of Integer, Decimal), Optional skipApproved As Boolean = False) As List(Of String)
        Dim list As New List(Of String)()
        For Each kv In need
            If kv.Value <= 0 Then Continue For
            Dim approved As Decimal
            If skipApproved AndAlso stockApproved.TryGetValue(kv.Key, approved) AndAlso kv.Value <= approved Then Continue For
            Dim p = Db.GetProduct(kv.Key)
            If p Is Nothing Then Continue For
            Dim available = p.StockQty
            If IsSale AndAlso editingNo.HasValue AndAlso editOriginal IsNot Nothing Then
                available += editOriginal.Lines.Where(Function(l) l.ProductId.HasValue AndAlso l.ProductId.Value = kv.Key).Sum(Function(l) l.Qty)
            End If
            If kv.Value > available Then list.Add(StockGuard.Line(p.Description, p.Unit, kv.Value, available))
        Next
        Return list
    End Function

    Private Sub SaveInvoice()
        If grid.Rows.Count = 0 Then
            Ui.Warn("Add at least one item before saving.")
            txtBarcode.Focus()
            Return
        End If

        Dim credit = IsCredit()
        Dim title = cboAccount.Text.Trim()
        Dim account = FindCustomer(title)
        Dim newAccountNote = ""

        If credit AndAlso IsSale Then
            ' Credit sale: only the customer's name is needed. Mobile / address / pay-by date are optional.
            If title = "" Then
                If Not ShowCreditDetails(forSave:=True) Then Return
                title = cboAccount.Text.Trim()
                account = FindCustomer(title)
            End If
            If account Is Nothing OrElse creditPhone <> "" OrElse creditAddress <> "" Then
                Try
                    Dim isNew = account Is Nothing
                    account = Db.SaveCustomerDetails(If(account Is Nothing, 0, account.Id), title, creditPhone, creditAddress)
                    customers.RemoveAll(Function(x) x.Id = account.Id)
                    customers.Add(account)
                    If isNew Then
                        cboAccount.Items.Add(account)
                        newAccountNote = vbCrLf & $"New customer account ""{account.Title}"" was made."
                    End If
                Catch ex As Exception
                    Ui.Fail("Could not save the customer: " & ex.Message)
                    Return
                End Try
            End If
        ElseIf credit AndAlso account Is Nothing Then
            If title = "" Then
                Ui.Warn(If(isPurchase, "Choose the supplier for a CREDIT purchase.", "Choose the customer account (Title of A/C) for a CREDIT sale."))
                cboAccount.Focus()
                Return
            End If
            If Not Ui.Confirm($"The account ""{title}"" does not exist. Create it now?") Then Return
            Try
                account = Db.CreateParty(isPurchase, title)
                customers.Add(account)
                cboAccount.Items.Add(account)
            Catch ex As Exception
                Ui.Fail("Could not create the account: " & ex.Message)
                Return
            End Try
        End If

        Dim smCode As Integer? = Nothing
        If Not isPurchase AndAlso txtSmCode.Text.Trim() <> "" Then
            Dim sc As Integer
            If Not Integer.TryParse(txtSmCode.Text, sc) OrElse Db.SalesmanName(sc) Is Nothing Then
                Ui.Warn("The salesman code was not found.")
                txtSmCode.Focus()
                Return
            End If
            smCode = sc
        End If

        Dim origInvoice As Integer? = Nothing
        If isReturn AndAlso txtRef.Text.Trim() <> "" Then
            Dim oi As Integer
            If Not Integer.TryParse(txtRef.Text.Trim(), oi) Then
                Ui.Warn("""Against Inv. No."" must be an invoice number.")
                txtRef.Focus()
                Return
            End If
            origInvoice = oi
        End If

        Dim gross = GrossTotal()
        Dim discount = Ui.ToDec(txtDiscount)
        Dim expenses = Ui.ToDec(txtExpenses)
        Dim payable = gross - discount + expenses
        If payable < 0 Then
            Ui.Warn("The discount is more than the bill total.")
            txtDiscount.Focus()
            Return
        End If

        Dim inv = CollectDoc()
        inv.SaleType = If(credit, "CREDIT", "CASH")
        inv.AccountId = If(account Is Nothing, New Integer?(), account.Id)
        inv.AccountTitle = If(account Is Nothing, title, account.Title)
        inv.OrigInvoiceNo = origInvoice
        inv.SmCode = smCode
        inv.SalesmanName = If(smCode.HasValue, SelectedSalesmanName(), "")
        inv.CustomerPhone = If(credit AndAlso account IsNot Nothing, account.Phone, "")
        inv.PayBy = If(credit AndAlso IsSale, creditPayBy, New Date?())

        ' Balance shown on the printed slip is the one before this document.
        ' Last stock check before saving (stock may have changed since the lines were added; held bills; bill edits).
        If StockGuard.Checking Then
            Dim need As New Dictionary(Of Integer, Decimal)()
            If IsSale OrElse (isPurchase AndAlso isReturn) Then
                For Each g In inv.Lines.Where(Function(l) l.ProductId.HasValue).GroupBy(Function(l) l.ProductId.Value)
                    need(g.Key) = g.Sum(Function(l) l.Qty)
                Next
            ElseIf isPurchase AndAlso editingNo.HasValue AndAlso editOriginal IsNot Nothing Then
                ' Purchase edit: less bought than before (or "record only" now) takes stock out again
                Dim ids = editOriginal.Lines.Concat(inv.Lines).Where(Function(l) l.ProductId.HasValue).Select(Function(l) l.ProductId.Value).Distinct()
                For Each pid In ids
                    Dim was = If(editOriginal.AddsStock, editOriginal.Lines.Where(Function(l) l.ProductId.HasValue AndAlso l.ProductId.Value = pid).Sum(Function(l) l.Qty), 0D)
                    Dim now = If(inv.AddsStock, inv.Lines.Where(Function(l) l.ProductId.HasValue AndAlso l.ProductId.Value = pid).Sum(Function(l) l.Qty), 0D)
                    If was > now Then need(pid) = was - now
                Next
            End If
            If Not StockGuard.Allow(StockShortages(need, skipApproved:=True),
                                    If(IsSale, "save the bill", If(isReturn, "return", "save the change"))) Then Return
        End If

        Dim balanceBefore As Decimal? = If(credit AndAlso account IsNot Nothing, prevBalance, New Decimal?())

        If editingNo.HasValue AndAlso editOriginal IsNot Nothing AndAlso editOriginal.AddsStock <> inv.AddsStock AndAlso
           Not Ui.Confirm(If(inv.AddsStock,
                "This purchase was a record only. Its items will now be ADDED to stock. Continue?",
                "This purchase had added its items to stock. They will now be TAKEN OUT of stock (the bill stays as a record). Continue?")) Then Return

        Dim no As Integer
        Try
            If editingNo.HasValue Then
                no = editingNo.Value
                inv.DocNo = no
                If isPurchase Then Db.UpdatePurchase(no, inv) Else Db.UpdateSalesInvoice(no, inv)
            ElseIf isPurchase Then
                no = If(isReturn, Db.SavePurchaseReturn(inv), Db.SavePurchase(inv))
            Else
                no = Db.SaveSalesDocument(inv, isReturn)
            End If
        Catch ex As InvalidOperationException
            Ui.Warn(ex.Message) ' return validation (e.g. returning more than was sold)
            Return
        Catch ex As Exception
            Ui.Fail($"Could not save the {DocTitle.ToLowerInvariant()}: " & ex.Message)
            Return
        End Try

        ' Pay-by date of a credit bill: a Promise for this bill, so it shows as due / overdue in Promise History
        Dim promiseNote = ""
        If inv.PayBy.HasValue AndAlso account IsNot Nothing AndAlso payable > 0 Then
            Try
                Dim pno = Db.SavePromise(account.Id, payable, Date.Today, inv.PayBy.Value, $"Bill No. {no}", no)
                promiseNote = vbCrLf & $"Promise No. {pno}: pay {Ui.Money(payable)} by {inv.PayBy.Value:dd-MM-yyyy}."
            Catch ex As Exception
                promiseNote = vbCrLf & "The pay-by promise could not be saved: " & ex.Message
            End Try
        End If

        Dim msg = $"{DocTitle} No. {no} {If(editingNo.HasValue, "updated", "saved")}." & vbCrLf & $"{If(isReturn, "Refund", "Payable")}: {Ui.Money(payable)}" &
                  If(isPurchase AndAlso Not inv.AddsStock, vbCrLf & "Saved as a record only: stock was not changed.", "") &
                  newAccountNote & promiseNote
        If PrintDocs.ShouldPrintAfterSave(msg) Then
            DocPrinter.Print(If(isPurchase, PrintDocs.ForPurchase(inv, balanceBefore, isReturn), PrintDocs.ForSales(inv, isReturn, balanceBefore)), Me)
        End If

        Try
            LoadLookups() ' stock changed
            ClearForm()
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Function ConfirmDiscard() As Boolean
        If editingNo.HasValue Then Return Ui.Confirm($"Stop editing {DocTitle.ToLowerInvariant()} {editingNo.Value}? Changes not saved are lost.")
        Return grid.Rows.Count = 0 OrElse Ui.Confirm($"Discard the current {DocTitle.ToLowerInvariant()}?" &
                                                     If(IsSale, vbCrLf & "(To keep it for later, choose No and press Hold.)", ""))
    End Function

    ''' <summary>The bill as it is on screen (no checks): used to save, and to hold it.</summary>
    Private Function CollectDoc() As SalesInvoiceData
        Dim title = cboAccount.Text.Trim()
        Dim account = FindCustomer(title)
        Dim sc As Integer
        Dim smCode As Integer? = If(Not isPurchase AndAlso Integer.TryParse(txtSmCode.Text.Trim(), sc), sc, New Integer?())
        Dim gross = GrossTotal()
        Dim discount = Ui.ToDec(txtDiscount)
        Dim expenses = Ui.ToDec(txtExpenses)
        Dim inv As New SalesInvoiceData With {
            .InvoiceDate = dtpDate.Value.Date,
            .SaleType = If(IsCredit(), "CREDIT", "CASH"),
            .AccountId = If(account Is Nothing, New Integer?(), account.Id),
            .AccountTitle = If(account Is Nothing, title, account.Title),
            .RefNo = If(isReturn OrElse IsSale, "", txtRef.Text),
            .SmCode = smCode,
            .SalesmanName = If(smCode.HasValue, SelectedSalesmanName(), ""),
            .Remarks = txtRemarks.Text,
            .TotalPks = Ui.ToDec(txtTotPks),
            .TotalQty = Ui.ToDec(txtTotQty),
            .GrossTotal = gross,
            .Discount = discount,
            .Expenses = expenses,
            .Payable = gross - discount + expenses,
            .AddsStock = Not ShowPricing OrElse chkAddStock.Checked,
            .CustomerPhone = creditPhone,
            .CustomerAddress = creditAddress,
            .PayBy = creditPayBy,
            .AmountReceived = If(txtReceived Is Nothing, 0D, Ui.ToDec(txtReceived)),
            .CreatedAt = DateTime.Now,
            .CreatedBy = AppConfig.CurrentUser
        }
        For Each r As DataGridViewRow In grid.Rows
            Dim pidObj = r.Cells("ProductId").Value
            inv.Lines.Add(New SalesInvoiceLine With {
                .ProductId = If(pidObj Is Nothing, New Integer?(), CInt(pidObj)),
                .Code = CStr(r.Cells("Code").Value),
                .Description = CStr(r.Cells("Description").Value),
                .Unit = CStr(r.Cells("Unit").Value),
                .Pks = CDec(r.Cells("Pks").Value),
                .QtyPerPack = CDec(r.Cells("QtyPerPack").Value),
                .Qty = CDec(r.Cells("Qty").Value),
                .Rate = CDec(r.Cells("Rate").Value),
                .DiscPct = CDec(r.Cells("DiscPct").Value),
                .Lengths = TryCast(r.Cells("Lengths").Value, String),
                .Value = CDec(r.Cells("Value").Value),
                .SaleRate = If(ShowPricing AndAlso r.Cells("SaleRate").Value IsNot Nothing AndAlso r.Cells("SaleRate").Value IsNot DBNull.Value,
                               CDec(r.Cells("SaleRate").Value), New Decimal?()),
                .ReplacesOpening = ShowPricing AndAlso Equals(r.Cells("ReplacesOpening").Value, True)
            })
        Next
        Return inv
    End Function

    ''' <summary>Puts a saved or held bill on the screen (header, lines, totals). keepDate = False uses today's date.</summary>
    Private Sub ShowDoc(doc As SalesInvoiceData, keepDate As Boolean)
        suppress = True
        cboType.SelectedItem = If(doc.SaleType = "CREDIT", "CREDIT", "CASH")
        cboAccount.Text = If(doc.AccountTitle, "")
        If keepDate Then dtpDate.Value = doc.InvoiceDate
        txtRemarks.Text = If(doc.Remarks, "")
        txtDiscount.Text = doc.Discount.ToString("0.00")
        txtExpenses.Text = doc.Expenses.ToString("0.00")
        txtSmCode.Text = If(doc.SmCode.HasValue, doc.SmCode.Value.ToString(), "")
        suppress = False
        If Not isPurchase Then SelectSalesman(txtSmCode.Text)
        creditPhone = If(doc.CustomerPhone, "")
        creditAddress = If(doc.CustomerAddress, "")
        creditPayBy = If(doc.PayBy.HasValue AndAlso doc.PayBy.Value >= Date.Today, doc.PayBy, New Date?())
        If btnDetails IsNot Nothing Then btnDetails.Visible = IsCredit()
        For Each ln In doc.Lines
            grid.Rows.Add(0, If(ln.ProductId.HasValue, CObj(ln.ProductId.Value), Nothing), ln.Code, ln.Description, ln.Unit,
                          ln.Pks, ln.QtyPerPack, ln.Qty, ln.Rate, ln.DiscPct, ln.Value, Nothing,
                          If(ln.SaleRate.HasValue, CObj(ln.SaleRate.Value), Nothing), ln.Lengths, ln.ReplacesOpening)
        Next
        AfterLinesChanged()
        UpdateBalances()
    End Sub

    Private Sub SetSaveCaption(editing As Boolean)
        If btnSave IsNot Nothing Then btnSave.Text = If(editing, "Update", "Save") & " (Ctrl+S)"
    End Sub

#Region "Credit customer, hold, invoices"

    ''' <summary>
    ''' Credit customer details: name (needed), mobile, address and pay-by date (optional). A CASH bill becomes CREDIT.
    ''' forSave: asked by Save because no name was typed; Cancel then stops the save. Returns True on OK.
    ''' </summary>
    Private Function ShowCreditDetails(Optional forSave As Boolean = False) As Boolean
        If Not IsSale Then Return False
        If Not IsCredit() Then cboType.SelectedItem = "CREDIT"
        Dim existing = FindCustomer(cboAccount.Text)
        Using dlg As New CreditCustomerDialog(customers, cboAccount.Text.Trim(),
                                              If(creditPhone <> "", creditPhone, existing?.Phone),
                                              If(creditAddress <> "", creditAddress, existing?.Address), creditPayBy)
            If forSave Then dlg.Text = "Credit bill: whose credit is this?"
            If dlg.ShowDialog(FindForm()) <> DialogResult.OK Then
                cboAccount.Focus()
                Return False
            End If
            suppress = True
            cboAccount.Text = dlg.CustomerName
            suppress = False
            Dim known = FindCustomer(dlg.CustomerName)
            ' Only keep a mobile / address that is new or changed (blank = leave what is saved)
            creditPhone = If(known IsNot Nothing AndAlso dlg.Phone = known.Phone, "", dlg.Phone)
            creditAddress = If(known IsNot Nothing AndAlso dlg.Address = known.Address, "", dlg.Address)
            creditPayBy = dlg.PayBy
        End Using
        UpdateBalances()
        ShowMsg($"Credit customer: {cboAccount.Text}" &
                If(creditPayBy.HasValue, $"   ·   will pay by {creditPayBy.Value:dd-MM-yyyy} (a Promise is made on Save)", ""), isError:=False)
        If Not forSave Then txtBarcode.Focus()
        Return True
    End Function

    ''' <summary>Customer rush: keeps the bill aside so the next customer can be served. Held (Ctrl+L) brings it back.</summary>
    Private Sub HoldCurrent()
        If Not IsSale Then Return
        If editingNo.HasValue Then
            Ui.Warn("A saved bill that is being edited cannot be held. Update it (Ctrl+S) or Clear it (Ctrl+N).")
            Return
        End If
        If grid.Rows.Count = 0 Then
            ShowMsg("Nothing to hold: add items first.")
            txtBarcode.Focus()
            Return
        End If
        Dim doc = CollectDoc()
        Dim no As Integer
        Try
            no = Db.HoldBill(doc)
        Catch ex As Exception
            Ui.Fail("Could not hold the bill: " & ex.Message)
            Return
        End Try
        ClearForm()
        UpdateHeldCaption()
        ShowMsg($"Bill held as Hold No. {no}" & If(doc.AccountTitle <> "", $" ({doc.AccountTitle})", "") &
                $", {doc.Lines.Count} item(s), {Ui.Money(doc.Payable)}. Press Held (Ctrl+L) to finish it later.", isError:=False)
    End Sub

    ''' <summary>Held bills: Resume brings one back to this screen (items can be added / removed), then Save as usual.</summary>
    Private Sub ShowHeld()
        If Not IsSale Then Return
        Dim holdNo As Integer
        Using dlg As New HeldBillsDialog()
            Dim result = dlg.ShowDialog(FindForm())
            UpdateHeldCaption()
            If result <> DialogResult.OK Then Return
            holdNo = dlg.ChosenHoldNo
        End Using
        If editingNo.HasValue Then
            If Not ConfirmDiscard() Then Return
        ElseIf grid.Rows.Count > 0 Then
            Select Case MessageBox.Show("This screen has a bill that is not saved." & vbCrLf & vbCrLf &
                                        "Yes = hold it too, then open the held bill" & vbCrLf & "No = throw it away" & vbCrLf & "Cancel = stay",
                                        Ui.AppTitle, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
                Case DialogResult.Cancel
                    Return
                Case DialogResult.Yes
                    HoldCurrent()
                    If grid.Rows.Count > 0 Then Return ' could not hold
            End Select
        End If
        Dim doc As SalesInvoiceData
        Try
            doc = Db.TakeHeldBill(holdNo)
        Catch ex As Exception
            Ui.Fail("Could not open the held bill: " & ex.Message)
            Return
        End Try
        If doc Is Nothing Then
            Ui.Warn($"Held bill {holdNo} is no longer there (it may have been opened on another computer).")
            UpdateHeldCaption()
            Return
        End If
        ClearForm()
        ShowDoc(doc, keepDate:=False)
        UpdateHeldCaption()
        ShowMsg($"Held bill {holdNo} opened. Add or remove items (double-click a line to change it, Delete removes it), then Save (Ctrl+S).",
                isError:=False)
        txtBarcode.Focus()
    End Sub

    Private Sub UpdateHeldCaption()
        If btnHeld Is Nothing Then Return
        Dim n = 0
        Try
            n = Db.HeldBillCount()
        Catch
        End Try
        btnHeld.Text = $"Held: {n} (Ctrl+L)"
        btnHeld.ForeColor = If(n > 0, Theme.MoneyRed, Color.Black)
        btnHeld.Font = If(n > 0, Theme.UiBold, Theme.UiFont)
    End Sub

    Private Sub OpenInvoices()
        Dim main = Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()
        If main IsNot Nothing Then main.OpenInvoices(If(editingNo, New Integer?()))
    End Sub

    ''' <summary>Sales Invoice: the Invoice No. box shows the number this bill gets (or the bill being edited).</summary>
    Private Sub ShowBillNumber()
        If Not IsSale Then Return
        Try
            txtRef.Text = If(editingNo.HasValue, editingNo.Value, Db.NextDocNo(False)).ToString()
        Catch
        End Try
    End Sub

    ''' <summary>Enter in Invoice No.: a different (saved) number opens that bill for editing.</summary>
    Private Sub OpenBillNumber()
        Dim no As Integer
        Dim current = If(editingNo, 0)
        If Not Integer.TryParse(txtRef.Text.Trim(), no) OrElse no = current OrElse (Not editingNo.HasValue AndAlso no = Db.NextDocNo(False)) Then
            ShowBillNumber()
            SelectNextControl(txtRef, True, True, True, True)
            Return
        End If
        If Db.LoadSalesDocument(no, isReturn:=False) Is Nothing Then
            ShowMsg($"There is no saved bill No. {no}.")
            ShowBillNumber()
            txtRef.SelectAll()
            Return
        End If
        LoadSaleForEdit(no)
    End Sub

    ''' <summary>
    ''' Invoices → Edit (or a bill number typed in Invoice No.): loads a saved sales invoice to change it. Saving changes
    ''' stock, the customer balance and the cash book by the difference; the bill keeps its number.
    ''' </summary>
    Public Sub LoadSaleForEdit(no As Integer)
        If Not IsSale Then Return
        If editingNo.HasValue AndAlso editingNo.Value = no Then Return
        If (editingNo.HasValue OrElse grid.Rows.Count > 0) AndAlso Not ConfirmDiscard() Then
            ShowBillNumber()
            Return
        End If
        Dim inv As SalesInvoiceData
        Dim returned As Decimal
        Try
            inv = Db.LoadSalesDocument(no, isReturn:=False)
            returned = Db.ReturnedAgainst(no)
        Catch ex As Exception
            Ui.Fail("Could not load the invoice: " & ex.Message)
            Return
        End Try
        If inv Is Nothing Then
            Ui.Warn($"Invoice {no} was not found.")
            Return
        End If
        ClearForm()
        editingNo = no
        editOriginal = inv
        ShowDoc(inv, keepDate:=True)
        creditPhone = "" ' already saved with the customer
        lblInvoiceNo.Text = $"EDIT Sales Invoice No. {no}"
        txtRef.Text = no.ToString()
        SetSaveCaption(True)
        ShowMsg($"Editing bill {no} of {inv.InvoiceDate:dd-MM-yyyy} ({Ui.Money(inv.Payable)})" &
                If(inv.EditedAt.HasValue, $", last edited by {inv.EditedBy} on {inv.EditedAt.Value:dd-MM-yy HH:mm}", "") &
                If(returned > 0, $". {Ui.Money(returned)} was returned against it: items cannot go below what was returned", "") &
                ". Add items, double-click a line to change it, Delete removes it, then Update (Ctrl+S). Clear (Ctrl+N) = cancel.",
                isError:=False)
        txtBarcode.Focus()
    End Sub

    ''' <summary>Invoices → Return: opens the return screen with the bill's items loaded.</summary>
    Public Sub LoadReturnFor(invoiceNo As Integer)
        If Not (isReturn AndAlso Not isPurchase) Then Return
        If grid.Rows.Count > 0 AndAlso Not ConfirmDiscard() Then Return
        ClearForm()
        txtRef.Text = invoiceNo.ToString()
        LoadOriginalInvoice()
    End Sub

#End Region

    ''' <summary>
    ''' Purchase History → Edit: loads a saved purchase to correct it. Saving applies only the difference to stock and
    ''' average cost (Db.UpdatePurchase); the purchase keeps its number.
    ''' </summary>
    Public Sub LoadPurchaseForEdit(no As Integer)
        If Not ShowPricing Then Return
        If editingNo.HasValue AndAlso editingNo.Value = no Then Return
        If (editingNo.HasValue OrElse grid.Rows.Count > 0) AndAlso Not ConfirmDiscard() Then Return
        Dim inv As SalesInvoiceData
        Try
            inv = Db.LoadPurchase(no)
        Catch ex As Exception
            Ui.Fail("Could not load the purchase: " & ex.Message)
            Return
        End Try
        If inv Is Nothing Then
            Ui.Warn($"Purchase {no} was not found.")
            Return
        End If

        ClearForm()
        editingNo = no
        editOriginal = inv
        suppress = True
        cboType.SelectedItem = inv.SaleType
        cboAccount.Text = If(inv.AccountTitle, "")
        txtRef.Text = If(inv.RefNo, "")
        dtpDate.Value = inv.InvoiceDate
        txtRemarks.Text = If(inv.Remarks, "")
        txtDiscount.Text = inv.Discount.ToString("0.00")
        txtExpenses.Text = inv.Expenses.ToString("0.00")
        chkAddStock.Checked = inv.AddsStock
        suppress = False
        For Each ln In inv.Lines
            grid.Rows.Add(0, If(ln.ProductId.HasValue, CObj(ln.ProductId.Value), Nothing), ln.Code, ln.Description, ln.Unit,
                          ln.Pks, ln.QtyPerPack, ln.Qty, ln.Rate, ln.DiscPct, ln.Value, Nothing,
                          If(ln.SaleRate.HasValue, CObj(ln.SaleRate.Value), Nothing), ln.Lengths)
        Next
        AfterLinesChanged()
        UpdateBalances()
        lblInvoiceNo.Text = $"EDIT Purchase No. {no}"
        SetSaveCaption(True)
        ShowMsg($"Editing purchase {no} of {inv.InvoiceDate:dd-MM-yyyy}" &
                If(inv.EditedAt.HasValue, $" (last edited by {inv.EditedBy} on {inv.EditedAt.Value:dd-MM-yy HH:mm})", "") &
                ". Double-click a line to change it, Delete removes it, then Update (Ctrl+S). Clear = cancel.", isError:=False)
        grid.Focus()
    End Sub

    ''' <summary>Return mode: loads what can still be returned from the invoice typed in "Against Inv. No.".</summary>
    Private Sub LoadOriginalInvoice()
        Dim no As Integer
        If Not Integer.TryParse(txtRef.Text.Trim(), no) Then
            ' No invoice number: a return without an invoice (items are scanned one by one).
            txtSmCode.Focus()
            Return
        End If
        Dim docName = If(isPurchase, $"purchase {no}", $"invoice {no}")
        If grid.Rows.Count > 0 AndAlso Not Ui.Confirm($"Replace the current lines with the items of {docName}?") Then Return

        Try
            Dim inv = If(isPurchase, Db.LoadPurchase(no), Db.LoadSalesDocument(no, isReturn:=False))
            If inv Is Nothing Then
                ShowMsg($"{If(isPurchase, "Purchase", "Invoice")} {no} was not found.")
                txtRef.SelectAll()
                Return
            End If
            Dim lines = If(isPurchase, Db.ReturnablePurchaseLines(no), Db.ReturnableLines(no))
            If lines.Count = 0 Then
                ShowMsg($"Everything on {docName} has already been returned.")
                txtRef.SelectAll()
                Return
            End If

            suppress = True
            cboType.SelectedItem = inv.SaleType
            cboAccount.Text = If(inv.AccountTitle, "")
            txtSmCode.Text = If(inv.SmCode.HasValue, inv.SmCode.Value.ToString(), "")
            suppress = False
            LookupSalesman()

            grid.Rows.Clear()
            For Each ln In lines
                grid.Rows.Add(0, If(ln.ProductId.HasValue, CObj(ln.ProductId.Value), Nothing), ln.Code, ln.Description, ln.Unit,
                              ln.Pks, ln.QtyPerPack, ln.Qty, ln.Rate, ln.DiscPct, ln.Value, Nothing, Nothing, ln.Lengths)
            Next
            ' The bill's discount is shared over what comes back (bill expenses such as delivery are not refunded)
            returnDiscRate = If(inv.GrossTotal > 0 AndAlso inv.Discount > 0, inv.Discount / inv.GrossTotal, New Decimal?())
            AfterLinesChanged()
            UpdateBalances()
            Dim creditNote = If(inv.SaleType = "CREDIT" AndAlso Not String.IsNullOrEmpty(inv.AccountTitle),
                                $" CREDIT bill: the refund is taken off {inv.AccountTitle}'s balance.", "")
            ShowMsg($"Loaded {docName} of {inv.InvoiceDate:dd-MM-yyyy}.{creditNote}" &
                    If(returnDiscRate.HasValue, $" Its bill discount ({Ui.Money(inv.Discount)}) is shared in the refund.", "") &
                    " Delete lines that are not returned (Delete key); double-click a line to change its qty.",
                    isError:=False)
            grid.Focus()
        Catch ex As Exception
            Ui.Fail("Could not load the invoice: " & ex.Message)
        End Try
    End Sub

    Private Sub ClearForm()
        grid.Rows.Clear()
        editingNo = Nothing
        editOriginal = Nothing
        stockApproved.Clear()
        returnDiscRate = Nothing
        creditPhone = ""
        creditAddress = ""
        creditPayBy = Nothing
        SetSaveCaption(False)
        If chkAddStock IsNot Nothing Then chkAddStock.Checked = True
        suppress = True
        cboType.SelectedIndex = 0
        cboAccount.SelectedIndex = -1
        cboAccount.Text = ""
        suppress = False
        txtRef.Text = ""
        dtpDate.Value = Date.Today
        txtSmCode.Text = ""
        txtSmCode.ForeColor = Theme.EntryText
        If cboSmName.Items.Count > 0 Then cboSmName.SelectedIndex = 0
        txtRemarks.Text = ""
        txtDiscount.Text = "0.00"
        txtExpenses.Text = "0.00"
        If txtReceived IsNot Nothing Then txtReceived.Text = ""
        prevBalance = 0D
        ClearEntry()

        ShowBillNumber()
        UpdateHeldCaption()
        lblInvoiceNo.Text = NumberCaption()
        lblHeaderDate.Text = dtpDate.Value.ToString("dd-MMM-yyyy, dddd")
        RecalcTotals()
        If IsHandleCreated Then BeginInvoke(New MethodInvoker(Sub() txtBarcode.Focus()))
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        txtBarcode.Focus()
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If e.CloseReason <> CloseReason.WindowsShutDown AndAlso Not ConfirmDiscard() Then e.Cancel = True
        MyBase.OnFormClosing(e)
    End Sub

#End Region

End Class
