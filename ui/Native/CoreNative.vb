Imports System.Runtime.InteropServices

Namespace Native

    Public Enum AcActionType As Integer
        MouseLeft = 0
        MouseRight = 1
        MouseMiddle = 2
        Key = 3
        Script = 4
        MouseX1 = 5
        MouseX2 = 6
        WheelUp = 7
        WheelDown = 8
        MouseDblClick = 9
        MouseMove = 10
        MouseDrag = 11
    End Enum

    Public Enum AcFreqUnit As Integer
        Ms = 0
        Cps = 1
        Window = 2
    End Enum

    Public Enum AcCoordMode As Integer
        Follow = 0
        Fixed = 1
    End Enum

    Public Enum AcStopMode As Integer
        Manual = 0
        Duration = 1
        Count = 2
    End Enum

    Public Enum AcEventType As Integer
        None = 0
        HotkeyTrigger = 1
        EmergencyStop = 2
        RunFinished = 3
        HotkeyRecorded = 4
        HotkeyRelease = 5
    End Enum

    <StructLayout(LayoutKind.Sequential, Pack:=8, CharSet:=CharSet.Unicode)>
    Public Structure AcActionDef
        Public ActionType As Integer
        Public FreqUnit As Integer
        Public FreqN As Double
        Public FreqM As Double
        Public FreqM2 As Double
        Public CoordMode As Integer
        Public CoordX As Integer
        Public CoordY As Integer
        Public CoordX2 As Integer
        Public CoordY2 As Integer
        Public CoordJitter As Integer
        Public RestoreCursor As Integer
        Public StopMode As Integer
        Public StopValue As Double
        Public HoldMs As Integer
        Public WaitColorOn As Integer
        Public WaitColorX As Integer
        Public WaitColorY As Integer
        Public WaitColorRgb As UInteger
        Public WaitColorTol As Integer
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)>
        Public KeyCombo As String
        <MarshalAs(UnmanagedType.LPWStr)>
        Public ScriptText As String
    End Structure

    <StructLayout(LayoutKind.Sequential, Pack:=8, CharSet:=CharSet.Unicode)>
    Public Structure AcNodeDef
        Public ActionType As Integer
        Public Clicks As Integer
        Public CoordMode As Integer
        Public CoordX As Integer
        Public CoordY As Integer
        Public CoordX2 As Integer
        Public CoordY2 As Integer
        Public CoordJitter As Integer
        Public RestoreCursor As Integer
        Public FreqN As Double
        Public FreqM As Double
        Public HoldMs As Integer
        Public MaxNodeMs As Integer
        Public PostIntervalMs As Integer
        Public WaitColorOn As Integer
        Public WaitColorX As Integer
        Public WaitColorY As Integer
        Public WaitColorRgb As UInteger
        Public WaitColorTol As Integer
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)>
        Public KeyCombo As String
        <MarshalAs(UnmanagedType.LPWStr)>
        Public ScriptText As String
    End Structure

    <StructLayout(LayoutKind.Sequential, Pack:=8, CharSet:=CharSet.Unicode)>
    Public Structure AcFlowConfig
        Public LoopCount As Integer
        Public GlobalIntervalMs As Integer
        Public StopMode As Integer
        Public StopValue As Double
        Public RestoreCursor As Integer
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)>
        Public TargetWindow As String
    End Structure

    <StructLayout(LayoutKind.Sequential, Pack:=8, CharSet:=CharSet.Unicode)>
    Public Structure AcEvent
        Public EventType As Integer
        Public TargetId As Integer
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)>
        Public Text As String
    End Structure

    <StructLayout(LayoutKind.Sequential, Pack:=8)>
    Public Structure AcGlobalStats
        Public ActiveRuns As Integer
        Public TotalClicks As Long
        Public EmergencyStopped As Integer
        Public IsRecordingHotkey As Integer
        Public IsRecordingMacro As Integer
        Public WaitReason As Integer
    End Structure

    <StructLayout(LayoutKind.Sequential, Pack:=8, CharSet:=CharSet.Unicode)>
    Public Structure AcScriptValidation
        Public Valid As Integer
        Public ErrorLine As Integer
        Public ErrorCol As Integer
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=256)>
        Public ErrorMsg As String
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)>
        Public DeclaredHotkey As String
    End Structure

    <StructLayout(LayoutKind.Sequential, Pack:=8, CharSet:=CharSet.Unicode)>
    Public Structure AcMacroStep
        Public ActionType As Integer
        Public CoordX As Integer
        Public CoordY As Integer
        Public CoordX2 As Integer
        Public CoordY2 As Integer
        Public HoldMs As Integer
        Public DelayBeforeMs As Integer
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)>
        Public KeyCombo As String
    End Structure

    Public NotInheritable Class CoreNative
        Private Const DllName As String = "autoclicker_core.dll"

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_init() As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_shutdown()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl, CharSet:=CharSet.Unicode)>
        Public Shared Function ac_set_emergency_hotkeys(primaryCombo As String, enableF12Backup As Integer) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl, CharSet:=CharSet.Unicode)>
        Public Shared Function ac_register_hotkey(slotId As Integer, comboText As String, holdMode As Integer) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_unregister_hotkey(slotId As Integer)
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_clear_hotkeys()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl, CharSet:=CharSet.Unicode)>
        Public Shared Function ac_validate_combo(comboText As String) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_begin_hotkey_record()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_cancel_hotkey_record()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_begin_macro_record()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_stop_macro_record()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_poll_macro_step(ByRef outStep As AcMacroStep) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl, CharSet:=CharSet.Unicode)>
        Public Shared Function ac_start_binding(bindingId As Integer, targetWindow As String, actions As AcActionDef(), actionCount As Integer) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_stop_run(runId As Integer)
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_start_flow(flowId As Integer, ByRef cfg As AcFlowConfig, nodes As AcNodeDef(), nodeCount As Integer) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_emergency_stop_all()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_clear_emergency_flag()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_is_run_active(runId As Integer) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_get_stats(ByRef outStats As AcGlobalStats)
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_reset_click_count()
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_poll_event(ByRef outEvent As AcEvent) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_get_cursor_pos(ByRef outX As Integer, ByRef outY As Integer)
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Sub ac_set_cursor_pos(x As Integer, y As Integer)
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_get_pixel_rgb(x As Integer, y As Integer) As UInteger
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_test_action(ByRef act As AcActionDef) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl)>
        Public Shared Function ac_test_click(actionType As Integer, x As Integer, y As Integer, useFixed As Integer, restoreCursor As Integer, holdMs As Integer) As Integer
        End Function

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl, CharSet:=CharSet.Unicode)>
        Public Shared Sub ac_script_validate(scriptText As String, ByRef outRes As AcScriptValidation)
        End Sub

        <DllImport(DllName, CallingConvention:=CallingConvention.Cdecl, CharSet:=CharSet.Unicode)>
        Public Shared Function ac_script_run_sync(scriptText As String, maxSteps As Integer, ByRef outRes As AcScriptValidation) As Integer
        End Function
    End Class

End Namespace
