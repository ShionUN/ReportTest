Imports System.IO
Imports ClosedXML.Excel

Public NotInheritable Class ExcelCommon
    Private Sub New()
    End Sub

    Private Const DataSheetName As String = "CSV_Data"

    Public Shared Sub CreateExcel(templatePath As String, dt As DataTable, output As Stream)
        Using wb As New XLWorkbook(templatePath)
            Dim ws As IXLWorksheet = wb.Worksheets.Add(DataSheetName)

            ' ヘッダー行の出力
            For i As Integer = 0 To dt.Columns.Count - 1
                ws.Cell(1, i + 1).Value = dt.Columns(i).ColumnName
            Next

            ' データ行の生成
            Dim rows As New List(Of String())(dt.Rows.Count)

            For Each row As DataRow In dt.Rows
                Dim values(dt.Columns.Count - 1) As String

                For i As Integer = 0 To dt.Columns.Count - 1
                    values(i) = If(row.IsNull(i), String.Empty, Convert.ToString(row(i)))
                Next

                rows.Add(values)
            Next

            ' データ行の一括出力
            ws.Cell(2, 1).InsertData(rows)

            wb.SaveAs(output)
        End Using
    End Sub
End Class
