Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Product search used by the invoice and stock adjustment screens.</summary>
Public Module ProductSearch

    ''' <summary>
    ''' Products matching what was typed: exact code/barcode first, then codes/barcodes starting with it,
    ''' names starting with it, then names containing every typed word (any order). Empty text = all (by name).
    ''' </summary>
    Public Function Find(products As IEnumerable(Of ProductInfo), text As String, Optional max As Integer = 100) As List(Of ProductInfo)
        Dim q = If(text, "").Trim()
        If q = "" Then Return products.OrderBy(Function(x) x.Description).Take(max).ToList()
        Dim words = q.Split({" "c}, StringSplitOptions.RemoveEmptyEntries)
        Return products.
            Select(Function(x) New With {.Product = x, .Rank = MatchRank(x, q, words)}).
            Where(Function(m) m.Rank < 9).
            OrderBy(Function(m) m.Rank).ThenBy(Function(m) m.Product.Description).
            Take(max).
            Select(Function(m) m.Product).ToList()
    End Function

    Private Function MatchRank(p As ProductInfo, q As String, words As String()) As Integer
        Const ic = StringComparison.OrdinalIgnoreCase
        If String.Equals(p.Code, q, ic) OrElse (p.Barcode <> "" AndAlso String.Equals(p.Barcode, q, ic)) Then Return 0
        If p.Code.StartsWith(q, ic) OrElse (p.Barcode <> "" AndAlso p.Barcode.StartsWith(q, ic)) Then Return 1
        If p.Description.StartsWith(q, ic) Then Return 2
        If words.All(Function(w) p.Description.IndexOf(w, ic) >= 0 OrElse p.Code.StartsWith(w, ic)) Then Return 3
        Return 9
    End Function

    ''' <summary>
    ''' Products that may be the same item under a slightly different name (to avoid adding it twice):
    ''' the same name ignoring spaces / dashes / dots, or names sharing words of 3+ letters. Most shared words first.
    ''' </summary>
    Public Function Similar(products As IEnumerable(Of ProductInfo), text As String, Optional max As Integer = 12) As List(Of ProductInfo)
        Dim squash = Function(s As String) New String(If(s, "").Where(Function(ch) Char.IsLetterOrDigit(ch)).ToArray()).ToLowerInvariant()
        Dim q = squash(text)
        If q = "" Then Return New List(Of ProductInfo)()
        Dim words = If(text, "").ToLowerInvariant().Split({" "c, "-"c, "."c, ","c, "/"c, "("c, ")"c}, StringSplitOptions.RemoveEmptyEntries).
            Where(Function(w) w.Length >= 3).Distinct().ToList()
        Return products.
            Select(Function(x)
                       Dim d = x.Description.ToLowerInvariant()
                       Dim score = If(squash(x.Description) = q, 100, 0) + words.Where(Function(w) d.Contains(w)).Count()
                       Return New With {.Product = x, .Score = score}
                   End Function).
            Where(Function(m) m.Score > 0).
            OrderByDescending(Function(m) m.Score).ThenBy(Function(m) m.Product.Description).
            Take(max).
            Select(Function(m) m.Product).ToList()
    End Function

    ''' <summary>Exact code, barcode or full name; Nothing if none.</summary>
    Public Function Exact(products As IEnumerable(Of ProductInfo), text As String) As ProductInfo
        Const ic = StringComparison.OrdinalIgnoreCase
        Dim t = If(text, "").Trim()
        If t = "" Then Return Nothing
        Return products.FirstOrDefault(Function(x) String.Equals(x.Code, t, ic) OrElse
                                                   (x.Barcode <> "" AndAlso String.Equals(x.Barcode, t, ic)) OrElse
                                                   String.Equals(x.Description, t, ic))
    End Function

End Module

''' <summary>
''' Turns a TextBox into a product search box: a list of matches floats under it as you type
''' (↑/↓ to move, Enter / click to pick, Esc to close, ↓ on an empty box lists everything).
''' The owning form calls HandleEnter / HandleEscape from its key handling.
''' </summary>
Public Class ProductPicker

    Private ReadOnly box As TextBox
    Private ReadOnly owner As Form
    Private ReadOnly list As New ListBox()
    Private suppress As Boolean

    Public Property Products As New List(Of ProductInfo)()
    ''' <summary>Show cost instead of sale rate in the list (purchases, stock).</summary>
    Public Property ShowCost As Boolean
    ''' <summary>The product currently chosen (Nothing after the text is changed by hand).</summary>
    Public Property Selected As ProductInfo

    Public Event Picked(product As ProductInfo)

    Public Sub New(box As TextBox, owner As Form)
        Me.box = box
        Me.owner = owner
        list.Visible = False
        list.TabStop = False
        list.IntegralHeight = False
        list.BorderStyle = BorderStyle.FixedSingle
        list.DrawMode = DrawMode.OwnerDrawFixed
        list.Font = Theme.UiFont
        list.ItemHeight = TextRenderer.MeasureText("Ag", Theme.UiFont).Height + Ui.Px(8)
        owner.Controls.Add(list)

        AddHandler box.TextChanged, AddressOf BoxTextChanged
        AddHandler box.KeyDown, AddressOf BoxKeyDown
        AddHandler box.Leave,
            Sub() owner.BeginInvoke(New MethodInvoker(Sub()
                                                          If owner.ActiveControl IsNot list Then Hide()
                                                      End Sub))
        AddHandler list.MouseClick, Sub() PickHighlighted()
        AddHandler list.MouseMove,
            Sub(s As Object, e As MouseEventArgs)
                Dim i = list.IndexFromPoint(e.Location)
                If i >= 0 AndAlso i <> list.SelectedIndex Then list.SelectedIndex = i
            End Sub
        AddHandler list.DrawItem, AddressOf DrawItem
    End Sub

    Public ReadOnly Property ListVisible As Boolean
        Get
            Return list.Visible
        End Get
    End Property

    ''' <summary>True if the list (not the text box) has the focus.</summary>
    Public Function OwnsFocus(c As Control) As Boolean
        Return c Is list
    End Function

    ''' <summary>Puts a product in the box without searching.</summary>
    Public Sub SetProduct(p As ProductInfo)
        suppress = True
        Selected = p
        box.Text = If(p Is Nothing, "", p.Description)
        suppress = False
        Hide()
    End Sub

    Public Sub Clear()
        SetProduct(Nothing)
    End Sub

    ''' <summary>
    ''' Enter in the box or list. Returns True when a product was picked; False when nothing matches
    ''' (the caller decides what to say) or the list was opened for the user to choose.
    ''' </summary>
    Public Function HandleEnter() As Boolean
        If list.Visible AndAlso list.SelectedItem IsNot Nothing Then
            PickHighlighted()
            Return True
        End If
        If Selected IsNot Nothing Then
            RaiseEvent Picked(Selected)
            Return True
        End If
        Dim p = ProductSearch.Exact(Products, box.Text)
        If p IsNot Nothing Then
            Pick(p)
            Return True
        End If
        Dim matches = ProductSearch.Find(Products, box.Text)
        If box.Text.Trim() <> "" AndAlso matches.Count = 1 Then
            Pick(matches(0))
            Return True
        End If
        If box.Text.Trim() <> "" AndAlso matches.Count > 1 Then Show(matches)
        Return False
    End Function

    ''' <summary>Esc: closes the list if it is open (returns True), otherwise does nothing.</summary>
    Public Function HandleEscape() As Boolean
        If Not list.Visible Then Return False
        Hide()
        box.Focus()
        Return True
    End Function

    Public Sub Hide()
        list.Visible = False
    End Sub

    Private Sub Pick(p As ProductInfo)
        SetProduct(p)
        RaiseEvent Picked(p)
    End Sub

    Private Sub PickHighlighted()
        Dim p = TryCast(list.SelectedItem, ProductInfo)
        Hide()
        If p IsNot Nothing Then Pick(p)
    End Sub

    Private Sub BoxTextChanged(sender As Object, e As EventArgs)
        If suppress Then Return
        If Selected IsNot Nothing AndAlso Not String.Equals(box.Text, Selected.Description, StringComparison.OrdinalIgnoreCase) Then
            Selected = Nothing
        End If
        If box.Focused Then
            If box.Text.Trim() = "" Then Hide() Else Show(ProductSearch.Find(Products, box.Text))
        End If
    End Sub

    Private Sub BoxKeyDown(sender As Object, e As KeyEventArgs)
        If Not list.Visible Then
            If e.KeyCode = Keys.Down Then
                Show(ProductSearch.Find(Products, box.Text))
                e.Handled = True
            End If
            Return
        End If
        Dim last = list.Items.Count - 1
        Select Case e.KeyCode
            Case Keys.Down : list.SelectedIndex = Math.Min(list.SelectedIndex + 1, last)
            Case Keys.Up : list.SelectedIndex = Math.Max(list.SelectedIndex - 1, 0)
            Case Keys.PageDown : list.SelectedIndex = Math.Min(list.SelectedIndex + 10, last)
            Case Keys.PageUp : list.SelectedIndex = Math.Max(list.SelectedIndex - 10, 0)
            Case Else : Return
        End Select
        e.Handled = True
        e.SuppressKeyPress = True
    End Sub

    Public Sub Show(matches As List(Of ProductInfo))
        If matches.Count = 0 Then
            Hide()
            Return
        End If
        list.BeginUpdate()
        list.Items.Clear()
        list.Items.AddRange(matches.Cast(Of Object)().ToArray())
        list.EndUpdate()
        list.SelectedIndex = 0
        Dim pt = owner.PointToClient(box.Parent.PointToScreen(New Point(box.Left, box.Bottom)))
        list.Location = New Point(pt.X, pt.Y + 1)
        list.Width = Math.Min(Math.Max(box.Width, Ui.Px(640)), owner.ClientSize.Width - pt.X - Ui.Px(6))
        list.Height = list.ItemHeight * Math.Min(matches.Count, 12) + 4
        list.Visible = True
        list.BringToFront()
    End Sub

    Private Sub DrawItem(sender As Object, e As DrawItemEventArgs)
        If e.Index < 0 Then Return
        Dim p = DirectCast(list.Items(e.Index), ProductInfo)
        e.DrawBackground()
        Dim isSelected = (e.State And DrawItemState.Selected) = DrawItemState.Selected
        Dim fore = If(isSelected, SystemColors.HighlightText, Color.Black)
        Dim muted = If(isSelected, SystemColors.HighlightText, If(p.StockQty <= 0, Theme.MoneyRed, Theme.GroupText))
        Const flags = TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix
        Dim r = e.Bounds
        Dim codeW = Ui.Px(85)
        Dim rightText = $"{p.Unit}    {Ui.Money(If(ShowCost, p.CostPrice, p.Rate))}    {p.ShortStockText()}"
        Dim rightW = TextRenderer.MeasureText(rightText, list.Font).Width + Ui.Px(10)
        TextRenderer.DrawText(e.Graphics, p.Code, Theme.UiBold, New Rectangle(r.X + Ui.Px(4), r.Y, codeW, r.Height), fore, flags)
        TextRenderer.DrawText(e.Graphics, p.Description, list.Font,
                              New Rectangle(r.X + Ui.Px(4) + codeW, r.Y, Math.Max(0, r.Width - codeW - rightW - Ui.Px(8)), r.Height), fore, flags)
        TextRenderer.DrawText(e.Graphics, rightText, list.Font, New Rectangle(r.Right - rightW, r.Y, rightW - Ui.Px(4), r.Height),
                              muted, flags Or TextFormatFlags.Right)
    End Sub

End Class
