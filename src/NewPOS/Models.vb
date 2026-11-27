Public Class ProductInfo
    Public Property Id As Integer
    Public Property Code As String = ""
    Public Property Barcode As String = ""
    Public Property Description As String = ""
    Public Property Unit As String = ""
    Public Property ThanMtr As Decimal = 1D
    Public Property Rate As Decimal
    Public Property CostPrice As Decimal
    Public Property StockQty As Decimal
    Public Property IsActive As Boolean = True
    ''' <summary>
    ''' Opening stock typed in the Product form that no purchase has taken over yet (0 = none). The first purchase of
    ''' the product can replace it, so goods entered in both places are not counted twice.
    ''' </summary>
    Public Property OpeningQty As Decimal
    ''' <summary>Show a stock alert when the stock is this much or less (Nothing = no alert).</summary>
    Public Property AlertQty As Decimal?
    ''' <summary>Fabric: show a stock alert when this many thans or fewer are left (Nothing = no alert).</summary>
    Public Property AlertThans As Integer?

    ' Fabric products: stock is kept as rolls (Than) of known length, and sold by meter / gaz.
    Public Property TrackRolls As Boolean
    ''' <summary>Rolls not yet cut.</summary>
    Public Property FullRolls As Integer
    ''' <summary>Opened rolls and loose pieces.</summary>
    Public Property CutPieces As Integer
    Public Property CutQty As Decimal
    ''' <summary>Total length left in all rolls and pieces.</summary>
    Public Property RollQty As Decimal

    ''' <summary>"m" or "gaz" — the unit the length and rate are in.</summary>
    Public ReadOnly Property LengthUnit As String
        Get
            Return If(String.Equals(Unit, "GAZ", StringComparison.OrdinalIgnoreCase), "gaz", "m")
        End Get
    End Property

    ''' <summary>Stock as people say it: "9 than + 2 cut (31 m) = 297 m" for fabric, "60 PCS" otherwise.</summary>
    Public Function StockText() As String
        If Not TrackRolls Then Return $"{Ui.Qty(StockQty)} {Unit}"
        Dim parts = $"{FullRolls} than"
        If CutPieces > 0 Then parts &= $" + {CutPieces} cut ({Ui.Qty(CutQty)} {LengthUnit})"
        Dim loose = StockQty - RollQty
        If loose > 0.0005D Then parts &= $" + {Ui.Qty(loose)} {LengthUnit} not in thans"
        If loose < -0.0005D Then parts &= $" (oversold {Ui.Qty(-loose)} {LengthUnit})"
        Return $"{parts} = {Ui.Qty(StockQty)} {LengthUnit}"
    End Function

    ''' <summary>Short form for the search list: "297 m · 9 than" (fabric) or "Stock 60".</summary>
    Public Function ShortStockText() As String
        If Not TrackRolls Then Return $"Stock {Ui.Qty(StockQty)}"
        Return $"{Ui.Qty(StockQty)} {LengthUnit} · {FullRolls} than" & If(CutPieces > 0, $" +{CutPieces} cut", "")
    End Function

    Public Overrides Function ToString() As String
        Return Description
    End Function
End Class

''' <summary>A customer or a supplier account (same shape).</summary>
Public Class CustomerInfo
    Public Property Id As Integer
    Public Property Title As String = ""
    Public Property OpeningBalance As Decimal
    Public Property Phone As String = ""
    Public Property Address As String = ""

    Public Overrides Function ToString() As String
        Return Title
    End Function
End Class

''' <summary>A salesman (for the Salesman Name list on the sales screens).</summary>
Public Class SalesmanInfo
    Public Property Code As Integer
    Public Property Name As String = ""

    Public Overrides Function ToString() As String
        Return Name
    End Function
End Class

''' <summary>A sales invoice or a sales return (same shape; returns use OrigInvoiceNo instead of RefNo).</summary>
Public Class SalesInvoiceData
    Public Property DocNo As Integer
    Public Property InvoiceDate As Date
    Public Property OrigInvoiceNo As Integer?
    Public Property SalesmanName As String
    Public Property CreatedBy As String
    Public Property SaleType As String = "CASH"
    Public Property AccountId As Integer?
    Public Property AccountTitle As String
    Public Property RefNo As String
    Public Property SmCode As Integer?
    Public Property Remarks As String
    Public Property TotalPks As Decimal
    Public Property TotalQty As Decimal
    Public Property GrossTotal As Decimal
    Public Property Discount As Decimal
    Public Property Expenses As Decimal
    Public Property Payable As Decimal
    Public Property Lines As New List(Of SalesInvoiceLine)()
    ''' <summary>Purchases: False = saved as a record only, stock is not changed.</summary>
    Public Property AddsStock As Boolean = True
    Public Property EditedBy As String
    Public Property EditedAt As DateTime?
    ''' <summary>Credit sales: the customer's mobile number (printed on the slip).</summary>
    Public Property CustomerPhone As String
    ''' <summary>Sales bill: cash the customer handed over (not saved; printed as Amount Received / Cash Back).</summary>
    Public Property AmountReceived As Decimal
    ''' <summary>When the document was saved (the time printed on the bill).</summary>
    Public Property CreatedAt As DateTime?
    ''' <summary>Held bills only: the address typed in the credit details (it is saved with the customer, not the bill).</summary>
    Public Property CustomerAddress As String
    ''' <summary>Credit sales: the date the customer will pay by (a Promise is made for it; printed on the slip).</summary>
    Public Property PayBy As Date?
End Class

''' <summary>One line of a stock adjustment: + adds stock, − removes it.</summary>
Public Class AdjustmentLine
    Public Property ProductId As Integer
    Public Property Code As String = ""
    Public Property Description As String = ""
    Public Property Unit As String = ""
    Public Property QtyChange As Decimal
    Public Property Reason As String = ""
    ' Filled in when saved
    Public Property StockBefore As Decimal
    Public Property StockAfter As Decimal
    Public Property CostPrice As Decimal
End Class

Public Class SalesInvoiceLine
    Public Property ProductId As Integer?
    Public Property Code As String = ""
    Public Property Description As String = ""
    Public Property Unit As String = ""
    Public Property Pks As Decimal
    Public Property QtyPerPack As Decimal
    Public Property Qty As Decimal
    Public Property Rate As Decimal
    Public Property DiscPct As Decimal
    Public Property Value As Decimal
    ''' <summary>Purchases only: new sale rate for the product (Nothing = leave the sale rate as it is).</summary>
    Public Property SaleRate As Decimal?
    ''' <summary>
    ''' Fabric: the length of each than on this line, in bill notation ("8x28", "42+40"). Only kept when it adds up
    ''' to Qty; Nothing for partial meters and for non-fabric items.
    ''' </summary>
    Public Property Lengths As String
    ''' <summary>Purchases only (not saved): this line is the same goods as the product's opening stock, which it replaces.</summary>
    Public Property ReplacesOpening As Boolean
End Class

''' <summary>
''' Reads and writes roll lengths the way they are written on fabric bills ("Tafseel Gazana"):
''' "8x28" = 8 thans of 28, "+20" = one than of 20, "42+40+38" = three thans, "2x40+38" = two of 40 and one of 38.
''' A plain number ("28") is not a list: it means "each than is 28" and the number of thans comes from the THAN box.
''' </summary>
Public Module FabricLengths

    ''' <summary>True when the text lists the thans themselves (contains + or x).</summary>
    Public Function IsList(text As String) As Boolean
        If String.IsNullOrWhiteSpace(text) Then Return False
        Return text.IndexOfAny({"+"c, "x"c, "X"c, "*"c, "×"c}) >= 0
    End Function

    ''' <summary>The length of every than in the text, or Nothing when the text is not valid.</summary>
    Public Function Parse(text As String) As List(Of Decimal)
        Dim result As New List(Of Decimal)()
        If String.IsNullOrWhiteSpace(text) Then Return result
        Dim s = text.Replace(" ", "").Replace("×", "x").Replace("X", "x").Replace("*", "x").Trim("+"c)
        If s = "" Then Return Nothing
        For Each term In s.Split("+"c)
            If term = "" Then Return Nothing
            Dim count = 1
            Dim lengthText = term
            If term.Contains("x") Then
                Dim parts = term.Split("x"c)
                If parts.Length <> 2 OrElse Not Integer.TryParse(parts(0), count) OrElse count <= 0 OrElse count > 1000 Then Return Nothing
                lengthText = parts(1)
            End If
            Dim length As Decimal
            If Not Decimal.TryParse(lengthText, Globalization.NumberStyles.Number, Globalization.CultureInfo.InvariantCulture, length) OrElse
               length <= 0 OrElse length > 10000 Then Return Nothing
            For i = 1 To count
                result.Add(length)
            Next
            If result.Count > 2000 Then Return Nothing
        Next
        Return result
    End Function

    ''' <summary>
    ''' A total length shared over a number of thans whose own lengths are not known: 172 over 9 = 8 × 19.11 + 19.12.
    ''' The last than takes the rounding, so the lengths always add up to the total.
    ''' </summary>
    Public Function EvenSplit(total As Decimal, count As Integer) As List(Of Decimal)
        Dim result As New List(Of Decimal)()
        If count <= 0 OrElse total <= 0 OrElse total / count < 0.05D Then Return result
        Dim part = Math.Round(total / count, 2)
        For i = 1 To count - 1
            result.Add(part)
        Next
        result.Add(total - part * (count - 1))
        Return result
    End Function

    ''' <summary>Lengths written back in bill notation, equal neighbours grouped: [28,28,28,42] → "3x28+42".</summary>
    Public Function Format(lengths As IEnumerable(Of Decimal)) As String
        Dim parts As New List(Of String)()
        Dim list = lengths.ToList()
        Dim i = 0
        While i < list.Count
            Dim j = i
            While j + 1 < list.Count AndAlso list(j + 1) = list(i)
                j += 1
            End While
            Dim n = j - i + 1
            Dim len = list(i).ToString("0.###", Globalization.CultureInfo.InvariantCulture)
            parts.Add(If(n = 1, len, $"{n}x{len}"))
            i = j + 1
        End While
        Dim text = String.Join("+", parts)
        ' A single than is written "+20" (as on the bill) so it still reads as a list, not as "each than is 20".
        Return If(IsList(text) OrElse text = "", text, "+" & text)
    End Function

End Module

''' <summary>What the Admin Dashboard cards show for a period (one day or more).</summary>
Public Class DashboardSummary
    Public Property FromDate As Date
    Public Property ToDate As Date
    Public Property CashSales As Decimal
    Public Property CashBills As Integer
    Public Property CreditSales As Decimal
    Public Property CreditBills As Integer
    Public Property CashReturns As Decimal
    Public Property CreditReturns As Decimal
    ''' <summary>Cash in the drawer before the first day (left from the day before: carried forward by itself).</summary>
    Public Property OpeningCash As Decimal
    ''' <summary>Cash in the drawer at the end of the last day.</summary>
    Public Property ClosingCash As Decimal
    ''' <summary>Cash taken out to the bank / home (Cash Transfer).</summary>
    Public Property Transferred As Decimal
    ''' <summary>Shop expenses from the cash book (not transfers, not owner withdrawals).</summary>
    Public Property Expenses As Decimal
    ''' <summary>Payments received from credit customers (all modes).</summary>
    Public Property Received As Decimal
    ''' <summary>What all credit customers owe today.</summary>
    Public Property Outstanding As Decimal
    Public Property ProfitSales As Decimal
    Public Property ProfitCost As Decimal
    Public Property ItemsWithoutCost As Integer

    Public ReadOnly Property TotalSales As Decimal
        Get
            Return CashSales + CreditSales
        End Get
    End Property

    Public ReadOnly Property GrossProfit As Decimal
        Get
            Return ProfitSales - ProfitCost
        End Get
    End Property

    ''' <summary>Cash that came in and went out in the period other than cash sales and transfers (receipts, refunds, expenses …).</summary>
    Public ReadOnly Property OtherCash As Decimal
        Get
            Return ClosingCash - OpeningCash - CashSales + Transferred
        End Get
    End Property
End Class

''' <summary>One alert in the alert bar (low stock, or a payment not received by its pay-by date).</summary>
Public Class AlertItem
    Public Const StockKind As String = "STOCK"
    Public Const PaymentKind As String = "PAYMENT"
    Public Property Kind As String = StockKind
    ''' <summary>ProductId (stock) or PromiseNo (payment).</summary>
    Public Property Id As Integer
    Public Property Text As String = ""
End Class

''' <summary>Stock Analysis: what came in, went out and is left of one product (all time).</summary>
Public Class ProductStoryInfo
    Public Property Unit As String = ""
    Public Property IsFabric As Boolean
    Public Property StockNow As Decimal
    Public Property OpeningQty As Decimal
    Public Property OpeningThans As Integer
    Public Property PurchasedQty As Decimal
    Public Property PurchasedThans As Integer
    Public Property ReturnedToSupplierQty As Decimal
    Public Property SoldQty As Decimal
    ''' <summary>Whole thans sold (and their meters); the rest of SoldQty was cut from thans.</summary>
    Public Property SoldThans As Decimal
    Public Property SoldThanQty As Decimal
    Public Property CustomerReturnQty As Decimal
    Public Property AdjustedQty As Decimal
    Public Property FullThansLeft As Integer
    Public Property CutPiecesLeft As Integer
    Public Property CutQtyLeft As Decimal

    Private ReadOnly Property U As String
        Get
            Return If(IsFabric, If(String.Equals(Unit, "GAZ", StringComparison.OrdinalIgnoreCase), "gaz", "m"), Unit)
        End Get
    End Property

    ''' <summary>Three lines in plain words: came in / went out / left now.</summary>
    Public Function Lines() As String()
        Dim inQty = OpeningQty + PurchasedQty
        Dim came As String, sold As String, left As String
        If IsFabric Then
            came = $"CAME IN:  {OpeningThans + PurchasedThans} than = {Ui.Qty(inQty)} {U}" &
                   $"     (old stock {OpeningThans} than / {Ui.Qty(OpeningQty)} {U}  +  purchases {PurchasedThans} than / {Ui.Qty(PurchasedQty)} {U})"
            Dim cut = SoldQty - SoldThanQty
            sold = $"SOLD:  {Ui.Qty(SoldQty)} {U}" &
                   $"     ({Ui.Qty(SoldThans)} whole than = {Ui.Qty(SoldThanQty)} {U}  +  {Ui.Qty(cut)} {U} cut by meter)"
            left = $"LEFT NOW:  {Ui.Qty(StockNow)} {U}  =  {FullThansLeft} full than" &
                   If(CutPiecesLeft > 0, $"  +  {CutPiecesLeft} cut piece(s) of {Ui.Qty(CutQtyLeft)} {U}", "")
        Else
            came = $"CAME IN:  {Ui.Qty(inQty)} {U}     (old stock {Ui.Qty(OpeningQty)}  +  purchases {Ui.Qty(PurchasedQty)})"
            sold = $"SOLD:  {Ui.Qty(SoldQty)} {U}"
            left = $"LEFT NOW:  {Ui.Qty(StockNow)} {U}"
        End If
        Dim extra As New List(Of String)()
        If CustomerReturnQty <> 0 Then extra.Add($"customers returned {Ui.Qty(CustomerReturnQty)} {U}")
        If ReturnedToSupplierQty <> 0 Then extra.Add($"sent back to suppliers {Ui.Qty(ReturnedToSupplierQty)} {U}")
        If AdjustedQty <> 0 Then extra.Add($"stock adjustment {If(AdjustedQty > 0, "+", "")}{Ui.Qty(AdjustedQty)} {U}")
        If extra.Count > 0 Then sold &= "     ·  " & String.Join(",  ", extra)
        Return {came, sold, left}
    End Function
End Class
