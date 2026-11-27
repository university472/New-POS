Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Ribbon → More Tools: the screens that are seldom needed (Bill Setup, Theme Setup, Token Print), kept off the ribbon
''' so it stays simple. One big button each.
''' </summary>
Public Class MoreToolsForm
    Inherits ScreenForm

    Public Sub New()
        Text = "More Tools"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("More Tools", t, r)
        header.BackColor = Theme.TilePurple
        r.Text = "Setup screens that are not needed every day"

        Dim flow As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .Padding = New Padding(30, 30, 30, 30), .AutoScroll = True}
        flow.Controls.Add(Tile("Bill Setup", "Shop name, address, phone, logo or QR code on the bill",
                               Glyphs.Print, Theme.TileGreen, Sub() Main?.OpenBillSetup()))
        flow.Controls.Add(Tile("Theme Setup", "Colours of the program",
                               Glyphs.Palette, Theme.TileOrange, Sub() Main?.OpenThemeSetup()))
        flow.Controls.Add(Tile("Token Print", "Tokens for customers who collect their goods later",
                               Glyphs.Print, Theme.TileTeal, Sub() Main?.OpenTokens()))

        Controls.Add(flow)
        Controls.Add(header)
    End Sub

    Private Shared ReadOnly Property Main As MainForm
        Get
            Return Application.OpenForms.OfType(Of MainForm)().FirstOrDefault()
        End Get
    End Property

    ''' <summary>A big button: icon, name and one line saying what it is for.</summary>
    Private Function Tile(title As String, note As String, glyph As Integer, colour As Color, action As Action) As Button
        Dim b As New Button With {
            .Size = New Size(260, 150), .Margin = New Padding(0, 0, 24, 24), .FlatStyle = FlatStyle.Flat, .BackColor = Color.White,
            .Cursor = Cursors.Hand, .Image = Theme.MakeIcon(glyph, colour, Ui.Px(48)), .ImageAlign = ContentAlignment.TopCenter,
            .TextImageRelation = TextImageRelation.ImageAboveText, .TextAlign = ContentAlignment.MiddleCenter,
            .Text = title & vbCrLf & note, .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold), .ForeColor = colour,
            .Padding = New Padding(10, 14, 10, 8), .UseMnemonic = False}
        b.FlatAppearance.BorderColor = colour
        b.FlatAppearance.BorderSize = 2
        AddHandler b.Click, Sub() action()
        Return b
    End Function

End Class
