Imports System.Windows
Imports System.Windows.Controls
Imports AutoClicker.Models
Imports AutoClicker.Native
Imports AutoClicker.Services

Namespace Views

    Public Class NodeEditorWindow
        Inherits Window

        Private ReadOnly _node As NodeItem
        Private ReadOnly _coords As IList(Of CoordItem)
        Private ReadOnly _bridge As EngineBridge
        Private _isRecording As Boolean = False

        Public Sub New(node As NodeItem, coords As IList(Of CoordItem), bridge As EngineBridge)
            InitializeComponent()
            UiHelpers.AnimateEntrance(Me)
            _node = node
            _coords = coords
            _bridge = bridge

            For i = 0 To CmbType.Items.Count - 1
                Dim ci = TryCast(CmbType.Items(i), ComboBoxItem)
                If ci IsNot Nothing AndAlso CInt(ci.Tag) = CInt(node.ActionType) Then
                    CmbType.SelectedIndex = i
                    Exit For
                End If
            Next
            TxtKeyCombo.Text = node.KeyCombo
            TxtScript.Text = node.ScriptText
            TxtClicks.Text = node.Clicks.ToString()
            TxtFreqN.Text = node.FreqN.ToString("0.##")
            TxtFreqM.Text = node.FreqM.ToString("0.##")
            CmbCoordMode.SelectedIndex = Math.Clamp(node.CoordMode, 0, 2)
            TxtX.Text = node.CoordX.ToString()
            TxtY.Text = node.CoordY.ToString()
            TxtX2.Text = node.CoordX2.ToString()
            TxtY2.Text = node.CoordY2.ToString()
            TxtJitter.Text = node.CoordJitter.ToString()
            ChkRestoreCursor.IsChecked = node.RestoreCursor
            TxtHoldMs.Text = node.HoldMs.ToString()
            TxtMaxMs.Text = node.MaxNodeMs.ToString()
            TxtPostMs.Text = node.PostIntervalMs.ToString()

            ChkWaitColor.IsChecked = node.WaitColorOn
            TxtColorX.Text = node.WaitColorX.ToString()
            TxtColorY.Text = node.WaitColorY.ToString()
            TxtColorHex.Text = If(String.IsNullOrWhiteSpace(node.WaitColorHex), "#FFFFFF", node.WaitColorHex)
            TxtColorTol.Text = node.WaitColorTol.ToString()

            For Each c In _coords
                CmbCoordRef.Items.Add(New ComboBoxItem With {.Content = c.DisplayLabel, .Tag = c.Id})
                If c.Id = node.CoordRefId Then CmbCoordRef.SelectedIndex = CmbCoordRef.Items.Count - 1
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
            PanelTiming.Visibility = If(t = AcActionType.Script, Visibility.Collapsed, Visibility.Visible)
            PanelCoord.Visibility = If(t = AcActionType.Key OrElse t = AcActionType.Script, Visibility.Collapsed, Visibility.Visible)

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

            _node.ActionType = t
            _node.KeyCombo = TxtKeyCombo.Text.Trim()
            _node.ScriptText = TxtScript.Text
            Integer.TryParse(TxtClicks.Text, _node.Clicks)
            If _node.Clicks < 1 Then _node.Clicks = 1
            Double.TryParse(TxtFreqN.Text, _node.FreqN)
            Double.TryParse(TxtFreqM.Text, _node.FreqM)
            _node.CoordMode = Math.Max(0, CmbCoordMode.SelectedIndex)
            Integer.TryParse(TxtX.Text, _node.CoordX)
            Integer.TryParse(TxtY.Text, _node.CoordY)
            Integer.TryParse(TxtX2.Text, _node.CoordX2)
            Integer.TryParse(TxtY2.Text, _node.CoordY2)
            Integer.TryParse(TxtJitter.Text, _node.CoordJitter)

            Dim selRef = TryCast(CmbCoordRef.SelectedItem, ComboBoxItem)
            If selRef IsNot Nothing AndAlso selRef.Tag IsNot Nothing Then
                _node.CoordRefId = CInt(selRef.Tag)
            End If

            _node.RestoreCursor = ChkRestoreCursor.IsChecked.GetValueOrDefault()
            Integer.TryParse(TxtHoldMs.Text, _node.HoldMs)
            Integer.TryParse(TxtMaxMs.Text, _node.MaxNodeMs)
            Integer.TryParse(TxtPostMs.Text, _node.PostIntervalMs)

            _node.WaitColorOn = ChkWaitColor.IsChecked.GetValueOrDefault()
            Integer.TryParse(TxtColorX.Text, _node.WaitColorX)
            Integer.TryParse(TxtColorY.Text, _node.WaitColorY)
            _node.WaitColorHex = TxtColorHex.Text.Trim()
            Integer.TryParse(TxtColorTol.Text, _node.WaitColorTol)

            DialogResult = True
            Close()
        End Sub
    End Class

End Namespace
