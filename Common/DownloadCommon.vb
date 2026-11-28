Imports System.IO
Imports System.Globalization
Imports System.Web.SessionState

Public NotInheritable Class DownloadCommon
    Private Sub New()
    End Sub

    Private Const BatchIdFormat As String = "MMddHHmmssfff"
    Private Const BatchSessionPrefix As String = "Download_"
    Private Const CreatedAtSuffix As String = "_CreatedAt"
    Private Const BatchLifetimeMinutes As Integer = 30

    Public Const DirectoryVirtualPath As String = "~/App_Data/Downloads"

    Public Shared Function CreateBatchId() As String
        Return DateTime.Now.ToString(BatchIdFormat, CultureInfo.InvariantCulture)
    End Function

    Public Shared Function IsValidBatchId(value As String) As Boolean
        Return Regex.IsMatch(If(value, ""), "\A[0-9]{" & BatchIdFormat.Length & "}\z")
    End Function

    Public Shared Function IsValidReportId(value As String) As Boolean
        Return Regex.IsMatch(If(value, ""), "\A[a-zA-Z0-9]{5}\z")
    End Function

    Public Shared Function GetSessionKey(batchId As String) As String
        Return BatchSessionPrefix & batchId
    End Function

    Public Shared Sub RegisterBatch(session As HttpSessionState, batchId As String, files As Dictionary(Of String, DownloadFileInfo))
        Dim key As String = GetSessionKey(batchId)
        session(key) = files
        session(key & CreatedAtSuffix) = DateTime.UtcNow
    End Sub

    Public Shared Sub RemoveBatch(session As HttpSessionState, batchId As String)
        Dim key As String = GetSessionKey(batchId)
        session.Remove(key)
        session.Remove(key & CreatedAtSuffix)
    End Sub

    Public Shared Sub RemoveExpiredBatches(session As HttpSessionState)
        Dim limit As DateTime = DateTime.UtcNow.AddMinutes(-BatchLifetimeMinutes)
        Dim expiredBatchIds As New List(Of String)

        For Each key As String In session.Keys
            If Not key.StartsWith(BatchSessionPrefix, StringComparison.Ordinal) OrElse
               Not key.EndsWith(CreatedAtSuffix, StringComparison.Ordinal) Then
                Continue For
            End If

            Dim batchId As String = key.Substring(BatchSessionPrefix.Length, key.Length - BatchSessionPrefix.Length - CreatedAtSuffix.Length)
            If Not IsValidBatchId(batchId) Then Continue For

            Dim createdAt As Object = session(key)
            If TypeOf createdAt Is DateTime AndAlso CDate(createdAt) <= limit Then
                expiredBatchIds.Add(batchId)
            End If
        Next

        For Each batchId As String In expiredBatchIds
            RemoveBatch(session, batchId)
        Next
    End Sub

    Public Shared Function GetCookieName(batchId As String, reportId As String) As String
        Return "download_" & batchId & "_" & reportId
    End Function

    Public Shared Function GetPhysicalName(userId As String, batchId As String, reportId As String, fileName As String) As String
        If Not Regex.IsMatch(If(userId, ""), "\A[a-zA-Z0-9_-]+\z") Then
            Throw New ArgumentException("ユーザーIDが不正です。")
        End If
        If Not IsValidBatchId(batchId) OrElse Not IsValidReportId(reportId) Then
            Throw New ArgumentException("バッチIDまたは処理IDが不正です。")
        End If

        Dim extension As String = Path.GetExtension(fileName)
        Select Case extension.ToLowerInvariant()
            Case ".csv", ".xlsm"
                Return $"{userId}_{batchId}_{reportId}{extension}"
            Case Else
                Throw New ArgumentException("拡張子が不正です。")
        End Select
    End Function

    Public Shared Sub DeleteFiles(paths As IEnumerable(Of String))
        For Each filePath In paths
            Try
                File.Delete(filePath)
            Catch ex As Exception
                Trace.TraceError(ex.ToString())
            End Try
        Next
    End Sub
End Class
