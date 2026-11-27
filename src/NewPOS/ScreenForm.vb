Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Screens that can reload their data when they are shown again.</summary>
Public Interface IRefreshable
    Sub RefreshData()
End Interface

''' <summary>
''' Base class for every screen hosted inside the main window's content area.
''' Layout is written in 96-DPI pixels; MainForm.ShowScreen calls Ui.ScaleForDpi before docking it.
''' Shortcut keys: BindButton / BindField / BindKey. The same keys mean the same on every screen
''' (Ctrl+S save, Ctrl+N clear / new, Ctrl+P print, Ctrl+W close); Ctrl+W closes any screen.
''' </summary>
Public Class ScreenForm
    Inherits Form

    Private ReadOnly keyMap As New Dictionary(Of Keys, Action)()

    Public Sub New()
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.None
        Font = Theme.UiFont
        BackColor = Theme.AppBack
        KeyPreview = True
        ' Design size: controls anchored to the right are placed relative to this width.
        Size = New Size(1100, 640)
    End Sub

    ''' <summary>Runs an action when the keys are pressed anywhere on this screen.</summary>
    Protected Sub BindKey(keys As Keys, action As Action)
        keyMap(keys) = action
    End Sub

    ''' <summary>The key is shown on the button ("Save (Ctrl+S)", widened to fit) and presses it.</summary>
    Protected Sub BindButton(keys As Keys, b As Button)
        Ui.KeyCaption(b, keys)
        keyMap(keys) = Sub() b.PerformClick()
    End Sub

    ''' <summary>The key is shown in the field's caption ("Remarks (Ctrl+R)") and jumps to the field.</summary>
    Protected Sub BindField(keys As Keys, field As Control, Optional caption As Label = Nothing)
        If caption IsNot Nothing Then caption.Text &= $" ({Ui.KeyName(keys)})"
        keyMap(keys) = Sub() Ui.FocusField(field)
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Dim action As Action = Nothing
        If keyMap.TryGetValue(keyData, action) Then
            action()
            Return True
        End If
        If keyData = (Keys.Control Or Keys.W) Then
            Close()
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

End Class
