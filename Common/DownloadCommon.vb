Imports System.IO
Imports System.Globalization

Public NotInheritable Class DownloadCommon
    Private Sub New()
    End Sub

    Private Const BatchIdFormat As String = "MMddHHmmssfff"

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

    Public Shared Sub RegisterBatch(session As HttpSessionState, batchId As String, files As Dictionary(Of String, String))
        session("DownloadBatchId") = batchId
        session("DownloadFiles") = files
    End Sub

    Public Shared Sub RemoveBatch(session As HttpSessionState, batchId As String)
        If Convert.ToString(session("DownloadBatchId")) = batchId Then
            session.Remove("DownloadBatchId")
            session.Remove("DownloadFiles")
        End If
    End Sub

    Public Shared Function GetCookieName(batchId As String, reportId As String) As String
        Return "download_" & batchId & "_" & reportId
    End Function

    Public Shared Function GetTempFileName(userId As String, batchId As String, reportId As String, fileName As String) As String
        If Not Regex.IsMatch(If(userId, ""), "\A[a-zA-Z0-9_-]+\z") Then
            Throw New ArgumentException("ユーザーIDが不正です。")
        End If
        If Not IsValidBatchId(batchId) OrElse Not IsValidReportId(reportId) Then
            Throw New ArgumentException("バッチIDまたは処理IDが不正です。")
        End If

        Dim extension As String = Path.GetExtension(fileName)
        Select Case extension.ToLowerInvariant()
            Case ".csv", ".xlsm"
                Return userId & "_" & batchId & "_" & reportId & extension
            Case Else
                Throw New ArgumentException("拡張子が不正です。")
        End Select
    End Function
End Class
