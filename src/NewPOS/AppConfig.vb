Imports System.IO
Imports System.Text.Json

''' <summary>Values read from appsettings.json (next to the .exe).</summary>
Public Class AppSettings
    Public Property ConnectionString As String = "Server=.\SQLEXPRESS;Database=NewPOS;Integrated Security=True;TrustServerCertificate=True"
    Public Property ShopName As String = "MY FABRIC SHOP"
    Public Property SoftwareBy As String = "YOUR COMPANY"
    Public Property SoftwareContact As String = ""

    ' Printed on invoices / receipts
    Public Property ShopAddress As String = ""
    Public Property ShopPhone As String = ""
    Public Property InvoiceFooter As String = "Thank you for shopping with us!"

    ' Printing
    ''' <summary>"Thermal80" (80 mm receipt roll) or "A4".</summary>
    Public Property PrintFormat As String = "Thermal80"
    ''' <summary>Empty = Windows default printer.</summary>
    Public Property PrinterName As String = ""
    ''' <summary>Show a preview window instead of printing straight away.</summary>
    Public Property PrintPreview As Boolean = True
    ''' <summary>After saving: "Ask", "Always" or "Never".</summary>
    Public Property PrintOnSave As String = "Ask"

    ' Backup
    ''' <summary>Where backups are written. Empty = "POS-Backups" on the drive the app runs from.</summary>
    Public Property BackupFolder As String = ""
    ''' <summary>On exit, offer a backup if none was taken today.</summary>
    Public Property BackupReminderOnExit As Boolean = True
End Class

''' <summary>Application-wide state: settings and the logged-in user.</summary>
Public Module AppConfig

    Public Property Settings As New AppSettings()
    Public Property CurrentUserId As Integer
    Public Property CurrentUser As String = ""
    ''' <summary>The logged-in user is an admin (may open the ADMIN tab without the user name being asked again).</summary>
    Public Property CurrentIsAdmin As Boolean
    ''' <summary>Set when the app restarts itself (e.g. after a restore) so the exit prompts are skipped.</summary>
    Public Property Restarting As Boolean

    ''' <summary>
    ''' When this version of the program was built (stamped at compile time by NewPOS.vbproj);
    ''' falls back to the program file's date. Shown as "Updated" in the title bar.
    ''' </summary>
    Public Function BuildTime() As DateTime
        Dim asm = GetType(AppConfig).Assembly
        Dim stamp = asm.GetCustomAttributes(GetType(System.Reflection.AssemblyMetadataAttribute), False).
            Cast(Of System.Reflection.AssemblyMetadataAttribute)().
            FirstOrDefault(Function(a) a.Key = "BuildTime")
        Dim t As DateTime
        If stamp IsNot Nothing AndAlso DateTime.TryParseExact(stamp.Value, "yyyy-MM-ddTHH:mm:ss",
                Globalization.CultureInfo.InvariantCulture, Globalization.DateTimeStyles.None, t) Then Return t
        Return File.GetLastWriteTime(asm.Location)
    End Function

    Public Sub Load()
        Dim cfgPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json")
        If Not File.Exists(cfgPath) Then Return

        Dim options As New JsonSerializerOptions With {
            .PropertyNameCaseInsensitive = True,
            .ReadCommentHandling = JsonCommentHandling.Skip,
            .AllowTrailingCommas = True
        }
        Dim loaded = JsonSerializer.Deserialize(Of AppSettings)(File.ReadAllText(cfgPath), options)
        If loaded IsNot Nothing Then Settings = loaded
    End Sub

End Module
