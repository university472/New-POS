Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' ADMIN tab (owner only): four cards for a day or a period: SALES (cash + credit), CASH (the drawer: what was left from
''' before + today's cash − cash taken out), CREDIT (udhaar sales) and PROFIT; below them the profit of every bill and of
''' every product. Cash Transfer takes cash out of the drawer at closing; the rest is carried to the next day by itself.
''' </summary>
Public Class AdminDashboardForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly dtFrom As DateTimePicker
    Private ReadOnly dtTo As DateTimePicker
    Private ReadOnly lblPeriod As Label

    Private ReadOnly cardSales As Card
    Private ReadOnly cardCash As Card
    Private ReadOnly cardCredit As Card
    Private ReadOnly cardProfit As Card

    Private ReadOnly tabs As New TabControl With {.Dock = DockStyle.Fill}
    Private ReadOnly gridBills As New DataGridView()
    Private ReadOnly gridProducts As New DataGridView()
    Private ReadOnly lblTotals As Label
    Private summary As DashboardSummary

    ''' <summary>One coloured card: title, big amount, detail lines and a hint of what a click opens.</summary>
    Private Class Card
        Inherits Panel
        Public ReadOnly Title As Label
        Public ReadOnly Amount As Label
        Public ReadOnly Details As Panel
        Public ReadOnly Hint As Label
        Public Event Clicked()
        Private rows As New List(Of (Caption As String, Value As String))()

        ''' <summary>Detail lines: caption on the left, amount on the right.</summary>
        Public Sub SetRows(ParamArray lines As (Caption As String, Value As String)())
            rows = lines.ToList()
            Details.Invalidate()
        End Sub

        Private Sub PaintRows(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.ClearTypeGridFit
            Using f As New Font("Segoe UI", 9.5F), sep As New Pen(Color.FromArgb(90, 255, 255, 255))
                Dim h = CInt(f.GetHeight(g)) + 3
                Dim y = 2
                For Each r In rows
                    If r.Caption = "-" Then
                        g.DrawLine(sep, 0, y + 1, Details.Width - 4, y + 1)
                        y += 4
                        Continue For
                    End If
                    Dim rc As New Rectangle(0, y, Details.Width - 4, h)
                    TextRenderer.DrawText(g, r.Caption, f, rc, Color.White, TextFormatFlags.Left Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis)
                    TextRenderer.DrawText(g, r.Value, f, rc, Color.White, TextFormatFlags.Right Or TextFormatFlags.NoPrefix)
                    y += h
                Next
            End Using
        End Sub

        Public Sub New(caption As String, colour As Color, hintText As String)
            BackColor = colour
            Margin = New Padding(6)
            Cursor = Cursors.Hand
            Padding = New Padding(12, 6, 10, 6)
            Title = New Label With {.Text = caption, .Dock = DockStyle.Top, .Height = 24, .ForeColor = Color.White,
                                    .Font = New Font("Segoe UI", 11.0F, FontStyle.Bold)}
            Amount = New Label With {.Dock = DockStyle.Top, .Height = 44, .ForeColor = Color.White,
                                     .Font = New Font("Segoe UI", 22.0F, FontStyle.Bold), .TextAlign = ContentAlignment.MiddleLeft}
            Details = New Panel With {.Dock = DockStyle.Fill}
            AddHandler Details.Paint, AddressOf PaintRows
            AddHandler Details.Resize, Sub() Details.Invalidate()
            Hint = New Label With {.Text = hintText, .Dock = DockStyle.Bottom, .Height = 18, .ForeColor = Color.FromArgb(230, 255, 255, 255),
                                   .Font = New Font("Segoe UI", 8.0F, FontStyle.Italic)}
            Controls.Add(Details)
            Controls.Add(Hint)
            Controls.Add(Amount)
            Controls.Add(Title)
            For Each c As Control In New Control() {Me, Title, Amount, Details, Hint}
                AddHandler c.Click, Sub() RaiseEvent Clicked()
            Next
        End Sub
    End Class

    Public Sub New()
        Text = "Admin Dashboard"
        Dim t As Label = Nothing
        Dim header = Ui.HeaderBar("Admin Dashboard", t, lblPeriod)
        header.BackColor = Theme.TilePurple

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 58}
        Ui.Lbl(p, "From", 10, 6)
        dtFrom = New DateTimePicker With {.Location = New Point(10, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                          .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtFrom)
        Ui.Lbl(p, "To", 130, 6)
        dtTo = New DateTimePicker With {.Location = New Point(130, 24), .Width = 110, .Format = DateTimePickerFormat.Custom,
                                        .CustomFormat = "dd-MM-yyyy", .Value = Date.Today}
        Ui.Add(p, dtTo)
        Dim btnShow = Ui.Btn(p, "Show", 250, 22, 60)
        Dim btnToday = Ui.Btn(p, "Today", 315, 22, 60)
        Dim btnPrev = Ui.Btn(p, "◀ Day", 380, 22, 60)
        Dim btnNext = Ui.Btn(p, "Day ▶", 445, 22, 60)
        Dim btnTransfer = Ui.Btn(p, "Cash Transfer", 510, 22, 110)
        btnTransfer.Font = Theme.UiBold
        btnTransfer.ForeColor = Theme.TileTeal
        Dim btnReport = Ui.Btn(p, "Sales Report", 625, 22, 100)
        BindButton(Keys.F5, btnShow)
        BindButton(Keys.Control Or Keys.T, btnToday)
        BindButton(Keys.PageUp, btnPrev)
        BindButton(Keys.PageDown, btnNext)
        BindButton(Keys.Control Or Keys.K, btnTransfer)
        BindButton(Keys.Control Or Keys.R, btnReport)

        cardSales = New Card("SALES  (cash + credit)", Theme.TileBlue, "Click: day-wise sales and the bills ▸")
        cardCash = New Card("CASH  (in the drawer)", Theme.TileGreen, "Click: Cash Book ▸     Ctrl+K: Cash Transfer")
        cardCredit = New Card("CREDIT  (udhaar)", Theme.TileOrange, "Click: credit bills ▸")
        cardProfit = New Card("PROFIT", Theme.TilePurple, "Click: profit of each bill ▸")
        Dim cards As New TableLayoutPanel With {.Dock = DockStyle.Top, .Height = 232, .ColumnCount = 4, .RowCount = 1,
                                                .Padding = New Padding(4, 2, 4, 2)}
        For i = 0 To 3
            cards.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25))
        Next
        cards.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        For Each c In {cardSales, cardCash, cardCredit, cardProfit}
            c.Dock = DockStyle.Fill
            cards.Controls.Add(c)
        Next

        For Each g In {gridBills, gridProducts}
            Ui.StyleGrid(g)
            g.Dock = DockStyle.Fill
            g.ReadOnly = True
            g.AllowUserToAddRows = False
            g.AllowUserToDeleteRows = False
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            AddHandler g.DataBindingComplete, Sub(s As Object, e As EventArgs) FormatGrid(CType(s, DataGridView))
            AddHandler g.CellFormatting, AddressOf ColourProfit
        Next
        Dim tabBills As New TabPage("Profit per Bill")
        tabBills.Controls.Add(gridBills)
        Dim tabProducts As New TabPage("Profit per Product")
        tabProducts.Controls.Add(gridProducts)
        tabs.TabPages.Add(tabBills)
        tabs.TabPages.Add(tabProducts)
        tabs.Font = Theme.UiBold

        lblTotals = New Label With {.Dock = DockStyle.Bottom, .Height = 30, .Font = Theme.UiBold,
                                    .TextAlign = ContentAlignment.MiddleRight, .Padding = New Padding(0, 0, 12, 0)}

        Controls.Add(tabs)
        Controls.Add(lblTotals)
        Controls.Add(cards)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnShow.Click, Sub() LoadAll()
        AddHandler btnToday.Click, Sub() SetPeriod(Date.Today, Date.Today)
        AddHandler btnPrev.Click, Sub() SetPeriod(dtFrom.Value.Date.AddDays(-1), dtFrom.Value.Date.AddDays(-1))
        AddHandler btnNext.Click, Sub() SetPeriod(dtTo.Value.Date.AddDays(1), dtTo.Value.Date.AddDays(1))
        AddHandler btnTransfer.Click, Sub() CashTransfer()
        AddHandler btnReport.Click, Sub() Main?.OpenSalesReport(dtFrom.Value.Date, dtTo.Value.Date, Nothing)
        AddHandler cardSales.Clicked, Sub() Main?.OpenSalesReport(dtFrom.Value.Date, dtTo.Value.Date, Nothing)
        AddHandler cardCredit.Clicked, Sub() Main?.OpenSalesReport(dtFrom.Value.Date, dtTo.Value.Date, "CREDIT")
        AddHandler cardCash.Clicked, Sub() Main?.OpenCashBookFor(dtFrom.Value.Date, dtTo.Value.Date)
        AddHandler cardProfit.Clicked, Sub() tabs.SelectedIndex = 0
        AddHandler gridBills.CellDoubleClick,
            Sub(s As Object, e As DataGridViewCellEventArgs)
                If e.RowIndex < 0 Then Return
                Dim row = gridBills.Rows(e.RowIndex)
                If CStr(row.Cells("Kind").Value) = "SALE" Then Main?.OpenInvoices(CInt(row.Cells("No").Value))
            End Sub

        LoadAll()
    End Sub

    Private Shared ReadOnly Property Main As MainForm
        Get
            Return Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()
        End Get
    End Property

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        LoadAll()
    End Sub

    Private Sub SetPeriod(fromDate As Date, toDate As Date)
        dtFrom.Value = fromDate
        dtTo.Value = toDate
        LoadAll()
    End Sub

    Private Sub LoadAll()
        If dtFrom.Value.Date > dtTo.Value.Date Then
            Ui.Warn("""From"" date is after ""To"" date.")
            Return
        End If
        Try
            Dim f = dtFrom.Value.Date, t = dtTo.Value.Date
            summary = Db.Dashboard(f, t)
            Dim s = summary
            Dim oneDay = f = t
            lblPeriod.Text = If(oneDay, If(f = Date.Today, "Today, ", "") & f.ToString("dddd dd-MMM-yyyy"), $"{f:dd-MMM-yyyy}  to  {t:dd-MMM-yyyy}")

            cardSales.Amount.Text = Ui.Money(s.TotalSales)
            cardSales.SetRows(
                ($"Cash sale  ({s.CashBills} bills)", Ui.Money(s.CashSales)),
                ($"Credit sale  ({s.CreditBills} bills)", Ui.Money(s.CreditSales)),
                ("Returns", "− " & Ui.Money(s.CashReturns + s.CreditReturns)),
                ("-", ""),
                ("Net sale", Ui.Money(s.TotalSales - s.CashReturns - s.CreditReturns)))

            cardCash.Amount.Text = Ui.Money(s.ClosingCash)
            cardCash.SetRows(
                (If(oneDay, "Left from yesterday", "Left from before"), Ui.Money(s.OpeningCash)),
                ("+ Cash sale", Ui.Money(s.CashSales)),
                ("± Other (receipts, refunds, expenses)", Ui.Money(s.OtherCash)),
                ("− Taken out (Cash Transfer)", Ui.Money(s.Transferred)),
                ("-", ""),
                ("= In the drawer", Ui.Money(s.ClosingCash)))

            cardCredit.Amount.Text = Ui.Money(s.CreditSales)
            cardCredit.SetRows(
                ("Credit bills", s.CreditBills.ToString()),
                ("Credit returns", "− " & Ui.Money(s.CreditReturns)),
                ("Received from customers", Ui.Money(s.Received)),
                ("-", ""),
                ("All customers owe (today)", Ui.Money(s.Outstanding)))

            cardProfit.Amount.Text = Ui.Money(s.GrossProfit)
            Dim profitRows As New List(Of (Caption As String, Value As String)) From {
                ("Sale (after discount)", Ui.Money(s.ProfitSales)),
                ("Cost of goods", "− " & Ui.Money(s.ProfitCost)),
                ("Shop expenses", "− " & Ui.Money(s.Expenses)),
                ("-", ""),
                ("Net profit", Ui.Money(s.GrossProfit - s.Expenses))}
            If s.ItemsWithoutCost > 0 Then profitRows.Add(($"⚠ {s.ItemsWithoutCost} item(s) without cost price", ""))
            cardProfit.SetRows(profitRows.ToArray())
            cardProfit.BackColor = If(s.GrossProfit < 0, Theme.TileRed, Theme.TilePurple)

            gridBills.DataSource = Db.ProfitByInvoice(f, t)
            gridProducts.DataSource = Db.ProfitByProduct(f, t)
            lblTotals.Text = $"Sale (after discount): {Ui.Money(s.ProfitSales)}      Cost: {Ui.Money(s.ProfitCost)}      " &
                             $"PROFIT: {Ui.Money(s.GrossProfit)}" &
                             If(s.ItemsWithoutCost > 0, "      Yellow rows: cost price not set, so their profit is too high.", "")
        Catch ex As Exception
            Ui.Fail("Could not load the dashboard: " & ex.Message)
        End Try
    End Sub

    Private Sub FormatGrid(g As DataGridView)
        Ui.AutoFormatColumns(g)
        If g.Columns.Contains("No Cost") Then g.Columns("No Cost").Visible = False
        If g.Columns.Contains("Margin %") Then g.Columns("Margin %").DefaultCellStyle.Format = "0.0"
        If g.Columns.Contains("Qty Sold") Then g.Columns("Qty Sold").DefaultCellStyle.Format = "#,0.###"
        If g.Columns.Contains("Profit") Then g.Columns("Profit").DefaultCellStyle.Font = Theme.UiBold
        For Each colName In {"Customer", "Product"}
            If g.Columns.Contains(colName) Then g.Columns(colName).FillWeight = 220
        Next
    End Sub

    Private Sub ColourProfit(sender As Object, e As DataGridViewCellFormattingEventArgs)
        Dim g = CType(sender, DataGridView)
        If e.RowIndex < 0 Then Return
        Dim row = g.Rows(e.RowIndex)
        If g.Columns.Contains("No Cost") AndAlso TypeOf row.Cells("No Cost").Value Is Integer AndAlso CInt(row.Cells("No Cost").Value) > 0 Then
            e.CellStyle.BackColor = Color.FromArgb(255, 236, 150)
        End If
        If g.Columns.Contains("Kind") AndAlso CStr(row.Cells("Kind").Value) = "RETURN" Then e.CellStyle.ForeColor = Theme.ReturnRed
        If g.Columns(e.ColumnIndex).Name = "Profit" AndAlso TypeOf e.Value Is Decimal Then
            e.CellStyle.ForeColor = If(CDec(e.Value) < 0, Theme.MoneyRed, Theme.HeaderGreen)
        End If
    End Sub

    Private Sub CashTransfer()
        Using dlg As New CashTransferDialog()
            If dlg.ShowDialog(Me) = DialogResult.OK Then LoadAll()
        End Using
    End Sub

End Class
