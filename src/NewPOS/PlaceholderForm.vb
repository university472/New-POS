Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Stand-in for screens that are planned but not built yet.</summary>
Public Class PlaceholderForm
    Inherits ScreenForm

    Public Sub New(title As String)
        Text = title
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar(title, t, r)

        Dim msg As New Label With {
            .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleCenter, .ForeColor = Theme.GroupText,
            .Font = New Font("Segoe UI", 13.0F),
            .Text = $"""{title}"" will be built in the next phase."
        }
        Controls.Add(msg)
        Controls.Add(header)
    End Sub

End Class
