Public Class ReportDef
    Public Property Id As String
    Public Property OrderNo As Integer
    Public Property Title As String
    Public Property FileName As String
    Public Property Multiple As Boolean
    Public Property ExcelType As Integer?
    Public Property ViewName As String
    Public Property SortKey As String
    Public Property Department As String
    Public Property OwnerDepartment As Integer
    Public Property Discontinued As Boolean
    Public Function GetExtension() As String
        If Not ExcelType.HasValue Then Return ".csv"

        Select Case ExcelType.Value
            Case 1, 2
                Return ".xlsm"
            Case Else
                Throw New InvalidOperationException("未対応のEXCEL種類です。")
        End Select
    End Function
End Class
