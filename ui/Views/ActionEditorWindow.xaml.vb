Imports System.Windows
Imports System.Windows.Controls
Imports AutoClicker.Models
Imports AutoClicker.Native
Imports AutoClicker.Services

Namespace Views

    Public Class ActionEditorWindow
        Inherits Window

        Private ReadOnly _action As ActionConfig
        Private ReadOnly _coords As IList(Of CoordItem)
        Private ReadOnly _bridge As EngineBridge
        Private _isRecording As Boolean = False

        Public Sub New(action As ActionConfig, coords As IList(Of CoordItem), bridge As EngineBridge)
            InitializeComponent()
            UiHelpers.AnimateEntrance(Me)
            _action = action
            _coords = coords
            _bridge = bridge

            For i = 0 To CmbType.Items.Count - 1
                Dim ci = TryCast(CmbType.Items(i), ComboBoxItem)
                If ci IsNot Nothing AndAlso CInt(ci.Tag) = CInt(action.ActionType) Then
                    CmbType.SelectedIndex = i
                    Exit For
                End If
            Next
            TxtKeyCombo.Text = action.KeyCombo
            TxtScript.Text = action.ScriptText
            CmbFreqUnit.SelectedIndex = CInt(action.FreqUnit)
            TxtN.Text = action.FreqN.ToString("0.##")
            TxtM.Text = action.FreqM.ToString("0.##")
            TxtM2.Text = action.FreqM2.ToString("0.##")
            CmbCoordMode.SelectedIndex = Math.Clamp(action.CoordMode, 0, 2)
            TxtX.Text = action.CoordX.ToString()
            TxtY.Text = action.CoordY.ToString()
            TxtX2.Text = action.CoordX2.ToString()
            TxtY2.Text = action.CoordY2.ToString()
            TxtJitter.Text = action.CoordJitter.ToString()
            ChkRestoreCursor.IsChecked = action.RestoreCursor
            TxtHoldMs.Text = action.HoldMs.ToString()
            CmbStopMode.SelectedIndex = CInt(action.StopMode)
            TxtStopVal.Text = action.StopValue.ToString("0.##")

            ChkWaitColor.IsChecked = action.WaitColorOn
            TxtColorX.Text = action.WaitColorX.ToString()
            TxtColorY.Text = action.WaitColorY.ToString()
            TxtColorHex.Text = If(String.IsNullOrWhiteSpace(action.WaitColorHex), "#FFFFFF", action.WaitColorHex)
            TxtColorTol.Text = action.WaitColorTol.ToString()

            For Each c In _coords
                CmbCoordRef.Items.Add(New ComboBoxItem With {.Content = c.DisplayLabel, .Tag = c.Id})
                If c.Id = action.CoordRefId Then CmbCoordRef.SelectedIndex = CmbCoordRef.Items.Count - 1
            Next
            If CmbCoordRef.SelectedIndex < 0 AndAlso CmbCoordRef.Items.Count > 0 Then CmbCoordRef.SelectedIndex = 0

            UpdateVisibility()
            AddHandler _bridge.HotkeyRecorded, AddressOf OnHotkeyRecorded
            AddHandler Closed, Sub()
                                   RemoveHandler _bridge.HotkeyRecorded, AddressOf OnHotkeyRecorded
                                   If _isRecording Then CoreNative.ac_cancel_hotkey_record()
                               End Sub
        End Sub

        Private Sub OnHotkeyRecorded(combo As String)
            If Not _isRecording Then Return
            _isRecording = False
            Dispatcher.Invoke(Sub()
                                  TxtKeyCombo.Text = combo
                                  BtnRecKey.Content = "录制"
                              End Sub)
        End Sub

        Private Sub OnRecordKey(sender As Object, e As RoutedEventArgs)
            If _isRecording Then
                _isRecording = False
                CoreNative.ac_cancel_hotkey_record()
                BtnRecKey.Content = "录制"
            Else
                _isRecording = True
                BtnRecKey.Content = "按下按键..."
                CoreNative.ac_begin_hotkey_record()
            End If
        End Sub

        Private Sub OnTypeChanged(sender As Object, e As SelectionChangedEventArgs)
            If IsLoaded Then UpdateVisibility()
        End Sub

        Private Sub OnFreqUnitChanged(sender As Object, e As SelectionChangedEventArgs)
            If IsLoaded Then UpdateVisibility()
        End Sub

        Private Sub OnCoordModeChanged(sender As Object, e As SelectionChangedEventArgs)
            If IsLoaded Then UpdateVisibility()
        End Sub

        Private Sub OnColorCheckChanged(sender As Object, e As RoutedEventArgs)
            If IsLoaded Then UpdateVisibility()
        End Sub

        Private Function SelectedActionType() As AcActionType
            Dim ci = TryCast(CmbType.SelectedItem, ComboBoxItem)
            If ci IsNot Nothing AndAlso ci.Tag IsNot Nothing Then
                Return CType(CInt(ci.Tag), AcActionType)
            End If
            Return AcActionType.MouseLeft
        End Function

        Private Sub UpdateVisibility()
            Dim t = SelectedActionType()
            PanelKey.Visibility = If(t = AcActionType.Key, Visibility.Visible, Visibility.Collapsed)
            PanelScript.Visibility = If(t = AcActionType.Script, Visibility.Visible, Visibility.Collapsed)
            PanelFreq.Visibility = If(t = AcActionType.Script, Visibility.Collapsed, Visibility.Visible)
            PanelCoord.Visibility = If(t = AcActionType.Key OrElse t = AcActionType.Script, Visibility.Collapsed, Visibility.Visible)

            Dim fu = CType(Math.Max(0, CmbFreqUnit.SelectedIndex), AcFreqUnit)
            If fu = AcFreqUnit.Window Then
                LblN.Text = "时间窗 (ms)"
                LblM.Text = "最少次数 m"
                PanelM2.Visibility = Visibility.Visible
            ElseIf fu = AcFreqUnit.Cps Then
                LblN.Text = "每秒次数 n"
                LblM.Text = "浮动 ±m"
                PanelM2.Visibility = Visibility.Collapsed
            Else
                LblN.Text = "间隔 n (ms)"
                LblM.Text = "浮动 ±m (ms)"
                PanelM2.Visibility = Visibility.Collapsed
            End If

            Dim cm = Math.Max(0, CmbCoordMode.SelectedIndex)
            PanelFixedCoord.Visibility = If(cm = 1, Visibility.Visible, Visibility.Collapsed)
            CmbCoordRef.Visibility = If(cm = 2, Visibility.Visible, Visibility.Collapsed)
            PanelDragEnd.Visibility = If(t = AcActionType.MouseDrag, Visibility.Visible, Visibility.Collapsed)
            PanelColorOpts.Visibility = If(ChkWaitColor.IsChecked.GetValueOrDefault(), Visibility.Visible, Visibility.Collapsed)
        End Sub

        Private Sub OnPickCoord(sender As Object, e As RoutedEventArgs)
            Dim picker As New CoordPickerOverlay()
            If picker.ShowDialog() = True Then
                TxtX.Text = picker.PickedX.ToString()
                TxtY.Text = picker.PickedY.ToString()
            End If
        End Sub

        Private Sub OnPickCoord2(sender As Object, e As RoutedEventArgs)
            Dim picker As New CoordPickerOverlay()
            If picker.ShowDialog() = True Then
                TxtX2.Text = picker.PickedX.ToString()
                TxtY2.Text = picker.PickedY.ToString()
            End If
        End Sub

        Private Sub OnPickColor(sender As Object, e As RoutedEventArgs)
            Dim picker As New CoordPickerOverlay()
            If picker.ShowDialog() = True Then
                TxtColorX.Text = picker.PickedX.ToString()
                TxtColorY.Text = picker.PickedY.ToString()
                TxtColorHex.Text = picker.PickedColorHex
            End If
        End Sub

        Private Sub OnTestAction(sender As Object, e As RoutedEventArgs)
            Dim t = SelectedActionType()
            If t = AcActionType.Key AndAlso CoreNative.ac_validate_combo(TxtKeyCombo.Text.Trim()) = 0 Then
                MessageBox.Show(Me, $"按键格式无效：{TxtKeyCombo.Text}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If
            Dim act As New AcActionDef With {
                .ActionType = CInt(t),
                .KeyCombo = TxtKeyCombo.Text.Trim(),
                .ScriptText = TxtScript.Text
            }
            Dim cm = Math.Max(0, CmbCoordMode.SelectedIndex)
            If cm = 1 Then
                act.CoordMode = CInt(AcCoordMode.Fixed)
                Integer.TryParse(TxtX.Text, act.CoordX)
                Integer.TryParse(TxtY.Text, act.CoordY)
            ElseIf cm = 2 Then
                act.CoordMode = CInt(AcCoordMode.Fixed)
                Dim selRef = TryCast(CmbCoordRef.SelectedItem, ComboBoxItem)
                If selRef IsNot Nothing AndAlso selRef.Tag IsNot Nothing Then
                    Dim refId = CInt(selRef.Tag)
                    Dim found = _coords.FirstOrDefault(Function(c) c.Id = refId)
                    If found IsNot Nothing Then
                        act.CoordX = found.X
                        act.CoordY = found.Y
                    End If
                End If
            End If
            Integer.TryParse(TxtX2.Text, act.CoordX2)
            Integer.TryParse(TxtY2.Text, act.CoordY2)
            Integer.TryParse(TxtJitter.Text, act.CoordJitter)
            Integer.TryParse(TxtHoldMs.Text, act.HoldMs)
            act.RestoreCursor = If(ChkRestoreCursor.IsChecked.GetValueOrDefault(), 1, 0)
            CoreNative.ac_test_action(act)
        End Sub

        Private Sub OnCancel(sender As Object, e As RoutedEventArgs)
            DialogResult = False
            Close()
        End Sub

        Private Sub OnSave(sender As Object, e As RoutedEventArgs)
            Dim t = SelectedActionType()
            If t = AcActionType.Key AndAlso CoreNative.ac_validate_combo(TxtKeyCombo.Text.Trim()) = 0 Then
                MessageBox.Show(Me, $"按键格式无效：{TxtKeyCombo.Text}。请点击「录制」或输入如 Ctrl+C、Space、F5。", "按键错误", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If

            _action.ActionType = t
            _action.KeyCombo = TxtKeyCombo.Text.Trim()
            _action.ScriptText = TxtScript.Text
            _action.FreqUnit = CType(Math.Max(0, CmbFreqUnit.SelectedIndex), AcFreqUnit)

            Double.TryParse(TxtN.Text, _action.FreqN)
            Double.TryParse(TxtM.Text, _action.FreqM)
            Double.TryParse(TxtM2.Text, _action.FreqM2)
            _action.CoordMode = Math.Max(0, CmbCoordMode.SelectedIndex)
            Integer.TryParse(TxtX.Text, _action.CoordX)
            Integer.TryParse(TxtY.Text, _action.CoordY)
            Integer.TryParse(TxtX2.Text, _action.CoordX2)
            Integer.TryParse(TxtY2.Text, _action.CoordY2)
            Integer.TryParse(TxtJitter.Text, _action.CoordJitter)

            Dim selRef = TryCast(CmbCoordRef.SelectedItem, ComboBoxItem)
            If selRef IsNot Nothing AndAlso selRef.Tag IsNot Nothing Then
                _action.CoordRefId = CInt(selRef.Tag)
            End If

            _action.RestoreCursor = ChkRestoreCursor.IsChecked.GetValueOrDefault()
            Integer.TryParse(TxtHoldMs.Text, _action.HoldMs)
            _action.StopMode = CType(Math.Max(0, CmbStopMode.SelectedIndex), AcStopMode)
            Double.TryParse(TxtStopVal.Text, _action.StopValue)

            _action.WaitColorOn = ChkWaitColor.IsChecked.GetValueOrDefault()
            Integer.TryParse(TxtColorX.Text, _action.WaitColorX)
            Integer.TryParse(TxtColorY.Text, _action.WaitColorY)
            _action.WaitColorHex = TxtColorHex.Text.Trim()
            Integer.TryParse(TxtColorTol.Text, _action.WaitColorTol)

            DialogResult = True
            Close()
        End Sub
    End Class

End Namespace
