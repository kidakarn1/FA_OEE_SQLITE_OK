Imports System
Imports System.Reflection
Imports System.Threading
Imports System.Windows.Forms
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports TBK_FA_System

<TestClass()> Public Class UiLineReadinessTests
    Private Shared Sub OnSta(action As Action)
        Dim failure As Exception = Nothing
        Dim worker As New Thread(Sub()
                                     Try
                                         action()
                                     Catch ex As Exception
                                         failure = ex
                                     End Try
                                 End Sub)
        worker.SetApartmentState(ApartmentState.STA)
        worker.Start()
        Assert.IsTrue(worker.Join(10000), "UI state test did not finish.")
        If failure IsNot Nothing Then Throw failure
    End Sub

    Private Shared Sub MarkReady(form As MainFrm)
        Dim method = GetType(MainFrm).GetMethod("MarkLineReady", BindingFlags.Instance Or BindingFlags.NonPublic)
        Assert.IsNotNull(method)
        method.Invoke(form, Nothing)
    End Sub

    Private Shared Function LineLabel(form As MainFrm) As Label
        Dim controls = form.Controls.Find("Label4", True)
        Assert.AreEqual(1, controls.Length)
        Return DirectCast(controls(0), Label)
    End Function

    <TestMethod()> Public Sub ScanIsRejectedUntilLineIsReady()
        OnSta(Sub()
                  Using form As New MainFrm()
                      LineLabel(form).Text = "LINE_A"
                      Assert.IsFalse(form.LineReadyForEmployee)
                      Assert.IsFalse(form.IsLineReadyForEmployee("LINE_A", form.LineReadinessVersion))
                      MarkReady(form)
                      Assert.IsTrue(form.IsLineReadyForEmployee("LINE_A", form.LineReadinessVersion))
                  End Using
              End Sub)
    End Sub

    <TestMethod()> Public Sub ChangingLineInvalidatesReadyIdentity()
        OnSta(Sub()
                  Using form As New MainFrm()
                      LineLabel(form).Text = "LINE_A"
                      MarkReady(form)
                      Dim oldVersion = form.LineReadinessVersion
                      form.InvalidateLineReadiness()
                      LineLabel(form).Text = "LINE_B"
                      Assert.IsFalse(form.LineReadyForEmployee)
                      Assert.IsFalse(form.IsLineReadyForEmployee("LINE_A", oldVersion))
                      MarkReady(form)
                      Assert.IsTrue(form.IsLineReadyForEmployee("LINE_B", form.LineReadinessVersion))
                      Assert.IsFalse(form.IsLineReadyForEmployee("LINE_A", oldVersion))
                  End Using
              End Sub)
    End Sub

    <TestMethod()> Public Sub OldPermissionResultIsRejectedEvenAfterReturningToSameLine()
        OnSta(Sub()
                  Using form As New MainFrm()
                      LineLabel(form).Text = "LINE_A"
                      MarkReady(form)
                      Dim oldVersion = form.LineReadinessVersion
                      form.InvalidateLineReadiness()
                      LineLabel(form).Text = "LINE_A"
                      MarkReady(form)
                      Assert.IsFalse(form.IsLineReadyForEmployee("LINE_A", oldVersion))
                      Assert.IsTrue(form.IsLineReadyForEmployee("LINE_A", form.LineReadinessVersion))
                  End Using
              End Sub)
    End Sub
End Class
