Imports System.Windows
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Animation

Namespace Views

    Public Class MiniHudWindow
        Inherits Window

        Public Event EmergencyStopRequested()
        Private _pulsing As Boolean = False

        Public Sub New()
            InitializeComponent()
            Left = SystemParameters.WorkArea.Right - 260
            Top = 24
        End Sub

        Public Sub UpdateState(activeRuns As Integer, totalClicks As Long, emergencyStopped As Boolean, waitReason As Integer)
            If activeRuns > 0 Then
                If waitReason = 1 Then
                    HudDot.Fill = DirectCast(Application.Current.Resources("WarnBrush"), Brush)
                    TxtHudInfo.Text = $"等待目标窗口 · {totalClicks:N0}"
                ElseIf waitReason = 2 Then
                    HudDot.Fill = DirectCast(Application.Current.Resources("WarnBrush"), Brush)
                    TxtHudInfo.Text = $"等待屏幕颜色 · {totalClicks:N0}"
                Else
                    HudDot.Fill = DirectCast(Application.Current.Resources("AccentBrush"), Brush)
                    TxtHudInfo.Text = $"运行中 ({activeRuns}) · {totalClicks:N0}"
                End If
                StartPulse()
            ElseIf emergencyStopped Then
                HudDot.Fill = DirectCast(Application.Current.Resources("DangerBrush"), Brush)
                TxtHudInfo.Text = $"已急停 · {totalClicks:N0}"
                StopPulse()
            Else
                HudDot.Fill = DirectCast(Application.Current.Resources("SuccessBrush"), Brush)
                TxtHudInfo.Text = $"就绪 · {totalClicks:N0}"
                StopPulse()
            End If
        End Sub

        Private Sub StartPulse()
            If _pulsing Then Return
            _pulsing = True
            Dim anim As New DoubleAnimation(1.0, 0.3, TimeSpan.FromMilliseconds(500)) With {
                .AutoReverse = True,
                .RepeatBehavior = RepeatBehavior.Forever
            }
            HudDot.BeginAnimation(UIElement.OpacityProperty, anim)
        End Sub

        Private Sub StopPulse()
            If Not _pulsing Then Return
            _pulsing = False
            HudDot.BeginAnimation(UIElement.OpacityProperty, Nothing)
            HudDot.Opacity = 1.0
        End Sub

        Private Sub OnDragMove(sender As Object, e As MouseButtonEventArgs)
            If e.LeftButton = MouseButtonState.Pressed Then
                DragMove()
            End If
        End Sub

        Private Sub OnStopClick(sender As Object, e As RoutedEventArgs)
            RaiseEvent EmergencyStopRequested()
        End Sub
    End Class

End Namespace
