Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Choose the colour scheme for this computer, with a live preview. The choice is saved per computer
''' (%LocalAppData%\NewPOS\ui.json) and applied after the app restarts.
''' </summary>
Public Class ThemeSetupForm
    Inherits ScreenForm

    Private ReadOnly lstThemes As New ListBox()
    Private ReadOnly preview As New Panel()
    Private ReadOnly previewTitleFont As New Font("Segoe UI", 12.0F, FontStyle.Bold)

    Public Sub New()
        Text = "Theme Setup"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Theme Setup", t, r)
        header.BackColor = Theme.TileOrange
        r.Text = $"Current: {Theme.CurrentTheme}"

        Dim left As New Panel With {.Dock = DockStyle.Left, .Width = 240, .Padding = New Padding(10)}
        Dim caption As New Label With {.Text = "Colour scheme", .Dock = DockStyle.Top, .Height = 24, .Font = Theme.UiBold}
        lstThemes.Dock = DockStyle.Top
        lstThemes.Height = 140
        lstThemes.Font = New Font("Segoe UI", 11.0F)
        lstThemes.IntegralHeight = False
        lstThemes.Items.AddRange(Theme.Presets.Cast(Of Object)().ToArray())
        Dim btnApply As New Button With {.Text = "Apply && Restart", .Dock = DockStyle.Top, .Height = 36, .Font = Theme.UiBold}
        Dim note As New Label With {.Dock = DockStyle.Top, .Height = 90, .ForeColor = Theme.GroupText,
                                    .Text = "The scheme is saved for this computer only. New POS restarts to apply it " &
                                            "(finish or save open invoices first)."}
        Dim spacer As New Panel With {.Dock = DockStyle.Top, .Height = 10}
        left.Controls.Add(note)
        left.Controls.Add(btnApply)
        left.Controls.Add(spacer)
        left.Controls.Add(lstThemes)
        left.Controls.Add(caption)

        preview.Dock = DockStyle.Fill
        preview.BackColor = Color.White
        preview.Margin = New Padding(10)
        AddHandler preview.Paint, AddressOf PaintPreview
        AddHandler preview.Resize, Sub() preview.Invalidate()

        Controls.Add(preview)
        Controls.Add(left)
        Controls.Add(header)

        AddHandler lstThemes.SelectedIndexChanged, Sub() preview.Invalidate()
        AddHandler btnApply.Click, Sub() ApplyTheme()
        lstThemes.SelectedItem = Theme.Presets.FirstOrDefault(Function(p) p.Name = Theme.CurrentTheme)
        If lstThemes.SelectedIndex < 0 Then lstThemes.SelectedIndex = 0
    End Sub

    Private ReadOnly Property Selected As ThemePreset
        Get
            Return TryCast(lstThemes.SelectedItem, ThemePreset)
        End Get
    End Property

    ''' <summary>A miniature of the main window in the selected colours.</summary>
    Private Sub PaintPreview(sender As Object, e As PaintEventArgs)
        Dim p = Selected
        If p Is Nothing Then Return
        Dim g = e.Graphics
        g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
        Dim s = Ui.Dpi
        Dim w = preview.ClientSize.Width, h = preview.ClientSize.Height
        Dim f = Theme.UiFont, fb = Theme.UiBold

        Using back As New SolidBrush(p.Back) : g.FillRectangle(back, 0, 0, w, h) : End Using
        ' Ribbon
        Dim ribbonH = CInt(70 * s)
        Using br As New SolidBrush(p.Ribbon) : g.FillRectangle(br, 0, 0, w, ribbonH) : End Using
        Dim tiles = {Theme.TileGreen, Theme.TileBlue, Theme.TileOrange, Theme.TilePurple, Theme.TileRed, Theme.TileTeal}
        For i = 0 To tiles.Length - 1
            Using br As New SolidBrush(tiles(i))
                Using path = Theme.RoundedRect(New RectangleF((14 + i * 62) * s, 10 * s, 32 * s, 32 * s), 6 * s)
                    g.FillPath(br, path)
                End Using
            End Using
            TextRenderer.DrawText(g, "Button", f, New Point(CInt((8 + i * 62) * s), CInt(46 * s)), Theme.GroupText)
        Next
        ' Sidebar
        Dim sideW = CInt(170 * s)
        Using br As New SolidBrush(p.Side) : g.FillRectangle(br, 0, ribbonH, sideW, h - ribbonH) : End Using
        Using br As New SolidBrush(p.Favorites) : g.FillRectangle(br, 0, ribbonH, sideW, 24 * s) : End Using
        TextRenderer.DrawText(g, "  FAVORITES", fb, New Rectangle(0, ribbonH, sideW, CInt(24 * s)), Color.White, TextFormatFlags.VerticalCenter)
        For i = 0 To 5
            Dim rowRect As New Rectangle(0, CInt(ribbonH + (30 + i * 26) * s), sideW, CInt(24 * s))
            If i = 1 Then
                Using br As New SolidBrush(p.SideHoverColor) : g.FillRectangle(br, rowRect) : End Using
            End If
            TextRenderer.DrawText(g, "   Favorite link " & (i + 1), f, rowRect, Color.Black, TextFormatFlags.VerticalCenter)
        Next
        ' Header bar
        Dim x0 = sideW
        Using br As New SolidBrush(p.Header) : g.FillRectangle(br, x0, ribbonH, w - x0, 32 * s) : End Using
        TextRenderer.DrawText(g, "  Sales Invoice No. 125", previewTitleFont,
                              New Rectangle(x0, ribbonH, w - x0, CInt(32 * s)), Color.White, TextFormatFlags.VerticalCenter)
        ' Input boxes
        Dim y = CInt(ribbonH + 44 * s)
        For i = 0 To 2
            Dim box As New Rectangle(CInt(x0 + (12 + i * 150) * s), y, CInt(140 * s), CInt(22 * s))
            Using br As New SolidBrush(p.Input) : g.FillRectangle(br, box) : End Using
            g.DrawRectangle(Pens.Gray, box)
        Next
        ' Grid
        Dim gy = CInt(y + 36 * s), rowH = CInt(24 * s), gx = x0 + CInt(12 * s), gw = w - gx - CInt(12 * s)
        Using br As New SolidBrush(p.GridHeaderColor) : g.FillRectangle(br, gx, gy, gw, rowH) : End Using
        TextRenderer.DrawText(g, "  CODE        DESCRIPTION                       QTY          VALUE", fb,
                              New Rectangle(gx, gy, gw, rowH), Color.Black, TextFormatFlags.VerticalCenter)
        For i = 0 To 6
            Dim rr As New Rectangle(gx, gy + rowH * (i + 1), gw, rowH)
            Using br As New SolidBrush(If(i Mod 2 = 0, p.Grid, p.GridAltColor)) : g.FillRectangle(br, rr) : End Using
            Using pen As New Pen(p.GridLineColor) : g.DrawLine(pen, rr.Left, rr.Bottom - 1, rr.Right, rr.Bottom - 1) : End Using
            TextRenderer.DrawText(g, $"  100{i}        Sample item {i + 1}", f, rr, Color.Black, TextFormatFlags.VerticalCenter)
        Next
    End Sub

    Private Sub ApplyTheme()
        Dim p = Selected
        If p Is Nothing Then Return
        Try
            Theme.SaveChoice(p.Name)
        Catch ex As Exception
            Ui.Fail("Could not save the choice: " & ex.Message)
            Return
        End Try
        If Ui.Confirm($"""{p.Name}"" is saved for this computer. Restart New POS now to apply it?" & vbCrLf &
                      "Anything not saved on open screens will be lost.") Then
            AppConfig.Restarting = True
            Application.Restart()
        End If
    End Sub

End Class
