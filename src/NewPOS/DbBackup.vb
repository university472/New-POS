Imports System.Data
Imports System.IO
Imports System.Security.AccessControl
Imports Microsoft.Data.SqlClient

''' <summary>
''' SQL Server backup and restore of the POS database.
''' BACKUP/RESTORE run inside the SQL Server service, so the folder must be writable by the service account;
''' PrepareFolder grants that on folders the app creates.
''' </summary>
Public Module DbBackup

    Private Function OpenMaster() As SqlConnection
        Dim csb As New SqlConnectionStringBuilder(Settings.ConnectionString) With {.InitialCatalog = "master", .Pooling = False}
        Dim cn As New SqlConnection(csb.ConnectionString)
        cn.Open()
        Return cn
    End Function

    Private Function Cmd(cn As SqlConnection, sql As String, ParamArray ps As SqlParameter()) As SqlCommand
        Dim c As New SqlCommand(sql, cn) With {.CommandTimeout = 0}
        c.Parameters.AddRange(ps)
        Return c
    End Function

    Private Function QuoteName(name As String) As String
        Return "[" & name.Replace("]", "]]") & "]"
    End Function

    ''' <summary>The configured backup folder, or "POS-Backups" on the drive the app runs from.</summary>
    Public Function DefaultFolder() As String
        If Not String.IsNullOrWhiteSpace(Settings.BackupFolder) Then Return Settings.BackupFolder
        Return Path.Combine(Path.GetPathRoot(AppContext.BaseDirectory), "POS-Backups")
    End Function

    ''' <summary>True when SQL Server runs on this PC (backup paths are then local paths).</summary>
    Public Function IsLocalServer() As Boolean
        Dim machine = TryCast(Db.Scalar("SELECT CAST(SERVERPROPERTY('MachineName') AS NVARCHAR(128))"), String)
        Return String.Equals(machine, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>Creates the folder and gives the SQL Server service account write access to it (best effort).</summary>
    Public Sub PrepareFolder(folder As String)
        Directory.CreateDirectory(folder)
        Try
            Dim account = TryCast(Db.Scalar("SELECT TOP 1 service_account FROM sys.dm_server_services WHERE servicename LIKE 'SQL Server (%'"), String)
            If String.IsNullOrWhiteSpace(account) OrElse account.Equals("LocalSystem", StringComparison.OrdinalIgnoreCase) Then Return
            Dim di As New DirectoryInfo(folder)
            Dim sec = di.GetAccessControl()
            sec.AddAccessRule(New FileSystemAccessRule(account, FileSystemRights.Modify,
                                                       InheritanceFlags.ContainerInherit Or InheritanceFlags.ObjectInherit,
                                                       PropagationFlags.None, AccessControlType.Allow))
            di.SetAccessControl(sec)
        Catch
            ' Not allowed to change permissions here: SQL Server may still be able to write; BACKUP reports it if not.
        End Try
    End Sub

    ''' <summary>Backs up the database to a new file in the folder, verifies it, and returns the file path.</summary>
    Public Function BackupNow(Optional folder As String = Nothing, Optional suffix As String = "") As String
        Dim dir = If(String.IsNullOrWhiteSpace(folder), DefaultFolder(), folder)
        PrepareFolder(dir)
        Dim bakPath = Path.Combine(dir, $"{Db.DatabaseName}_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.bak")
        Using cn = OpenMaster()
            Cmd(cn, "BACKUP DATABASE @db TO DISK = @path WITH INIT, COPY_ONLY, CHECKSUM, NAME = @name",
                New SqlParameter("@db", Db.DatabaseName), New SqlParameter("@path", bakPath),
                New SqlParameter("@name", $"New POS backup by {AppConfig.CurrentUser}")).ExecuteNonQuery()
            Cmd(cn, "RESTORE VERIFYONLY FROM DISK = @path WITH CHECKSUM", New SqlParameter("@path", bakPath)).ExecuteNonQuery()
        End Using
        Return bakPath
    End Function

    ''' <summary>Full backups of this database recorded by SQL Server (newest first).</summary>
    Public Function History() As DataTable
        Return Db.Table(
            "SELECT TOP 200 bs.backup_finish_date AS [Finished], mf.physical_device_name AS [File],
                    CAST(bs.backup_size / 1048576.0 AS DECIMAL(10,2)) AS [Size MB], bs.user_name AS [SQL User]
             FROM msdb.dbo.backupset bs
             JOIN msdb.dbo.backupmediafamily mf ON mf.media_set_id = bs.media_set_id
             WHERE bs.database_name = @db AND bs.type = 'D'
             ORDER BY bs.backup_finish_date DESC", Db.P("@db", Db.DatabaseName))
    End Function

    Public Function LastBackup() As Date?
        Dim v = Db.Scalar("SELECT MAX(backup_finish_date) FROM msdb.dbo.backupset WHERE database_name = @db AND type = 'D'",
                          Db.P("@db", Db.DatabaseName))
        Return If(v Is Nothing, New Date?(), CDate(v))
    End Function

    ''' <summary>Reads which database a backup file contains and when it was made.</summary>
    Public Function ReadHeader(bakPath As String) As (DatabaseName As String, Finished As Date)
        Using cn = OpenMaster()
            Using rd = Cmd(cn, "RESTORE HEADERONLY FROM DISK = @path", New SqlParameter("@path", bakPath)).ExecuteReader()
                If Not rd.Read() Then Throw New InvalidOperationException("The file contains no backup.")
                Return (CStr(rd("DatabaseName")), CDate(rd("BackupFinishDate")))
            End Using
        End Using
    End Function

    ''' <summary>
    ''' Replaces the POS database with the backup. All connections are closed first.
    ''' The database files stay where the current database keeps them, so backups from another PC restore too.
    ''' </summary>
    Public Sub Restore(bakPath As String)
        Dim dbName = Db.DatabaseName
        SqlConnection.ClearAllPools()

        Using cn = OpenMaster()
            ' Where the current database files live (data = 0, log = 1)
            Dim targets As New Dictionary(Of Integer, String)()
            Using rd = Cmd(cn, "SELECT type, physical_name FROM sys.master_files WHERE database_id = DB_ID(@db) ORDER BY file_id",
                           New SqlParameter("@db", dbName)).ExecuteReader()
                While rd.Read()
                    Dim t = CInt(rd.GetByte(0))
                    If Not targets.ContainsKey(t) Then targets(t) = rd.GetString(1)
                End While
            End Using
            Dim exists = targets.Count > 0

            ' Logical files inside the backup, mapped to the current locations
            Dim moves As New List(Of String)()
            Dim ps As New List(Of SqlParameter) From {New SqlParameter("@db", dbName), New SqlParameter("@path", bakPath)}
            If exists Then
                Dim i = 0
                Using rd = Cmd(cn, "RESTORE FILELISTONLY FROM DISK = @path", New SqlParameter("@path", bakPath)).ExecuteReader()
                    Dim usedData = False, usedLog = False
                    While rd.Read()
                        Dim logical = CStr(rd("LogicalName"))
                        Dim isLog = CStr(rd("Type")) = "L"
                        Dim target = If(isLog, targets.GetValueOrDefault(1), targets.GetValueOrDefault(0))
                        If target Is Nothing Then Continue While
                        ' Extra files of the same type go next to the first one with their own name.
                        If (isLog AndAlso usedLog) OrElse (Not isLog AndAlso usedData) Then
                            target = Path.Combine(Path.GetDirectoryName(target), $"{dbName}_{logical}{If(isLog, ".ldf", ".ndf")}")
                        End If
                        If isLog Then usedLog = True Else usedData = True
                        moves.Add($"MOVE @l{i} TO @p{i}")
                        ps.Add(New SqlParameter($"@l{i}", logical))
                        ps.Add(New SqlParameter($"@p{i}", target))
                        i += 1
                    End While
                End Using
            End If

            If exists Then Cmd(cn, $"ALTER DATABASE {QuoteName(dbName)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE").ExecuteNonQuery()
            Try
                Dim sql = "RESTORE DATABASE @db FROM DISK = @path WITH REPLACE" &
                          If(moves.Count > 0, ", " & String.Join(", ", moves), "")
                Cmd(cn, sql, ps.ToArray()).ExecuteNonQuery()
            Finally
                Try
                    Cmd(cn, $"IF DB_ID(@db) IS NOT NULL ALTER DATABASE {QuoteName(dbName)} SET MULTI_USER",
                        New SqlParameter("@db", dbName)).ExecuteNonQuery()
                Catch
                    ' Reported by the restore error itself.
                End Try
            End Try
        End Using
        SqlConnection.ClearAllPools()
    End Sub

    ''' <summary>Turns "Operating system error 5" into advice the shop can act on.</summary>
    Public Function Explain(ex As Exception) As String
        Dim msg = ex.Message
        If msg.Contains("Operating system error 5") Then
            msg &= vbCrLf & vbCrLf & "SQL Server is not allowed to use that folder. Choose a folder on another drive " &
                   "(for example D:\POS-Backups) or a folder the app created, or copy the file there first."
        ElseIf msg.Contains("Operating system error 3") OrElse msg.Contains("Operating system error 2") Then
            msg &= vbCrLf & vbCrLf & "SQL Server cannot find that path. If SQL Server runs on another computer, the path must exist on that computer."
        End If
        Return msg
    End Function

End Module
