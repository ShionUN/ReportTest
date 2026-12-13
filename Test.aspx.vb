Imports System.IO
Imports System.Web.Script.Serialization
Imports WebT1.ReportDataSet
Imports WebT1.ReportDataSetTableAdapters

Public Class Test
    Inherits System.Web.UI.Page

    Private Const TestUserId As String = "user001"
    Private Const TestDepartment As String = "120"

    '帳票画面の初期化
    Protected Sub Page_Init(sender As Object, e As EventArgs) Handles Me.Init
        ' 新規表示時は帳票定義・条件定義・候補キャッシュを初期化
        If Not IsPostBack Then
            ' タイムアウト後の表示では帳票を初期化しない
            If Request.QueryString("timeout") = "1" Then
                ShowError("セッションの有効期限が切れました。再度メニューからアクセスしてください。")

                pnlActionBar.Visible = False
                pnlReportList.Visible = False
                Return
            End If

            Using ta As New ReportsTableAdapter()
                Session("Reports") = ta.GetData(TestDepartment)
            End Using

            Using ta As New ConditionsTableAdapter()
                Session("Conditions") = ta.GetData()
            End Using

            Session("Options") = New Dictionary(Of String, DataTable)

            Session("UserId") = TestUserId

        ElseIf Session("Reports") Is Nothing OrElse
                Session("Conditions") Is Nothing OrElse
                Session("Options") Is Nothing OrElse
                Session("UserId") Is Nothing Then
            Response.Redirect(Request.Url.AbsolutePath & "?timeout=1", True)

            Return
        End If

        ' Initで毎回同じ構成を生成し、ポストバック値の復元に間に合わせる。
        gvReports.DataSource = Session("Reports")
        gvReports.DataBind()
    End Sub

    ' 帳票ごとの抽出条件入力欄の生成
    Protected Sub gvReports_RowDataBound(sender As Object, e As GridViewRowEventArgs)
        If e.Row.RowType = DataControlRowType.Header Then
            e.Row.Cells(0).Attributes("aria-label") = "選択"
        End If

        If e.Row.RowType <> DataControlRowType.DataRow Then
            Return
        End If

        Dim drv As DataRowView = DirectCast(e.Row.DataItem, DataRowView)
        Dim report As ReportsRow = DirectCast(drv.Row, ReportsRow)

        ' 複数条件区分をdata属性に設定
        e.Row.Attributes("data-multiple") = report.複数条件区分.ToString()

        ' チェックボックスのアクセシビリティ対応
        Dim chk As CheckBox = DirectCast(e.Row.FindControl("chkSelect"), CheckBox)
        chk.InputAttributes("aria-label") = report.タイトル & "を選択"

        ' 抽出条件の配置先
        Dim ph As PlaceHolder = DirectCast(e.Row.FindControl("phConditions"), PlaceHolder)

        For Each condition As ConditionsRow In GetConditions(report)

            Dim controlId As String = "cond_" & condition.No.ToString()

            ' 条件項目
            Dim item As New Panel With {
                .CssClass = "condition-item"
            }

            ' ラベル
            Dim label As New Label With {
                .CssClass = "condition-label",
                .AssociatedControlID = controlId,
                .Text = Server.HtmlEncode(condition.項目名) &
                If(condition.必須区分 = 1, " <span class=""required"">*</span>", "")
            }

            item.Controls.Add(label)
            item.Controls.Add(CreateConditionControl(report, condition, controlId))
            ph.Controls.Add(item)
        Next
    End Sub

    ' 対象帳票の抽出条件定義を取得
    Private Function GetConditions(report As ReportsRow) As IEnumerable(Of ConditionsRow)
        Dim conditions As ConditionsDataTable = DirectCast(Session("Conditions"), ConditionsDataTable)
        Return conditions.Where(Function(c) c.処理ID = report.処理ID)
    End Function

    ' 抽出条件入力コントロールの生成
    Private Function CreateConditionControl(report As ReportsRow, condition As ConditionsRow, controlId As String) As WebControl
        Select Case condition.指定区分
            Case 1
                ' DDL候補値をSessionに保持し、DBへの再問い合わせを防ぐ
                Dim cache As Dictionary(Of String, DataTable) = DirectCast(Session("Options"), Dictionary(Of String, DataTable))
                Dim key As String = report.処理ID & "_" & condition.No.ToString()

                If Not cache.ContainsKey(key) Then
                    Using ta As New ReportsTableAdapter()
                        cache(key) = ta.GetDistinctValues(report, condition)
                    End Using
                End If

                Dim ddl As New DropDownList With {
                    .ID = controlId,
                    .DataSource = cache(key),
                    .DataTextField = "Text",
                    .DataValueField = "Value"
                }
                ddl.DataBind()

                Return ddl

            Case 2
                Dim tb As New TextBox With {
                    .ID = controlId,
                    .MaxLength = condition.桁数,
                    .TextMode = TextBoxMode.Phone
                }

                Return tb

            Case Else
                Throw New InvalidOperationException("未対応の入力タイプです: " & condition.指定区分.ToString())

        End Select
    End Function

    ' ダウンロード処理：全帳票生成後に個別ダウンロード
    Protected Sub btnDownload_Click(sender As Object, e As EventArgs)
        lblMessage.Text = String.Empty
        lblMessage.CssClass = "message"

        Try
            Dim errorMessage As String
            Dim selectedRows As New List(Of GridViewRow)

            For Each row As GridViewRow In gvReports.Rows
                Dim chk As CheckBox = DirectCast(row.FindControl("chkSelect"), CheckBox)
                If chk.Checked Then selectedRows.Add(row)
            Next

            If selectedRows.Count = 0 Then
                ShowError("ダウンロードする帳票を選択してください。")
                Return
            End If

            Dim reports As ReportsDataTable = DirectCast(Session("Reports"), ReportsDataTable)

            ' 送信前に全帳票の条件とファイル名を確認する
            Dim targets As New List(Of DownloadTarget)
            Dim usedNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            For Each row As GridViewRow In selectedRows
                Dim reportId As String = Convert.ToString(gvReports.DataKeys(row.RowIndex).Value)
                Dim report As ReportsRow = reports.FindBy処理ID(reportId)
                Dim conditionValues As New Dictionary(Of String, String)

                errorMessage = LoadConditionValues(row, report, conditionValues)
                If errorMessage IsNot Nothing Then
                    ShowError(errorMessage)
                    Return
                End If

                Dim fileName As String = GetDownloadFileName(report, conditionValues)
                If Not usedNames.Add(fileName) Then
                    ShowError("ファイル名が重複しています：" & fileName)
                    Return
                End If

                targets.Add(New DownloadTarget With {
                    .Report = report,
                    .ConditionValues = conditionValues,
                    .FileName = fileName
                })
            Next

            errorMessage = PrepareDownloads(targets, Convert.ToString(Session("UserId")))

            If errorMessage IsNot Nothing Then
                ShowError(errorMessage)
            End If

        Catch ex As Exception
            System.Diagnostics.Trace.TraceError(ex.ToString())
            ShowError("ダウンロード処理に失敗しました。")
        End Try
    End Sub

    ' 選択された帳票の抽出条件値を取得・検証
    Private Function LoadConditionValues(selectedRow As GridViewRow, report As ReportsRow, conditionValues As Dictionary(Of String, String)) As String
        For Each condition As ConditionsRow In GetConditions(report)
            Dim ctrl As Control = selectedRow.FindControl("cond_" & condition.No.ToString())
            Dim value As String

            If TypeOf ctrl Is DropDownList Then
                value = DirectCast(ctrl, DropDownList).SelectedValue
            ElseIf TypeOf ctrl Is TextBox Then
                value = DirectCast(ctrl, TextBox).Text.Trim()
            Else
                Throw New InvalidOperationException("抽出条件のコントロールが不正です。")
            End If

            Dim errorMessage As String = ValidateCondition(condition, value)
            If errorMessage IsNot Nothing Then
                ctrl.Focus()
                Return report.タイトル & "：" & errorMessage
            End If

            conditionValues(condition.項目名) = value
        Next

        Return Nothing
    End Function

    ' 抽出条件の入力値を検証
    Private Shared Function ValidateCondition(condition As ConditionsRow, value As String) As String
        ' 未入力の場合は必須区分をチェック
        If String.IsNullOrWhiteSpace(value) Then
            If condition.必須区分 = 1 Then
                Return condition.項目名 & "は必須です。"
            End If
            Return Nothing
        End If

        ' TextBoxは指定桁数以内の半角数字のみ許可する
        If condition.指定区分 = 2 Then
            If value.Length > condition.桁数 Then
                Return condition.項目名 & "は" &
                   condition.桁数.ToString() & "桁以内で入力してください。"
            End If

            If Not System.Text.RegularExpressions.Regex.IsMatch(value, "\A[0-9]+\z") Then
                Return condition.項目名 & "は半角数字で入力してください。"
            End If
        End If

        Return Nothing
    End Function

    ' ダウンロードファイル名を生成
    Private Function GetDownloadFileName(report As ReportsRow, conditionValues As Dictionary(Of String, String)) As String
        Dim parts As New List(Of String)

        For Each condition As ConditionsRow In GetConditions(report)
            Dim value As String = conditionValues(condition.項目名)
            If Not String.IsNullOrWhiteSpace(value) Then parts.Add(value)
        Next

        parts.Add(report.ファイル)

        Dim separator As String = If(report.複数条件区分 = "1", "_", "")
        Dim extension As String = If(report.EXCEL種類 = 0, ".csv", ".xlsm")

        Return String.Join(separator, parts) & extension
    End Function

    ' ダウンロード準備
    Private Function PrepareDownloads(targets As List(Of DownloadTarget), userId As String) As String
        DownloadCommon.RemoveExpiredBatches(Session)

        Dim batchId As String = DownloadCommon.CreateBatchId()
        Dim sessionKey As String = DownloadCommon.GetSessionKey(batchId)

        If Session(sessionKey) IsNot Nothing Then
            Return "時間をおいて再度実行してください。"
        End If

        Dim directoryPath As String = Server.MapPath(DownloadCommon.DirectoryVirtualPath)
        Dim files As New Dictionary(Of String, String)

        Try
            For Each target As DownloadTarget In targets
                Dim reportId As String = target.Report.処理ID
                Dim tempFileName As String = DownloadCommon.GetTempFileName(userId, batchId, reportId, target.FileName)
                Dim tempFilePath As String = Path.Combine(directoryPath, tempFileName)

                Using fs As New FileStream(tempFilePath, FileMode.CreateNew)
                    Dim errorMessage As String = CreateReportFile(target.Report, target.ConditionValues, fs)
                    If errorMessage IsNot Nothing Then Return errorMessage
                End Using

                files.Add(reportId, target.FileName)
            Next

            ' 全帳票の生成成功後にダウンロードを許可する
            DownloadCommon.RegisterBatch(Session, batchId, files)

            Dim serializer As New JavaScriptSerializer()
            Dim script As String = "startDownloads(" &
                serializer.Serialize(batchId) & "," &
                serializer.Serialize(targets.Select(Function(t) t.Report.処理ID).ToArray()) & ");"

            ClientScript.RegisterStartupScript(Me.GetType(), "startDownloads", script, True)
            Return Nothing

        Catch
            DownloadCommon.RemoveBatch(Session, batchId)
            Throw
        End Try
    End Function

    ' 帳票データの取得・ファイル生成
    Private Function CreateReportFile(report As ReportsRow, conditionValues As Dictionary(Of String, String), output As Stream) As String
        ' DBから帳票データを取得
        Dim dt As DataTable
        Using ta As New ReportsTableAdapter()
            dt = ta.GetReportData(report, conditionValues)
        End Using

        ' 0件チェック
        If dt.Rows.Count = 0 Then
            Return report.タイトル & "：該当データがありません。"
        End If

        ' CSV／Excel生成
        If report.EXCEL種類 = 0 Then
            CsvCommon.CreateCsv(dt, output)
        Else
            Dim templatePath As String = Server.MapPath("~/App_Data/ExcelTemplates/ABC" & report.処理ID & ".xlsm")
            ExcelCommon.CreateExcel(templatePath, dt, output)
        End If

        Return Nothing
    End Function

    ' エラーメッセージ表示
    Private Sub ShowError(message As String)
        lblMessage.CssClass = "message error"
        lblMessage.Text = Server.HtmlEncode(message)
    End Sub

    ' ストアド実行ボタン
    Protected Sub btnExecProc_Click(sender As Object, e As EventArgs)

    End Sub

    ' ダウンロード対象（画面内でのみ使用）
    Private Class DownloadTarget
        Public Property Report As ReportsRow
        Public Property ConditionValues As Dictionary(Of String, String)
        Public Property FileName As String
    End Class

End Class
