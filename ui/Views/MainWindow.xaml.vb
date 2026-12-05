Imports System.ComponentModel
Imports System.Diagnostics
Imports System.IO
Imports System.Security.Principal
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Animation
Imports System.Windows.Media.Imaging
Imports System.Windows.Threading
Imports AutoClicker.Models
Imports AutoClicker.Native
Imports AutoClicker.Services
Imports Microsoft.Win32

Namespace Views

    Public Class MainWindow
        Inherits Window

        Private ReadOnly _config As RootConfig
        Private ReadOnly _bridge As New EngineBridge()
        Private ReadOnly _tray As New TrayService()
        Private ReadOnly _pollTimer As New DispatcherTimer() With {.Interval = TimeSpan.FromMilliseconds(35)}

        Private _activeProfile As ProfileData
        Private _currentTab As Integer = 0
        Private _suppressSettings As Boolean = True
        Private _isRecordingEmg As Boolean = False
        Private _forceExit As Boolean = False
        Private _pulseRunning As Boolean = False
        Private _logsOpen As Boolean = False
        Private _lastWaitReason As Integer = 0
        Private _hud As MiniHudWindow = Nothing

        Public Sub New(Optional startMinimized As Boolean = False)
            InitializeComponent()
            UiHelpers.AnimateEntrance(Me)

            _config = ConfigService.Load()
            _activeProfile = _config.Profiles.FirstOrDefault(Function(p) p.Name = _config.ActiveProfileName)
            If _activeProfile Is Nothing Then _activeProfile = _config.Profiles(0)

            _bridge.Initialize()
            AddHandler _bridge.HotkeyRecorded, AddressOf OnEmgHotkeyRecorded
            AddHandler _bridge.EmergencyStopped, AddressOf OnEmergencyStopped
            AddHandler _bridge.StateChanged, AddressOf OnEngineStateChanged
            AddHandler _bridge.LogMessage, AddressOf AppendLog

            If IsRunningAsAdmin() Then
                BtnAdmin.Content = "🛡 管理员"
                BtnAdmin.IsEnabled = False
                AppendLog("已以管理员权限运行")
            Else
                AppendLog("当前为标准用户权限（如需向管理员窗口注入可点击提权）")
            End If

            AddHandler _tray.ShowRequested, Sub() RestoreFromTray()
            AddHandler _tray.EmergencyStopRequested, Sub() _bridge.EmergencyStopAll()
            AddHandler _tray.ExitRequested, Sub()
                                                _forceExit = True
                                                Close()
                                            End Sub

            AddHandler _pollTimer.Tick, AddressOf OnPollTick
            _pollTimer.Start()

            LoadUiFromConfig()
            ThemeService.ApplyTheme(_config.Settings, animate:=False)
            ApplyBackgroundImage()
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)

            If _config.Settings.ShowMiniHud Then
                ShowHud()
            End If

            If startMinimized Then
                WindowState = WindowState.Minimized
                Hide()
            End If
        End Sub

        Private Sub LoadUiFromConfig()
            _suppressSettings = True
            CmbProfiles.ItemsSource = _config.Profiles
            CmbProfiles.DisplayMemberPath = "Name"
            CmbProfiles.SelectedItem = _activeProfile

            BindProfileLists()

            TxtScriptEditor.Text = _config.SavedScript
            UpdateLineNumbers()
            TxtConfigPath.Text = $"配置: {ConfigService.ConfigPath}"

            Dim s = _config.Settings
            TxtEmgHotkey.Text = s.EmergencyHotkey
            BtnEmergency.Content = $"■ 急停 ({s.EmergencyHotkey})"
            ChkF12Emg.IsChecked = s.EnableF12Emergency
            ChkMinToTray.IsChecked = s.MinimizeToTrayOnClose
            ChkAutoStart.IsChecked = s.AutoStart
            ChkStartTray.IsChecked = s.StartMinimizedToTray
            ChkGlobalRestore.IsChecked = s.RestoreCursorGlobal
            ChkAdvScript.IsChecked = s.EnableAdvancedScript
            ChkDarkTheme.IsChecked = s.DarkTheme
            ChkAnimations.IsChecked = s.EnableAnimations
            ChkBadges.IsChecked = s.ShowStatusBadges
            CmbAccent.SelectedIndex = Math.Clamp(s.AccentIndex, 0, 4)
            SldRadius.Value = Math.Clamp(s.CornerRadius, 6, 26)
            SldOpacity.Value = Math.Clamp(s.PanelOpacity, 0.1, 0.95)
            PanelBadges.Visibility = If(s.ShowStatusBadges, Visibility.Visible, Visibility.Collapsed)
            _suppressSettings = False
        End Sub

        Private Sub BindProfileLists()
            LstBindings.ItemsSource = _activeProfile.Bindings
            LstFlows.ItemsSource = _activeProfile.Flows
            LstCoords.ItemsSource = _activeProfile.Coords
        End Sub

        Private Sub SaveAll()
            _config.SavedScript = TxtScriptEditor.Text
            ConfigService.Save(_config)
        End Sub

        ' ---- Window Chrome & Tray ----
        Private Sub OnMinimizeClick(sender As Object, e As RoutedEventArgs)
            WindowState = WindowState.Minimized
        End Sub

        Private Sub OnMaximizeClick(sender As Object, e As RoutedEventArgs)
            If WindowState = WindowState.Maximized Then
                WindowState = WindowState.Normal
                BtnMaximize.Content = "□"
            Else
                WindowState = WindowState.Maximized
                BtnMaximize.Content = "❐"
            End If
        End Sub

        Private Sub OnCloseClick(sender As Object, e As RoutedEventArgs)
            Close()
        End Sub

        Private Sub OnResetClicks(sender As Object, e As RoutedEventArgs)
            CoreNative.ac_reset_click_count()
            TxtTotalClicks.Text = "总点击: 0"
            AppendLog("已清零总点击计数")
        End Sub

        Private Shared Function IsRunningAsAdmin() As Boolean
            Try
                Using id = WindowsIdentity.GetCurrent()
                    Dim p As New WindowsPrincipal(id)
                    Return p.IsInRole(WindowsBuiltInRole.Administrator)
                End Using
            Catch
                Return False
            End Try
        End Function

        Private Sub OnElevateAdminClick(sender As Object, e As RoutedEventArgs)
            If IsRunningAsAdmin() Then Return
            Try
                Dim exePath = Environment.ProcessPath
                If String.IsNullOrEmpty(exePath) Then Return
                Dim psi As New ProcessStartInfo(exePath, "--elevate") With {
                    .UseShellExecute = True,
                    .Verb = "runas"
                }
                Process.Start(psi)
                _forceExit = True
                Close()
            Catch
            End Try
        End Sub

        Private Sub AppendLog(msg As String)
            If LstLogs Is Nothing Then Return
            Dispatcher.BeginInvoke(
                Sub()
                    LstLogs.Items.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {msg}")
                    While LstLogs.Items.Count > 120
                        LstLogs.Items.RemoveAt(LstLogs.Items.Count - 1)
                    End While
                End Sub)
        End Sub

        Private Sub OnToggleLogs(sender As Object, e As RoutedEventArgs)
            _logsOpen = Not _logsOpen
            Dim targetH As Double = If(_logsOpen, 130, 0)
            Dim targetOp As Double = If(_logsOpen, 1.0, 0.0)
            If _config.Settings.EnableAnimations Then
                Dim ease As New CubicEase With {.EasingMode = EasingMode.EaseOut}
                LogDrawer.BeginAnimation(HeightProperty, New DoubleAnimation(targetH, TimeSpan.FromMilliseconds(220)) With {.EasingFunction = ease})
                LogDrawer.BeginAnimation(OpacityProperty, New DoubleAnimation(targetOp, TimeSpan.FromMilliseconds(200)) With {.EasingFunction = ease})
            Else
                LogDrawer.BeginAnimation(HeightProperty, Nothing)
                LogDrawer.BeginAnimation(OpacityProperty, Nothing)
                LogDrawer.Height = targetH
                LogDrawer.Opacity = targetOp
            End If
        End Sub

        Private Sub OnClearLogs(sender As Object, e As RoutedEventArgs)
            LstLogs.Items.Clear()
        End Sub

        Protected Overrides Sub OnClosing(e As CancelEventArgs)
            If Not _forceExit AndAlso _config.Settings.MinimizeToTrayOnClose Then
                e.Cancel = True
                Hide()
                Return
            End If
            SaveAll()
            _pollTimer.Stop()
            _bridge.EmergencyStopAll()
            _bridge.Shutdown()
            If _hud IsNot Nothing Then
                _hud.Close()
                _hud = Nothing
            End If
            _tray.Dispose()
            MyBase.OnClosing(e)
        End Sub

        Public Sub RestoreFromTray()
            Show()
            WindowState = WindowState.Normal
            Activate()
        End Sub

        Private Sub OnToggleHud(sender As Object, e As RoutedEventArgs)
            If _hud Is Nothing Then
                ShowHud()
                _config.Settings.ShowMiniHud = True
            Else
                _hud.Close()
                _hud = Nothing
                _config.Settings.ShowMiniHud = False
            End If
            SaveAll()
        End Sub

        Private Sub ShowHud()
            If _hud IsNot Nothing Then Return
            _hud = New MiniHudWindow()
            AddHandler _hud.EmergencyStopRequested, Sub() _bridge.EmergencyStopAll()
            _hud.Show()
        End Sub

        ' ---- Polling & Status Pulse ----
        Private Sub OnPollTick(sender As Object, e As EventArgs)
            _bridge.Poll(_activeProfile, _config.Settings)

            Dim stats As New AcGlobalStats()
            CoreNative.ac_get_stats(stats)
            TxtTotalClicks.Text = $"总点击: {stats.TotalClicks:N0}"
            If _hud IsNot Nothing Then
                _hud.UpdateState(stats.ActiveRuns, stats.TotalClicks, stats.EmergencyStopped <> 0, stats.WaitReason)
            End If

            If stats.ActiveRuns > 0 Then
                If stats.WaitReason <> _lastWaitReason Then
                    _lastWaitReason = stats.WaitReason
                    If stats.WaitReason = 1 Then AppendLog("目标窗口不在前台，已自动暂停等待...")
                    If stats.WaitReason = 2 Then AppendLog("正在等待指定像素颜色匹配...")
                End If
                If stats.WaitReason = 1 Then
                    TxtGlobalStatus.Text = "等待目标窗口..."
                    StatusDot.Fill = DirectCast(Application.Current.Resources("WarnBrush"), Brush)
                ElseIf stats.WaitReason = 2 Then
                    TxtGlobalStatus.Text = "等待屏幕颜色..."
                    StatusDot.Fill = DirectCast(Application.Current.Resources("WarnBrush"), Brush)
                Else
                    TxtGlobalStatus.Text = $"运行中 ({stats.ActiveRuns})"
                    StatusDot.Fill = DirectCast(Application.Current.Resources("AccentBrush"), Brush)
                End If
                StartDotPulse()
            ElseIf stats.EmergencyStopped <> 0 Then
                _lastWaitReason = 0
                TxtGlobalStatus.Text = "已急停"
                StatusDot.Fill = DirectCast(Application.Current.Resources("DangerBrush"), Brush)
                StopDotPulse()
            Else
                _lastWaitReason = 0
                TxtGlobalStatus.Text = "就绪"
                StatusDot.Fill = DirectCast(Application.Current.Resources("SuccessBrush"), Brush)
                StopDotPulse()
            End If
        End Sub

        Private Sub StartDotPulse()
            If _pulseRunning OrElse Not _config.Settings.EnableAnimations Then Return
            _pulseRunning = True
            Dim anim As New DoubleAnimation(1.0, 0.25, TimeSpan.FromMilliseconds(550)) With {
                .AutoReverse = True,
                .RepeatBehavior = RepeatBehavior.Forever
            }
            StatusDot.BeginAnimation(UIElement.OpacityProperty, anim)
        End Sub

        Private Sub StopDotPulse()
            If Not _pulseRunning Then Return
            _pulseRunning = False
            StatusDot.BeginAnimation(UIElement.OpacityProperty, Nothing)
            StatusDot.Opacity = 1.0
        End Sub

        Private Sub OnEmergencyStopped()
            Dispatcher.Invoke(Sub() TxtGlobalStatus.Text = "已急停")
        End Sub

        Private Sub OnEngineStateChanged()
            ' Observable properties on BindingGroup/FlowItem update UI automatically
        End Sub

        Private Sub OnEmergencyStopClick(sender As Object, e As RoutedEventArgs)
            _bridge.EmergencyStopAll()
        End Sub

        ' ---- Animated Segmented Tab Bar ----
        Private Sub OnTabClick(sender As Object, e As RoutedEventArgs)
            Dim btn = TryCast(sender, Button)
            If btn Is Nothing OrElse btn.Tag Is Nothing Then Return
            Dim idx = CInt(btn.Tag)
            SwitchTab(idx)
        End Sub

        Private Sub SwitchTab(idx As Integer)
            If idx = _currentTab Then Return
            _currentTab = idx

            Dim buttons As Button() = {TabBtn0, TabBtn1, TabBtn2, TabBtn3, TabBtn4}
            Dim pages As FrameworkElement() = {Page0, Page1, Page2, Page3, Page4}

            Dim targetX As Double = 0
            For i = 0 To buttons.Length - 1
                If i < idx Then targetX += buttons(i).ActualWidth
                buttons(i).Foreground = If(i = idx,
                    Brushes.White,
                    DirectCast(Application.Current.Resources("TextSecondaryBrush"), Brush))
                pages(i).Visibility = If(i = idx, Visibility.Visible, Visibility.Collapsed)
            Next

            Dim targetW = buttons(idx).ActualWidth
            If _config.Settings.EnableAnimations Then
                Dim ease As New CubicEase With {.EasingMode = EasingMode.EaseOut}
                TabIndicatorTranslate.BeginAnimation(TranslateTransform.XProperty,
                    New DoubleAnimation(targetX, TimeSpan.FromMilliseconds(220)) With {.EasingFunction = ease})
                TabIndicator.BeginAnimation(WidthProperty,
                    New DoubleAnimation(targetW, TimeSpan.FromMilliseconds(220)) With {.EasingFunction = ease})
                UiHelpers.AnimateContentSwap(pages(idx), True)
            Else
                TabIndicatorTranslate.BeginAnimation(TranslateTransform.XProperty, Nothing)
                TabIndicator.BeginAnimation(WidthProperty, Nothing)
                TabIndicatorTranslate.X = targetX
                TabIndicator.Width = targetW
            End If
        End Sub

        ' ---- Profile Management ----
        Private Sub OnProfileChanged(sender As Object, e As SelectionChangedEventArgs)
            If _suppressSettings Then Return
            Dim sel = TryCast(CmbProfiles.SelectedItem, ProfileData)
            If sel Is Nothing OrElse sel Is _activeProfile Then Return
            _bridge.EmergencyStopAll()
            _activeProfile = sel
            _config.ActiveProfileName = sel.Name
            BindProfileLists()
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)
            SaveAll()
        End Sub

        Private Sub OnExportProfile(sender As Object, e As RoutedEventArgs)
            Dim dlg As New SaveFileDialog With {
                .Title = "导出当前方案",
                .Filter = "方案文件 (*.json)|*.json",
                .FileName = $"{_activeProfile.Name}.json"
            }
            If dlg.ShowDialog() = True Then
                Try
                    Dim opts As New System.Text.Json.JsonSerializerOptions With {.WriteIndented = True}
                    File.WriteAllText(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(_activeProfile, opts))
                Catch ex As Exception
                    MessageBox.Show(Me, $"导出失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error)
                End Try
            End If
        End Sub

        Private Sub OnImportProfile(sender As Object, e As RoutedEventArgs)
            Dim dlg As New OpenFileDialog With {
                .Title = "导入方案",
                .Filter = "方案文件 (*.json)|*.json"
            }
            If dlg.ShowDialog() = True Then
                Try
                    Dim prof = System.Text.Json.JsonSerializer.Deserialize(Of ProfileData)(File.ReadAllText(dlg.FileName))
                    If prof Is Nothing Then Return
                    Dim baseName = If(String.IsNullOrWhiteSpace(prof.Name), "导入方案", prof.Name)
                    Dim name = baseName
                    Dim idx = 2
                    While _config.Profiles.Any(Function(p) p.Name = name)
                        name = $"{baseName} ({idx})"
                        idx += 1
                    End While
                    prof.Name = name
                    _config.Profiles.Add(prof)
                    _activeProfile = prof
                    _config.ActiveProfileName = name
                    CmbProfiles.SelectedItem = prof
                    BindProfileLists()
                    _bridge.SyncHotkeys(_activeProfile, _config.Settings)
                    SaveAll()
                Catch ex As Exception
                    MessageBox.Show(Me, $"导入失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error)
                End Try
            End If
        End Sub

        Private Sub OnSaveProfileAs(sender As Object, e As RoutedEventArgs)
            Dim name = UiHelpers.PromptText(Me, "另存方案", "请输入新方案名称：", _activeProfile.Name & " 副本")
            If String.IsNullOrWhiteSpace(name) Then Return
            If _config.Profiles.Any(Function(p) p.Name = name) Then
                MessageBox.Show(Me, "方案名称已存在。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If
            ' Deep clone via JSON
            Dim json = System.Text.Json.JsonSerializer.Serialize(_activeProfile)
            Dim copy = System.Text.Json.JsonSerializer.Deserialize(Of ProfileData)(json)
            If copy Is Nothing Then Return
            copy.Name = name
            _config.Profiles.Add(copy)
            _activeProfile = copy
            _config.ActiveProfileName = name
            CmbProfiles.SelectedItem = copy
            BindProfileLists()
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)
            SaveAll()
        End Sub

        Private Sub OnDeleteProfile(sender As Object, e As RoutedEventArgs)
            If _config.Profiles.Count <= 1 Then
                MessageBox.Show(Me, "至少保留一个方案。", "提示", MessageBoxButton.OK, MessageBoxImage.Information)
                Return
            End If
            _bridge.EmergencyStopAll()
            _config.Profiles.Remove(_activeProfile)
            _activeProfile = _config.Profiles(0)
            _config.ActiveProfileName = _activeProfile.Name
            CmbProfiles.SelectedItem = _activeProfile
            BindProfileLists()
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)
            SaveAll()
        End Sub

        ' ---- Basic Clicks CRUD ----
        Private Sub OnAddBinding(sender As Object, e As RoutedEventArgs)
            Dim nextId = If(_activeProfile.Bindings.Count = 0, 1, _activeProfile.Bindings.Max(Function(item) item.Id) + 1)
            Dim b As New BindingGroup With {.Id = nextId, .Name = $"绑定 #{nextId}", .Hotkey = ""}
            b.Actions.Add(New ActionConfig())
            Dim dlg As New BindingEditorWindow(b, _activeProfile.Coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                _activeProfile.Bindings.Add(b)
                SyncHotkeysAndWarn()
                SaveAll()
            End If
        End Sub

        Private Sub OnEditBinding(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstBindings.SelectedItem, BindingGroup)
            If sel Is Nothing Then Return
            Dim dlg As New BindingEditorWindow(sel, _activeProfile.Coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                SyncHotkeysAndWarn()
                SaveAll()
            End If
        End Sub

        Private Sub OnBindingDoubleClick(sender As Object, e As MouseButtonEventArgs)
            OnEditBinding(sender, e)
        End Sub

        Private Sub OnScheduleBinding(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstBindings.SelectedItem, BindingGroup)
            If sel Is Nothing Then Return
            Dim dlg As New ScheduleWindow(sel.Schedule) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                _bridge.ArmSchedule(sel, sel.Schedule)
                SaveAll()
            End If
        End Sub

        Private Sub OnDeleteBinding(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstBindings.SelectedItem, BindingGroup)
            If sel Is Nothing Then Return
            _bridge.StopTarget(sel)
            _activeProfile.Bindings.Remove(sel)
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)
            SaveAll()
        End Sub

        Private Sub OnToggleBindingRow(sender As Object, e As RoutedEventArgs)
            Dim btn = TryCast(sender, Button)
            Dim b = TryCast(btn?.DataContext, BindingGroup)
            If b IsNot Nothing Then _bridge.ToggleBinding(b, _activeProfile, _config.Settings)
        End Sub

        Private Sub OnCtxToggleBinding(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstBindings.SelectedItem, BindingGroup)
            If sel IsNot Nothing Then _bridge.ToggleBinding(sel, _activeProfile, _config.Settings)
        End Sub

        Private Sub OnCloneBinding(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstBindings.SelectedItem, BindingGroup)
            If sel Is Nothing Then Return
            Dim copy = System.Text.Json.JsonSerializer.Deserialize(Of BindingGroup)(System.Text.Json.JsonSerializer.Serialize(sel))
            If copy Is Nothing Then Return
            copy.Id = If(_activeProfile.Bindings.Count = 0, 1, _activeProfile.Bindings.Max(Function(item) item.Id) + 1)
            copy.Name = sel.Name & " 副本"
            copy.Hotkey = ""
            _activeProfile.Bindings.Add(copy)
            SaveAll()
        End Sub

        Private Sub OnCancelScheduleBinding(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstBindings.SelectedItem, BindingGroup)
            If sel IsNot Nothing Then
                _bridge.CancelSchedule(sel)
                SaveAll()
            End If
        End Sub

        ' ---- Node Flows CRUD ----
        Private Sub SyncHotkeysAndWarn()
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)
            Dim conflicts = EngineBridge.FindHotkeyConflicts(_activeProfile, _config.Settings)
            If conflicts.Count > 0 Then
                MessageBox.Show(Me, "检测到以下热键冲突，可能导致部分触发异常：" & vbCrLf & String.Join(vbCrLf, conflicts),
                                "热键冲突提醒", MessageBoxButton.OK, MessageBoxImage.Warning)
            End If
        End Sub

        Private Sub OnOpenMacroRecorder(sender As Object, e As RoutedEventArgs)
            Dim rec As New MacroRecorderWindow() With {.Owner = Me}
            If rec.ShowDialog() = True AndAlso rec.ResultFlow IsNot Nothing Then
                Dim nextId = If(_activeProfile.Flows.Count = 0, 1001, _activeProfile.Flows.Max(Function(item) item.Id) + 1)
                rec.ResultFlow.Id = nextId
                _activeProfile.Flows.Add(rec.ResultFlow)
                SaveAll()
            End If
        End Sub

        Private Sub OnAddFlow(sender As Object, e As RoutedEventArgs)
            Dim nextId = If(_activeProfile.Flows.Count = 0, 1001, _activeProfile.Flows.Max(Function(item) item.Id) + 1)
            Dim f As New FlowItem With {.Id = nextId, .Name = $"流程 #{nextId - 1000}", .Hotkey = ""}
            f.Nodes.Add(New NodeItem())
            Dim dlg As New FlowEditorWindow(f, _activeProfile.Coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                _activeProfile.Flows.Add(f)
                SyncHotkeysAndWarn()
                SaveAll()
            End If
        End Sub

        Private Sub OnEditFlow(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstFlows.SelectedItem, FlowItem)
            If sel Is Nothing Then Return
            Dim dlg As New FlowEditorWindow(sel, _activeProfile.Coords, _bridge) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                SyncHotkeysAndWarn()
                SaveAll()
            End If
        End Sub

        Private Sub OnFlowDoubleClick(sender As Object, e As MouseButtonEventArgs)
            OnEditFlow(sender, e)
        End Sub

        Private Sub OnScheduleFlow(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstFlows.SelectedItem, FlowItem)
            If sel Is Nothing Then Return
            Dim dlg As New ScheduleWindow(sel.Schedule) With {.Owner = Me}
            If dlg.ShowDialog() = True Then
                _bridge.ArmSchedule(sel, sel.Schedule)
                SaveAll()
            End If
        End Sub

        Private Sub OnDeleteFlow(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstFlows.SelectedItem, FlowItem)
            If sel Is Nothing Then Return
            _bridge.StopTarget(sel)
            _activeProfile.Flows.Remove(sel)
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)
            SaveAll()
        End Sub

        Private Sub OnToggleFlowRow(sender As Object, e As RoutedEventArgs)
            Dim btn = TryCast(sender, Button)
            Dim f = TryCast(btn?.DataContext, FlowItem)
            If f IsNot Nothing Then _bridge.ToggleFlow(f, _activeProfile, _config.Settings)
        End Sub

        Private Sub OnCtxToggleFlow(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstFlows.SelectedItem, FlowItem)
            If sel IsNot Nothing Then _bridge.ToggleFlow(sel, _activeProfile, _config.Settings)
        End Sub

        Private Sub OnCloneFlow(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstFlows.SelectedItem, FlowItem)
            If sel Is Nothing Then Return
            Dim copy = System.Text.Json.JsonSerializer.Deserialize(Of FlowItem)(System.Text.Json.JsonSerializer.Serialize(sel))
            If copy Is Nothing Then Return
            copy.Id = If(_activeProfile.Flows.Count = 0, 1001, _activeProfile.Flows.Max(Function(item) item.Id) + 1)
            copy.Name = sel.Name & " 副本"
            copy.Hotkey = ""
            _activeProfile.Flows.Add(copy)
            SaveAll()
        End Sub

        Private Sub OnCancelScheduleFlow(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstFlows.SelectedItem, FlowItem)
            If sel IsNot Nothing Then
                _bridge.CancelSchedule(sel)
                SaveAll()
            End If
        End Sub

        ' ---- Coordinate Library ----
        Private Sub OnPickNewCoord(sender As Object, e As RoutedEventArgs)
            Dim picker As New CoordPickerOverlay()
            If picker.ShowDialog() = True Then
                Dim nextId = If(_activeProfile.Coords.Count = 0, 1, _activeProfile.Coords.Max(Function(c) c.Id) + 1)
                Dim name = UiHelpers.PromptText(Me, "坐标命名", "请输入该坐标的名称：", $"点位 #{nextId}")
                If String.IsNullOrWhiteSpace(name) Then name = $"点位 #{nextId}"
                _activeProfile.Coords.Add(New CoordItem With {
                    .Id = nextId,
                    .Name = name,
                    .X = picker.PickedX,
                    .Y = picker.PickedY
                })
                SaveAll()
            End If
        End Sub

        Private Sub OnRenameCoord(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstCoords.SelectedItem, CoordItem)
            If sel Is Nothing Then Return
            Dim name = UiHelpers.PromptText(Me, "重命名坐标", "请输入新名称：", sel.Name)
            If Not String.IsNullOrWhiteSpace(name) Then
                sel.Name = name
                LstCoords.Items.Refresh()
                SaveAll()
            End If
        End Sub

        Private Sub OnRepickCoord(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstCoords.SelectedItem, CoordItem)
            If sel Is Nothing Then Return
            Dim picker As New CoordPickerOverlay()
            If picker.ShowDialog() = True Then
                sel.X = picker.PickedX
                sel.Y = picker.PickedY
                LstCoords.Items.Refresh()
                SaveAll()
            End If
        End Sub

        Private Sub OnDeleteCoord(sender As Object, e As RoutedEventArgs)
            Dim sel = TryCast(LstCoords.SelectedItem, CoordItem)
            If sel IsNot Nothing Then
                _activeProfile.Coords.Remove(sel)
                SaveAll()
            End If
        End Sub

        ' ---- Pseudo-C Script Studio ----
        Private Sub OnScriptScrollChanged(sender As Object, e As ScrollChangedEventArgs)
            If LineNumScroll IsNot Nothing Then
                LineNumScroll.ScrollToVerticalOffset(e.VerticalOffset)
            End If
        End Sub

        Private Sub OnScriptTextChanged(sender As Object, e As TextChangedEventArgs)
            UpdateLineNumbers()
        End Sub

        Private Sub UpdateLineNumbers()
            If TxtLineNumbers Is Nothing OrElse TxtScriptEditor Is Nothing Then Return
            Dim lines = Math.Max(1, TxtScriptEditor.Text.Split(ControlChars.Lf).Length)
            Dim sb As New System.Text.StringBuilder()
            For i = 1 To lines
                If i > 1 Then sb.AppendLine()
                sb.Append(i)
            Next
            TxtLineNumbers.Text = sb.ToString()
        End Sub

        Private Sub OnScriptTemplateChanged(sender As Object, e As SelectionChangedEventArgs)
            If Not IsLoaded OrElse CmbScriptTemplates.SelectedIndex <= 0 Then Return
            Select Case CmbScriptTemplates.SelectedIndex
                Case 1
                    TxtScriptEditor.Text =
                        "hotkey(""Ctrl+Alt+S"");" & vbCrLf &
                        "int i;" & vbCrLf &
                        "for (i = 0; i < 10; i++) {" & vbCrLf &
                        "    left(mouse());" & vbCrLf &
                        "    pause(rand(80, 160));" & vbCrLf &
                        "}"
                Case 2
                    TxtScriptEditor.Text =
                        "hotkey(""Ctrl+Alt+S"");" & vbCrLf &
                        "while (!stopped()) {" & vbCrLf &
                        "    left(400, 300);" & vbCrLf &
                        "    pause(200);" & vbCrLf &
                        "    left(800, 500);" & vbCrLf &
                        "    pause(500);" & vbCrLf &
                        "}"
                Case 3
                    TxtScriptEditor.Text =
                        "hotkey(""Ctrl+Alt+S"");" & vbCrLf &
                        "int i;" & vbCrLf &
                        "for (i = 0; i < 5; i++) {" & vbCrLf &
                        "    keyboard(""Space"");" & vbCrLf &
                        "    pause(100);" & vbCrLf &
                        "    right();" & vbCrLf &
                        "    pause(250);" & vbCrLf &
                        "}"
            End Select
            CmbScriptTemplates.SelectedIndex = 0
        End Sub

        Private Sub JumpToScriptLine(lineNo As Integer)
            If lineNo <= 0 Then Return
            Dim text = TxtScriptEditor.Text
            Dim curLine = 1
            Dim charIdx = 0
            While curLine < lineNo AndAlso charIdx < text.Length
                If text(charIdx) = ControlChars.Lf Then curLine += 1
                charIdx += 1
            End While
            TxtScriptEditor.Focus()
            TxtScriptEditor.CaretIndex = Math.Min(charIdx, text.Length)
        End Sub

        Private Sub OnScriptSelectionChanged(sender As Object, e As RoutedEventArgs)
            If TxtScriptHint Is Nothing OrElse TxtScriptEditor Is Nothing Then Return
            Dim pos = TxtScriptEditor.CaretIndex
            Dim txt = TxtScriptEditor.Text
            Dim start = Math.Max(0, pos - 24)
            Dim seg = txt.Substring(start, pos - start).ToLowerInvariant()
            If seg.Contains("drag") Then
                TxtScriptHint.Text = "签名：drag(x1, y1, x2, y2, durationMs) — 从 (x1,y1) 按住左键平滑拖到 (x2,y2)"
            ElseIf seg.Contains("move") Then
                TxtScriptHint.Text = "签名：move(x, y) 或 move(point(x, y)) — 移动鼠标光标到指定坐标"
            ElseIf seg.Contains("pixel") Then
                TxtScriptHint.Text = "签名：pixel(x, y) — 返回屏幕坐标 (x,y) 的 0xRRGGBB 颜色值，如 pixel(100,200) == 16777215"
            ElseIf seg.Contains("wheel") Then
                TxtScriptHint.Text = "签名：wheel(delta) — 滚动滚轮（120 为向上一格，-120 为向下一格）"
            ElseIf seg.Contains("dblclick") Then
                TxtScriptHint.Text = "签名：dblclick() / dblclick(x, y) — 鼠标左键快速双击"
            ElseIf seg.Contains("keyboard") OrElse seg.Contains("hotkey") Then
                TxtScriptHint.Text = "签名：keyboard(""Ctrl+Shift+F5"") / hotkey(""Ctrl+Alt+X"") — 模拟按键组合或首行声明启动热键"
            ElseIf seg.Contains("pause") Then
                TxtScriptHint.Text = "签名：pause(ms) — 等待指定毫秒，可被急停立即中断"
            ElseIf seg.Contains("rand") Then
                TxtScriptHint.Text = "签名：rand() / rand(min, max) — 生成随机整数（如 pause(rand(80, 150));）"
            Else
                TxtScriptHint.Text = "函数提示：left(x,y) · right() · dblclick() · move(x,y) · drag(x1,y1,x2,y2,ms) · wheel(n) · pixel(x,y) · pause(ms)"
            End If
        End Sub

        Private Sub OnInsertSnippet(sender As Object, e As RoutedEventArgs)
            Dim btn = TryCast(sender, Button)
            Dim snip = TryCast(btn?.Tag, String)
            If String.IsNullOrEmpty(snip) Then Return
            Dim idx = TxtScriptEditor.CaretIndex
            TxtScriptEditor.Text = TxtScriptEditor.Text.Insert(idx, snip & vbCrLf)
            TxtScriptEditor.CaretIndex = idx + snip.Length + 2
            TxtScriptEditor.Focus()
        End Sub

        Private Sub OnValidateScript(sender As Object, e As RoutedEventArgs)
            Dim res As New AcScriptValidation()
            CoreNative.ac_script_validate(TxtScriptEditor.Text, res)
            If res.Valid <> 0 Then
                Dim hk = If(String.IsNullOrEmpty(res.DeclaredHotkey), "无声明热键", $"声明热键: {res.DeclaredHotkey}")
                TxtScriptStatus.Text = $"✓ 语法检查通过 ({hk})"
                TxtScriptStatus.Foreground = DirectCast(Application.Current.Resources("SuccessBrush"), Brush)
            Else
                TxtScriptStatus.Text = $"✗ 语法错误 (第 {res.ErrorLine} 行, 第 {res.ErrorCol} 列): {res.ErrorMsg}"
                TxtScriptStatus.Foreground = DirectCast(Application.Current.Resources("DangerBrush"), Brush)
                JumpToScriptLine(res.ErrorLine)
            End If
        End Sub

        Private Sub OnRunScriptOnce(sender As Object, e As RoutedEventArgs)
            If Not _config.Settings.EnableAdvancedScript Then
                MessageBox.Show(Me, "请先在「设置与外观」中启用伪代码脚本功能。", "提示", MessageBoxButton.OK, MessageBoxImage.Information)
                Return
            End If
            Dim res As New AcScriptValidation()
            CoreNative.ac_script_validate(TxtScriptEditor.Text, res)
            If res.Valid = 0 Then
                TxtScriptStatus.Text = $"✗ 语法错误 (第 {res.ErrorLine} 行): {res.ErrorMsg}"
                TxtScriptStatus.Foreground = DirectCast(Application.Current.Resources("DangerBrush"), Brush)
                Return
            End If
            Dim act As New ActionConfig With {
                .ActionType = AcActionType.Script,
                .ScriptText = TxtScriptEditor.Text
            }
            Dim tempGroup As New BindingGroup With {.Id = 0, .Name = "脚本试运行"}
            tempGroup.Actions.Add(act)
            _bridge.StartBinding(tempGroup, _activeProfile, _config.Settings)
            TxtScriptStatus.Text = "▶ 脚本正在底层 C 引擎运行中..."
            TxtScriptStatus.Foreground = DirectCast(Application.Current.Resources("AccentBrush"), Brush)
        End Sub

        Private Sub OnBindScript(sender As Object, e As RoutedEventArgs)
            Dim res As New AcScriptValidation()
            CoreNative.ac_script_validate(TxtScriptEditor.Text, res)
            If res.Valid = 0 Then
                MessageBox.Show(Me, $"脚本存在语法错误 (第 {res.ErrorLine} 行): {res.ErrorMsg}", "无法绑定", MessageBoxButton.OK, MessageBoxImage.Warning)
                Return
            End If
            Dim nextId = If(_activeProfile.Bindings.Count = 0, 1, _activeProfile.Bindings.Max(Function(item) item.Id) + 1)
            Dim hk = If(String.IsNullOrEmpty(res.DeclaredHotkey), "Ctrl+Alt+S", res.DeclaredHotkey)
            Dim b As New BindingGroup With {
                .Id = nextId,
                .Name = $"脚本 #{nextId}",
                .Hotkey = hk
            }
            b.Actions.Add(New ActionConfig With {
                .ActionType = AcActionType.Script,
                .ScriptText = TxtScriptEditor.Text
            })
            _activeProfile.Bindings.Add(b)
            _bridge.SyncHotkeys(_activeProfile, _config.Settings)
            SaveAll()
            SwitchTab(0)
        End Sub

        ' ---- Settings & Appearance ----
        Private Sub OnRecordEmgHotkey(sender As Object, e As RoutedEventArgs)
            If _isRecordingEmg Then
                _isRecordingEmg = False
                CoreNative.ac_cancel_hotkey_record()
                BtnRecEmg.Content = "录制"
            Else
                _isRecordingEmg = True
                BtnRecEmg.Content = "按下按键..."
                CoreNative.ac_begin_hotkey_record()
            End If
        End Sub

        Private Sub OnEmgHotkeyRecorded(combo As String)
            If Not _isRecordingEmg Then Return
            _isRecordingEmg = False
            Dispatcher.Invoke(Sub()
                                  TxtEmgHotkey.Text = combo
                                  BtnRecEmg.Content = "录制"
                                  _config.Settings.EmergencyHotkey = combo
                                  BtnEmergency.Content = $"■ 急停 ({combo})"
                                  _bridge.SyncHotkeys(_activeProfile, _config.Settings)
                                  SaveAll()
                              End Sub)
        End Sub

        Private Sub OnSettingChanged(sender As Object, e As RoutedEventArgs)
            If _suppressSettings Then Return
            Dim s = _config.Settings
            s.EmergencyHotkey = TxtEmgHotkey.Text.Trim()
            s.EnableF12Emergency = ChkF12Emg.IsChecked.GetValueOrDefault()
            s.MinimizeToTrayOnClose = ChkMinToTray.IsChecked.GetValueOrDefault()
            s.AutoStart = ChkAutoStart.IsChecked.GetValueOrDefault()
            s.StartMinimizedToTray = ChkStartTray.IsChecked.GetValueOrDefault()
            s.RestoreCursorGlobal = ChkGlobalRestore.IsChecked.GetValueOrDefault()
            s.EnableAdvancedScript = ChkAdvScript.IsChecked.GetValueOrDefault()

            BtnEmergency.Content = $"■ 急停 ({s.EmergencyHotkey})"
            ConfigService.ApplyAutoStart(s.AutoStart, s.StartMinimizedToTray)
            _bridge.SyncHotkeys(_activeProfile, s)
            SaveAll()
        End Sub

        Private Sub OnAppearanceChanged(sender As Object, e As RoutedEventArgs)
            If _suppressSettings Then Return
            Dim s = _config.Settings
            s.DarkTheme = ChkDarkTheme.IsChecked.GetValueOrDefault()
            s.EnableAnimations = ChkAnimations.IsChecked.GetValueOrDefault()
            s.ShowStatusBadges = ChkBadges.IsChecked.GetValueOrDefault()
            PanelBadges.Visibility = If(s.ShowStatusBadges, Visibility.Visible, Visibility.Collapsed)
            ThemeService.ApplyTheme(s, animate:=True)
            SaveAll()
        End Sub

        Private Sub OnAccentChanged(sender As Object, e As SelectionChangedEventArgs)
            If _suppressSettings Then Return
            _config.Settings.AccentIndex = Math.Clamp(CmbAccent.SelectedIndex, 0, 4)
            ThemeService.ApplyTheme(_config.Settings, animate:=True)
            SaveAll()
        End Sub

        Private Sub OnRadiusChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
            If _suppressSettings Then Return
            _config.Settings.CornerRadius = SldRadius.Value
            ThemeService.ApplyTheme(_config.Settings, animate:=False)
            SaveAll()
        End Sub

        Private Sub OnOpacityChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
            If _suppressSettings Then Return
            _config.Settings.PanelOpacity = SldOpacity.Value
            ThemeService.ApplyTheme(_config.Settings, animate:=False)
            SaveAll()
        End Sub

        Private Sub OnPickBgImage(sender As Object, e As RoutedEventArgs)
            Dim dlg As New OpenFileDialog With {
                .Title = "选择背景图片",
                .Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.webp",
                .InitialDirectory = ConfigService.PicturesDir
            }
            If dlg.ShowDialog() = True Then
                Try
                    Directory.CreateDirectory(ConfigService.PicturesDir)
                    Dim dest = Path.Combine(ConfigService.PicturesDir, Path.GetFileName(dlg.FileName))
                    If Not String.Equals(dlg.FileName, dest, StringComparison.OrdinalIgnoreCase) Then
                        File.Copy(dlg.FileName, dest, overwrite:=True)
                    End If
                    _config.Settings.BackgroundImagePath = dest
                    ApplyBackgroundImage()
                    ThemeService.ApplyTheme(_config.Settings, animate:=True)
                    SaveAll()
                Catch ex As Exception
                    MessageBox.Show(Me, $"加载图片失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error)
                End Try
            End If
        End Sub

        Private Sub OnClearBgImage(sender As Object, e As RoutedEventArgs)
            _config.Settings.BackgroundImagePath = ""
            ApplyBackgroundImage()
            ThemeService.ApplyTheme(_config.Settings, animate:=True)
            SaveAll()
        End Sub

        Private Sub ApplyBackgroundImage()
            Dim p = _config.Settings.BackgroundImagePath
            If Not String.IsNullOrWhiteSpace(p) AndAlso File.Exists(p) Then
                Try
                    Dim bmp As New BitmapImage()
                    bmp.BeginInit()
                    bmp.UriSource = New Uri(p, UriKind.Absolute)
                    bmp.CacheOption = BitmapCacheOption.OnLoad
                    bmp.EndInit()
                    ImgBg.Source = bmp
                    ImgBg.Visibility = Visibility.Visible
                    Return
                Catch
                End Try
            End If
            ImgBg.Source = Nothing
            ImgBg.Visibility = Visibility.Collapsed
        End Sub

        Private Sub OnOpenAClib(sender As Object, e As RoutedEventArgs)
            Directory.CreateDirectory(ConfigService.AClibDir)
            Process.Start(New ProcessStartInfo("explorer.exe", ConfigService.AClibDir) With {.UseShellExecute = True})
        End Sub

        Private Sub OnAuthorLinkClick(sender As Object, e As RoutedEventArgs)
            Process.Start(New ProcessStartInfo("https://github.com/Luo-Jacob/autoclicker/releases/latest") With {.UseShellExecute = True})
        End Sub
    End Class

End Namespace
