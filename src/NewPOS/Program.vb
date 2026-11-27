Imports System.Windows.Forms

Public Module Program

    <STAThread>
    Public Sub Main()
        Application.SetHighDpiMode(HighDpiMode.SystemAware)
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)

        AppConfig.Load()
        Theme.LoadSaved()

        Try
            Db.EnsureDatabase()
            ShopProfile.Load()
        Catch ex As Exception
            MessageBox.Show("Could not connect to or set up the database." & vbCrLf & vbCrLf &
                            ex.Message & vbCrLf & vbCrLf &
                            "Check ""ConnectionString"" in appsettings.json.",
                            Ui.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        End Try

        Using login As New LoginForm()
            If login.ShowDialog() <> DialogResult.OK Then Return
        End Using

        Application.Run(New MainForm())
    End Sub

End Module
