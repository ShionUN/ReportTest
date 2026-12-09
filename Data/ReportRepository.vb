Imports System.Data.SqlClient
Imports WebT1.ReportDataSet

Public Class ReportRepository

    Private ReadOnly _connectionString As String

    Public Sub New()
        _connectionString = ConfigurationManager.ConnectionStrings("TESTConnectionString").ConnectionString
    End Sub

    Public Function GetDistinctValues(report As ReportsRow, def As ConditionsRow) As List(Of String)
        Dim result As New List(Of String)
        Dim sql As String

        If def.項目名 = "基準日" Then
            sql =
                "SELECT DISTINCT [基準日]
                 FROM dbo.T_RD
                 WHERE [処理ID] = @ReportId
                 ORDER BY [基準日] DESC"

        Else
            ' ビュー名・列名はパラメータ化できないため、
            ' DBの帳票定義から取得した値を識別子として扱う
            Dim viewName As String = QuoteSqlIdentifier(report.テーブル名)
            Dim columnName As String = QuoteSqlIdentifier(def.項目名)
            Dim direction As String = If(def.表示順 = 2, "DESC", "ASC")

            sql =
            "SELECT DISTINCT " & columnName & " " &
            "FROM dbo." & viewName & " " &
            "WHERE " & columnName & " IS NOT NULL " &
            "ORDER BY " & columnName & " " & direction
        End If

        Using con As New SqlConnection(_connectionString)
            Using cmd As New SqlCommand(sql, con)
                If def.項目名 = "基準日" Then
                    cmd.Parameters.Add("@ReportId", SqlDbType.VarChar, 5).Value = report.処理ID
                End If

                con.Open()

                Using reader As SqlDataReader = cmd.ExecuteReader()
                    While reader.Read()
                        If Not reader.IsDBNull(0) Then
                            result.Add(Convert.ToString(reader(0)))
                        End If
                    End While
                End Using
            End Using
        End Using

        Return result
    End Function

    Public Function GetReportData(report As ReportsRow, conditions As Dictionary(Of String, String)) As DataTable
        Dim dt As New DataTable()
        Dim whereParts As New List(Of String)
        Dim sql As String = "SELECT * FROM dbo." & QuoteSqlIdentifier(report.テーブル名)

        Using con As New SqlConnection(_connectionString)
            Using cmd As New SqlCommand()
                cmd.Connection = con

                For Each condition In conditions
                    If String.IsNullOrWhiteSpace(condition.Value) Then
                        Continue For
                    End If

                    Dim parameterName As String = "@p" & whereParts.Count.ToString()

                    whereParts.Add(QuoteSqlIdentifier(condition.Key) & " = " & parameterName)

                    cmd.Parameters.Add(parameterName, SqlDbType.VarChar, condition.Value.Length).Value = condition.Value
                Next

                If whereParts.Count = 0 Then
                    Throw New InvalidOperationException("帳票の抽出条件が指定されていません。")
                End If

                sql &= " WHERE " & String.Join(" AND ", whereParts)

                ' ソートキーはDB管理者が登録した定義のみ使用する
                If Not String.IsNullOrWhiteSpace(report.ソートキー) Then
                    sql &= " " & report.ソートキー
                End If

                cmd.CommandText = sql.ToString()

                Using adapter As New SqlDataAdapter(cmd)
                    adapter.Fill(dt)
                End Using
            End Using
        End Using

        Return dt
    End Function

    Private Shared Function QuoteSqlIdentifier(value As String) As String
        If String.IsNullOrWhiteSpace(value) OrElse value.Length > 128 Then
            Throw New ArgumentException("SQL識別子が不正です。")
        End If

        Return "[" & value.Replace("]", "]]") & "]"
    End Function
End Class
