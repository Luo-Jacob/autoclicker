Imports System.Collections.ObjectModel
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports AutoClicker.Models
Imports AutoClicker.Native
Imports AutoClicker.Services

Namespace Views

    Public Class FlowEditorWindow
        Inherits Window

        Private ReadOnly _flow As FlowItem
        Private ReadOnly _coords As IList(Of CoordItem)
        Private ReadOnly _bridge As EngineBridge
        Private ReadOnly _workingNodes As New ObservableCollection(Of NodeItem)()
        Private _isRecording As Boolean = False
        Private _dragStart As Point
        Private _dragItem As NodeItem = Nothing

        Public Sub New(flow As FlowItem, coords As IList(Of CoordItem), bridge As EngineBridge)
            InitializeComponent()
            UiHelpers.AnimateEntrance(Me)
            _flow = flow
            _coords = coords
            _bridge = bridge

            TxtName.Text = flow.Name
            TxtHotkey.Text = flow.Hotkey
            CmbTriggerMode.SelectedIndex = If(flow.HoldMode, 1, 0)
            TxtTargetWindow.Text = flow.TargetWindow
            TxtLoops.Text = flow.LoopCount.ToString()
            TxtGlobalInt.Text = flow.GlobalIntervalMs.ToString()
            CmbStopMode.SelectedIndex = CInt(flow.StopMode)
            TxtStopVal.Text = flow.StopValue.ToString("0.##")

            For Each n In flow.Nodes
                _workingNodes.Add(CloneNode(n))
            Next
            LstNodes.ItemsSource = _workingNodes

            AddHandler _bridge.HotkeyRecorded, AddressOf OnHotkeyRecorded
            AddHandler Closed, Sub()
                                   RemoveHandler _bridge.HotkeyRecorded, AddressOf OnHotkeyRecorded
                                   If _isRecording Then CoreNative.ac_cancel_hotkey_record()
                               End Sub
        End Sub

        Private Shared Function CloneNode(src As NodeItem) As NodeItem
            Return New NodeItem With {
                .ActionType = src.ActionType, .Clicks = src.Clicks,
                .CoordMode = src.CoordMode, .CoordX = src.CoordX, .CoordY = src.CoordY,
                .CoordX2 = src.CoordX2, .CoordY2 = src.CoordY2,
                .CoordRefId = src.CoordRefId, .CoordJitter = src.CoordJitter,
                .RestoreCursor = src.RestoreCursor, .FreqN = src.FreqN, .FreqM = src.FreqM,
                .HoldMs = src.HoldMs, .MaxNodeMs = src.MaxNodeMs, .PostIntervalMs = src.PostIntervalMs,
                .WaitColorOn = src.WaitColorOn, .WaitColorX = src.WaitColorX, .WaitColorY = src.WaitColorY,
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

        Private Sub OnAddNode(sender As Object, e As RoutedEventArgs)
            Dim nd As New NodeItem()
            Dim dlg As New NodeEditorWindow(nd, _coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then _workingNodes.Add(nd)
        End Sub

        Private Sub OnEditNode(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstNodes.SelectedItem, NodeItem)
            If sel Is Nothing Then Return
            Dim dlg As New NodeEditorWindow(sel, _coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then LstNodes.Items.Refresh()
        End Sub

        Private Sub OnNodeDoubleClick(sender As Object, e As MouseButtonEventArgs)
            OnEditNode(sender, e)
        End Sub

        Private Sub OnNodeListPreviewMouseDown(sender As Object, e As MouseButtonEventArgs)
            _dragStart = e.GetPosition(Nothing)
            Dim dep = TryCast(e.OriginalSource, DependencyObject)
            While dep IsNot Nothing AndAlso Not (TypeOf dep Is ListBoxItem)
                dep = VisualTreeHelper.GetParent(dep)
            End While
            Dim lbi = TryCast(dep, ListBoxItem)
            _dragItem = TryCast(lbi?.DataContext, NodeItem)
        End Sub

        Private Sub OnNodeListMouseMove(sender As Object, e As MouseEventArgs)
            If e.LeftButton <> MouseButtonState.Pressed OrElse _dragItem Is Nothing Then Return
            Dim diff = _dragStart - e.GetPosition(Nothing)
            If Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance OrElse
               Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance Then
                DragDrop.DoDragDrop(LstNodes, _dragItem, DragDropEffects.Move)
                _dragItem = Nothing
            End If
        End Sub

        Private Sub OnNodeListDrop(sender As Object, e As DragEventArgs)
            Dim dropped = TryCast(e.Data.GetData(GetType(NodeItem)), NodeItem)
            If dropped Is Nothing Then Return
            Dim dep = TryCast(e.OriginalSource, DependencyObject)
            While dep IsNot Nothing AndAlso Not (TypeOf dep Is ListBoxItem)
                dep = VisualTreeHelper.GetParent(dep)
            End While
            Dim targetItem = TryCast(TryCast(dep, ListBoxItem)?.DataContext, NodeItem)
            Dim oldIdx = _workingNodes.IndexOf(dropped)
            Dim newIdx = If(targetItem IsNot Nothing, _workingNodes.IndexOf(targetItem), _workingNodes.Count - 1)
            If oldIdx >= 0 AndAlso newIdx >= 0 AndAlso oldIdx <> newIdx Then
                _workingNodes.Move(oldIdx, newIdx)
                LstNodes.SelectedIndex = newIdx
            End If
        End Sub

        Private Sub OnMoveUp(sender As Object, e As RoutedEventArgs)
            Dim idx = LstNodes.SelectedIndex
            If idx > 0 Then
                _workingNodes.Move(idx, idx - 1)
                LstNodes.SelectedIndex = idx - 1
            End If
        End Sub

        Private Sub OnMoveDown(sender As Object, e As RoutedEventArgs)
            Dim idx = LstNodes.SelectedIndex
            If idx >= 0 AndAlso idx < _workingNodes.Count - 1 Then
                _workingNodes.Move(idx, idx + 1)
                LstNodes.SelectedIndex = idx + 1
            End If
        End Sub

        Private Sub OnRemoveNode(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstNodes.SelectedItem, NodeItem)
            If sel IsNot Nothing Then _workingNodes.Remove(sel)
        End Sub

        Private Sub OnCancel(sender As Object, e As RoutedEventArgs)
            DialogResult = False
            Close()
        End Sub

        Private Sub OnSave(sender As Object, e As RoutedEventArgs)
            If _workingNodes.Count = 0 Then
                MessageBox.Show(Me, "请至少添加一个节点。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If
            Dim hk = TxtHotkey.Text.Trim()
            If Not String.IsNullOrEmpty(hk) AndAlso CoreNative.ac_validate_combo(hk) = 0 Then
                MessageBox.Show(Me, $"热键格式无效：{hk}", "热键错误", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If

            _flow.Name = If(String.IsNullOrWhiteSpace(TxtName.Text), "节点流程", TxtName.Text.Trim())
            _flow.Hotkey = hk
            _flow.HoldMode = (CmbTriggerMode.SelectedIndex = 1)
            _flow.TargetWindow = TxtTargetWindow.Text.Trim()
            Integer.TryParse(TxtLoops.Text, _flow.LoopCount)
            Integer.TryParse(TxtGlobalInt.Text, _flow.GlobalIntervalMs)
            _flow.StopMode = CType(Math.Max(0, CmbStopMode.SelectedIndex), AcStopMode)
            Double.TryParse(TxtStopVal.Text, _flow.StopValue)
            _flow.Nodes.Clear()
            For Each n In _workingNodes
                _flow.Nodes.Add(n)
            Next
            _flow.RefreshDisplay()
            DialogResult = True
            Close()
        End Sub
    End Class

End Namespace
