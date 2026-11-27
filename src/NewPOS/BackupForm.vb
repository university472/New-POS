Imports System.Data
Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>
''' Back up the database, copy backups elsewhere (USB), and restore from a backup.
''' A restore always takes a safety backup first and then restarts the application.
''' </summary>
Public Class BackupForm
    Inherits ScreenForm
    Implements IRefreshable

    Private ReadOnly txtFolder As TextBox
    Private ReadOnly lblLast As Label
    Private ReadOnly lblStatus As Label
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly buttons As New List(Of Button)()

    Public Sub New()
        Text = "Backup Data"
        Dim t As Label = Nothing, r As Label = Nothing
        Dim header = Ui.HeaderBar("Backup Data", t, r)
        header.BackColor = Theme.TileGray
        r.Text = $"Database: {Db.DatabaseName}  ·  {Db.EngineName}"

        Dim p As New Panel With {.Dock = DockStyle.Top, .Height = 150}
        Ui.Lbl(p, "Backup folder", 10, 8)
        txtFolder = Ui.Txt(p, 10, 26, 480)
        txtFolder.Text = DbBackup.DefaultFolder()
        Dim btnBrowse = Ui.Btn(p, "Browse...", 495, 24, 80)
        Dim btnOpen = Ui.Btn(p, "Open Folder", 580, 24, 95)

        Dim btnBackup = Ui.Btn(p, "Backup Now", 10, 62, 150)
        btnBackup.Height = 40
        btnBackup.Font = New Font("Segoe UI", 10.0F, FontStyle.Bold)
        btnBackup.BackColor = Theme.TileGreen
        btnBackup.ForeColor = Color.White
        btnBackup.FlatStyle = FlatStyle.Flat
        btnBackup.UseVisualStyleBackColor = False
        Dim btnCopy = Ui.Btn(p, "Copy Selected To...", 170, 68, 140)
        Dim btnRestoreSel = Ui.Btn(p, "Restore Selected...", 320, 68, 140)
        Dim btnRestoreFile = Ui.Btn(p, "Restore From File...", 470, 68, 145)
        For Each rb In {btnRestoreSel, btnRestoreFile}
            rb.ForeColor = Theme.ReturnRed
        Next
        buttons.AddRange({btnBrowse, btnOpen, btnBackup, btnCopy, btnRestoreSel, btnRestoreFile})

        lblLast = Ui.Lbl(p, "", 10, 110, bold:=True)
        lblStatus = Ui.Lbl(p, "", 10, 128, Theme.GroupText)

        Dim caption As New Label With {.Text = "  Backups of this database recorded by SQL Server", .Dock = DockStyle.Top, .Height = 24,
                                       .Font = Theme.UiBold, .ForeColor = Theme.GroupText, .TextAlign = ContentAlignment.MiddleLeft}
        Ui.StyleGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.ReadOnly = True
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        AddHandler grid.DataBindingComplete,
            Sub()
                Ui.AutoFormatColumns(grid)
                If grid.Columns.Contains("Finished") Then grid.Columns("Finished").DefaultCellStyle.Format = "dd-MM-yyyy hh:mm tt"
                If grid.Columns.Contains("File") Then grid.Columns("File").FillWeight = 300
            End Sub

        Controls.Add(grid)
        Controls.Add(caption)
        Controls.Add(p)
        Controls.Add(header)

        AddHandler btnBrowse.Click, Sub() BrowseFolder()
        AddHandler btnOpen.Click, Sub() OpenFolder()
        AddHandler btnBackup.Click, Sub() DoBackup()
        AddHandler btnCopy.Click, Sub() CopySelected()
        AddHandler btnRestoreSel.Click, Sub() RestoreFrom(SelectedFile())
        AddHandler btnRestoreFile.Click, Sub() RestoreFromFile()

        RefreshData()
    End Sub

    Public Sub RefreshData() Implements IRefreshable.RefreshData
        Try
            Dim hist = DbBackup.History()
            hist.Columns.Add("On disk", GetType(String))
            For Each row As DataRow In hist.Rows
                Dim f = CStr(row("File"))
                row("On disk") = If(FileReadable(f), "Yes", "No / not readable")
            Next
            grid.DataSource = hist

            Dim last = DbBackup.LastBackup()
            If Not last.HasValue Then
                lblLast.Text = "No backup has been taken yet."
                lblLast.ForeColor = Theme.MoneyRed
            Else
                Dim days = (Date.Today - last.Value.Date).Days
                lblLast.Text = $"Last backup: {last.Value:dd-MM-yyyy hh:mm tt}" &
                               If(days = 0, "  (today)", $"  ({days} day{If(days = 1, "", "s")} ago)")
                lblLast.ForeColor = If(days = 0, Theme.HeaderGreen, Theme.MoneyRed)
            End If
        Catch ex As Exception
            Ui.Fail("Could not read backup history: " & ex.Message)
        End Try
    End Sub

    Private Shared Function FileReadable(f As String) As Boolean
        Try
            Return File.Exists(f)
        Catch
            Return False
        End Try
    End Function

    Private Function SelectedFile() As String
        Dim row = grid.CurrentRow
        If row Is Nothing OrElse Not grid.Columns.Contains("File") Then Return Nothing
        Return CStr(row.Cells("File").Value)
    End Function

    Private Sub Busy(text As String)
        lblStatus.Text = text
        For Each b In buttons
            b.Enabled = text = ""
        Next
        UseWaitCursor = text <> ""
        Application.DoEvents()
    End Sub

    Private Sub BrowseFolder()
        Using dlg As New FolderBrowserDialog With {.SelectedPath = txtFolder.Text, .Description = "Folder for backups"}
            If dlg.ShowDialog(Me) = DialogResult.OK Then txtFolder.Text = dlg.SelectedPath
        End Using
    End Sub

    Private Sub OpenFolder()
        Try
            Directory.CreateDirectory(txtFolder.Text)
            Process.Start(New ProcessStartInfo(txtFolder.Text) With {.UseShellExecute = True})
        Catch ex As Exception
            Ui.Fail(ex.Message)
        End Try
    End Sub

    Private Sub DoBackup()
        Try
            Busy("Backing up and verifying...")
            Dim f = DbBackup.BackupNow(txtFolder.Text.Trim())
            Busy("")
            lblStatus.Text = "Saved " & f
            RefreshData()
            Ui.Info("Backup completed and verified:" & vbCrLf & f & vbCrLf & vbCrLf &
                    "Tip: copy it to a USB drive or another computer regularly (Copy Selected To...).")
        Catch ex As Exception
            Busy("")
            Ui.Fail("Backup failed: " & DbBackup.Explain(ex))
        End Try
    End Sub

    Private Sub CopySelected()
        Dim f = SelectedFile()
        If f Is Nothing Then
            Ui.Info("Select a backup in the list.")
            Return
        End If
        If Not FileReadable(f) Then
            Ui.Warn("This backup file is not on disk any more, or this Windows user cannot read it." & vbCrLf & f)
            Return
        End If
        Using dlg As New FolderBrowserDialog With {.Description = "Copy the backup to (e.g. a USB drive)"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Busy("Copying...")
                Dim target = Path.Combine(dlg.SelectedPath, Path.GetFileName(f))
                File.Copy(f, target, overwrite:=False)
                Busy("")
                Ui.Info("Copied to" & vbCrLf & target)
            Catch ex As Exception
                Busy("")
                Ui.Fail("Could not copy: " & ex.Message)
            End Try
        End Using
    End Sub

    Private Sub RestoreFromFile()
        Using dlg As New OpenFileDialog With {.Filter = "SQL Server backup (*.bak)|*.bak|All files (*.*)|*.*",
                                              .InitialDirectory = txtFolder.Text, .Title = "Restore from backup file"}
            If dlg.ShowDialog(Me) = DialogResult.OK Then RestoreFrom(dlg.FileName)
        End Using
    End Sub

    Private Sub RestoreFrom(bakPath As String)
        If String.IsNullOrEmpty(bakPath) Then
            Ui.Info("Select a backup in the list.")
            Return
        End If

        Dim info As (DatabaseName As String, Finished As Date)
        Try
            info = DbBackup.ReadHeader(bakPath)
        Catch ex As Exception
            Ui.Fail("Cannot read the backup: " & DbBackup.Explain(ex))
            Return
        End Try

        Dim warning = $"RESTORE will REPLACE all current data in ""{Db.DatabaseName}"" with the backup of " &
                      $"""{info.DatabaseName}"" taken {info.Finished:dd-MM-yyyy hh:mm tt}." & vbCrLf & vbCrLf &
                      "Everything entered after that time will be lost (a safety backup of the current data is taken first)." & vbCrLf &
                      "Other computers using the POS must close it now." & vbCrLf & vbCrLf &
                      "Type RESTORE to continue."
        If Not String.Equals(Microsoft.VisualBasic.Interaction.InputBox(warning, Ui.AppTitle & " - Restore").Trim(), "RESTORE", StringComparison.Ordinal) Then
            Ui.Info("Restore cancelled.")
            Return
        End If

        Dim safety As String
        Try
            Busy("Taking a safety backup of the current data...")
            safety = DbBackup.BackupNow(txtFolder.Text.Trim(), "_before_restore")
            Busy("Restoring...")
            DbBackup.Restore(bakPath)
            Busy("")
        Catch ex As Exception
            Busy("")
            Ui.Fail("Restore failed: " & DbBackup.Explain(ex))
            RefreshData()
            Return
        End Try

        Ui.Info("Restore completed. The current data before the restore was saved to:" & vbCrLf & safety & vbCrLf & vbCrLf &
                "New POS will now restart.")
        AppConfig.Restarting = True
        Application.Restart()
    End Sub

End Class
