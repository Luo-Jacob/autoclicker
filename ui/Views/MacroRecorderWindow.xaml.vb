Imports System.Collections.ObjectModel
Imports System.Windows
Imports System.Windows.Threading
Imports AutoClicker.Models
Imports AutoClicker.Native
Imports AutoClicker.Services

Namespace Views

    Public Class RecordedStepDisplay
        Public Property Raw As AcMacroStep
        Public ReadOnly Property TypeLabel As String
            Get
                Select Case CType(Raw.ActionType, AcActionType)
                    Case AcActionType.MouseLeft : Return "鼠标左键"
                    Case AcActionType.MouseRight : Return "鼠标右键"
                    Case AcActionType.MouseMiddle : Return "鼠标中键"
                    Case AcActionType.MouseX1 : Return "鼠标侧键1"
                    Case AcActionType.MouseX2 : Return "鼠标侧键2"
                    Case AcActionType.WheelUp : Return "滚轮向上"
                    Case AcActionType.WheelDown : Return "滚轮向下"
                    Case AcActionType.MouseDrag : Return "拖拽鼠标"
                    Case AcActionType.Key : Return $"按键 [{Raw.KeyCombo}]"
                    Case Else : Return "未知"
                End Select
            End Get
        End Property

        Public ReadOnly Property CoordText As String
            Get
                If CType(Raw.ActionType, AcActionType) = AcActionType.Key Then Return "键盘输入"
                If CType(Raw.ActionType, AcActionType) = AcActionType.MouseDrag Then Return $"({Raw.CoordX},{Raw.CoordY})→({Raw.CoordX2},{Raw.CoordY2})"
                Return $"({Raw.CoordX}, {Raw.CoordY})"
            End Get
        End Property

        Public ReadOnly Property DelayText As String
            Get
                Return $"前序间隔 {Raw.DelayBeforeMs} ms"
            End Get
        End Property
    End Class

    Public Class MacroRecorderWindow
        Inherits Window

        Private ReadOnly _steps As New ObservableCollection(Of RecordedStepDisplay)()
        Private ReadOnly _timer As New DispatcherTimer() With {.Interval = TimeSpan.FromMilliseconds(50)}
        Private _isRecording As Boolean = False

        Public Property ResultFlow As FlowItem

        Public Sub New()
            InitializeComponent()
            UiHelpers.AnimateEntrance(Me)
            LstSteps.ItemsSource = _steps
            AddHandler _timer.Tick, AddressOf OnPollSteps
            AddHandler Closed, Sub()
                                   _timer.Stop()
                                   If _isRecording Then CoreNative.ac_stop_macro_record()
                               End Sub
        End Sub

        Private Sub OnToggleRecord(sender As Object, e As RoutedEventArgs)
            If Not _isRecording Then
                _isRecording = True
                CoreNative.ac_begin_macro_record()
                _timer.Start()
                BtnToggleRec.Content = "■ 停止录制"
                TxtRecStatus.Text = "正在录制键鼠操作..."
            Else
                _isRecording = False
                _timer.Stop()
                CoreNative.ac_stop_macro_record()
                OnPollSteps(Nothing, EventArgs.Empty)

                ' Trim trailing click if it landed inside this recorder window (clicking Stop)
                If _steps.Count > 0 Then
                    Dim last = _steps(_steps.Count - 1).Raw
                    If last.ActionType = CInt(AcActionType.MouseLeft) Then
                        Dim pt = PointFromScreen(New Point(last.CoordX, last.CoordY))
                        If pt.X >= 0 AndAlso pt.X <= ActualWidth AndAlso pt.Y >= 0 AndAlso pt.Y <= ActualHeight Then
                            _steps.RemoveAt(_steps.Count - 1)
                        End If
                    End If
                End If

                BtnToggleRec.Content = "● 开始录制"
                TxtRecStatus.Text = $"已录制 {_steps.Count} 步操作"
            End If
        End Sub

        Private Sub OnPollSteps(sender As Object, e As EventArgs)
            Dim st As New AcMacroStep()
            While CoreNative.ac_poll_macro_step(st) <> 0
                _steps.Add(New RecordedStepDisplay With {.Raw = st})
            End While
        End Sub

        Private Sub OnClear(sender As Object, e As RoutedEventArgs)
            _steps.Clear()
            TxtRecStatus.Text = "已清空"
        End Sub

        Private Sub OnCancel(sender As Object, e As RoutedEventArgs)
            DialogResult = False
            Close()
        End Sub

        Private Sub OnCreateFlow(sender As Object, e As RoutedEventArgs)
            If _isRecording Then OnToggleRecord(sender, e)
            If _steps.Count = 0 Then
                MessageBox.Show(Me, "尚未录制任何操作。", "提示", MessageBoxButton.OK, MessageBoxImage.Information)
                Return
            End If

            Dim loops As Integer = 1
            Integer.TryParse(TxtLoops.Text, loops)
            Dim flow As New FlowItem With {
                .Name = If(String.IsNullOrWhiteSpace(TxtFlowName.Text), "录制流程", TxtFlowName.Text.Trim()),
                .LoopCount = Math.Max(0, loops),
                .GlobalIntervalMs = 200
            }

            For i = 0 To _steps.Count - 1
                Dim cur = _steps(i).Raw
                Dim postWait = If(i + 1 < _steps.Count, Math.Max(10, _steps(i + 1).Raw.DelayBeforeMs), 50)
                Dim nd As New NodeItem With {
                    .ActionType = CType(cur.ActionType, AcActionType),
                    .Clicks = 1,
                    .CoordMode = If(CType(cur.ActionType, AcActionType) = AcActionType.Key, 0, 1),
                    .CoordX = cur.CoordX,
                    .CoordY = cur.CoordY,
                    .CoordX2 = cur.CoordX2,
                    .CoordY2 = cur.CoordY2,
                    .KeyCombo = If(cur.KeyCombo, ""),
                    .HoldMs = If(cur.HoldMs > 0, cur.HoldMs, 15),
                    .PostIntervalMs = postWait
                }
                flow.Nodes.Add(nd)
            Next

            ResultFlow = flow
            DialogResult = True
            Close()
        End Sub
    End Class

End Namespace
