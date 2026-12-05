Imports System.Windows
Imports System.Windows.Controls
Imports AutoClicker.Models
Imports AutoClicker.Services

Namespace Views

    Public Class ScheduleWindow
        Inherits Window

        Private ReadOnly _sched As ScheduleConfig

        Public Sub New(sched As ScheduleConfig)
            InitializeComponent()
            UiHelpers.AnimateEntrance(Me)
            _sched = sched
            ChkEnabled.IsChecked = sched.Enabled
            CmbMode.SelectedIndex = Math.Clamp(sched.Mode, 0, 2)
            TxtSeconds.Text = sched.CountdownSeconds.ToString()
            TxtTime.Text = sched.TargetTimeStr
            UpdateMode()
        End Sub

        Private Sub OnModeChanged(sender As Object, e As SelectionChangedEventArgs)
            If IsLoaded Then UpdateMode()
        End Sub

        Private Sub UpdateMode()
            Dim m = Math.Max(0, CmbMode.SelectedIndex)
            PanelCountdown.Visibility = If(m = 0, Visibility.Visible, Visibility.Collapsed)
            PanelTime.Visibility = If(m > 0, Visibility.Visible, Visibility.Collapsed)
        End Sub

        Private Sub OnCancel(sender As Object, e As RoutedEventArgs)
            DialogResult = False
            Close()
        End Sub

        Private Sub OnSave(sender As Object, e As RoutedEventArgs)
            _sched.Enabled = ChkEnabled.IsChecked.GetValueOrDefault()
            _sched.Mode = Math.Max(0, CmbMode.SelectedIndex)
            Integer.TryParse(TxtSeconds.Text, _sched.CountdownSeconds)
            If _sched.CountdownSeconds < 1 Then _sched.CountdownSeconds = 1
            _sched.TargetTimeStr = TxtTime.Text.Trim()
            DialogResult = True
            Close()
        End Sub
    End Class

End Namespace
