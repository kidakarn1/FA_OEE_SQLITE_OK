Imports System
Imports System.ComponentModel
Imports System.Threading
Imports System.IO.Ports
Imports System.Web.Script.Serialization
Public Class Sc
    Private _checkEmpInFlight As Integer = 0
    Private _acceptEmployeeSerial As Boolean = False
    Dim myPort As Array
    Private Sub Sc_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Me.Enabled = True
        Me.Location = New Point(13, 95)
        myPort = IO.Ports.SerialPort.GetPortNames()
        Dim sc_type As String = MainFrm.lb_scanner_port.Text
        _acceptEmployeeSerial = (MainFrm.lb_ctrl_sc_flg.Text = "emp")
        If sc_type = "USB" Or sc_type = "NO DEVICE" Then
            ''msgBox("Data")
        Else
            If MainFrm.lb_ctrl_sc_flg.Text = "emp" Then
                Try
                    SerialPort1.PortName = sc_type
                    SerialPort1.BaudRate = 9600
                    SerialPort1.Parity = IO.Ports.Parity.None
                    SerialPort1.StopBits = IO.Ports.StopBits.One
                    SerialPort1.DataBits = 8
                    SerialPort1.Open()
                Catch ex As Exception
                    Dim textlist = "Please check the USB cable or contact administrator!"
                    Button1.Enabled = False
                    PictureBox3.Enabled = False
                    PictureBox1.Enabled = False
                    Label1.BringToFront()
                    Label1.Show()
                    PictureBox5.BringToFront()
                    PictureBox5.Show()
                    PictureBox4.Show()
                    PictureBox3.Focus()
                    PictureBox4.Visible = True
                    Panel1.Visible = True
                    Label1.Visible = True
                    Label1.Text = textlist
                    Panel1.BringToFront()
                    PictureBox5.Visible = True
                    ''msgBox("Please check the USB cable or contact administrator!")
                End Try

            End If
        End If
    End Sub
    Private Sub SerialPort1_DataReceived(ByVal sender As Object, ByVal e As System.IO.Ports.SerialDataReceivedEventArgs) Handles SerialPort1.DataReceived
        If Not _acceptEmployeeSerial Then Return
        Try
            Dim text As String = SerialPort1.ReadExisting()
            If String.IsNullOrEmpty(text) OrElse IsDisposed OrElse Not IsHandleCreated Then Return
            BeginInvoke(New MethodInvoker(Sub()
                                              If Not IsDisposed AndAlso MainFrm.LineReadyForEmployee Then ReceivedText(text)
                                          End Sub))
        Catch ex As ObjectDisposedException
            ' The port or form was closed while a scan was arriving.
        Catch ex As InvalidOperationException
        Catch ex As System.IO.IOException
            Backoffice_model.LogPerformance("Employee.Scanner | PortReadFailed", 0)
        End Try
    End Sub
    Private Sub ReceivedText(ByVal [text] As String)
        If System.Threading.Interlocked.CompareExchange(_checkEmpInFlight, 0, 0) <> 0 Then Return
        Me.TextBox2.Text &= [text]
        If MainFrm.lb_ctrl_sc_flg.Text = "emp" Then
            If MainFrm.lb_scanner_port.Text IsNot "USB" And Trim(TextBox2.Text.Count) = 6 Then
                    BeginInvoke(Sub()
                                    TextBox2.Text = TextBox2.Text.Substring(0, 5)
                                    TextBox2.Text = TextBox2.Text.ToUpper()
                                    checkEmp()
                                End Sub)
            Else
                    ''msgBox("Incorrected")
                    'msgBox("Please scan employee card only!!!")
                    TextBox2.Text = ""
                    List_Emp.Enabled = True
                    'List_Emp.Show()
                    Dim numPrd As Integer = List_Emp.ListView1.Items.Count
                    If numPrd > 0 Then
                        List_Emp.Button2.Enabled = True
                    End If
            End If
            'SerialPort1.Close()
        End If
        'SerialPort1.Close()
    End Sub
    Private Sub Label1_Click(sender As Object, e As EventArgs)

    End Sub
    Private Sub Button1_Click(sender As Object, e As EventArgs) Handles Button1.Click
        List_Emp.Show()
        List_Emp.Enabled = True
        TextBox2.Text = ""
        Me.Close()
    End Sub

    Private Sub PictureBox2_Click(sender As Object, e As EventArgs)
        List_Emp.Show()
        List_Emp.Enabled = True
        Me.Close()
    End Sub
    Private Sub TextBox1_TextChanged(sender As Object, e As EventArgs)

    End Sub

    Private Sub PictureBox2_Click_1(sender As Object, e As EventArgs) Handles PictureBox2.Click

    End Sub
    Public Async Sub checkEmp(Optional refreshMaxManPower As Boolean = False)
recheck:
        If System.Threading.Interlocked.CompareExchange(_checkEmpInFlight, 1, 0) <> 0 Then
            Backoffice_model.LogPerformance("Employee.Check | DoubleScanSkipped", 0)
            Return
        End If
        Dim watch As System.Diagnostics.Stopwatch = System.Diagnostics.Stopwatch.StartNew()
        Dim lineAtCheck As String = String.Empty
        Dim lineVersionAtCheck As Integer = -1
        Try
            If Not MainFrm.LineReadyForEmployee Then
                Backoffice_model.LogPerformance("Employee.Check | LineNotReady | MainEnabled=" & MainFrm.Enabled.ToString(), watch.ElapsedMilliseconds)
                MessageBox.Show("Line data is not ready. Return to the main menu and press Production to retry initialization.",
                                "Line not ready", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If
            lineAtCheck = MainFrm.Label4.Text
            lineVersionAtCheck = MainFrm.LineReadinessVersion
            TextBox2.Enabled = False
            Backoffice_model.LogPerformance("Employee.Check | Begin | LineReady=True", 0)
            If refreshMaxManPower Then
                Dim maxManPowerForLine = Await System.Threading.Tasks.Task.Run(Function() New Backoffice_model().Get_MaxManPower(lineAtCheck))
                If Not MainFrm.IsLineReadyForEmployee(lineAtCheck, lineVersionAtCheck) Then Return
                List_Emp.MaxManPower = maxManPowerForLine
            End If
            Dim pingOk As Boolean = Await System.Threading.Tasks.Task.Run(Function() My.Computer.Network.Ping(Backoffice_model.svp_ping))
            If Not MainFrm.IsLineReadyForEmployee(lineAtCheck, lineVersionAtCheck) Then Return
            Backoffice_model.LogPerformance("Employee.Check | Ping=" & pingOk.ToString(), watch.ElapsedMilliseconds)
            If pingOk Then
                Dim total = List_Emp.ListView1.Items.Count
                If total < List_Emp.MaxManPower Then
                    TextBox2.Text = TextBox2.Text.ToUpper()
                    If Ck_dup(List_Emp.ListBox2, TextBox2.Text) Then
                        ''msgBox("คุณลงทะเบียนไว้เรียบร้อยแล้ว")
                        Button1.Enabled = False
                        PictureBox3.Enabled = False
                        PictureBox1.Enabled = False
                        Dim listdetail = "You are already registered."
                        PictureBox6.BringToFront()
                        PictureBox6.Show()
                        PictureBox5.BringToFront()
                        PictureBox5.Show()
                        Panel1.BringToFront()
                        Panel1.Show()
                        Label1.Text = listdetail
                        Label1.BringToFront()
                        Label1.Show()
                        PictureBox6.Visible = True
                        PictureBox5.Visible = True
                        TextBox2.Text = ""
                        List_Emp.Enabled = True
                        'List_Emp.Show()
                        Dim numPrd As Integer = List_Emp.ListView1.Items.Count
                        If numPrd > 0 Then
                            List_Emp.Button2.Enabled = True
                        End If
                        'Me.Hide()
                    Else
                        TextBox2.Text = TextBox2.Text.ToUpper().Trim
                        If TextBox2.Text.Length = 5 Then
                            TextBox2.Text = TextBox2.Text.ToUpper()
                            Dim employeeCode As String = Trim(TextBox2.Text)
                            Dim LoadSQL = Await System.Threading.Tasks.Task.Run(Function() Backoffice_model.chk_user_skill_line(employeeCode, lineAtCheck))
                            Backoffice_model.LogPerformance("Employee.Check | PermissionReturned", watch.ElapsedMilliseconds)
                            If Not MainFrm.IsLineReadyForEmployee(lineAtCheck, lineVersionAtCheck) Then
                                Backoffice_model.LogPerformance("Employee.Check | LineChangedDuringPermission", watch.ElapsedMilliseconds)
                                Return
                            End If
                            Dim chkUser As Boolean = True
                            'Dim sk_user As New ArrayList
                            Dim emp_name As String
                            Dim numi As Integer = 0
                            Dim mp_adm_control_flg As String = ""
                            Dim mp_prod_control_flg As String = ""
                            ' While LoadSQL.Read()
                            '  Dim tempp As String = LoadSQL("sk_id").ToString()
                            '  sk_user.Add(tempp)
                            '  numi = numi + 1
                            '  emp_name = LoadSQL("fname").ToString() & " " & LoadSQL("lname").ToString()
                            '  End While
                            If LoadSQL <> "0" Then
                                Dim dict3 As Object = New JavaScriptSerializer().Deserialize(Of List(Of Object))(LoadSQL)
                                For Each item As Object In dict3
                                    'Dim tempp As String = item("sk_id").ToString()
                                    '  sk_user.Add(tempp)
                                    mp_adm_control_flg = item("mp_adm_control_flg").ToString()
                                    mp_prod_control_flg = item("mp_prod_control_flg").ToString()
                                    emp_cd = item("sau_username").ToString()
                                    emp_name = item("sau_fname").ToString() & " " & item("sau_lname").ToString()
                                    numi = numi + 1
                                    emp_name = item("sau_fname").ToString() & " " & item("sau_lname").ToString()
                                Next
                                If mp_prod_control_flg = "1" Then
                                    Dim temp1 As Integer = Convert.ToInt32(List_Emp.lb_count_emp.Text)
                                    List_Emp.lb_count_emp.Text = temp1 + 1
                                    Dim target As Integer = List_Emp.ListBox1.Items.Count
                                    Dim resultTarget As Integer = 0
                                    'For i As Integer = 0 To List_Emp.ListBox1.Items.Count - 1
                                    'For j As Integer = 0 To sk_user.Count - 1
                                    'If List_Emp.ListBox1.Items(i).ToString = sk_user.Item(j).ToString Then
                                    'resultTarget = resultTarget + 1
                                    'End If
                                    '    Next
                                    '    Next
                                    '  If target = resultTarget Then
                                    ' If emp_name = "" Then
                                    ''msgBox("Please Register User Or Skill of user")
                                    'Else
                                    List_Emp.ListBox2.Items.Add(Trim(TextBox2.Text))
                                    List_Emp.ListView1.View = View.Details
                                    List_Emp.ListView1.Items.Add(TextBox2.Text).SubItems.Add(emp_name)
                                    Backoffice_model.arr_list_user.Add(Trim(TextBox2.Text))
                                    'Display(Backoffice_model.arr_list_user)
                                    'Dim result As IEnumerable(Of String) = From numbers In Backoffice_model.arr_list_user Where numbers = "K0071"
                                    '       End If
                                    TextBox2.Text = ""
                                    List_Emp.Enabled = True
                                    List_Emp.Show()
                                    'Dim numPrd As Integer = List_Emp.ListView1.Items.Count
                                    'If numPrd > 0 Then
                                    'List_Emp.Button2.Enabled = True
                                    'End If
                                    'List_Emp.Button4.Visible = True
                                    Me.Hide()
                                    ' Else
                                    ' 'msgBox("You need more skill for this production line")
                                    ' TextBox2.Text = ""
                                    ' 'List_Emp.Enabled = True
                                    ' List_Emp.Show()
                                    ' Dim numPrd As Integer = List_Emp.ListView1.Items.Count
                                    ' If numPrd > 0 Then
                                    ' List_Emp.Button2.Enabled = True
                                    'End If
                                    '    'Me.Hide()
                                    'End If
                                Else
                                    Button1.Enabled = False
                                    PictureBox3.Enabled = False
                                    PictureBox1.Enabled = False
                                    Dim listdetail = "You not have right to run production line."
                                    PictureBox4.BringToFront()
                                    PictureBox4.Show()
                                    PictureBox5.BringToFront()
                                    PictureBox5.Show()
                                    Panel1.BringToFront()
                                    Panel1.Show()
                                    Label1.Text = listdetail
                                    Label1.BringToFront()
                                    Label1.Show()
                                    PictureBox4.Visible = True
                                    PictureBox5.Visible = True
                                    Panel1.Visible = True
                                    Label1.Visible = True
                                    ' 'msgBox("คุณไม่มีสิทธิ์ในการเดินไลน์การผลิต")
                                    TextBox2.Text = ""
                                End If
                            Else
                                Button1.Enabled = False
                                PictureBox3.Enabled = False
                                PictureBox1.Enabled = False
                                Dim listdetail = "You not have right to run production line."
                                PictureBox4.BringToFront()
                                PictureBox4.Show()
                                PictureBox5.BringToFront()
                                PictureBox5.Show()
                                Panel1.BringToFront()
                                Panel1.Show()
                                Label1.Text = listdetail
                                Label1.BringToFront()
                                Label1.Show()
                                TextBox2.Text = ""
                            End If
                        Else
                            Button1.Enabled = False
                            PictureBox3.Enabled = False
                            PictureBox1.Enabled = False
                            Dim listdetail = "Please scan employee card only!"
                            PictureBox4.BringToFront()
                            PictureBox4.Show()
                            PictureBox5.BringToFront()
                            PictureBox5.Show()
                            Panel1.BringToFront()
                            Panel1.Show()
                            Label1.Text = listdetail
                            Label1.BringToFront()
                            Label1.Show()


                            TextBox2.Text = ""
                            List_Emp.Enabled = True
                            'List_Emp.Show()
                            Dim numPrd As Integer = List_Emp.ListView1.Items.Count
                            If numPrd > 0 Then
                                List_Emp.Button2.Enabled = True
                            End If
                            'Me.Hide()
                        End If
                    End If
                Else
                    Dim maxManPowerForLine = Await System.Threading.Tasks.Task.Run(Function() New Backoffice_model().Get_MaxManPower(lineAtCheck))
                    If Not MainFrm.IsLineReadyForEmployee(lineAtCheck, lineVersionAtCheck) Then Return
                    List_Emp.MaxManPower = maxManPowerForLine
                    MsgBox("ไลน์นี้มีพนักงานเดินไลน์ได้ " & List_Emp.MaxManPower & " คนเท่านั้น")
                End If
            Else
                load_show.Show()
                Dim maxManPowerForLine = Await System.Threading.Tasks.Task.Run(Function() New Backoffice_model().Get_MaxManPower(lineAtCheck))
                If Not MainFrm.IsLineReadyForEmployee(lineAtCheck, lineVersionAtCheck) Then Return
                List_Emp.MaxManPower = maxManPowerForLine
                If load_show.Visible Then load_show.Hide()
                List_Emp.Enabled = True
                Backoffice_model.LogPerformance("Employee.Check | NetworkUnavailable | UIReleased", watch.ElapsedMilliseconds)
            End If
        Catch ex As Exception
            Backoffice_model.LogPerformance("Employee.Check | Failed | " & ex.GetType().Name, watch.ElapsedMilliseconds)
            Try
                If load_show.Visible Then load_show.Hide()
                List_Emp.Enabled = True
                Me.Enabled = True
            Catch
            End Try
        Finally
            System.Threading.Interlocked.Exchange(_checkEmpInFlight, 0)
            Try
                If Not MainFrm.IsLineReadyForEmployee(lineAtCheck, lineVersionAtCheck) Then
                    If load_show.Visible Then load_show.Hide()
                    List_Emp.Enabled = True
                End If
                TextBox2.Enabled = True
                Backoffice_model.LogPerformance("Employee.Check | End | ScannerEnabled=" & Me.Enabled.ToString(), watch.ElapsedMilliseconds)
            Catch
            End Try
        End Try
    End Sub
    Private Sub TextBox2_KeyDown(ByVal sender As Object, ByVal e As System.Windows.Forms.KeyEventArgs) Handles TextBox2.KeyDown
        Try
            If e.KeyCode = Keys.Enter Then
                checkEmp(True)
            End If
        Catch ex As Exception
            load_show.Show()
        End Try
    End Sub
    Public Sub Display(ByVal argument As IEnumerable(Of String))
        Try
            ' Loop over IEnumerable.
            For Each value As String In argument
                ''Console.WriteLine("Value: {0}" & value)
            Next
            ''Console.WriteLine()
        Catch ex As Exception
            'msgBox(ex.Message)
        End Try
    End Sub
    Private Function Ck_dup(ByVal Lis As ListBox, ByVal Str As String)
        'Dim Lit = ListBox1.Items.Count - 1
        For i = 0 To Lis.Items.Count - 1
            If Lis.Items(i).ToString = Str Then
                Return True
            End If

            'Lit = ListBox1.Items.Count - 1
            ''msgBox("Code is : " & ListBox1.Items(0).ToString, 0, "Show")
            'ListBox1.Items.RemoveAt(0)
        Next
        Return False
    End Function

    Private Sub PictureBox3_Click(sender As Object, e As EventArgs) Handles PictureBox3.Click
        '   Me.Enabled = False
        Keyboards.ShowDialog()
    End Sub
    Private Sub PictureBox5_Click(sender As Object, e As EventArgs) Handles PictureBox5.Click
        PictureBox4.Hide()
        PictureBox5.Hide()
        PictureBox6.Hide()
        Panel1.Hide()
        Button1.Enabled = True
        PictureBox3.Enabled = True
        PictureBox1.Enabled = True
    End Sub
    Private Sub PictureBox4_Click(sender As Object, e As EventArgs) Handles PictureBox4.Click

    End Sub
    Private Sub Label1_Click_1(sender As Object, e As EventArgs) Handles Label1.Click

    End Sub
    Private Sub PictureBox6_Click(sender As Object, e As EventArgs) Handles PictureBox6.Click

    End Sub
End Class
