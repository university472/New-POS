Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>Small helpers to build forms in code with a consistent look.</summary>
Public Module Ui

    Public Const AppTitle As String = "New POS"

#Region "DPI"

    Private dpiFactor As Single = 0

    ''' <summary>Screen scale (1.0 = 100 %, 1.5 = 150 %). Layout is written in 96-DPI pixels and multiplied by this.</summary>
    Public ReadOnly Property Dpi As Single
        Get
            If dpiFactor = 0 Then
                Using g = Graphics.FromHwnd(IntPtr.Zero)
                    dpiFactor = g.DpiX / 96.0F
                End Using
            End If
            Return dpiFactor
        End Get
    End Property

    ''' <summary>Scales a 96-DPI pixel value to the current screen.</summary>
    Public Function Px(value As Integer) As Integer
        Return CInt(Math.Round(value * Dpi))
    End Function

    ''' <summary>Scales positions and sizes of a form built at 96 DPI (fonts already scale by themselves).</summary>
    Public Sub ScaleForDpi(c As Control)
        If Math.Abs(Dpi - 1.0F) > 0.01F Then c.Scale(New SizeF(Dpi, Dpi))
    End Sub

#End Region

#Region "Control factories"

    ''' <summary>Adds a control and gives it the next tab position (creation order = tab order).</summary>
    Public Sub Add(parent As Control, c As Control)
        c.TabIndex = parent.Controls.Count
        parent.Controls.Add(c)
    End Sub

    Public Function Lbl(parent As Control, text As String, x As Integer, y As Integer,
                        Optional fore As Color? = Nothing, Optional bold As Boolean = False) As Label
        Dim l As New Label With {.Text = text, .Location = New Point(x, y), .AutoSize = True, .BackColor = Color.Transparent,
                                 .UseMnemonic = False} ' show "&" in names like "Wash & Wear"
        If fore.HasValue Then l.ForeColor = fore.Value
        If bold Then l.Font = Theme.UiBold
        Add(parent, l)
        Return l
    End Function

    ''' <summary>Fixed-width, right-aligned label (for captions in front of totals).</summary>
    Public Function RightLbl(parent As Control, text As String, x As Integer, y As Integer, w As Integer,
                             Optional fore As Color? = Nothing, Optional bold As Boolean = True) As Label
        Dim l As New Label With {.Text = text, .Location = New Point(x, y), .AutoSize = False, .Size = New Size(w, 23), .UseMnemonic = False,
                                 .TextAlign = ContentAlignment.MiddleRight, .BackColor = Color.Transparent}
        If fore.HasValue Then l.ForeColor = fore.Value
        If bold Then l.Font = Theme.UiBold
        Add(parent, l)
        Return l
    End Function

    Public Function Txt(parent As Control, x As Integer, y As Integer, w As Integer,
                        Optional isReadOnly As Boolean = False) As TextBox
        Dim t As New TextBox With {.Location = New Point(x, y), .Width = w, .BorderStyle = BorderStyle.FixedSingle,
                                   .BackColor = Theme.InputBack}
        If isReadOnly Then
            t.ReadOnly = True
            t.TabStop = False
            t.BackColor = Theme.ReadOnlyBack
        End If
        Add(parent, t)
        Return t
    End Function

    ''' <summary>Right-aligned numeric text box: digits and one decimal separator only, selects all on focus.</summary>
    Public Function NumTxt(parent As Control, x As Integer, y As Integer, w As Integer,
                           Optional isReadOnly As Boolean = False) As TextBox
        Dim t = Txt(parent, x, y, w, isReadOnly)
        t.TextAlign = HorizontalAlignment.Right
        If Not isReadOnly Then
            NumericOnly(t)
            AddHandler t.Enter, Sub() t.BeginInvoke(New MethodInvoker(Sub() t.SelectAll()))
        End If
        Return t
    End Function

    Public Sub NumericOnly(t As TextBox)
        AddHandler t.KeyPress,
            Sub(sender As Object, e As KeyPressEventArgs)
                If Char.IsControl(e.KeyChar) OrElse Char.IsDigit(e.KeyChar) Then Return
                Dim sep = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator
                If e.KeyChar.ToString() = sep AndAlso (Not t.Text.Contains(sep) OrElse t.SelectedText.Contains(sep)) Then Return
                e.Handled = True
            End Sub
    End Sub

    Public Function Combo(parent As Control, x As Integer, y As Integer, w As Integer, dropDownList As Boolean) As ComboBox
        Dim c As New ComboBox With {.Location = New Point(x, y), .Width = w, .BackColor = Theme.InputBack, .MaxDropDownItems = 15}
        If dropDownList Then
            c.DropDownStyle = ComboBoxStyle.DropDownList
        Else
            c.DropDownStyle = ComboBoxStyle.DropDown
            c.AutoCompleteMode = AutoCompleteMode.SuggestAppend
            c.AutoCompleteSource = AutoCompleteSource.ListItems
        End If
        Add(parent, c)
        Return c
    End Function

    Public Function Btn(parent As Control, text As String, x As Integer, y As Integer, w As Integer) As Button
        Dim b As New Button With {.Text = text, .Location = New Point(x, y), .Size = New Size(w, 27), .UseVisualStyleBackColor = True}
        Add(parent, b)
        Return b
    End Function

#Region "Shortcut keys"

    ''' <summary>How a key is written on screen: "Ctrl+S", "F5", "Alt+D", "PgUp".</summary>
    Public Function KeyName(keys As Keys) As String
        Dim parts As New List(Of String)()
        If (keys And Keys.Control) = Keys.Control Then parts.Add("Ctrl")
        If (keys And Keys.Alt) = Keys.Alt Then parts.Add("Alt")
        If (keys And Keys.Shift) = Keys.Shift Then parts.Add("Shift")
        Dim k = keys And Keys.KeyCode
        Dim name As String
        Select Case k
            Case Keys.PageUp : name = "PgUp"
            Case Keys.PageDown : name = "PgDn"
            Case Keys.Delete : name = "Del"
            Case Keys.Insert : name = "Ins"
            Case Keys.Escape : name = "Esc"
            Case Keys.Enter : name = "Enter"
            Case Else : name = k.ToString()
        End Select
        parts.Add(name)
        Return String.Join("+", parts)
    End Function

    ''' <summary>
    ''' Adds the key to a button's text and widens the button to fit. Buttons next to it on the same row are moved along
    ''' (to the left for buttons anchored to the right edge, otherwise to the right). Positions are in 96-DPI units.
    ''' </summary>
    Public Sub KeyCaption(b As Button, keys As Keys)
        Dim oldLeft = b.Left, oldRight = b.Right
        b.Text &= $" ({KeyName(keys)})"
        Dim need = CInt(Math.Ceiling(TextRenderer.MeasureText(b.Text.Replace("&&", "&"), b.Font).Width / Dpi)) + 14
        If need <= b.Width Then Return
        Dim grow = need - b.Width
        Dim toLeft = (b.Anchor And AnchorStyles.Right) = AnchorStyles.Right AndAlso (b.Anchor And AnchorStyles.Left) <> AnchorStyles.Left
        b.Width = need
        If toLeft Then b.Left -= grow
        If b.Parent Is Nothing Then Return
        For Each c As Control In b.Parent.Controls
            If c Is b OrElse Not TypeOf c Is Button OrElse Math.Abs(c.Top - b.Top) > 6 Then Continue For
            If toLeft AndAlso c.Right <= oldLeft + 2 Then c.Left -= grow
            If Not toLeft AndAlso c.Left >= oldRight - 2 Then c.Left += grow
        Next
    End Sub

    ''' <summary>Moves the cursor to a field (opening a drop-down list) and selects its text.</summary>
    Public Sub FocusField(c As Control)
        If c Is Nothing OrElse Not c.CanFocus Then Return
        c.Focus()
        Dim t = TryCast(c, TextBoxBase)
        If t IsNot Nothing Then t.SelectAll()
        Dim cb = TryCast(c, ComboBox)
        If cb IsNot Nothing AndAlso cb.DropDownStyle <> ComboBoxStyle.DropDownList Then cb.SelectAll()
    End Sub

#End Region

    ''' <summary>Green title bar like the invoice header. Returns the bar; outputs its left and right labels.</summary>
    Public Function HeaderBar(title As String, ByRef titleLabel As Label, ByRef rightLabel As Label) As Panel
        Dim bar As New Panel With {.Dock = DockStyle.Top, .Height = 34, .BackColor = Theme.HeaderGreen}
        rightLabel = New Label With {.Dock = DockStyle.Right, .AutoSize = False, .Width = 420, .ForeColor = Color.White,
                                     .Font = New Font("Segoe UI", 10.5F, FontStyle.Bold), .TextAlign = ContentAlignment.MiddleRight,
                                     .Padding = New Padding(0, 0, 10, 0)}
        titleLabel = New Label With {.Dock = DockStyle.Fill, .AutoSize = False, .Text = title, .ForeColor = Color.White,
                                     .Font = New Font("Segoe UI", 12.0F, FontStyle.Bold), .TextAlign = ContentAlignment.MiddleLeft,
                                     .Padding = New Padding(8, 0, 0, 0)}
        bar.Controls.Add(titleLabel)
        bar.Controls.Add(rightLabel)
        Return bar
    End Function

    Public Sub StyleGrid(g As DataGridView)
        g.BackgroundColor = Theme.GridBack
        ' No outer border: with a border the grid's own "fill" sizing is 2 px wider than the visible area, which
        ' shows a sideways scrollbar for nothing. The grid colour already sets it apart from the screen.
        g.BorderStyle = BorderStyle.None
        g.EnableHeadersVisualStyles = False
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.GridHeader
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.GridHeader
        g.ColumnHeadersDefaultCellStyle.Font = Theme.UiBold
        ' Header row grows to two lines when a header wraps ("Stock / Value").
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
        g.ColumnHeadersDefaultCellStyle.Padding = New Padding(0, Px(3), 0, Px(3))
        g.DefaultCellStyle.BackColor = Theme.GridBack
        g.AlternatingRowsDefaultCellStyle.BackColor = Theme.GridAlt
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0, 102, 204)
        g.DefaultCellStyle.SelectionForeColor = Color.White
        g.GridColor = Theme.GridLine
        g.RowHeadersVisible = False
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        g.MultiSelect = False
        g.AllowUserToResizeRows = False
        g.RowTemplate.Height = Px(24)

        ' Column widths: headers may wrap onto two lines, so a column only needs room for its longest header word;
        ' numbers and dates always get room to show in full; names (Description…) are the columns that shrink
        ' (with "…"). The grid only scrolls sideways when even that does not fit.
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True
        g.ScrollBars = ScrollBars.Both
        AddHandler g.ColumnAdded, Sub(s As Object, e As DataGridViewColumnEventArgs) FitHeader(g, e.Column)
        AddHandler g.DataBindingComplete, Sub() QueueFitColumns(g)
        AddHandler g.RowsAdded, Sub() QueueFitColumns(g)
        AddHandler g.Resize, Sub() QueueFitColumns(g) ' window resized / docked: fit again and re-check the scrollbar
    End Sub

    ''' <summary>Smallest width at which the header fits when wrapped: its longest word (+ sort arrow).</summary>
    Private Function HeaderMinWidth(g As DataGridView, col As DataGridViewColumn) As Integer
        If String.IsNullOrEmpty(col.HeaderText) Then Return Px(20)
        Dim headerFont = If(g.ColumnHeadersDefaultCellStyle.Font, g.Font)
        Dim longest = col.HeaderText.Split({" "c, "/"c}, StringSplitOptions.RemoveEmptyEntries).
                          Select(Function(w) TextRenderer.MeasureText(w, headerFont).Width).DefaultIfEmpty(0).Max()
        ' The sort arrow only appears on the one column being sorted, so no room is reserved for it.
        Return longest + Px(9)
    End Function

    Public Sub FitHeader(g As DataGridView, col As DataGridViewColumn)
        col.MinimumWidth = Math.Max(HeaderMinWidth(g, col), 2)
        If col.Width < col.MinimumWidth Then col.Width = col.MinimumWidth
    End Sub

    Private ReadOnly pendingFits As New HashSet(Of DataGridView)()

    ''' <summary>Fits columns after the screen has applied its own number formats (runs once per batch of changes).</summary>
    Private Sub QueueFitColumns(g As DataGridView)
        If Not g.IsHandleCreated Then
            AddHandler g.HandleCreated, AddressOf FitOnHandleCreated
            Return
        End If
        If pendingFits.Add(g) Then
            g.BeginInvoke(New MethodInvoker(Sub()
                                                pendingFits.Remove(g)
                                                FitColumns(g)
                                            End Sub))
        End If
    End Sub

    Private Sub FitOnHandleCreated(sender As Object, e As EventArgs)
        Dim g = CType(sender, DataGridView)
        RemoveHandler g.HandleCreated, AddressOf FitOnHandleCreated
        QueueFitColumns(g)
    End Sub

    Private Function IsNumberColumn(col As DataGridViewColumn) As Boolean
        Dim t = col.ValueType
        If t IsNot Nothing AndAlso (t Is GetType(Decimal) OrElse t Is GetType(Double) OrElse t Is GetType(Integer) OrElse
                                    t Is GetType(Long) OrElse t Is GetType(Date) OrElse t Is GetType(TimeSpan)) Then Return True
        Return col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
    End Function

    ''' <summary>
    ''' Minimum widths from the data: numbers/dates = widest value (never cut); short text (codes, units) shown in full
    ''' up to a limit; long text may shrink. Measures at most 300 rows so big lists stay fast.
    ''' </summary>
    Public Sub FitColumns(g As DataGridView)
        If g.IsDisposed Then Return
        Dim rows = Math.Min(g.Rows.Count, 300)
        Dim textColumns As New List(Of DataGridViewColumn)()
        For Each col As DataGridViewColumn In g.Columns
            If Not col.Visible Then Continue For
            Dim font = If(col.DefaultCellStyle.Font, If(g.DefaultCellStyle.Font, g.Font))
            Dim widest = 0
            For i = 0 To rows - 1
                Dim cell = g.Rows(i).Cells(col.Index)
                Dim text = TryCast(cell.FormattedValue, String)
                If Not String.IsNullOrEmpty(text) Then widest = Math.Max(widest, TextRenderer.MeasureText(text, font).Width)
            Next
            If widest > 0 Then widest += Px(8)
            Dim need = HeaderMinWidth(g, col)
            If TypeOf col Is DataGridViewCheckBoxColumn Then
                ' header is enough
            ElseIf IsNumberColumn(col) Then
                need = Math.Max(need, widest)
            Else
                need = Math.Max(need, Math.Min(widest, Px(95)))
                textColumns.Add(col)
            End If
            col.MinimumWidth = Math.Max(Math.Min(need, Px(400)), 2)
            If col.Width < col.MinimumWidth Then col.Width = col.MinimumWidth
        Next

        ' Still too wide for the grid? Let the name columns shrink to their header (they show "…"), numbers stay whole.
        Dim available = g.ClientSize.Width - 1 - If(g.Controls.OfType(Of VScrollBar)().Any(Function(b) b.Visible), SystemInformation.VerticalScrollBarWidth, 0)
        Dim total = g.Columns.Cast(Of DataGridViewColumn)().Where(Function(c) c.Visible).Sum(Function(c) c.MinimumWidth)
        For Each col In textColumns.OrderByDescending(Function(c) c.MinimumWidth)
            If total <= available Then Exit For
            Dim floor = HeaderMinWidth(g, col)
            Dim cut = Math.Min(col.MinimumWidth - floor, total - available)
            If cut > 0 Then
                col.MinimumWidth -= cut
                total -= cut
            End If
        Next
        ' Sideways scrollbar only when the columns really cannot fit. (When they can, "fill" sizing uses exactly the
        ' visible width and the grid would otherwise show a scrollbar for a 1-pixel rounding difference.)
        Dim needSideways = g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill AndAlso total > available OrElse
                           g.AutoSizeColumnsMode <> DataGridViewAutoSizeColumnsMode.Fill AndAlso
                           g.Columns.Cast(Of DataGridViewColumn)().Where(Function(c) c.Visible).Sum(Function(c) c.Width) > available + 1
        Dim bars = If(needSideways, ScrollBars.Both, ScrollBars.Vertical)
        If g.ScrollBars <> bars Then g.ScrollBars = bars
    End Sub

    ''' <summary>Formats auto-generated columns: dates, quantities and money.</summary>
    Public Sub AutoFormatColumns(g As DataGridView)
        Dim qtyNames = {"PKS", "Q/P", "QTY", "Total Qty", "Total PKS", "Disc %",
                        "Stock Qty", "Sold Qty", "Returned", "Net Sold", "Out", "In", "Purchased", "Than"}
        For Each col As DataGridViewColumn In g.Columns
            If col.ValueType Is GetType(Decimal) OrElse col.ValueType Is GetType(Double) Then
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                col.DefaultCellStyle.Format = If(qtyNames.Contains(col.HeaderText), "#,0.###", "N2")
            ElseIf col.ValueType Is GetType(Date) Then
                col.DefaultCellStyle.Format = "dd-MM-yyyy"
            End If
        Next
    End Sub

#End Region

#Region "CSV export"

    ''' <summary>DataTable as CSV (invariant numbers, ISO dates), leaving out the named columns.</summary>
    Public Function ToCsv(dt As DataTable, Optional exclude As String() = Nothing) As String
        Dim sb As New System.Text.StringBuilder()
        Dim cols = dt.Columns.Cast(Of DataColumn)().
            Where(Function(c) exclude Is Nothing OrElse Not exclude.Contains(c.ColumnName)).ToList()
        sb.AppendLine(String.Join(",", cols.Select(Function(c) CsvField(c.ColumnName))))
        For Each row As DataRow In dt.Rows
            sb.AppendLine(String.Join(",", cols.Select(
                Function(c)
                    Dim v = row(c)
                    If v Is DBNull.Value Then Return ""
                    If TypeOf v Is Date Then Return CDate(v).ToString("yyyy-MM-dd")
                    If TypeOf v Is Decimal Then Return CDec(v).ToString(CultureInfo.InvariantCulture)
                    Return CsvField(v.ToString())
                End Function)))
        Next
        Return sb.ToString()
    End Function

    Private Function CsvField(s As String) As String
        If s.IndexOfAny({","c, """"c, ControlChars.Cr, ControlChars.Lf}) >= 0 Then Return """" & s.Replace("""", """""") & """"
        Return s
    End Function

    ''' <summary>Asks where to save and writes the CSV with a BOM so Excel reads it as UTF-8.</summary>
    Public Sub ExportCsv(owner As IWin32Window, dt As DataTable, fileName As String, Optional exclude As String() = Nothing)
        If dt Is Nothing OrElse dt.Rows.Count = 0 Then
            Info("Nothing to export.")
            Return
        End If
        Using dlg As New SaveFileDialog With {.Filter = "CSV file (*.csv)|*.csv", .FileName = fileName}
            If dlg.ShowDialog(owner) <> DialogResult.OK Then Return
            Try
                System.IO.File.WriteAllText(dlg.FileName, ToCsv(dt, exclude), New System.Text.UTF8Encoding(True))
                Info($"Exported {dt.Rows.Count} rows to{vbCrLf}{dlg.FileName}")
            Catch ex As Exception
                Fail("Could not export: " & ex.Message)
            End Try
        End Using
    End Sub

#End Region

#Region "Numbers"

    Public Function ToDec(c As Control) As Decimal
        Dim v As Decimal
        If Decimal.TryParse(c.Text, NumberStyles.Number, CultureInfo.CurrentCulture, v) Then Return v
        Return 0D
    End Function

    Public Function Money(d As Decimal) As String
        Return d.ToString("N2")
    End Function

    Public Function Qty(d As Decimal) As String
        Return d.ToString("0.###")
    End Function

#End Region

#Region "Messages"

    Public Sub Info(msg As String)
        MessageBox.Show(msg, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

    Public Sub Warn(msg As String)
        MessageBox.Show(msg, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning)
    End Sub

    Public Sub Fail(msg As String)
        MessageBox.Show(msg, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
    End Sub

    Public Function Confirm(msg As String) As Boolean
        Return MessageBox.Show(msg, AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes
    End Function

#End Region

End Module
