Imports System.Collections.ObjectModel
Imports System.ComponentModel
Imports System.Runtime.CompilerServices
Imports System.Text.Json.Serialization
Imports AutoClicker.Native

Namespace Models

    Public Class NotifyBase
        Implements INotifyPropertyChanged

        Public Event PropertyChanged As PropertyChangedEventHandler Implements INotifyPropertyChanged.PropertyChanged

        Protected Sub OnPropertyChanged(<CallerMemberName> Optional propName As String = Nothing)
            RaiseEvent PropertyChanged(Me, New PropertyChangedEventArgs(propName))
        End Sub
    End Class

    Public Class CoordItem
        Inherits NotifyBase

        Public Property Id As Integer = 1
        Public Property Name As String = "坐标"
        Public Property X As Integer = 0
        Public Property Y As Integer = 0

        <JsonIgnore>
        Public ReadOnly Property DisplayLabel As String
            Get
                Return $"#{Id} {Name} ({X}, {Y})"
            End Get
        End Property
    End Class

    Public Class ScheduleConfig
        Public Property Enabled As Boolean = False
        ''' <summary>0=Countdown, 1=SpecificDateTime, 2=DailyTime</summary>
        Public Property Mode As Integer = 0
        Public Property CountdownSeconds As Integer = 10
        Public Property TargetTimeStr As String = "12:00:00"
    End Class

    Public Class ActionConfig
        Inherits NotifyBase

        Public Property ActionType As AcActionType = AcActionType.MouseLeft
        Public Property FreqUnit As AcFreqUnit = AcFreqUnit.Ms
        Public Property FreqN As Double = 100
        Public Property FreqM As Double = 0
        Public Property FreqM2 As Double = 5
        ''' <summary>0=Follow, 1=Fixed, 2=NamedRef</summary>
        Public Property CoordMode As Integer = 0
        Public Property CoordX As Integer = 0
        Public Property CoordY As Integer = 0
        Public Property CoordX2 As Integer = 0
        Public Property CoordY2 As Integer = 0
        Public Property CoordRefId As Integer = 0
        Public Property CoordJitter As Integer = 0
        Public Property RestoreCursor As Boolean = False
        Public Property StopMode As AcStopMode = AcStopMode.Manual
        Public Property StopValue As Double = 10
        Public Property HoldMs As Integer = 10
        Public Property WaitColorOn As Boolean = False
        Public Property WaitColorX As Integer = 0
        Public Property WaitColorY As Integer = 0
        Public Property WaitColorHex As String = "#FFFFFF"
        Public Property WaitColorTol As Integer = 15
        Public Property KeyCombo As String = "Space"
        Public Property ScriptText As String = ""

        <JsonIgnore>
        Public ReadOnly Property TypeLabel As String
            Get
                Select Case ActionType
                    Case AcActionType.MouseLeft : Return "鼠标左键"
                    Case AcActionType.MouseRight : Return "鼠标右键"
                    Case AcActionType.MouseMiddle : Return "鼠标中键"
                    Case AcActionType.MouseX1 : Return "鼠标侧键1 (X1)"
                    Case AcActionType.MouseX2 : Return "鼠标侧键2 (X2)"
                    Case AcActionType.WheelUp : Return "滚轮向上"
                    Case AcActionType.WheelDown : Return "滚轮向下"
                    Case AcActionType.MouseDblClick : Return "鼠标左键双击"
                    Case AcActionType.MouseMove : Return "移动鼠标"
                    Case AcActionType.MouseDrag : Return "拖拽鼠标"
                    Case AcActionType.Key : Return $"按键 [{KeyCombo}]"
                    Case AcActionType.Script : Return "伪代码脚本"
                    Case Else : Return "未知"
                End Select
            End Get
        End Property

        <JsonIgnore>
        Public ReadOnly Property FreqLabel As String
            Get
                If ActionType = AcActionType.Script Then Return "脚本控制"
                Select Case FreqUnit
                    Case AcFreqUnit.Ms : Return If(FreqM > 0, $"{FreqN:0.##}±{FreqM:0.##} ms/次", $"{FreqN:0.##} ms/次")
                    Case AcFreqUnit.Cps : Return If(FreqM > 0, $"{FreqN:0.##}±{FreqM:0.##} 次/s", $"{FreqN:0.##} 次/s")
                    Case AcFreqUnit.Window : Return $"每 {FreqN:0} ms 随机 {FreqM:0}~{FreqM2:0} 次"
                    Case Else : Return ""
                End Select
            End Get
        End Property

        <JsonIgnore>
        Public ReadOnly Property CoordLabel As String
            Get
                If ActionType = AcActionType.Key OrElse ActionType = AcActionType.Script Then Return "-"
                Select Case CoordMode
                    Case 1 : Return $"固定 ({CoordX}, {CoordY})"
                    Case 2 : Return $"编号 #{CoordRefId}"
                    Case Else : Return "跟随鼠标"
                End Select
            End Get
        End Property
    End Class

    Public Class BindingGroup
        Inherits NotifyBase

        Public Property Id As Integer = 1
        Public Property Name As String = "基础连点"
        Public Property Hotkey As String = "Ctrl+Alt+X"
        Public Property HoldMode As Boolean = False
        Public Property TargetWindow As String = ""
        Public Property Enabled As Boolean = True
        Public Property Actions As New ObservableCollection(Of ActionConfig)()
        Public Property Schedule As New ScheduleConfig()

        Private _isRunning As Boolean = False
        <JsonIgnore>
        Public Property IsRunning As Boolean
            Get
                Return _isRunning
            End Get
            Set(value As Boolean)
                If _isRunning <> value Then
                    _isRunning = value
                    OnPropertyChanged()
                    OnPropertyChanged(NameOf(StatusLabel))
                End If
            End Set
        End Property

        Private _countdownText As String = ""
        <JsonIgnore>
        Public Property CountdownText As String
            Get
                Return _countdownText
            End Get
            Set(value As String)
                If _countdownText <> value Then
                    _countdownText = value
                    OnPropertyChanged()
                    OnPropertyChanged(NameOf(StatusLabel))
                End If
            End Set
        End Property

        <JsonIgnore>
        Public ReadOnly Property StatusLabel As String
            Get
                If IsRunning Then Return "运行中"
                If Not String.IsNullOrEmpty(CountdownText) Then Return CountdownText
                Return "就绪"
            End Get
        End Property

        <JsonIgnore>
        Public ReadOnly Property SummaryText As String
            Get
                If Actions.Count = 0 Then Return "无动作"
                Dim baseStr = If(Actions.Count = 1,
                                 $"{Actions(0).TypeLabel} · {Actions(0).FreqLabel}",
                                 $"{Actions.Count} 个并行动作 ({Actions(0).TypeLabel} 等)")
                If HoldMode Then baseStr &= " · [按住]"
                If Not String.IsNullOrWhiteSpace(TargetWindow) Then baseStr &= $" · 🪟{TargetWindow}"
                If Actions.Any(Function(a) a.WaitColorOn) Then baseStr &= " · 🎨取色"
                Return baseStr
            End Get
        End Property

        Public Sub RefreshDisplay()
            OnPropertyChanged(NameOf(Name))
            OnPropertyChanged(NameOf(Hotkey))
            OnPropertyChanged(NameOf(HoldMode))
            OnPropertyChanged(NameOf(TargetWindow))
            OnPropertyChanged(NameOf(SummaryText))
            OnPropertyChanged(NameOf(StatusLabel))
        End Sub
    End Class

    Public Class NodeItem
        Inherits NotifyBase

        Public Property ActionType As AcActionType = AcActionType.MouseLeft
        Public Property Clicks As Integer = 1
        Public Property CoordMode As Integer = 0
        Public Property CoordX As Integer = 0
        Public Property CoordY As Integer = 0
        Public Property CoordX2 As Integer = 0
        Public Property CoordY2 As Integer = 0
        Public Property CoordRefId As Integer = 0
        Public Property CoordJitter As Integer = 0
        Public Property RestoreCursor As Boolean = False
        Public Property FreqN As Double = 100
        Public Property FreqM As Double = 0
        Public Property HoldMs As Integer = 10
        Public Property MaxNodeMs As Integer = 0
        Public Property PostIntervalMs As Integer = 50
        Public Property WaitColorOn As Boolean = False
        Public Property WaitColorX As Integer = 0
        Public Property WaitColorY As Integer = 0
        Public Property WaitColorHex As String = "#FFFFFF"
        Public Property WaitColorTol As Integer = 15
        Public Property KeyCombo As String = "Space"
        Public Property ScriptText As String = ""

        <JsonIgnore>
        Public ReadOnly Property TypeLabel As String
            Get
                Select Case ActionType
                    Case AcActionType.MouseLeft : Return "鼠标左键"
                    Case AcActionType.MouseRight : Return "鼠标右键"
                    Case AcActionType.MouseMiddle : Return "鼠标中键"
                    Case AcActionType.MouseX1 : Return "鼠标侧键1 (X1)"
                    Case AcActionType.MouseX2 : Return "鼠标侧键2 (X2)"
                    Case AcActionType.WheelUp : Return "滚轮向上"
                    Case AcActionType.WheelDown : Return "滚轮向下"
                    Case AcActionType.MouseDblClick : Return "鼠标左键双击"
                    Case AcActionType.MouseMove : Return "移动鼠标"
                    Case AcActionType.MouseDrag : Return "拖拽鼠标"
                    Case AcActionType.Key : Return $"按键 [{KeyCombo}]"
                    Case AcActionType.Script : Return "伪代码脚本"
                    Case Else : Return "未知"
                End Select
            End Get
        End Property

        <JsonIgnore>
        Public ReadOnly Property DetailLabel As String
            Get
                Dim coord = If(CoordMode = 1, $"({CoordX},{CoordY})", If(CoordMode = 2, $"#{CoordRefId}", "跟随"))
                Return $"{Clicks}次 · {FreqN:0}±{FreqM:0}ms · {coord} · 后置{PostIntervalMs}ms"
            End Get
        End Property
    End Class

    Public Class FlowItem
        Inherits NotifyBase

        Public Property Id As Integer = 1001
        Public Property Name As String = "节点流程"
        Public Property Hotkey As String = "Ctrl+Alt+J"
        Public Property HoldMode As Boolean = False
        Public Property TargetWindow As String = ""
        Public Property LoopCount As Integer = 1
        Public Property GlobalIntervalMs As Integer = 200
        Public Property StopMode As AcStopMode = AcStopMode.Manual
        Public Property StopValue As Double = 60
        Public Property RestoreCursor As Boolean = False
        Public Property Nodes As New ObservableCollection(Of NodeItem)()
        Public Property Schedule As New ScheduleConfig()

        Private _isRunning As Boolean = False
        <JsonIgnore>
        Public Property IsRunning As Boolean
            Get
                Return _isRunning
            End Get
            Set(value As Boolean)
                If _isRunning <> value Then
                    _isRunning = value
                    OnPropertyChanged()
                    OnPropertyChanged(NameOf(StatusLabel))
                End If
            End Set
        End Property

        Private _countdownText As String = ""
        <JsonIgnore>
        Public Property CountdownText As String
            Get
                Return _countdownText
            End Get
            Set(value As String)
                If _countdownText <> value Then
                    _countdownText = value
                    OnPropertyChanged()
                    OnPropertyChanged(NameOf(StatusLabel))
                End If
            End Set
        End Property

        <JsonIgnore>
        Public ReadOnly Property StatusLabel As String
            Get
                If IsRunning Then Return "运行中"
                If Not String.IsNullOrEmpty(CountdownText) Then Return CountdownText
                Return "就绪"
            End Get
        End Property

        <JsonIgnore>
        Public ReadOnly Property SummaryText As String
            Get
                Dim loops = If(LoopCount = 0, "无限轮", $"{LoopCount}轮")
                Dim s = $"{Nodes.Count} 个节点 · {loops} · 轮间 {GlobalIntervalMs}ms"
                If HoldMode Then s &= " · [按住]"
                If Not String.IsNullOrWhiteSpace(TargetWindow) Then s &= $" · 🪟{TargetWindow}"
                If Nodes.Any(Function(n) n.WaitColorOn) Then s &= " · 🎨取色"
                Return s
            End Get
        End Property

        Public Sub RefreshDisplay()
            OnPropertyChanged(NameOf(Name))
            OnPropertyChanged(NameOf(Hotkey))
            OnPropertyChanged(NameOf(HoldMode))
            OnPropertyChanged(NameOf(TargetWindow))
            OnPropertyChanged(NameOf(SummaryText))
            OnPropertyChanged(NameOf(StatusLabel))
        End Sub
    End Class

    Public Class ProfileData
        Public Property Name As String = "默认方案"
        Public Property Bindings As New ObservableCollection(Of BindingGroup)()
        Public Property Flows As New ObservableCollection(Of FlowItem)()
        Public Property Coords As New ObservableCollection(Of CoordItem)()
    End Class

    Public Class AppSettings
        Public Property EmergencyHotkey As String = "Ctrl+Alt+K"
        Public Property EnableF12Emergency As Boolean = True
        Public Property MinimizeToTrayOnClose As Boolean = True
        Public Property AutoStart As Boolean = False
        Public Property StartMinimizedToTray As Boolean = False
        Public Property EnableAdvancedScript As Boolean = True
        Public Property RestoreCursorGlobal As Boolean = False

        ' Appearance & Personalization
        Public Property DarkTheme As Boolean = True
        ''' <summary>0=Blue, 1=Emerald, 2=Violet, 3=Amber, 4=Rose</summary>
        Public Property AccentIndex As Integer = 0
        ''' <summary>0=Comfortable, 1=Compact</summary>
        Public Property DensityIndex As Integer = 0
        Public Property CornerRadius As Double = 16
        Public Property EnableAnimations As Boolean = True
        Public Property ShowStatusBadges As Boolean = True
        Public Property ShowMiniHud As Boolean = False
        Public Property BackgroundImagePath As String = ""
        Public Property PanelOpacity As Double = 0.78
    End Class

    Public Class RootConfig
        Public Property SchemaVersion As Integer = 4
        Public Property ActiveProfileName As String = "默认方案"
        Public Property Settings As New AppSettings()
        Public Property Profiles As New ObservableCollection(Of ProfileData)()
        Public Property SavedScript As String =
            "// 首行可用 hotkey(""..."") 声明启动热键" & vbCrLf &
            "hotkey(""Ctrl+Alt+S"");" & vbCrLf &
            "int i;" & vbCrLf &
            "for (i = 0; i < 5; i++) {" & vbCrLf &
            "    left(mouse());" & vbCrLf &
            "    pause(120);" & vbCrLf &
            "}"
    End Class

End Namespace
