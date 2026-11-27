Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Application shell: title info, ribbon-style toolbar, Favorites sidebar with clock + calendar,
''' a content area that hosts one screen at a time, and a status bar with the current user.
''' </summary>
Public Class MainForm
    Inherits Form

    Private ReadOnly pnlContent As New Panel With {.Dock = DockStyle.Fill, .BackColor = Theme.AppBack}
    Private ReadOnly lblClock As New Label()
    ''' <summary>Favorites sidebar width (96-DPI units): narrow, so the screens get the room.</summary>
    Private Const SidebarWidth As Integer = 186
    Private ReadOnly lblPromises As New ToolStripStatusLabel() With {.IsLink = True, .ForeColor = Color.Firebrick}
    Private ReadOnly clockTimer As New System.Windows.Forms.Timer With {.Interval = 1000}
    Private ReadOnly screens As New Dictionary(Of String, Form)()
    ' SALES | ADMIN tabs: each shows its own ribbon. ADMIN asks an admin's password every time it is opened.
    Private tabSales As Label
    Private tabAdmin As Label
    Private salesRibbon As Control
    Private adminRibbon As Control
    Private adminOpen As Boolean
    Private adminTabShown As Boolean
    ' Alert bar (low stock, payments not received by their pay-by date): above the open screen
    Private ReadOnly alertBar As New FlowLayoutPanel With {.Dock = DockStyle.Top, .FlowDirection = FlowDirection.TopDown,
                                                         .WrapContents = False, .AutoScroll = True, .Visible = False,
                                                         .BackColor = Color.FromArgb(255, 243, 205), .Padding = New Padding(4, 2, 4, 2)}
    Private ReadOnly alertTimer As New System.Windows.Forms.Timer With {.Interval = 30000}

    Public Sub New()
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        BackColor = Theme.AppBack
        StartPosition = FormStartPosition.CenterScreen
        Size = New Size(1366, 768)
        MinimumSize = New Size(1100, 680)
        WindowState = FormWindowState.Maximized
        Text = $"{Ui.AppTitle}  —  {Settings.ShopName}  |  {Date.Today:dd-MMM-yyyy}  |  CATALOG: {Db.DatabaseName}  |  " &
               $"Updated : {AppConfig.BuildTime():dd-MMM-yyyy hh:mm tt}  |  Engine: {Db.EngineName}"

        SuspendLayout()
        ' Dock order: the last control added is laid out first (outermost).
        Controls.Add(pnlContent)
        Controls.Add(alertBar)
        Controls.Add(BuildSidebar())
        salesRibbon = BuildRibbon()
        adminRibbon = BuildAdminRibbon()
        adminRibbon.Visible = False
        Controls.Add(adminRibbon)
        Controls.Add(salesRibbon)
        Controls.Add(BuildTabStrip())
        Controls.Add(BuildStatusBar())
        pnlContent.BringToFront()
        Ui.ScaleForDpi(Me)
        ResumeLayout()

        AddHandler clockTimer.Tick, Sub() UpdateClock()
        UpdateClock()
        clockTimer.Start()
        AddHandler alertBar.Resize,
            Sub()
                For Each c As Control In alertBar.Controls
                    c.Width = Math.Max(Ui.Px(400), alertBar.ClientSize.Width - Ui.Px(28))
                Next
            End Sub
        AddHandler alertTimer.Tick, Sub() RefreshAlerts()
        alertTimer.Start()
        AddHandler Shown, Sub() RefreshAlerts()

        AddHandler Shown, Sub() OpenSalesInvoice()
    End Sub

    Private Sub UpdateClock()
        lblClock.Text = DateTime.Now.ToString("dd-MMM-yy  hh:mm:ss tt")
    End Sub

#Region "Layout"

    Private Function BuildTabStrip() As Control
        Dim strip As New Panel With {.Dock = DockStyle.Top, .Height = 24, .BackColor = Theme.AppBack}
        tabSales = New Label With {.Text = "SALES", .AutoSize = False, .Size = New Size(80, 24), .Location = New Point(8, 0),
                                   .TextAlign = ContentAlignment.MiddleCenter, .Cursor = Cursors.Hand}
        tabAdmin = New Label With {.Text = "ADMIN", .AutoSize = False, .Size = New Size(90, 24), .Location = New Point(90, 0),
                                   .TextAlign = ContentAlignment.MiddleCenter, .Cursor = Cursors.Hand}
        AddHandler tabSales.Click, Sub() OpenSalesTab()
        AddHandler tabAdmin.Click, Sub() OpenAdminTab()
        StyleTabs()
        Dim shop As New Label With {.Text = Settings.ShopName, .Dock = DockStyle.Right, .AutoSize = False, .Width = 400,
                                    .TextAlign = ContentAlignment.MiddleRight, .ForeColor = Theme.HeaderGreen,
                                    .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold), .Padding = New Padding(0, 0, 10, 0)}
        strip.Controls.Add(tabSales)
        strip.Controls.Add(tabAdmin)
        strip.Controls.Add(shop)
        Return strip
    End Function

    Private Function BuildRibbon() As Control
        Dim ribbon As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 88, .BackColor = Theme.RibbonBack,
                                                .WrapContents = False, .AutoScroll = False, .Padding = New Padding(4, 2, 4, 0)}

        ribbon.Controls.Add(RibbonGroup("Sales", New ToolStripItem() {
            RibbonButton("Sales" & vbCrLf & "Invoice", Glyphs.Cart, Theme.TileGreen, AddressOf OpenSalesInvoice),
            RibbonButton("Invoices" & vbCrLf & "(Edit Bills)", Glyphs.Document, Theme.TileTeal, Sub() OpenInvoices()),
            RibbonButton("Sales" & vbCrLf & "History", Glyphs.History, Theme.TileBlue, AddressOf OpenSalesHistory),
            RibbonButton("Define" & vbCrLf & "Salesman", Glyphs.Contact, Theme.TileOrange, AddressOf OpenSalesmen),
            RibbonButton("Salesman" & vbCrLf & "Report", Glyphs.Report, Theme.TilePurple, AddressOf OpenSalesmanReport)}))
        ribbon.Controls.Add(Separator())

        ribbon.Controls.Add(RibbonGroup("Returns", New ToolStripItem() {
            RibbonButton("Sales" & vbCrLf & "Return", Glyphs.Undo, Theme.TileRed, AddressOf OpenSalesReturn),
            RibbonButton("Sales Return" & vbCrLf & "History", Glyphs.History, Theme.TileGold, AddressOf OpenReturnHistory)}))
        ribbon.Controls.Add(Separator())

        ribbon.Controls.Add(RibbonGroup("Purchases", New ToolStripItem() {
            RibbonButton("Purchase" & vbCrLf & "Entry", Glyphs.Package, Theme.PurchaseBrown, AddressOf OpenPurchase),
            RibbonButton("Purchase" & vbCrLf & "Return", Glyphs.Undo, Theme.ReturnRed, AddressOf OpenPurchaseReturn),
            RibbonButton("Purchase" & vbCrLf & "History", Glyphs.History, Theme.TileOrange, AddressOf OpenPurchaseHistory),
            RibbonButton("Define" & vbCrLf & "Supplier", Glyphs.People, Theme.TilePurple, AddressOf OpenSuppliers),
            RibbonButton("Supplier" & vbCrLf & "Payment", Glyphs.Card, Theme.TileRed, AddressOf OpenSupplierPayments),
            RibbonButton("Supplier" & vbCrLf & "Statement", Glyphs.Report, Theme.TileBlue, AddressOf OpenSupplierStatement)}))
        ribbon.Controls.Add(Separator())

        ribbon.Controls.Add(RibbonGroup("Tools", New ToolStripItem() {
            RibbonButton("Stock" & vbCrLf & "Analysis", Glyphs.Chart, Theme.TileTeal, AddressOf OpenStock),
            RibbonButton("Stock" & vbCrLf & "Adjust", Glyphs.Edit, Theme.TileGreen, AddressOf OpenStockAdjustment),
            RibbonButton("Windows" & vbCrLf & "Calculator", Glyphs.Calculator, Theme.TileGray, AddressOf OpenCalculator),
            RibbonButton("Change" & vbCrLf & "Password", Glyphs.Lock, Theme.TileBlue, AddressOf OpenChangePassword),
            RibbonButton("Barcode" & vbCrLf & "Labels", Glyphs.Tag, Theme.TileGray, AddressOf OpenBarcodes),
            RibbonButton("More" & vbCrLf & "Tools", Glyphs.List, Theme.TilePurple, Sub() ShowScreen("moreTools", Function() New MoreToolsForm()))}))
        ribbon.Controls.Add(Separator())

        ribbon.Controls.Add(RibbonGroup("Promises", New ToolStripItem() {
            RibbonButton("Promise" & vbCrLf & "Entry", Glyphs.Edit, Theme.TileGold, AddressOf OpenPromiseEntry),
            RibbonButton("Promise" & vbCrLf & "History", Glyphs.List, Theme.TilePurple, AddressOf OpenPromiseHistory)}))

        Return ribbon
    End Function

    ''' <summary>The ADMIN tab's ribbon (owner only).</summary>
    Private Function BuildAdminRibbon() As Control
        Dim ribbon As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 88, .BackColor = Theme.RibbonBack,
                                                .WrapContents = False, .AutoScroll = False, .Padding = New Padding(4, 2, 4, 0)}
        ribbon.Controls.Add(RibbonGroup("Dashboard", New ToolStripItem() {
            RibbonButton("Admin" & vbCrLf & "Dashboard", Glyphs.Chart, Theme.TilePurple, AddressOf OpenDashboard),
            RibbonButton("Sales" & vbCrLf & "Report", Glyphs.Report, Theme.TileBlue, Sub() OpenSalesReport(Date.Today, Date.Today, Nothing))}))
        ribbon.Controls.Add(Separator())
        ribbon.Controls.Add(RibbonGroup("Cash", New ToolStripItem() {
            RibbonButton("Cash" & vbCrLf & "Transfer", Glyphs.Card, Theme.TileTeal, AddressOf OpenCashTransfer),
            RibbonButton("Cash" & vbCrLf & "Book", Glyphs.Book, Theme.TileGreen, AddressOf OpenCashBook)}))
        ribbon.Controls.Add(Separator())
        ribbon.Controls.Add(RibbonGroup("Users", New ToolStripItem() {
            RibbonButton("Users" & vbCrLf & "(Logins)", Glyphs.People, Theme.TileOrange, Sub() ShowAdminScreen("admin:users", Function() New UsersForm())),
            RibbonButton("Settings" & vbCrLf & "(Stock check)", Glyphs.Edit, Theme.TilePurple, Sub() ShowAdminScreen("admin:settings", Function() New AdminSettingsForm()))}))
        ribbon.Controls.Add(Separator())
        ribbon.Controls.Add(RibbonGroup("Close", New ToolStripItem() {
            RibbonButton("Lock" & vbCrLf & "Admin", Glyphs.Lock, Theme.TileRed, AddressOf OpenSalesTab)}))
        Return ribbon
    End Function

    Private Function RibbonButton(text As String, glyph As Integer, tile As Color, action As Action) As ToolStripButton
        Dim b As New ToolStripButton(text, Theme.MakeIcon(glyph, tile, Ui.Px(32))) With {
            .DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
            .TextImageRelation = TextImageRelation.ImageAboveText,
            .ImageScaling = ToolStripItemImageScaling.None,
            .AutoSize = True,
            .Padding = New Padding(1, 0, 1, 0)
        }
        AddHandler b.Click, Sub() action()
        Return b
    End Function

    Private Function RibbonGroup(title As String, items As ToolStripItem()) As Control
        Dim ts As New ToolStrip With {
            .GripStyle = ToolStripGripStyle.Hidden, .Dock = DockStyle.None, .AutoSize = True,
            .BackColor = Theme.RibbonBack, .RenderMode = ToolStripRenderMode.System, .CanOverflow = False,
            .ImageScalingSize = New Size(Ui.Px(32), Ui.Px(32)), .Padding = New Padding(0)
        }
        ts.Items.AddRange(items)

        Dim caption As New Label With {.Text = title, .Anchor = AnchorStyles.None, .AutoSize = True,
                                       .TextAlign = ContentAlignment.MiddleCenter, .ForeColor = Theme.GroupText}

        Dim group As New TableLayoutPanel With {.AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                                                .ColumnCount = 1, .RowCount = 2, .Margin = New Padding(0),
                                                .BackColor = Theme.RibbonBack}
        group.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        group.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        group.Controls.Add(ts, 0, 0)
        group.Controls.Add(caption, 0, 1)
        Return group
    End Function

    Private Function Separator() As Control
        Return New Panel With {.Width = 1, .Height = 78, .BackColor = Theme.RibbonLine, .Margin = New Padding(3, 2, 3, 0)}
    End Function

    <Runtime.InteropServices.DllImport("uxtheme.dll", CharSet:=Runtime.InteropServices.CharSet.Unicode)>
    Private Shared Function SetWindowTheme(hWnd As IntPtr, appName As String, idList As String) As Integer
    End Function

    Private Function BuildSidebar() As Control
        Dim side As New Panel With {.Dock = DockStyle.Left, .Width = SidebarWidth, .BackColor = Theme.SideBack}

        Dim header As New Label With {.Text = "  FAVORITES", .Dock = DockStyle.Top, .Height = 26, .BackColor = Theme.FavPink,
                                      .ForeColor = Color.White, .Font = Theme.UiBold, .TextAlign = ContentAlignment.MiddleLeft}

        Dim links As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .FlowDirection = FlowDirection.TopDown,
                                               .WrapContents = False, .AutoScroll = True, .Padding = New Padding(4, 4, 0, 4)}
        links.Controls.Add(FavLink("Sales Invoice", Glyphs.Cart, Theme.TileGreen, AddressOf OpenSalesInvoice))
        links.Controls.Add(FavLink("Invoices", Glyphs.Document, Theme.TileTeal, Sub() OpenInvoices()))
        links.Controls.Add(FavLink("Sales History", Glyphs.History, Theme.TileBlue, AddressOf OpenSalesHistory))
        links.Controls.Add(FavLink("Sales Return", Glyphs.Undo, Theme.TileRed, AddressOf OpenSalesReturn))
        links.Controls.Add(FavLink("Return History", Glyphs.History, Theme.TileGold, AddressOf OpenReturnHistory))
        links.Controls.Add(FavLink("Barcode Labels", Glyphs.Tag, Theme.TileGray, AddressOf OpenBarcodes))
        links.Controls.Add(FavLink("Stock Adjustment", Glyphs.Edit, Theme.TileGreen, AddressOf OpenStockAdjustment))
        links.Controls.Add(FavLink("Products", Glyphs.Package, Theme.TileOrange, AddressOf OpenProducts))
        links.Controls.Add(FavLink("Purchase Entry", Glyphs.Package, Theme.PurchaseBrown, AddressOf OpenPurchase))
        links.Controls.Add(FavLink("Purchase Return", Glyphs.Undo, Theme.ReturnRed, AddressOf OpenPurchaseReturn))
        links.Controls.Add(FavLink("Pur. Return History", Glyphs.History, Theme.TileGold, AddressOf OpenPurchaseReturnHistory))
        links.Controls.Add(FavLink("Suppliers", Glyphs.People, Theme.TileOrange, AddressOf OpenSuppliers))
        links.Controls.Add(FavLink("Customers", Glyphs.People, Theme.TilePurple, AddressOf OpenCustomers))
        links.Controls.Add(FavLink("Supplier Payments", Glyphs.Card, Theme.TileRed, AddressOf OpenSupplierPayments))
        links.Controls.Add(FavLink("Receipts", Glyphs.Document, Theme.TileGreen, AddressOf OpenReceipts))
        links.Controls.Add(FavLink("Cash Book", Glyphs.Book, Theme.TileTeal, AddressOf OpenCashBook))
        links.Controls.Add(FavLink("A/C Statement", Glyphs.Report, Theme.TileBlue, AddressOf OpenStatement))
        links.Controls.Add(FavLink("Backup Data", Glyphs.Download, Theme.TileGray, AddressOf OpenBackup))

        lblClock.Dock = DockStyle.Bottom
        lblClock.Height = 26
        lblClock.ForeColor = Theme.MoneyRed
        lblClock.Font = New Font("Segoe UI", 9.0F, FontStyle.Bold)
        lblClock.TextAlign = ContentAlignment.MiddleCenter

        Dim calendar As New MonthCalendar With {.Dock = DockStyle.Bottom, .MaxSelectionCount = 1, .ShowTodayCircle = True,
                                                .Font = New Font("Segoe UI", 7.5F)}
        ' The themed (visual-style) calendar ignores Font and is too wide for the sidebar. Drawn in the classic style
        ' it uses the small font. If it is still wider than the sidebar on some PC, the sidebar widens to show it all.
        AddHandler calendar.HandleCreated,
            Sub()
                SetWindowTheme(calendar.Handle, "", "")
                calendar.Font = New Font("Segoe UI", 7.5F) ' apply again now that the calendar is classic
                Dim need = calendar.SingleMonthSize.Width + 2
                If side.Width < need Then side.Width = need
            End Sub

        side.Controls.Add(links)
        side.Controls.Add(lblClock)
        side.Controls.Add(calendar)
        side.Controls.Add(header)
        Return side
    End Function

    Private Function FavLink(text As String, glyph As Integer, tile As Color, action As Action) As Button
        Dim b As New Button With {
            .Text = "  " & text, .Image = Theme.MakeIcon(glyph, tile, Ui.Px(20)),
            .ImageAlign = ContentAlignment.MiddleLeft, .TextAlign = ContentAlignment.MiddleLeft,
            .TextImageRelation = TextImageRelation.ImageBeforeText,
            .FlatStyle = FlatStyle.Flat, .Size = New Size(SidebarWidth - 14, 28), .Cursor = Cursors.Hand,
            .Margin = New Padding(0, 1, 0, 1), .BackColor = Theme.SideBack, .TabStop = False
        }
        b.FlatAppearance.BorderSize = 0
        b.FlatAppearance.MouseOverBackColor = Theme.SideHover
        AddHandler b.Click, Sub() action()
        Return b
    End Function

    Private Function BuildStatusBar() As Control
        Dim ss As New StatusStrip With {.SizingGrip = False, .BackColor = Theme.RibbonBack}
        ss.Items.Add(New ToolStripStatusLabel(ShopProfile.SoftwareCredit.ToUpperInvariant()) With {
            .Spring = True, .TextAlign = ContentAlignment.MiddleLeft, .Font = New Font("Segoe UI", 8.0F, FontStyle.Italic)})
        ss.Items.Add(lblPromises)
        AddHandler lblPromises.Click, Sub() OpenPromiseHistory()
        ss.Items.Add(New ToolStripStatusLabel($"CURRENT USER : {AppConfig.CurrentUser.ToUpperInvariant()}") With {
            .Font = New Font("Segoe UI", 8.5F, FontStyle.Bold Or FontStyle.Italic)})
        Return ss
    End Function

#End Region

#Region "Screens"

    ''' <summary>Shows a screen in the content area, reusing it if it is already open.</summary>
    Private Sub ShowScreen(key As String, factory As Func(Of Form))
        Dim f As Form = Nothing
        Try
            If screens.TryGetValue(key, f) AndAlso Not f.IsDisposed Then
                TryCast(f, IRefreshable)?.RefreshData()
            Else
                f = factory()
                f.TopLevel = False
                Ui.ScaleForDpi(f)
                f.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None
                f.Dock = DockStyle.Fill
                pnlContent.Controls.Add(f)
                screens(key) = f
                f.Show()
            End If
            f.BringToFront()
            f.SelectNextControl(f, True, True, True, True)
            UpdatePromiseStatus()
            RefreshAlerts()
        Catch ex As Exception
            Ui.Fail("Could not open the screen: " & ex.Message)
        End Try
    End Sub

    Public Sub OpenSalesInvoice()
        ShowScreen("invoice", Function() New SalesInvoiceForm())
    End Sub

    Private Sub OpenPurchase()
        ShowScreen("purchase", Function() New SalesInvoiceForm(isPurchase:=True))
    End Sub

    ''' <summary>Purchase History → Edit: loads a saved purchase into Purchase Entry for correction.</summary>
    Public Sub OpenPurchaseForEdit(no As Integer)
        OpenPurchase()
        Dim f As Form = Nothing
        If screens.TryGetValue("purchase", f) Then TryCast(f, SalesInvoiceForm)?.LoadPurchaseForEdit(no)
    End Sub

    ''' <summary>Invoices screen (all sales bills: find, previous / next, edit, return, reprint); selectNo = bill to show.</summary>
    Public Sub OpenInvoices(Optional selectNo As Integer? = Nothing)
        ShowScreen("invoices", Function() New InvoicesForm())
        Dim f As Form = Nothing
        If selectNo.HasValue AndAlso screens.TryGetValue("invoices", f) Then TryCast(f, InvoicesForm)?.ShowBill(selectNo.Value)
    End Sub

    ''' <summary>Invoices → Edit: loads a saved bill into the Sales Invoice screen.</summary>
    Public Sub OpenInvoiceForEdit(no As Integer)
        OpenSalesInvoice()
        Dim f As Form = Nothing
        If screens.TryGetValue("invoice", f) Then TryCast(f, SalesInvoiceForm)?.LoadSaleForEdit(no)
    End Sub

    ''' <summary>Invoices → Return: opens Sales Return with the bill's items loaded.</summary>
    Public Sub OpenReturnFor(invoiceNo As Integer)
        OpenSalesReturn()
        Dim f As Form = Nothing
        If screens.TryGetValue("return", f) Then TryCast(f, SalesInvoiceForm)?.LoadReturnFor(invoiceNo)
    End Sub

    Private Sub OpenPurchaseReturn()
        ShowScreen("purchaseReturn", Function() New SalesInvoiceForm(isReturn:=True, isPurchase:=True))
    End Sub

    Private Sub OpenPurchaseReturnHistory()
        ShowScreen("purchaseReturnHistory", Function() New SalesHistoryForm(isReturn:=True, isPurchase:=True))
    End Sub

    Private Sub OpenPurchaseHistory()
        ShowScreen("purchaseHistory", Function() New SalesHistoryForm(isPurchase:=True))
    End Sub

    Private Sub OpenSuppliers()
        ShowScreen("suppliers", Function() New MasterEditorForm(
            "Suppliers",
            "SELECT SupplierId, Title, Phone, Address, OpeningBalance FROM dbo.Suppliers ORDER BY Title",
            New Dictionary(Of String, String) From {
                {"SupplierId", "ID"}, {"Title", "Supplier"}, {"OpeningBalance", "Opening Balance (payable)"}},
            New Dictionary(Of String, Object) From {{"OpeningBalance", 0D}}))
    End Sub

    Private Sub OpenSupplierPayments()
        ShowScreen("supplierPayments", Function() New ReceiptForm(forSupplier:=True))
    End Sub

    Private Sub OpenSupplierStatement()
        ShowScreen("supplierStatement", Function() New AccountStatementForm(forSupplier:=True))
    End Sub

    Public Sub OpenTokens()
        ShowScreen("tokens", Function() New TokenForm())
    End Sub

    Private Sub OpenPromiseEntry()
        ShowScreen("promiseEntry", Function() New PromiseForm())
    End Sub

    Private Sub OpenPromiseHistory()
        ShowScreen("promiseHistory", Function() New PromiseForm(historyMode:=True))
    End Sub

    Public Sub OpenThemeSetup()
        ShowScreen("theme", Function() New ThemeSetupForm())
    End Sub

    Private Sub OpenSalesmanReport()
        ShowScreen("salesmanReport", Function() New SalesmanReportForm())
    End Sub

    Private Sub OpenCashBook()
        ShowScreen("cashbook", Function() New CashBookForm())
    End Sub

    Private Sub OpenStockAdjustment()
        ShowScreen("stockAdjustment", Function() New StockAdjustmentForm())
    End Sub

    Private Sub OpenStock()
        ShowScreen("stock", Function() New StockAnalysisForm())
    End Sub

    Private Sub OpenBackup()
        ShowScreen("backup", Function() New BackupForm())
    End Sub

    Private Sub OpenSalesReturn()
        ShowScreen("return", Function() New SalesInvoiceForm(isReturn:=True))
    End Sub

    Private Sub OpenReturnHistory()
        ShowScreen("returnHistory", Function() New SalesHistoryForm(isReturn:=True))
    End Sub

    Private Sub OpenReceipts()
        ShowScreen("receipts", Function() New ReceiptForm())
    End Sub

    Private Sub OpenStatement()
        ShowScreen("statement", Function() New AccountStatementForm())
    End Sub

    Private Sub OpenSalesHistory()
        ShowScreen("history", Function() New SalesHistoryForm())
    End Sub

    Private Sub OpenSalesmen()
        ShowScreen("salesmen", Function() New MasterEditorForm(
            "Define Salesman",
            "SELECT SmCode, Name, Phone, CommissionPct, IsActive FROM dbo.Salesmen ORDER BY SmCode",
            New Dictionary(Of String, String) From {{"SmCode", "SM Code"}, {"Name", "Salesman Name"}, {"CommissionPct", "Commission %"}, {"IsActive", "Active"}},
            New Dictionary(Of String, Object) From {{"CommissionPct", 0D}, {"IsActive", True}}))
    End Sub

    Private Sub OpenProducts()
        ShowScreen("products", Function() New ProductListForm())
    End Sub

    ''' <summary>Barcode Labels: print labels; products without a barcode get one there.</summary>
    Private Sub OpenBarcodes()
        ShowScreen("barcodes", Function() New BarcodeLabelsForm())
    End Sub

    ''' <summary>Products -> Print Barcode: the labels screen with this product ticked.</summary>
    Public Sub OpenBarcodesFor(productId As Integer, code As String)
        OpenBarcodes()
        Dim f As Form = Nothing
        If screens.TryGetValue("barcodes", f) Then TryCast(f, BarcodeLabelsForm)?.ChooseProduct(productId, code)
    End Sub

    ''' <summary>Cash Book for a period (Admin Dashboard -> CASH card).</summary>
    Public Sub OpenCashBookFor(fromDate As Date, toDate As Date)
        OpenCashBook()
        Dim f As Form = Nothing
        If screens.TryGetValue("cashbook", f) Then TryCast(f, CashBookForm)?.ShowPeriod(fromDate, toDate)
    End Sub

#Region "Admin tab"

    Private Sub StyleTabs()
        Dim admin = adminTabShown
        tabSales.BackColor = If(admin, Theme.AppBack, Theme.RibbonBack)
        tabSales.ForeColor = If(admin, Color.Gray, Theme.GroupText)
        tabSales.Font = If(admin, Theme.UiFont, Theme.UiBold)
        tabAdmin.BackColor = If(admin, Theme.RibbonBack, Theme.AppBack)
        tabAdmin.ForeColor = If(admin, Theme.TilePurple, Theme.GroupText)
        tabAdmin.Font = Theme.UiBold
    End Sub

    ''' <summary>ADMIN tab: an admin's user name and password first (every time), then the admin ribbon and the dashboard.</summary>
    Public Sub OpenAdminTab()
        If Not AskAdmin() Then Return
        salesRibbon.Visible = False
        adminRibbon.Visible = True
        adminTabShown = True
        StyleTabs()
        OpenDashboard()
    End Sub

    Private Function AskAdmin() As Boolean
        If adminOpen Then Return True
        Using dlg As New AdminLoginDialog()
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return False
        End Using
        adminOpen = True
        Return True
    End Function

    ''' <summary>SALES tab (or Lock Admin): the admin screens close and ADMIN is locked again.</summary>
    Public Sub OpenSalesTab()
        adminOpen = False
        adminRibbon.Visible = False
        salesRibbon.Visible = True
        adminTabShown = False
        StyleTabs()
        For Each key In screens.Keys.Where(Function(k) k.StartsWith("admin:")).ToList()
            Dim f = screens(key)
            screens.Remove(key)
            If Not f.IsDisposed Then
                f.Close()
                f.Dispose()
            End If
        Next
        If Not screens.Values.Any(Function(f) Not f.IsDisposed AndAlso f.Visible) Then OpenSalesInvoice()
    End Sub

    ''' <summary>An admin-only screen: asks for the admin password if ADMIN is locked.</summary>
    Private Sub ShowAdminScreen(key As String, factory As Func(Of Form))
        If Not adminOpen Then
            OpenAdminTab()
            If Not adminOpen Then Return
        End If
        ShowScreen(key, factory)
    End Sub

    Private Sub OpenDashboard()
        ShowAdminScreen("admin:dashboard", Function() New AdminDashboardForm())
    End Sub

    ''' <summary>Sales Report for a period; tab = "CASH", "CREDIT" or Nothing.</summary>
    Public Sub OpenSalesReport(fromDate As Date, toDate As Date, tab As String)
        ShowAdminScreen("admin:salesReport", Function() New SalesReportForm())
        Dim f As Form = Nothing
        If adminOpen AndAlso screens.TryGetValue("admin:salesReport", f) Then TryCast(f, SalesReportForm)?.ShowPeriod(fromDate, toDate, tab)
    End Sub

    Private Sub OpenCashTransfer()
        If Not adminOpen Then Return
        Using dlg As New CashTransferDialog()
            If dlg.ShowDialog(Me) = DialogResult.OK Then
                For Each f In screens.Values.Where(Function(x) Not x.IsDisposed)
                    TryCast(f, IRefreshable)?.RefreshData()
                Next
            End If
        End Using
    End Sub

#End Region
    Private Sub OpenCustomers()
        ShowScreen("customers", Function() New MasterEditorForm(
            "Customers (Accounts)",
            "SELECT AccountId, Title, Phone, Address, OpeningBalance FROM dbo.Customers ORDER BY Title",
            New Dictionary(Of String, String) From {
                {"AccountId", "A/C ID"}, {"Title", "Title of A/C"}, {"OpeningBalance", "Opening Balance"}},
            New Dictionary(Of String, Object) From {{"OpeningBalance", 0D}}))
    End Sub

    '' <summary>Status bar: open promises due today / overdue (click to open Promise History).</summary>
    ''' <summary>More Tools -> Bill Setup.</summary>
    Public Sub OpenBillSetup()
        ShowScreen("billSetup", Function() New BillSetupForm())
    End Sub

    ''' <summary>
    ''' Fills the alert bar: one line per alert with "Open" and a close button. A closed alert is not shown again
    ''' (a stock alert comes back only after the product was refilled and runs low again).
    ''' </summary>
    Public Sub RefreshAlerts()
        Dim alerts As List(Of AlertItem)
        Try
            alerts = Db.ActiveAlerts()
        Catch
            Return ' database busy: try again at the next tick
        End Try
        alertBar.SuspendLayout()
        For Each c As Control In alertBar.Controls.Cast(Of Control)().ToList()
            c.Dispose()
        Next
        alertBar.Controls.Clear()
        Dim rowH = Ui.Px(26)
        For Each a In alerts
            Dim item = a
            Dim row As New Panel With {.Height = rowH, .Width = Math.Max(Ui.Px(400), alertBar.ClientSize.Width - Ui.Px(28)),
                                       .Margin = New Padding(0, 1, 0, 1)}
            Dim isStock = item.Kind = AlertItem.StockKind
            Dim lbl As New Label With {.Text = "  ⚠  " & item.Text, .Dock = DockStyle.Fill, .UseMnemonic = False,
                                       .TextAlign = ContentAlignment.MiddleLeft, .Font = Theme.UiBold, .Cursor = Cursors.Hand,
                                       .ForeColor = If(item.Text.StartsWith("OUT") OrElse item.Text.StartsWith("Payment NOT"), Theme.MoneyRed, Color.FromArgb(120, 70, 0))}
            Dim btnOpen As New Button With {.Text = "Open", .Dock = DockStyle.Right, .Width = Ui.Px(60), .FlatStyle = FlatStyle.Flat, .TabStop = False}
            Dim btnClose As New Button With {.Text = "✕", .Dock = DockStyle.Right, .Width = Ui.Px(32), .FlatStyle = FlatStyle.Flat, .TabStop = False,
                                             .ForeColor = Theme.MoneyRed, .Font = Theme.UiBold}
            btnOpen.FlatAppearance.BorderSize = 0
            btnClose.FlatAppearance.BorderSize = 0
            Dim open As Action = Sub()
                                     If isStock Then OpenStock() Else OpenPromiseHistory()
                                 End Sub
            AddHandler lbl.Click, Sub() open()
            AddHandler btnOpen.Click, Sub() open()
            AddHandler btnClose.Click,
                Sub()
                    Try
                        Db.DismissAlert(item.Kind, item.Id)
                    Catch ex As Exception
                        Ui.Fail("Could not close the alert: " & ex.Message)
                    End Try
                    RefreshAlerts()
                End Sub
            row.Controls.Add(lbl)
            row.Controls.Add(btnOpen)
            row.Controls.Add(btnClose)
            alertBar.Controls.Add(row)
        Next
        alertBar.Height = Math.Min(alerts.Count, 4) * (rowH + 2) + Ui.Px(6)
        alertBar.Visible = alerts.Count > 0
        alertBar.ResumeLayout()
    End Sub

    Private Sub UpdatePromiseStatus()
        Try
            Dim due = Db.PromisesDue()
            lblPromises.Text = If(due.DueToday + due.Overdue = 0, "",
                                  $"Promises: {due.DueToday} due today, {due.Overdue} overdue   ")
        Catch
            lblPromises.Text = ""
        End Try
    End Sub

    Private Sub Soon(name As String)
        ShowScreen("soon:" & name, Function() New PlaceholderForm(name))
    End Sub

    Private Sub OpenCalculator()
        Try
            Process.Start(New ProcessStartInfo("calc.exe") With {.UseShellExecute = True})
        Catch ex As Exception
            Ui.Fail("Could not start the calculator: " & ex.Message)
        End Try
    End Sub

    Private Sub OpenChangePassword()
        Using dlg As New ChangePasswordForm()
            dlg.ShowDialog(Me)
        End Using
    End Sub

#End Region

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.F2
                OpenSalesInvoice()
                Return True
            Case Keys.F3
                OpenSalesHistory()
                Return True
            Case Keys.F4
                OpenSalesReturn()
                Return True
            Case Keys.F7
                OpenReceipts()
                Return True
            Case Keys.F8
                OpenStatement()
                Return True
            Case Keys.F9
                OpenStock()
                Return True
            Case Keys.Shift Or Keys.F9
                OpenStockAdjustment()
                Return True
            Case Keys.Control Or Keys.B
                OpenCashBook()
                Return True
            Case Keys.Shift Or Keys.F11
                OpenPurchaseReturn()
                Return True
            Case Keys.F11
                OpenPurchase()
                Return True
            Case Keys.F12
                OpenSupplierPayments()
                Return True
            Case Keys.Control Or Keys.Shift Or Keys.A
                OpenAdminTab()
                Return True
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If e.CloseReason = CloseReason.UserClosing AndAlso Not AppConfig.Restarting Then
            If NeedsBackupReminder() Then
                Select Case MessageBox.Show("No backup has been taken today." & vbCrLf & vbCrLf &
                                            "Yes = back up now and exit" & vbCrLf & "No = exit without a backup" & vbCrLf & "Cancel = stay",
                                            "Exit " & Ui.AppTitle, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
                    Case DialogResult.Cancel
                        e.Cancel = True
                    Case DialogResult.Yes
                        Try
                            UseWaitCursor = True
                            Dim f = DbBackup.BackupNow()
                            UseWaitCursor = False
                            Ui.Info("Backup saved:" & vbCrLf & f)
                        Catch ex As Exception
                            UseWaitCursor = False
                            e.Cancel = Not Ui.Confirm("Backup failed: " & DbBackup.Explain(ex) & vbCrLf & vbCrLf & "Exit anyway?")
                        End Try
                End Select
            ElseIf Not Ui.Confirm("Exit " & Ui.AppTitle & "?") Then
                e.Cancel = True
            End If
        End If
        MyBase.OnFormClosing(e)
    End Sub

    Private Function NeedsBackupReminder() As Boolean
        If Not Settings.BackupReminderOnExit Then Return False
        Try
            Dim last = DbBackup.LastBackup()
            Return Not last.HasValue OrElse last.Value.Date < Date.Today
        Catch
            Return False ' e.g. no permission to read msdb: don't block exiting
        End Try
    End Function

End Class
