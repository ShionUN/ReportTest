Imports System.IO

Public Class Download
    Implements IHttpHandler
    Implements IReadOnlySessionState

    Public Sub ProcessRequest(context As HttpContext) _
        Implements IHttpHandler.ProcessRequest

        Dim request As HttpRequest = context.Request
        Dim response As HttpResponse = context.Response

        Dim batchId As String = request.QueryString("batch")
        Dim reportId As String = request.QueryString("report")

        ' パラメータチェック
        If Not DownloadCommon.IsValidBatchId(batchId) OrElse
           Not DownloadCommon.IsValidReportId(reportId) Then

            response.StatusCode = 400
            Return
        End If

        ' キャッシュを無効化
        response.Cache.SetCacheability(HttpCacheability.NoCache)
        response.Cache.SetNoStore()

        ' Sessionからダウンロード情報を取得
        Dim files As Dictionary(Of String, String) = TryCast(context.Session("DownloadFiles"), Dictionary(Of String, String))
        Dim fileName As String = Nothing

        ' ダウンロード権限チェック
        If batchId <> Convert.ToString(context.Session("DownloadBatchId")) OrElse
            files Is Nothing OrElse
            Not files.TryGetValue(reportId, fileName) Then

            SetDownloadError(context, batchId, reportId, 403)
            Return
        End If

        Dim userId As String = Convert.ToString(context.Session("UserId"))
        Dim tempFileName As String = DownloadCommon.GetTempFileName(userId, batchId, reportId, fileName)

        ' 一時ファイルのパスを取得
        Dim filePath As String = Path.Combine(context.Server.MapPath(DownloadCommon.DirectoryVirtualPath), tempFileName)

        ' ファイル存在チェック
        If Not File.Exists(filePath) Then
            SetDownloadError(context, batchId, reportId, 404)
            Return
        End If

        ' ダウンロードレスポンスの設定
        response.Clear()
        response.BufferOutput = False

        response.ContentType = MimeMapping.GetMimeMapping(fileName)

        response.AddHeader("Content-Disposition", "attachment; filename*=UTF-8''" & Uri.EscapeDataString(fileName))
        response.AddHeader("Content-Length", New FileInfo(filePath).Length.ToString())

        ' ダウンロード開始通知
        SetDownloadCookie(context, batchId, reportId, "ready")

        ' ファイル送信
        response.TransmitFile(filePath)

        context.ApplicationInstance.CompleteRequest()
    End Sub

    Private Sub SetDownloadError(context As HttpContext, batchId As String, reportId As String, statusCode As Integer)
        context.Response.StatusCode = statusCode
        context.Response.TrySkipIisCustomErrors = True
        SetDownloadCookie(context, batchId, reportId, "error")
    End Sub

    ' ダウンロード状態通知用Cookie
    Private Sub SetDownloadCookie(context As HttpContext, batchId As String, reportId As String, value As String)
        Dim cookie As New HttpCookie(DownloadCommon.GetCookieName(batchId, reportId), value) With {
            .Path = "/",
            .HttpOnly = False,
            .Secure = context.Request.IsSecureConnection,
            .Expires = DateTime.Now.AddMinutes(5)
        }

        context.Response.Cookies.Add(cookie)
    End Sub

    Public ReadOnly Property IsReusable As Boolean _
        Implements IHttpHandler.IsReusable

        Get
            Return False
        End Get
    End Property
End Class
