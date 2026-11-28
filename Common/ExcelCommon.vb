Imports System.IO
Imports ClosedXML.Excel

Public NotInheritable Class ExcelCommon
    Private Sub New()
    End Sub

    Private Const DataSheetName As String = "CSV_Data"

    Public Shared Sub CreateExcel(templatePath As String, dt As DataTable, output As Stream)
        Using wb As New XLWorkbook(templatePath)
            Dim ws = wb.Worksheets.Add(DataSheetName)

            ' CSVと同じ文字列表現で、ヘッダーなしのデータを挿入
            Dim rows As New List(Of String())(dt.Rows.Count)

            For Each row As DataRow In dt.Rows
                Dim values(dt.Columns.Count - 1) As String

                For i As Integer = 0 To dt.Columns.Count - 1
                    values(i) = If(row.IsNull(i), "", Convert.ToString(row(i)))
                Next

                rows.Add(values)
            Next

            If rows.Count > 0 Then
                ws.Cell(1, 1).InsertData(rows)
            End If

            wb.SaveAs(output)
        End Using
    End Sub
End Class
