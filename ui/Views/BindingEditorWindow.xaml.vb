Imports System.Collections.ObjectModel
Imports System.Windows
Imports System.Windows.Input
Imports AutoClicker.Models
Imports AutoClicker.Native
Imports AutoClicker.Services

Namespace Views

    Public Class BindingEditorWindow
        Inherits Window

        Private ReadOnly _binding As BindingGroup
        Private ReadOnly _coords As IList(Of CoordItem)
        Private ReadOnly _bridge As EngineBridge
        Private ReadOnly _workingActions As New ObservableCollection(Of ActionConfig)()
        Private _isRecording As Boolean = False

        Public Sub New(binding As BindingGroup, coords As IList(Of CoordItem), bridge As EngineBridge)
            InitializeComponent()
            UiHelpers.AnimateEntrance(Me)
            _binding = binding
            _coords = coords
            _bridge = bridge

            TxtName.Text = binding.Name
            TxtHotkey.Text = binding.Hotkey
            CmbTriggerMode.SelectedIndex = If(binding.HoldMode, 1, 0)
            TxtTargetWindow.Text = binding.TargetWindow
            For Each a In binding.Actions
                _workingActions.Add(CloneAction(a))
            Next
            LstActions.ItemsSource = _workingActions

            AddHandler _bridge.HotkeyRecorded, AddressOf OnHotkeyRecorded
            AddHandler Closed, Sub()
                                   RemoveHandler _bridge.HotkeyRecorded, AddressOf OnHotkeyRecorded
                                   If _isRecording Then CoreNative.ac_cancel_hotkey_record()
                               End Sub
        End Sub

        Private Shared Function CloneAction(src As ActionConfig) As ActionConfig
            Return New ActionConfig With {
                .ActionType = src.ActionType, .FreqUnit = src.FreqUnit,
                .FreqN = src.FreqN, .FreqM = src.FreqM, .FreqM2 = src.FreqM2,
                .CoordMode = src.CoordMode, .CoordX = src.CoordX, .CoordY = src.CoordY,
                .CoordX2 = src.CoordX2, .CoordY2 = src.CoordY2,
                .CoordRefId = src.CoordRefId, .CoordJitter = src.CoordJitter,
                .RestoreCursor = src.RestoreCursor, .StopMode = src.StopMode, .StopValue = src.StopValue,
                .HoldMs = src.HoldMs, .WaitColorOn = src.WaitColorOn,
                .WaitColorX = src.WaitColorX, .WaitColorY = src.WaitColorY,
                .WaitColorHex = src.WaitColorHex, .WaitColorTol = src.WaitColorTol,
                .KeyCombo = src.KeyCombo, .ScriptText = src.ScriptText
            }
        End Function

        Private Sub OnHotkeyRecorded(combo As String)
            If Not _isRecording Then Return
            _isRecording = False
            Dispatcher.Invoke(Sub()
                                  TxtHotkey.Text = combo
                                  BtnRecord.Content = "录制..."
                              End Sub)
        End Sub

        Private Sub OnRecordHotkey(sender As Object, e As RoutedEventArgs)
            If _isRecording Then
                _isRecording = False
                CoreNative.ac_cancel_hotkey_record()
                BtnRecord.Content = "录制..."
            Else
                _isRecording = True
                BtnRecord.Content = "按下按键..."
                CoreNative.ac_begin_hotkey_record()
            End If
        End Sub

        Private Sub OnPickWindow(sender As Object, e As RoutedEventArgs)
            Dim w = UiHelpers.PickRunningWindowTitle(Me)
            If Not String.IsNullOrWhiteSpace(w) Then TxtTargetWindow.Text = w
        End Sub

        Private Sub OnAddAction(sender As Object, e As RoutedEventArgs)
            Dim act As New ActionConfig()
            Dim dlg As New ActionEditorWindow(act, _coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                _workingActions.Add(act)
            End If
        End Sub

        Private Sub OnEditAction(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstActions.SelectedItem, ActionConfig)
            If sel Is Nothing Then Return
            Dim dlg As New ActionEditorWindow(sel, _coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                LstActions.Items.Refresh()
            End If
        End Sub

        Private Sub OnActionDoubleClick(sender As Object, e As MouseButtonEventArgs)
            OnEditAction(sender, e)
        End Sub

        Private Sub OnRemoveAction(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstActions.SelectedItem, ActionConfig)
            If sel IsNot Nothing Then _workingActions.Remove(sel)
        End Sub

        Private Sub OnCancel(sender As Object, e As RoutedEventArgs)
            DialogResult = False
            Close()
        End Sub

        Private Sub OnSave(sender As Object, e As RoutedEventArgs)
            If _workingActions.Count = 0 Then
                MessageBox.Show(Me, "请至少添加一个动作。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If
            Dim hk = TxtHotkey.Text.Trim()
            If Not String.IsNullOrEmpty(hk) AndAlso CoreNative.ac_validate_combo(hk) = 0 Then
                MessageBox.Show(Me, $"热键格式无效：{hk}", "热键错误", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If

            _binding.Name = If(String.IsNullOrWhiteSpace(TxtName.Text), "基础连点", TxtName.Text.Trim())
            _binding.Hotkey = hk
            _binding.HoldMode = (CmbTriggerMode.SelectedIndex = 1)
            _binding.TargetWindow = TxtTargetWindow.Text.Trim()
            _binding.Actions.Clear()
            For Each a In _workingActions
                _binding.Actions.Add(a)
            Next
            _binding.RefreshDisplay()
            DialogResult = True
            Close()
        End Sub
    End Class

End Namespace
