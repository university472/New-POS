Imports System.Drawing
Imports System.Windows.Forms

''' <summary>ADMIN → Settings: what happens when a sale (or return to a supplier, or adjustment) needs more than the stock.</summary>
Public Class AdminSettingsForm
    Inherits ScreenForm

    Private ReadOnly optStop As RadioButton
    Private ReadOnly optAsk As RadioButton
    Private ReadOnly optOff As RadioButton

    Public Sub New()
        Text = "Settings"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Settings", t, r)
        header.BackColor = Theme.TilePurple
        r.Text = "Owner only"

        Dim box As New GroupBox With {.Text = "  When there is NOT ENOUGH STOCK for a sale  ", .Location = New Point(20, 50), .Size = New Size(760, 250),
                                      .Font = Theme.UiBold, .ForeColor = Theme.GroupText}
        optStop = Opt(box, "Stop the sale", "The quantity cannot be more than the stock. Best when every purchase is entered in Purchase Entry.", 30)
        optAsk = Opt(box, "Ask each time", "The counter sees how much is in stock and decides: sell anyway, or change the quantity.", 100)
        optOff = Opt(box, "Don't check the stock (only keep a record of sales)",
                     "For goods brought to the shop without entering them in stock. Sales are saved as usual; the stock can go below zero.", 170)
        Ui.Add(Me, box)
        Ui.Lbl(Me, "This also applies to Invoices → Edit, held bills, Purchase Return, Purchase edits and Stock Adjustment (Remove).", 20, 310, Theme.GroupText)

        Dim btnSave = Ui.Btn(Me, "Save", 20, 345, 110)
        btnSave.Font = Theme.UiBold
        BindButton(Keys.Control Or Keys.S, btnSave)
        AddHandler btnSave.Click, Sub() SaveSettings()

        Controls.Add(header)
        Select Case ShopProfile.StockCheck
            Case StockGuard.ModeStop : optStop.Checked = True
            Case StockGuard.ModeOff : optOff.Checked = True
            Case Else : optAsk.Checked = True
        End Select
    End Sub

    Private Function Opt(parent As Control, title As String, note As String, y As Integer) As RadioButton
        Dim rb As New RadioButton With {.Text = title, .Location = New Point(20, y), .AutoSize = True, .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold),
                                        .ForeColor = Color.Black}
        parent.Controls.Add(rb)
        parent.Controls.Add(New Label With {.Text = note, .Location = New Point(42, y + 26), .AutoSize = True, .Font = Theme.UiFont,
                                            .ForeColor = Theme.GroupText, .UseMnemonic = False})
        Return rb
    End Function

    Private Sub SaveSettings()
        Try
            ShopProfile.StockCheck = If(optStop.Checked, StockGuard.ModeStop, If(optOff.Checked, StockGuard.ModeOff, StockGuard.ModeAsk))
            ShopProfile.Save()
            Ui.Info("Saved.")
        Catch ex As Exception
            Ui.Fail("Could not save: " & ex.Message)
        End Try
    End Sub

End Class
