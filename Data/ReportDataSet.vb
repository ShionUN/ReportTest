Imports System.Data.SqlClient
Imports WebT1.ReportDataSet

Namespace ReportDataSetTableAdapters
    Partial Public Class ReportsTableAdapter

        ' 抽出条件のプルダウン値を取得
        Public Function GetDdlValues(report As ReportsRow, condition As ConditionsRow) As DataTable
            Dim dt As New DataTable

            Using cmd As New SqlCommand()
                cmd.Connection = Me.Connection

                If condition.項目名 = "基準日" Then
                    cmd.CommandText = "SELECT DISTINCT [基準日] AS [Value]," &
                        " CONVERT(varchar(10), CONVERT(date, CONVERT(char(8), [基準日]), 112), 111) AS [Text]" &
                        " FROM dbo.T_RD WHERE [処理ID] = @ReportId AND [基準日] IS NOT NULL" &
                        " ORDER BY [Value] DESC"
                    cmd.Parameters.Add("@ReportId", SqlDbType.VarChar, 5).Value = report.処理ID
                Else
                    Dim column As String = "[" & condition.項目名 & "]"
                    Dim direction As String = If(condition.表示順 = 2, "DESC", "ASC")

                    cmd.CommandText = "SELECT DISTINCT " & column & " AS [Value], " & column & " AS [Text]" &
                        " FROM dbo.[" & report.テーブル名 & "]" &
                        " WHERE " & column & " IS NOT NULL ORDER BY [Value] " & direction
                End If

                Using adapter As New SqlDataAdapter(cmd)
                    adapter.Fill(dt)
                End Using
            End Using

            Return dt
        End Function

        ' 帳票データを取得
        Public Function GetReportData(report As ReportsRow, conditionValues As Dictionary(Of String, String)) As DataTable
            Dim dt As New DataTable
            Dim filters As New List(Of String)

            Using cmd As New SqlCommand()
                cmd.Connection = Me.Connection
                cmd.CommandTimeout = 300

                For Each condition As KeyValuePair(Of String, String) In conditionValues
                    If String.IsNullOrWhiteSpace(condition.Value) Then Continue For

                    Dim param As String = "@p" & filters.Count.ToString()
                    filters.Add("[" & condition.Key & "] = " & param)
                    cmd.Parameters.Add(param, SqlDbType.VarChar, condition.Value.Length).Value = condition.Value
                Next

                If filters.Count = 0 Then
                    Throw New InvalidOperationException("抽出条件が指定されていません。")
                End If

                cmd.CommandText = "SELECT * FROM dbo.[" & report.テーブル名 & "]" &
                                  " WHERE " & String.Join(" AND ", filters) &
                                  " " & report.ソートキー

                Using adapter As New SqlDataAdapter(cmd)
                    adapter.Fill(dt)
                End Using
            End Using

            Return dt
        End Function
    End Class
End Namespace
