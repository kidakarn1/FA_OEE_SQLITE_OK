Imports System.Diagnostics
Imports System.IO
Imports System.Threading
Imports System.Windows.Forms

' Opt-in, best-effort diagnostics. Never include staff numbers, URLs or SQL text.
Friend NotInheritable Class CloseLotNgDiagnostic
    Private Shared ReadOnly enabledValue As Boolean = String.Equals(
        Environment.GetEnvironmentVariable("FA_CLOSELOT_NG_DIAG"), "1", StringComparison.Ordinal)
    Private Shared ReadOnly requestId As New AsyncLocal(Of String)()
    Private Shared ReadOnly writeLock As New Object()

    Private Sub New()
    End Sub

    Public Shared ReadOnly Property Enabled As Boolean
        Get
            Return enabledValue
        End Get
    End Property

    Public Shared Function StartRequest() As Long
        If Not Enabled Then Return 0
        requestId.Value = Guid.NewGuid().ToString("N")
        Return Stopwatch.GetTimestamp()
    End Function

    Public Shared Sub EndRequest()
        If Enabled Then requestId.Value = Nothing
    End Sub

    Public Shared Function StartStage() As Long
        If Not Enabled Then Return 0
        Return Stopwatch.GetTimestamp()
    End Function

    Public Shared Function Clean(value As Object, Optional maxLength As Integer = 80) As String
        If value Is Nothing Then Return ""
        Dim result As String = Convert.ToString(value)
        If result Is Nothing Then Return ""
        result = result.Replace(vbCr, " ").Replace(vbLf, " ").Replace("|", "/")
        If result.Length > maxLength Then result = result.Substring(0, maxLength)
        Return result
    End Function

    Public Shared Function ErrorInfo(ex As Exception) As String
        If ex Is Nothing Then Return ""
        ' Exception.Message may contain a connection string or SQL payload.
        Dim category As String = "redacted"
        If TypeOf ex Is TimeoutException Then category = "timeout"
        If TypeOf ex Is System.Data.SqlClient.SqlException Then
            Dim sqlError = DirectCast(ex, System.Data.SqlClient.SqlException)
            category = "sql_error_" & sqlError.Number.ToString()
        End If
        If TypeOf ex Is System.Data.SQLite.SQLiteException Then
            category = "sqlite_error_" & DirectCast(ex, System.Data.SQLite.SQLiteException).ResultCode.ToString()
        End If
        ' Use a fixed safe summary; the raw message can contain SQL text or credentials.
        Return "ErrorType=" & ex.GetType().Name & " ErrorCode=" & category &
            " SafeMessage=" & If(category = "timeout", "Operation timed out", "Exception details redacted")
    End Function

    Public Shared Sub Mark(stage As String, startedAt As Long, Optional details As Func(Of String) = Nothing,
                           Optional form As Form = Nothing, Optional failure As Exception = Nothing)
        If Not Enabled Then Return
        Try
            Dim elapsed As Double = 0
            If startedAt <> 0 Then
                elapsed = (Stopwatch.GetTimestamp() - startedAt) * 1000.0R / Stopwatch.Frequency
            End If
            Dim uiThread As String = "unknown"
            Dim uiEnabled As String = "unknown"
            If form IsNot Nothing AndAlso Not form.IsDisposed AndAlso form.IsHandleCreated Then
                uiThread = If(form.InvokeRequired, "0", "1")
                If Not form.InvokeRequired Then uiEnabled = If(form.Enabled, "1", "0")
            End If
            Dim extra As String = If(details Is Nothing, "", Clean(details(), 500))
            Dim line As String = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") &
                " | Request=" & If(requestId.Value, "none") &
                " | Stage=" & Clean(stage) &
                " | ElapsedMs=" & elapsed.ToString("F0", Globalization.CultureInfo.InvariantCulture) &
                " | ThreadId=" & Thread.CurrentThread.ManagedThreadId.ToString() &
                " | IsUIThread=" & uiThread & " | UIEnabled=" & uiEnabled &
                " | " & extra & " | " & ErrorInfo(failure) & Environment.NewLine
            Dim directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TBK FA System")
            SyncLock writeLock
                Directory.CreateDirectory(directory)
                File.AppendAllText(Path.Combine(directory, "close-lot-ng-diagnostic.log"), line)
            End SyncLock
        Catch
            ' Diagnostics must never interrupt production or printing.
        End Try
    End Sub

    Public Shared Function ShouldLogRetry(retryCount As Integer) As Boolean
        Return retryCount = 1 OrElse retryCount = 10 OrElse retryCount = 30 OrElse
            retryCount = 60 OrElse retryCount = 120 OrElse
            (retryCount > 120 AndAlso retryCount Mod 60 = 0)
    End Function

    Public Shared Sub Heartbeat(form As Form, stage As String)
        If Not Enabled Then Return
        Try
            If form Is Nothing OrElse form.IsDisposed OrElse Not form.IsHandleCreated Then Return
            Mark("UI_HEARTBEAT_POST", 0, Function() "At=" & stage, form)
            form.BeginInvoke(New MethodInvoker(Sub() Mark("UI_HEARTBEAT_EXEC", 0, Function() "At=" & stage, form)))
        Catch
        End Try
    End Sub
End Class
