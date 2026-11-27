''' <summary>
''' What happens when goods leave the shop and there is not enough stock (sale, bill edit, purchase return, stock
''' adjustment, purchase edit). The owner chooses in ADMIN → Settings:
''' STOP = not allowed · ASK = the user is shown the stock and decides · OFF = no check (shop keeps only a record of sales).
''' </summary>
Public Module StockGuard

    Public Const ModeStop As String = "STOP"
    Public Const ModeAsk As String = "ASK"
    Public Const ModeOff As String = "OFF"

    ''' <summary>True when the stock is checked at all.</summary>
    Public ReadOnly Property Checking As Boolean
        Get
            Return ShopProfile.StockCheck <> ModeOff
        End Get
    End Property

    ''' <summary>
    ''' shortages = one line per product without enough stock. Returns True if the action may go on:
    ''' nothing short, check off, or (Ask) the user said Yes. Stop shows why and returns False.
    ''' </summary>
    Public Function Allow(shortages As List(Of String), Optional action As String = "sell") As Boolean
        If shortages Is Nothing OrElse shortages.Count = 0 OrElse ShopProfile.StockCheck = ModeOff Then Return True
        Dim list = String.Join(vbCrLf, shortages.Take(10).Select(Function(s) "  •  " & s))
        If ShopProfile.StockCheck = ModeStop Then
            Ui.Warn("NOT ENOUGH STOCK" & vbCrLf & vbCrLf & list & vbCrLf & vbCrLf &
                    "Lower the quantity." & vbCrLf &
                    "(If the goods are in the shop but not in the stock, add them through Purchase Entry first.)")
            Return False
        End If
        Return Ui.Confirm("NOT ENOUGH STOCK" & vbCrLf & vbCrLf & list & vbCrLf & vbCrLf &
                          $"Yes = {action} anyway (the stock will go below zero)" & vbCrLf &
                          "No = go back and change the quantity")
    End Function

    ''' <summary>One line for the message: "Karandi: 15 MTR needed, only 11 MTR in stock".</summary>
    Public Function Line(description As String, unit As String, needed As Decimal, available As Decimal) As String
        Return $"{description}: {Ui.Qty(needed)} {unit} needed, only {Ui.Qty(Math.Max(0D, available))} {unit} in stock"
    End Function

End Module
