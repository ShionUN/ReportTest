Imports System.IO
Imports System.Web.Script.Serialization

Public Class Test
    Inherits System.Web.UI.Page

    Private Const TestUserId As String = "user001"
    Private Const TestDepartment As String = "120"
    Private Const OptionsSessionKey As String = "ReportOptions"
    Private Const ReportsSessionKey As String = "Reports"
    Private Const ConditionsSessionKey As String = "ReportConditions"
    Private Const ActiveSessionKey As String = "ReportPageActive"

    Private _repository As ReportRepository

    Private ReadOnly Property Repository As ReportRepository
        Get
            If _repository Is Nothing Then
                _repository = New ReportRepository()
            End If

            Return _repository
        End Get
    End Property

    Private ReadOnly Property Reports As List(Of ReportDef)
        Get
            Return DirectCast(Session(ReportsSessionKey), List(Of ReportDef))
        End Get
    End Property

    Private ReadOnly Property ConditionDefinitions As List(Of ConditionDef)
        Get
            Return DirectCast(Session(ConditionsSessionKey), List(Of ConditionDef))
        End Get
    End Property

    Protected Sub Page_Init(sender As Object, e As EventArgs) Handles Me.Init
        ' タイムアウト後の表示では帳票を初期化しない
        If Request.QueryString("timeout") = "1" Then
            Return
        End If

        ' PostBack時にSessionが失われていたら処理しない
        If IsPostBack AndAlso (Session(ActiveSessionKey) Is Nothing OrElse
                               Session(ReportsSessionKey) Is Nothing OrElse
                               Session(ConditionsSessionKey) Is Nothing OrElse
                               Session(OptionsSessionKey) Is Nothing) Then

            Response.Redirect(Request.Url.AbsolutePath & "?timeout=1", True)
            Return
        End If

        ' 新規表示時は帳票定義・条件定義・候補キャッシュを初期化
        If Not IsPostBack Then
            Session.Remove(ActiveSessionKey)
            Session(ReportsSessionKey) = Repository.GetReports(TestDepartment)
            Session(ConditionsSessionKey) = Repository.GetConditionDefinitions()
            Session(OptionsSessionKey) = New Dictionary(Of String, List(Of String))
            Session(ActiveSessionKey) = True
        End If

        ' Initで毎回同じ構成を生成し、ポストバック値の復元に間に合わせる。
        Dim dt As New DataTable()
        dt.Columns.Add("処理ID", GetType(String))
        dt.Columns.Add("タイトル", GetType(String))
        dt.Columns.Add("ファイル", GetType(String))

        For Each report In Reports.Where(Function(r) Not r.Discontinued).OrderBy(Function(r) r.OrderNo)
            dt.Rows.Add(report.Id, report.Title, report.FileName & report.GetExtension())
        Next

        gvReports.DataSource = dt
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

    ' ダウンロード処理：全帳票生成後に個別ダウンロード
    Protected Sub btnDownload_Click(sender As Object, e As EventArgs)
        lblMessage.Text = String.Empty
        lblMessage.CssClass = "message"

        Dim selectedRows = GetSelectedRows()

        If selectedRows.Count = 0 Then
            ShowDownloadError("ダウンロードする帳票を選択してください。")
            Return
        End If

        Try
            ' 送信前に全帳票の条件とファイル名を確認する
            Dim targets As New List(Of DownloadTarget)
            Dim usedNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            For Each row As GridViewRow In selectedRows
                Dim reportId As String = Convert.ToString(gvReports.DataKeys(row.RowIndex).Value)
                Dim report = Reports.First(Function(r) r.Id = reportId)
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

    ' ダウンロード対象（画面内でのみ使用）
    Private Class DownloadTarget
        Public Property Report As ReportDef
        Public Property Conditions As Dictionary(Of String, String)
        Public Property FileName As String
    End Class

    Private Function GetSelectedRows() As List(Of GridViewRow)
        Dim rows As New List(Of GridViewRow)

        For Each row As GridViewRow In gvReports.Rows
            Dim chk = TryCast(row.FindControl("chkSelect"), CheckBox)
            If chk IsNot Nothing AndAlso chk.Checked Then rows.Add(row)
        Next

        Return rows
    End Function

    Protected Sub gvReports_RowDataBound(sender As Object, e As GridViewRowEventArgs)
        If e.Row.RowType = DataControlRowType.Header Then
            e.Row.Cells(0).Attributes("aria-label") = "選択"
        End If

        If e.Row.RowType <> DataControlRowType.DataRow Then
            Return
        End If

        ' 対象帳票
        Dim reportId As String = Convert.ToString(DataBinder.Eval(e.Row.DataItem, "処理ID"))
        Dim report = Reports.First(Function(r) r.Id = reportId)

        ' チェックボックスのアクセシビリティ対応
        Dim chk = CType(e.Row.FindControl("chkSelect"), CheckBox)
        chk.InputAttributes("aria-label") = report.Title & "を選択"

        ' 抽出条件の配置先
        Dim ph = CType(e.Row.FindControl("phConditions"), PlaceHolder)

        Dim wrapper As New Panel With {
            .CssClass = "condition-list"
        }

        For Each def In GetConditions(report)

            Dim controlId As String = GetConditionControlId(def)
            Dim inputControl As WebControl = CreateConditionControl(report, def, controlId)

            ' 条件項目
            Dim item As New Panel With {
                .CssClass = "condition-item"
            }

            ' ラベル
            Dim caption As New Label With {
                .CssClass = "condition-label",
                .AssociatedControlID = controlId,
                .Text = Server.HtmlEncode(def.FieldName) &
                If(def.Required, " <span class=""required"">*</span>", "")
            }

            item.Controls.Add(caption)
            item.Controls.Add(inputControl)

            wrapper.Controls.Add(item)

        Next

        ph.Controls.Add(wrapper)
    End Sub

    Private Function CreateConditionControl(report As ReportDef, def As ConditionDef, controlId As String) As WebControl
        Select Case def.InputType
            Case 1
                ' DropDownList
                Dim ddl As New DropDownList With {
                    .ID = controlId,
                    .ClientIDMode = ClientIDMode.AutoID
                }

                For Each value As String In GetCachedDistinctValues(report, def)
                    ddl.Items.Add(New ListItem(FormatOption(def.FieldName, value), value))
                Next

                Return ddl
            Case 2
                ' TextBox
                Dim tb As New TextBox With {
                    .ID = controlId,
                    .ClientIDMode = ClientIDMode.AutoID,
                    .MaxLength = def.Length,
                    .TextMode = TextBoxMode.Phone
                }

                Return tb

            Case Else
                Throw New InvalidOperationException("未対応の入力タイプです: " & def.InputType.ToString())
        End Select
    End Function

    Private Shared Function GetConditionControlId(def As ConditionDef) As String
        Return "cond_" & def.No.ToString()
    End Function

    Private Function GetConditions(report As ReportDef) As List(Of ConditionDef)
        If Not report.Multiple Then

            Return New List(Of ConditionDef) From {
            New ConditionDef With {
                .ReportId = report.Id,
                .No = 1,
                .FieldName = "基準日",
                .InputType = 1,
                .Required = True,
                .SortDirection = 2,
                .Length = 0
            }
        }

        End If

        Return ConditionDefinitions.
            Where(Function(c) c.ReportId = report.Id).
            OrderBy(Function(c) c.No).
            ToList()
    End Function

    Private Shared Function FormatOption(fieldName As String, value As String) As String
        If fieldName = "基準日" AndAlso value.Length = 8 Then
            Return value.Substring(0, 4) & "/" & value.Substring(4, 2) & "/" & value.Substring(6, 2)
        End If
        Return value
    End Function

    Private Shared Function FindChild(parent As Control, id As String) As Control
        For Each child As Control In parent.Controls
            If child.ID = id Then Return child
            Dim found = FindChild(child, id)
            If found IsNot Nothing Then Return found
        Next
        Return Nothing
    End Function

    Private Function GetTemplatePath(report As ReportDef) As String
        If Not report.ExcelType.HasValue Then
            Throw New InvalidOperationException("CSV帳票にテンプレートはありません。")
        End If

        If Not report.ViewName.StartsWith("VW_", StringComparison.OrdinalIgnoreCase) Then
            Throw New InvalidOperationException("ビュー名の形式が不正です。")
        End If

        Dim extension As String = report.GetExtension()

        Dim templateName As String = report.ViewName.Substring(3) & extension
        Dim templatePath As String = Server.MapPath("~/App_Data/ExcelTemplates/" & templateName)

        If Not File.Exists(templatePath) Then
            Throw New FileNotFoundException("Excelテンプレートが見つかりません。", templatePath)
        End If

        Return templatePath
    End Function

    Private Function GetDownloadFileName(report As ReportDef, conditions As Dictionary(Of String, String)) As String
        Dim parts As New List(Of String)

        For Each def In GetConditions(report)
            Dim value As String = Nothing

            If conditions.TryGetValue(def.FieldName, value) AndAlso
                Not String.IsNullOrWhiteSpace(value) Then
                parts.Add(value)
            End If
        Next

        parts.Add(report.FileName)

        Dim separator As String = If(report.Multiple, "_", "")

        Return String.Join(separator, parts) & report.GetExtension()
    End Function

    Private Shared Function ValidateCondition(def As ConditionDef, value As String) As String
        ' 必須チェック
        If def.Required AndAlso String.IsNullOrWhiteSpace(value) Then
            Return def.FieldName & "は必須です。"
        End If

        ' 未入力の任意項目はチェック不要
        If String.IsNullOrEmpty(value) Then
            Return Nothing
        End If

        ' TextBoxのみチェック
        If def.InputType = 2 Then
            ' 最大桁数チェック
            If value.Length > def.Length Then
                Return def.FieldName & "は" &
                   def.Length.ToString() & "桁以内で入力してください。"
            End If

            ' 半角数字のみ許可
            If Not System.Text.RegularExpressions.Regex.IsMatch(value, "\A[0-9]+\z") Then

                Return def.FieldName & "は半角数字で入力してください。"
            End If
        End If

        Return Nothing
    End Function

    Private Function GetCachedDistinctValues(report As ReportDef, def As ConditionDef) As List(Of String)
        Dim cache = TryCast(Session(OptionsSessionKey), Dictionary(Of String, List(Of String)))

        If cache Is Nothing Then
            cache = New Dictionary(Of String, List(Of String))
            Session(OptionsSessionKey) = cache
        End If

        Dim key As String = report.Id & "_" & def.No

        If Not cache.ContainsKey(key) Then
            cache(key) = Repository.GetDistinctValues(report, def)
        End If

        Return cache(key)
    End Function

    Protected Sub btnExecProc_Click(sender As Object, e As EventArgs)

    End Sub

    Private Sub ShowDownloadError(message As String)
        lblMessage.CssClass = "message error"
        lblMessage.Text = Server.HtmlEncode(message)
    End Sub

    Private Function GetSelectedConditions(selectedRow As GridViewRow, report As ReportDef) As Dictionary(Of String, String)

        Dim ph = CType(selectedRow.FindControl("phConditions"), PlaceHolder)

        Dim conditions As New Dictionary(Of String, String)

        For Each def In GetConditions(report)

            Dim ctrl = FindChild(ph, GetConditionControlId(def))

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
                ShowDownloadError(report.Title & "：" & errorMessage)
                ctrl.Focus()
                Return Nothing
            End If

            conditions(def.FieldName) = value
        Next

        Return conditions
    End Function

    Private Function CreateReportFile(report As ReportDef, conditions As Dictionary(Of String, String), output As Stream) As Boolean

        ' DBから帳票データを取得
        Dim dt As DataTable = Repository.GetReportData(report, conditions, GetConditions(report))

        ' 0件チェック
        If dt.Rows.Count = 0 Then
            ShowDownloadError(report.Title & "：該当データがありません。")
            Return False
        End If

        ' CSV／Excel生成
        If Not report.ExcelType.HasValue Then
            CsvCommon.CreateCsv(dt, output)
        Else
            Dim templatePath As String = GetTemplatePath(report)
            ExcelCommon.CreateExcel(templatePath, dt, output)
        End If

        Return True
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
            Directory.CreateDirectory(directoryPath)

            For Each target In targets
                Dim reportId As String = target.Report.Id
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
End Class
