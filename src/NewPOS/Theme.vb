Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Text

''' <summary>Colours, fonts and generated toolbar icons used across the app.</summary>
Public Module Theme

    Public HeaderGreen As Color = Color.FromArgb(24, 120, 44)
    Public ReadOnly ReturnRed As Color = Color.FromArgb(165, 30, 40)
    Public ReadOnly ReceiptBlue As Color = Color.FromArgb(25, 85, 160)
    Public ReadOnly PurchaseBrown As Color = Color.FromArgb(125, 75, 25)
    Public FavPink As Color = Color.FromArgb(214, 34, 122)
    Public AppBack As Color = Color.FromArgb(220, 230, 224)
    Public SideBack As Color = Color.FromArgb(236, 241, 238)
    Public SideHover As Color = Color.FromArgb(205, 224, 212)
    Public RibbonBack As Color = Color.FromArgb(242, 245, 250)
    Public ReadOnly RibbonLine As Color = Color.FromArgb(200, 208, 222)
    Public ReadOnly GroupText As Color = Color.FromArgb(70, 90, 140)
    Public GridBack As Color = Color.FromArgb(255, 251, 222)
    Public GridAlt As Color = Color.FromArgb(250, 244, 205)
    Public GridHeader As Color = Color.FromArgb(232, 226, 190)
    Public GridLine As Color = Color.FromArgb(220, 210, 170)
    Public InputBack As Color = Color.FromArgb(255, 252, 238)
    Public ReadOnly ReadOnlyBack As Color = Color.FromArgb(243, 243, 236)
    Public ReadOnly BarcodeGreen As Color = Color.FromArgb(30, 140, 60)
    Public ReadOnly EntryText As Color = Color.FromArgb(180, 30, 30)
    Public ReadOnly MoneyRed As Color = Color.FromArgb(200, 30, 30)
    Public ReadOnly MoneyBlue As Color = Color.FromArgb(30, 60, 170)

    ' Tile colours for icons
    Public ReadOnly TileBlue As Color = Color.FromArgb(33, 110, 200)
    Public ReadOnly TileGreen As Color = Color.FromArgb(40, 150, 70)
    Public ReadOnly TileOrange As Color = Color.FromArgb(230, 130, 20)
    Public ReadOnly TileRed As Color = Color.FromArgb(205, 45, 45)
    Public ReadOnly TilePurple As Color = Color.FromArgb(120, 70, 180)
    Public ReadOnly TileTeal As Color = Color.FromArgb(20, 140, 150)
    Public ReadOnly TileGray As Color = Color.FromArgb(100, 110, 125)
    Public ReadOnly TileGold As Color = Color.FromArgb(200, 160, 20)

    Public ReadOnly UiFont As New Font("Segoe UI", 9.0F)
    Public ReadOnly UiBold As New Font("Segoe UI", 9.0F, FontStyle.Bold)

    Private iconFontName As String

#Region "Colour schemes (Theme Setup)"

    ''' <summary>Name of the colour scheme in use.</summary>
    Public Property CurrentTheme As String = "Classic Green"

    ''' <summary>Per-computer preference file (each counter can have its own scheme).</summary>
    Public Property PrefsPath As String = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NewPOS", "ui.json")

    Private presetList As List(Of ThemePreset)

    Public ReadOnly Property Presets As List(Of ThemePreset)
        Get
            If presetList Is Nothing Then
                presetList = New List(Of ThemePreset) From {
                    New ThemePreset("Classic Green", Col(24, 120, 44), Col(214, 34, 122), Col(220, 230, 224), Col(236, 241, 238), Col(205, 224, 212),
                                    Col(242, 245, 250), Col(255, 251, 222), Col(250, 244, 205), Col(232, 226, 190), Col(220, 210, 170), Col(255, 252, 238)),
                    New ThemePreset("Ocean Blue", Col(28, 88, 160), Col(0, 122, 184), Col(219, 228, 239), Col(235, 241, 248), Col(205, 222, 242),
                                    Col(243, 247, 252), Col(250, 252, 255), Col(236, 243, 252), Col(208, 223, 242), Col(200, 214, 232), Col(255, 255, 255)),
                    New ThemePreset("Maroon", Col(128, 26, 42), Col(176, 64, 30), Col(236, 227, 223), Col(245, 238, 235), Col(232, 214, 206),
                                    Col(248, 244, 242), Col(255, 250, 241), Col(250, 239, 226), Col(233, 213, 198), Col(222, 200, 186), Col(255, 252, 246)),
                    New ThemePreset("Slate Grey", Col(55, 66, 82), Col(88, 100, 122), Col(224, 227, 232), Col(238, 240, 243), Col(214, 219, 227),
                                    Col(245, 246, 248), Col(255, 255, 255), Col(242, 244, 247), Col(217, 222, 229), Col(210, 215, 222), Col(255, 255, 255))}
            End If
            Return presetList
        End Get
    End Property

    Private Function Col(r As Integer, g As Integer, b As Integer) As Color
        Return Color.FromArgb(r, g, b)
    End Function

    ''' <summary>Switches the colours. Screens already open keep their old colours until the app restarts.</summary>
    Public Sub Apply(name As String)
        Dim p = Presets.FirstOrDefault(Function(x) String.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
        If p Is Nothing Then p = Presets(0)
        HeaderGreen = p.Header
        FavPink = p.Favorites
        AppBack = p.Back
        SideBack = p.Side
        SideHover = p.SideHoverColor
        RibbonBack = p.Ribbon
        GridBack = p.Grid
        GridAlt = p.GridAltColor
        GridHeader = p.GridHeaderColor
        GridLine = p.GridLineColor
        InputBack = p.Input
        CurrentTheme = p.Name
    End Sub

    ''' <summary>Applies the scheme saved on this computer (called at start-up).</summary>
    Public Sub LoadSaved()
        Try
            If Not System.IO.File.Exists(PrefsPath) Then Return
            Using doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(PrefsPath))
                Dim el As System.Text.Json.JsonElement
                If doc.RootElement.TryGetProperty("Theme", el) Then Apply(el.GetString())
            End Using
        Catch
            ' A damaged preference file must not stop the app: keep the default colours.
        End Try
    End Sub

    Public Sub SaveChoice(name As String)
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefsPath))
        System.IO.File.WriteAllText(PrefsPath, System.Text.Json.JsonSerializer.Serialize(New Dictionary(Of String, String) From {{"Theme", name}}))
    End Sub

#End Region

    ''' <summary>Draws a rounded coloured tile with a Segoe icon glyph (no image files needed).</summary>
    Public Function MakeIcon(glyph As Integer, tile As Color, size As Integer) As Bitmap
        Dim bmp As New Bitmap(size, size)
        Using g = Graphics.FromImage(bmp)
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.TextRenderingHint = TextRenderingHint.AntiAlias
            Using br As New SolidBrush(tile)
                Using shape = RoundedRect(New RectangleF(0, 0, size - 1, size - 1), size / 5.0F)
                    g.FillPath(br, shape)
                End Using
            End Using
            Using f As New Font(IconFont(), size * 0.55F, FontStyle.Regular, GraphicsUnit.Pixel)
                Using sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                    g.DrawString(ChrW(glyph).ToString(), f, Brushes.White, New RectangleF(0, 1, size, size), sf)
                End Using
            End Using
        End Using
        Return bmp
    End Function

    Private Function IconFont() As String
        If iconFontName Is Nothing Then
            Using fonts As New InstalledFontCollection()
                Dim names = fonts.Families.Select(Function(ff) ff.Name).ToList()
                If names.Contains("Segoe Fluent Icons") Then
                    iconFontName = "Segoe Fluent Icons"
                ElseIf names.Contains("Segoe MDL2 Assets") Then
                    iconFontName = "Segoe MDL2 Assets"
                Else
                    iconFontName = "Segoe UI Symbol"
                End If
            End Using
        End If
        Return iconFontName
    End Function

    Public Function RoundedRect(rc As RectangleF, radius As Single) As GraphicsPath
        Dim d = radius * 2
        Dim path As New GraphicsPath()
        path.AddArc(rc.X, rc.Y, d, d, 180, 90)
        path.AddArc(rc.Right - d, rc.Y, d, d, 270, 90)
        path.AddArc(rc.Right - d, rc.Bottom - d, d, d, 0, 90)
        path.AddArc(rc.X, rc.Bottom - d, d, d, 90, 90)
        path.CloseFigure()
        Return path
    End Function

End Module

''' <summary>One colour scheme for Theme Setup.</summary>
Public NotInheritable Class ThemePreset
    Public ReadOnly Property Name As String
    Public ReadOnly Property Header As Color
    Public ReadOnly Property Favorites As Color
    Public ReadOnly Property Back As Color
    Public ReadOnly Property Side As Color
    Public ReadOnly Property SideHoverColor As Color
    Public ReadOnly Property Ribbon As Color
    Public ReadOnly Property Grid As Color
    Public ReadOnly Property GridAltColor As Color
    Public ReadOnly Property GridHeaderColor As Color
    Public ReadOnly Property GridLineColor As Color
    Public ReadOnly Property Input As Color

    Public Sub New(name As String, header As Color, favorites As Color, back As Color, side As Color, sideHover As Color,
                   ribbon As Color, grid As Color, gridAlt As Color, gridHeader As Color, gridLine As Color, input As Color)
        Me.Name = name
        Me.Header = header
        Me.Favorites = favorites
        Me.Back = back
        Me.Side = side
        SideHoverColor = sideHover
        Me.Ribbon = ribbon
        Me.Grid = grid
        GridAltColor = gridAlt
        GridHeaderColor = gridHeader
        GridLineColor = gridLine
        Me.Input = input
    End Sub

    Public Overrides Function ToString() As String
        Return Name
    End Function
End Class

''' <summary>Segoe MDL2 / Fluent icon code points.</summary>
Public NotInheritable Class Glyphs
    Public Const Cart As Integer = &HE7BF
    Public Const History As Integer = &HE81C
    Public Const Contact As Integer = &HE77B
    Public Const Report As Integer = &HE9F9
    Public Const Undo As Integer = &HE7A7
    Public Const Chart As Integer = &HE9D2
    Public Const Calculator As Integer = &HE8EF
    Public Const Lock As Integer = &HE72E
    Public Const Palette As Integer = &HE790
    Public Const Print As Integer = &HE749
    Public Const Edit As Integer = &HE70F
    Public Const List As Integer = &HE8FD
    Public Const Tag As Integer = &HE8EC
    Public Const Package As Integer = &HE7B8
    Public Const People As Integer = &HE716
    Public Const Card As Integer = &HE8C7
    Public Const Document As Integer = &HE8A5
    Public Const Book As Integer = &HE82D
    Public Const Download As Integer = &HE896

    Private Sub New()
    End Sub
End Class
