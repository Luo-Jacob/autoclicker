Imports System.Windows.Threading
Imports AutoClicker.Models
Imports AutoClicker.Native

Namespace Services

    Public NotInheritable Class EngineBridge
        Private ReadOnly _activeRuns As New Dictionary(Of Integer, Object)() ' runId -> BindingGroup or FlowItem
        Private ReadOnly _slotMap As New Dictionary(Of Integer, Object)()    ' slotId -> BindingGroup or FlowItem
        Private ReadOnly _scheduleTargets As New Dictionary(Of Object, DateTime)()

        Public Event HotkeyRecorded(combo As String)
        Public Event EmergencyStopped()
        Public Event StateChanged()
        Public Event LogMessage(msg As String)

        Public Function Initialize() As Boolean
            Return CoreNative.ac_init() <> 0
        End Function

        Public Sub Shutdown()
            CoreNative.ac_shutdown()
        End Sub

        Public Sub SyncHotkeys(profile As ProfileData, settings As AppSettings)
            CoreNative.ac_clear_hotkeys()
            _slotMap.Clear()

            CoreNative.ac_set_emergency_hotkeys(settings.EmergencyHotkey, If(settings.EnableF12Emergency, 1, 0))

            If profile Is Nothing Then Return
            Dim nextSlot As Integer = 1
            For Each b In profile.Bindings
                If Not String.IsNullOrWhiteSpace(b.Hotkey) Then
                    Dim sid = nextSlot
                    nextSlot += 1
                    If CoreNative.ac_register_hotkey(sid, b.Hotkey, If(b.HoldMode, 1, 0)) <> 0 Then
                        _slotMap(sid) = b
                    End If
                End If
            Next

            For Each f In profile.Flows
                If Not String.IsNullOrWhiteSpace(f.Hotkey) Then
                    Dim sid = nextSlot
                    nextSlot += 1
                    If CoreNative.ac_register_hotkey(sid, f.Hotkey, If(f.HoldMode, 1, 0)) <> 0 Then
                        _slotMap(sid) = f
                    End If
                End If
            Next
        End Sub

        Public Sub ToggleBinding(b As BindingGroup, profile As ProfileData, settings As AppSettings)
            If b.IsRunning Then
                StopTarget(b)
            Else
                StartBinding(b, profile, settings)
            End If
        End Sub

        Public Sub StartBinding(b As BindingGroup, profile As ProfileData, settings As AppSettings)
            If b.IsRunning OrElse b.Actions.Count = 0 Then Return
            CoreNative.ac_clear_emergency_flag()

            Dim defs(b.Actions.Count - 1) As AcActionDef
            For i = 0 To b.Actions.Count - 1
                Dim a = b.Actions(i)
                Dim cx = a.CoordX
                Dim cy = a.CoordY
                Dim cmode = AcCoordMode.Follow
                If a.CoordMode = 1 Then
                    cmode = AcCoordMode.Fixed
                ElseIf a.CoordMode = 2 Then
                    cmode = AcCoordMode.Fixed
                    Dim ref = profile.Coords.FirstOrDefault(Function(c) c.Id = a.CoordRefId)
                    If ref IsNot Nothing Then
                        cx = ref.X
                        cy = ref.Y
                    End If
                End If

                defs(i) = New AcActionDef With {
                    .ActionType = CInt(a.ActionType),
                    .FreqUnit = CInt(a.FreqUnit),
                    .FreqN = a.FreqN,
                    .FreqM = a.FreqM,
                    .FreqM2 = a.FreqM2,
                    .CoordMode = CInt(cmode),
                    .CoordX = cx,
                    .CoordY = cy,
                    .CoordX2 = a.CoordX2,
                    .CoordY2 = a.CoordY2,
                    .CoordJitter = Math.Max(0, a.CoordJitter),
                    .RestoreCursor = If(a.RestoreCursor OrElse settings.RestoreCursorGlobal, 1, 0),
                    .StopMode = CInt(a.StopMode),
                    .StopValue = a.StopValue,
                    .HoldMs = a.HoldMs,
                    .WaitColorOn = If(a.WaitColorOn, 1, 0),
                    .WaitColorX = a.WaitColorX,
                    .WaitColorY = a.WaitColorY,
                    .WaitColorRgb = ParseHexRgb(a.WaitColorHex),
                    .WaitColorTol = Math.Clamp(a.WaitColorTol, 0, 255),
                    .KeyCombo = If(a.KeyCombo, ""),
                    .ScriptText = If(a.ScriptText, "")
                }
            Next

            Dim runId = CoreNative.ac_start_binding(0, If(b.TargetWindow, ""), defs, defs.Length)
            If runId > 0 Then
                _activeRuns(runId) = b
                b.IsRunning = True
                b.CountdownText = ""
                _scheduleTargets.Remove(b)
                RaiseEvent LogMessage($"启动绑定「{b.Name}」({b.Actions.Count} 个动作)")
                RaiseEvent StateChanged()
            End If
        End Sub

        Public Sub ToggleFlow(f As FlowItem, profile As ProfileData, settings As AppSettings)
            If f.IsRunning Then
                StopTarget(f)
            Else
                StartFlow(f, profile, settings)
            End If
        End Sub

        Public Sub StartFlow(f As FlowItem, profile As ProfileData, settings As AppSettings)
            If f.IsRunning OrElse f.Nodes.Count = 0 Then Return
            CoreNative.ac_clear_emergency_flag()

            Dim cfg As New AcFlowConfig With {
                .LoopCount = f.LoopCount,
                .GlobalIntervalMs = f.GlobalIntervalMs,
                .StopMode = CInt(f.StopMode),
                .StopValue = f.StopValue,
                .RestoreCursor = If(f.RestoreCursor OrElse settings.RestoreCursorGlobal, 1, 0),
                .TargetWindow = If(f.TargetWindow, "")
            }

            Dim defs(f.Nodes.Count - 1) As AcNodeDef
            For i = 0 To f.Nodes.Count - 1
                Dim nd = f.Nodes(i)
                Dim cx = nd.CoordX
                Dim cy = nd.CoordY
                Dim cmode = AcCoordMode.Follow
                If nd.CoordMode = 1 Then
                    cmode = AcCoordMode.Fixed
                ElseIf nd.CoordMode = 2 Then
                    cmode = AcCoordMode.Fixed
                    Dim ref = profile.Coords.FirstOrDefault(Function(c) c.Id = nd.CoordRefId)
                    If ref IsNot Nothing Then
                        cx = ref.X
                        cy = ref.Y
                    End If
                End If

                defs(i) = New AcNodeDef With {
                    .ActionType = CInt(nd.ActionType),
                    .Clicks = Math.Max(1, nd.Clicks),
                    .CoordMode = CInt(cmode),
                    .CoordX = cx,
                    .CoordY = cy,
                    .CoordX2 = nd.CoordX2,
                    .CoordY2 = nd.CoordY2,
                    .CoordJitter = Math.Max(0, nd.CoordJitter),
                    .RestoreCursor = If(nd.RestoreCursor OrElse settings.RestoreCursorGlobal, 1, 0),
                    .FreqN = nd.FreqN,
                    .FreqM = nd.FreqM,
                    .HoldMs = nd.HoldMs,
                    .MaxNodeMs = nd.MaxNodeMs,
                    .PostIntervalMs = nd.PostIntervalMs,
                    .WaitColorOn = If(nd.WaitColorOn, 1, 0),
                    .WaitColorX = nd.WaitColorX,
                    .WaitColorY = nd.WaitColorY,
                    .WaitColorRgb = ParseHexRgb(nd.WaitColorHex),
                    .WaitColorTol = Math.Clamp(nd.WaitColorTol, 0, 255),
                    .KeyCombo = If(nd.KeyCombo, ""),
                    .ScriptText = If(nd.ScriptText, "")
                }
            Next

            Dim runId = CoreNative.ac_start_flow(0, cfg, defs, defs.Length)
            If runId > 0 Then
                _activeRuns(runId) = f
                f.IsRunning = True
                f.CountdownText = ""
                _scheduleTargets.Remove(f)
                RaiseEvent LogMessage($"启动流程「{f.Name}」({f.Nodes.Count} 个节点)")
                RaiseEvent StateChanged()
            End If
        End Sub

        Public Sub StopTarget(target As Object)
            Dim toStop = _activeRuns.Where(Function(kv) kv.Value Is target).Select(Function(kv) kv.Key).ToList()
            For Each rid In toStop
                CoreNative.ac_stop_run(rid)
            Next
        End Sub

        Public Sub EmergencyStopAll()
            CoreNative.ac_emergency_stop_all()
            For Each kv In _activeRuns.ToList()
                MarkStopped(kv.Value)
            Next
            _activeRuns.Clear()
            _scheduleTargets.Clear()
            RaiseEvent LogMessage("触发全局急停，已停止全部任务")
            RaiseEvent EmergencyStopped()
            RaiseEvent StateChanged()
        End Sub

        Public Sub CancelSchedule(target As Object)
            _scheduleTargets.Remove(target)
            SetCountdown(target, "")
            If TypeOf target Is BindingGroup Then
                DirectCast(target, BindingGroup).Schedule.Enabled = False
            ElseIf TypeOf target Is FlowItem Then
                DirectCast(target, FlowItem).Schedule.Enabled = False
            End If
        End Sub

        Public Sub ArmSchedule(target As Object, sched As ScheduleConfig)
            If sched Is Nothing OrElse Not sched.Enabled Then
                _scheduleTargets.Remove(target)
                SetCountdown(target, "")
                Return
            End If

            Dim now = DateTime.Now
            Dim fireAt As DateTime
            If sched.Mode = 0 Then
                fireAt = now.AddSeconds(Math.Max(1, sched.CountdownSeconds))
            Else
                Dim ts As TimeSpan
                If Not TimeSpan.TryParse(sched.TargetTimeStr, ts) Then
                    ts = New TimeSpan(12, 0, 0)
                End If
                fireAt = now.Date.Add(ts)
                If fireAt <= now Then fireAt = fireAt.AddDays(1)
            End If
            _scheduleTargets(target) = fireAt
        End Sub

        Public Sub Poll(profile As ProfileData, settings As AppSettings)
            Dim evt As New AcEvent()
            While CoreNative.ac_poll_event(evt) <> 0
                Select Case CType(evt.EventType, AcEventType)
                    Case AcEventType.HotkeyRecorded
                        RaiseEvent HotkeyRecorded(If(evt.Text, ""))

                    Case AcEventType.EmergencyStop
                        For Each kv In _activeRuns.ToList()
                            MarkStopped(kv.Value)
                        Next
                        _activeRuns.Clear()
                        _scheduleTargets.Clear()
                        RaiseEvent LogMessage("热键触发急停，已停止全部任务")
                        RaiseEvent EmergencyStopped()
                        RaiseEvent StateChanged()

                    Case AcEventType.RunFinished
                        Dim target As Object = Nothing
                        If _activeRuns.TryGetValue(evt.TargetId, target) Then
                            _activeRuns.Remove(evt.TargetId)
                            MarkStopped(target)
                            RaiseEvent LogMessage($"任务已结束：{GetTargetName(target)}")
                            RaiseEvent StateChanged()
                        End If

                    Case AcEventType.HotkeyTrigger
                        Dim target As Object = Nothing
                        If _slotMap.TryGetValue(evt.TargetId, target) Then
                            If TypeOf target Is BindingGroup Then
                                Dim b = DirectCast(target, BindingGroup)
                                If b.HoldMode Then
                                    StartBinding(b, profile, settings)
                                Else
                                    ToggleBinding(b, profile, settings)
                                End If
                            ElseIf TypeOf target Is FlowItem Then
                                Dim f = DirectCast(target, FlowItem)
                                If f.HoldMode Then
                                    StartFlow(f, profile, settings)
                                Else
                                    ToggleFlow(f, profile, settings)
                                End If
                            End If
                        End If

                    Case AcEventType.HotkeyRelease
                        Dim target As Object = Nothing
                        If _slotMap.TryGetValue(evt.TargetId, target) Then
                            StopTarget(target)
                        End If
                End Select
            End While

            ' Check scheduled launches
            If _scheduleTargets.Count > 0 AndAlso profile IsNot Nothing Then
                Dim now = DateTime.Now
                For Each kv In _scheduleTargets.ToList()
                    Dim remSec = (kv.Value - now).TotalSeconds
                    If remSec <= 0 Then
                        _scheduleTargets.Remove(kv.Key)
                        SetCountdown(kv.Key, "")
                        If TypeOf kv.Key Is BindingGroup Then
                            Dim b = DirectCast(kv.Key, BindingGroup)
                            b.Schedule.Enabled = False
                            StartBinding(b, profile, settings)
                        ElseIf TypeOf kv.Key Is FlowItem Then
                            Dim f = DirectCast(kv.Key, FlowItem)
                            If f.Schedule.Mode = 2 Then
                                _scheduleTargets(f) = kv.Value.AddDays(1)
                            Else
                                f.Schedule.Enabled = False
                            End If
                            StartFlow(f, profile, settings)
                        End If
                    Else
                        Dim span = TimeSpan.FromSeconds(Math.Ceiling(remSec))
                        SetCountdown(kv.Key, $"定时 {span:hh\:mm\:ss}")
                    End If
                Next
            End If
        End Sub

        Private Shared Function GetTargetName(target As Object) As String
            If TypeOf target Is BindingGroup Then Return DirectCast(target, BindingGroup).Name
            If TypeOf target Is FlowItem Then Return DirectCast(target, FlowItem).Name
            Return "任务"
        End Function

        Private Shared Sub MarkStopped(target As Object)
            If TypeOf target Is BindingGroup Then
                DirectCast(target, BindingGroup).IsRunning = False
            ElseIf TypeOf target Is FlowItem Then
                DirectCast(target, FlowItem).IsRunning = False
            End If
        End Sub

        Private Shared Sub SetCountdown(target As Object, text As String)
            If TypeOf target Is BindingGroup Then
                DirectCast(target, BindingGroup).CountdownText = text
            ElseIf TypeOf target Is FlowItem Then
                DirectCast(target, FlowItem).CountdownText = text
            End If
        End Sub

        Public Shared Function ParseHexRgb(hex As String) As UInteger
            If String.IsNullOrWhiteSpace(hex) Then Return &HFFFFFFUI
            Dim s = hex.Trim().TrimStart("#"c)
            Dim val As UInteger
            If UInteger.TryParse(s, Globalization.NumberStyles.HexNumber, Globalization.CultureInfo.InvariantCulture, val) Then
                Return val And &HFFFFFFUI
            End If
            Return &HFFFFFFUI
        End Function

        Public Shared Function FindHotkeyConflicts(profile As ProfileData, settings As AppSettings) As List(Of String)
            Dim map As New Dictionary(Of String, List(Of String))(StringComparer.OrdinalIgnoreCase)
            Dim addKey = Sub(hk As String, owner As String)
                             If String.IsNullOrWhiteSpace(hk) Then Return
                             Dim norm = hk.Trim()
                             If Not map.ContainsKey(norm) Then map(norm) = New List(Of String)()
                             map(norm).Add(owner)
                         End Sub

            addKey(settings.EmergencyHotkey, "主急停热键")
            If settings.EnableF12Emergency Then addKey("Ctrl+Alt+F12", "备用急停热键")
            If profile IsNot Nothing Then
                For Each b In profile.Bindings
                    addKey(b.Hotkey, $"绑定 [{b.Name}]")
                Next
                For Each f In profile.Flows
                    addKey(f.Hotkey, $"流程 [{f.Name}]")
                Next
            End If

            Dim conflicts As New List(Of String)()
            For Each kv In map
                If kv.Value.Count > 1 Then
                    conflicts.Add($"{kv.Key}: {String.Join(" 与 ", kv.Value)}")
                End If
            Next
            Return conflicts
        End Function
    End Class

End Namespace
