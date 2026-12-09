Imports System.IO
Imports System.Web.Script.Serialization
Imports WebT1.ReportDataSet
Imports WebT1.ReportDataSetTableAdapters

Public Class Test
    Inherits System.Web.UI.Page

    Private Const TestUserId As String = "user001"
    Private Const TestDepartment As String = "120"

    Private ReadOnly Repository As New ReportRepository()

    Protected Sub Page_Init(sender As Object, e As EventArgs) Handles Me.Init
        ' タイムアウト後の表示では帳票を初期化しない
        If Request.QueryString("timeout") = "1" Then
            Return
        End If

        ' 新規表示時は帳票定義・条件定義・候補キャッシュを初期化
        If Not IsPostBack Then
            Using ta As New ReportsTableAdapter()
                Session("Reports") = ta.GetData(TestDepartment)
            End Using

            Using ta As New ConditionsTableAdapter()
                Session("Conditions") = ta.GetData()
            End Using

            Session("Options") = New Dictionary(Of String, List(Of String))

        ElseIf (Session("Reports") Is Nothing OrElse
                Session("Conditions") Is Nothing OrElse
                Session("Options") Is Nothing) Then
            Response.Redirect(Request.Url.AbsolutePath & "?timeout=1", True)

            Return
        End If

        ' Initで毎回同じ構成を生成し、ポストバック値の復元に間に合わせる。
        gvReports.DataSource = Session("Reports")
        gvReports.DataBind()
    End Sub

    Protected Sub Page_Load(ByVal sender As Object, ByVal e As System.EventArgs) Handles Me.Load
        If Not IsPostBack AndAlso Request.QueryString("timeout") = "1" Then
            lblMessage.CssClass = "message error"
            lblMessage.Text = "セッションの有効期限が切れました。再度メニューからアクセスしてください。"

            pnlActionBar.Visible = False
            pnlReportList.Visible = False

            Return
        End If
    End Sub

    Protected Sub gvReports_RowDataBound(sender As Object, e As GridViewRowEventArgs)
        If e.Row.RowType = DataControlRowType.Header Then
            e.Row.Cells(0).Attributes("aria-label") = "選択"
        End If

        If e.Row.RowType <> DataControlRowType.DataRow Then
            Return
        End If

        ' 対象帳票

        Dim rowView As DataRowView = DirectCast(e.Row.DataItem, DataRowView)
        Dim report As ReportsRow = DirectCast(rowView.Row, ReportsRow)

        ' 複数条件区分をdata属性に設定
        e.Row.Attributes("data-multiple") = report.複数条件区分.ToString()

        ' チェックボックスのアクセシビリティ対応
        Dim chk As CheckBox = DirectCast(e.Row.FindControl("chkSelect"), CheckBox)
        chk.InputAttributes("aria-label") = report.タイトル & "を選択"

        ' 抽出条件の配置先
        Dim ph As PlaceHolder = DirectCast(e.Row.FindControl("phConditions"), PlaceHolder)

        Dim wrapper As New Panel With {
            .CssClass = "condition-list"
        }

        For Each def In GetConditions(report)

            Dim controlId As String = "cond_" & def.No.ToString()
            Dim inputControl As WebControl = CreateConditionControl(report, def, controlId)

            ' 条件項目
            Dim item As New Panel With {
                .CssClass = "condition-item"
            }

            ' ラベル
            Dim caption As New Label With {
                .CssClass = "condition-label",
                .AssociatedControlID = controlId,
                .Text = Server.HtmlEncode(def.項目名) &
                If(def.必須区分 = 1, " <span class=""required"">*</span>", "")
            }

            item.Controls.Add(caption)
            item.Controls.Add(inputControl)

            wrapper.Controls.Add(item)

        Next

        ph.Controls.Add(wrapper)
    End Sub

    Private Function GetConditions(report As ReportsRow) As List(Of ConditionsRow)
        Dim result As New List(Of ConditionsRow)

        If report.複数条件区分 = "0" Then
            Dim dt As New ConditionsDataTable()
            Dim def As ConditionsRow = dt.NewConditionsRow()

            def.処理ID = report.処理ID
            def.No = 1
            def.項目名 = "基準日"
            def.指定区分 = 1
            def.必須区分 = 1
            def.表示順 = 2
            def.桁数 = 0

            result.Add(def)

        Else
            Dim conditions As ConditionsDataTable =
                DirectCast(Session("Conditions"), ConditionsDataTable)

            For Each def As ConditionsRow In conditions
                If def.処理ID = report.処理ID Then
                    result.Add(def)
                End If
            Next

        End If

        Return result
    End Function

    Private Function CreateConditionControl(report As ReportsRow, def As ConditionsRow, controlId As String) As WebControl
        Select Case def.指定区分
            Case 1
                ' DropDownList
                Dim ddl As New DropDownList With {
                    .ID = controlId
                }

                ' DDL候補値をSessionに保持し、DBへの再問い合わせを防ぐ
                Dim cache As Dictionary(Of String, List(Of String)) =
                    DirectCast(Session("Options"), Dictionary(Of String, List(Of String)))

                Dim key As String = report.処理ID & "_" & def.No.ToString()

                If Not cache.ContainsKey(key) Then
                    cache(key) = Repository.GetDistinctValues(report, def)
                End If

                ' DDL候補値を設定する（基準日は表示形式のみ変更）
                For Each value As String In cache(key)
                    Dim text As String = value

                    If def.項目名 = "基準日" AndAlso value.Length = 8 Then
                        text = value.Insert(6, "/").Insert(4, "/")
                    End If

                    ddl.Items.Add(New ListItem(text, value))
                Next

                Return ddl

            Case 2
                ' TextBox
                Dim tb As New TextBox With {
                    .ID = controlId,
                    .MaxLength = def.桁数,
                    .TextMode = TextBoxMode.Phone
                }

                Return tb

            Case Else
                Throw New InvalidOperationException("未対応の入力タイプです: " & def.指定区分.ToString())

        End Select
    End Function

    ' ダウンロード処理：全帳票生成後に個別ダウンロード
    Protected Sub btnDownload_Click(sender As Object, e As EventArgs)
        lblMessage.Text = String.Empty
        lblMessage.CssClass = "message"

        Dim selectedRows As New List(Of GridViewRow)

        For Each row As GridViewRow In gvReports.Rows
            Dim chk = DirectCast(row.FindControl("chkSelect"), CheckBox)
            If chk.Checked Then selectedRows.Add(row)
        Next

        If selectedRows.Count = 0 Then
            ShowDownloadError("ダウンロードする帳票を選択してください。")
            Return
        End If

        Try
            Dim reports As ReportsDataTable =
                DirectCast(Session("Reports"), ReportsDataTable)

            ' 送信前に全帳票の条件とファイル名を確認する
            Dim targets As New List(Of DownloadTarget)
            Dim usedNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            For Each row As GridViewRow In selectedRows
                Dim reportId As String = Convert.ToString(gvReports.DataKeys(row.RowIndex).Value)
                Dim report As ReportsRow = reports.FindBy処理ID(reportId)
                Dim conditions = GetSelectedConditions(row, report)

                If conditions Is Nothing Then Return

                Dim fileName As String = GetDownloadFileName(report, conditions)
                If Not usedNames.Add(fileName) Then
                    ShowDownloadError("ファイル名が重複しています：" & fileName)
                    Return
                End If

                targets.Add(New DownloadTarget With {
                    .Report = report,
                    .Conditions = conditions,
                    .FileName = fileName
                })
            Next

            PrepareDownloads(targets, TestUserId) ' テスト用。本番では認証済みユーザーIDを渡す

        Catch ex As Exception
            System.Diagnostics.Trace.TraceError(ex.ToString())
            ShowDownloadError("帳票の作成に失敗しました。")
        End Try
    End Sub

    Private Function GetSelectedConditions(selectedRow As GridViewRow, report As ReportsRow) As Dictionary(Of String, String)
        Dim conditions As New Dictionary(Of String, String)

        For Each def In GetConditions(report)

            Dim ctrl As Control = selectedRow.FindControl("cond_" & def.No.ToString())

            Dim value As String = ""

            If ctrl Is Nothing Then
                Throw New InvalidOperationException("抽出条件のコントロールが見つかりません。")
            End If

            If TypeOf ctrl Is DropDownList Then
                value = CType(ctrl, DropDownList).SelectedValue
            ElseIf TypeOf ctrl Is TextBox Then
                value = CType(ctrl, TextBox).Text.Trim()
            End If

            Dim errorMessage As String = ValidateCondition(def, value)

            If errorMessage IsNot Nothing Then
                ShowDownloadError(report.タイトル & "：" & errorMessage)
                ctrl.Focus()
                Return Nothing
            End If

            conditions(def.項目名) = value
        Next

        Return conditions
    End Function

    Private Shared Function ValidateCondition(def As ConditionsRow, value As String) As String
        ' 必須チェック
        If def.必須区分 = 1 AndAlso String.IsNullOrWhiteSpace(value) Then
            Return def.項目名 & "は必須です。"
        End If

        ' 未入力の任意項目はチェック不要
        If String.IsNullOrEmpty(value) Then
            Return Nothing
        End If

        ' TextBoxのみチェック
        If def.指定区分 = 2 Then
            ' 最大桁数チェック
            If value.Length > def.桁数 Then
                Return def.項目名 & "は" &
                   def.桁数.ToString() & "桁以内で入力してください。"
            End If

            ' 半角数字のみ許可
            If Not System.Text.RegularExpressions.Regex.IsMatch(value, "\A[0-9]+\z") Then

                Return def.項目名 & "は半角数字で入力してください。"
            End If
        End If

        Return Nothing
    End Function

    Private Function GetDownloadFileName(report As ReportsRow, conditions As Dictionary(Of String, String)) As String
        Dim parts As New List(Of String)

        For Each def In GetConditions(report)
            Dim value As String = Nothing

            If conditions.TryGetValue(def.項目名, value) AndAlso
                Not String.IsNullOrWhiteSpace(value) Then
                parts.Add(value)
            End If
        Next

        parts.Add(report.ファイル)

        Dim separator As String = If(report.複数条件区分 = "1", "_", "")

        Return String.Join(separator, parts) & If(report.EXCEL種類 = 0, ".csv", ".xlsm")
    End Function

    Private Sub PrepareDownloads(targets As List(Of DownloadTarget), userId As String)
        DownloadCommon.RemoveExpiredBatches(Session)

        Dim batchId As String = DownloadCommon.CreateBatchId()
        Dim sessionKey As String = DownloadCommon.GetSessionKey(batchId)

        If Session(sessionKey) IsNot Nothing Then
            ShowDownloadError("時間をおいて再度実行してください。")
            Return
        End If

        Dim directoryPath As String = Server.MapPath(DownloadCommon.DirectoryVirtualPath)
        Dim files As New Dictionary(Of String, DownloadFileInfo)
        Dim reportIds As New List(Of String)
        Dim createdPaths As New List(Of String)
        Dim prepared As Boolean = False

        Try
            For Each target In targets
                Dim reportId As String = target.Report.処理ID
                Dim physicalName As String = DownloadCommon.GetPhysicalName(userId, batchId, reportId, target.FileName)
                Dim filePath As String = Path.Combine(directoryPath, physicalName)

                Using fs As New FileStream(filePath, FileMode.CreateNew)
                    createdPaths.Add(filePath)

                    If Not CreateReportFile(target.Report, target.Conditions, fs) Then Return
                End Using

                files.Add(reportId, New DownloadFileInfo With {
                    .PhysicalName = physicalName,
                    .FileName = target.FileName
                })
                reportIds.Add(reportId)
            Next

            DownloadCommon.RegisterBatch(Session, batchId, files)
            Dim serializer As New JavaScriptSerializer()
            Dim script As String = "startDownloads(" & serializer.Serialize(batchId) & "," & serializer.Serialize(reportIds) & ");"
            ClientScript.RegisterStartupScript(Me.GetType(), "startDownloads", script, True)
            prepared = True
        Finally
            If Not prepared Then
                DownloadCommon.RemoveBatch(Session, batchId)
                DownloadCommon.DeleteFiles(createdPaths)
            End If
        End Try
    End Sub

    Private Function CreateReportFile(report As ReportsRow, conditions As Dictionary(Of String, String), output As Stream) As Boolean

        ' DBから帳票データを取得
        Dim dt As DataTable = Repository.GetReportData(report, conditions)

        ' 0件チェック
        If dt.Rows.Count = 0 Then
            ShowDownloadError(report.タイトル & "：該当データがありません。")
            Return False
        End If

        ' CSV／Excel生成
        If report.EXCEL種類 = 0 Then
            CsvCommon.CreateCsv(dt, output)
        Else
            Dim templatePath As String = GetTemplatePath(report)
            ExcelCommon.CreateExcel(templatePath, dt, output)
        End If

        Return True
    End Function

    Private Function GetTemplatePath(report As ReportsRow) As String
        If report.EXCEL種類 = 0 Then
            Throw New InvalidOperationException("CSV帳票にテンプレートはありません。")
        End If

        Dim extension As String = If(report.EXCEL種類 = 0, ".csv", ".xlsm")
        Dim templateName As String = "ABC" & report.処理ID & extension
        Dim templatePath As String = Server.MapPath("~/App_Data/ExcelTemplates/" & templateName)

        If Not File.Exists(templatePath) Then
            Throw New FileNotFoundException("Excelテンプレートが見つかりません。", templatePath)
        End If

        Return templatePath
    End Function

    Private Sub ShowDownloadError(message As String)
        lblMessage.CssClass = "message error"
        lblMessage.Text = Server.HtmlEncode(message)
    End Sub

    Protected Sub btnExecProc_Click(sender As Object, e As EventArgs)

    End Sub

    ' ダウンロード対象（画面内でのみ使用）
    Private Class DownloadTarget
        Public Property Report As ReportsRow
        Public Property Conditions As Dictionary(Of String, String)
        Public Property FileName As String
    End Class

End Class
