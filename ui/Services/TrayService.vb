Imports System.Drawing
Imports System.IO
Imports System.Windows
Imports Forms = System.Windows.Forms

Namespace Services

    Public NotInheritable Class TrayService
        Implements IDisposable

        Private ReadOnly _notify As Forms.NotifyIcon

        Public Event ShowRequested()
        Public Event EmergencyStopRequested()
        Public Event ExitRequested()

        Public Sub New()
            _notify = New Forms.NotifyIcon With {
                .Text = "AutoClicker",
                .Visible = True
            }

            Try
                Dim uri = New Uri("pack://application:,,,/Assets/icon.ico", UriKind.Absolute)
                Dim info = Application.GetResourceStream(uri)
                If info IsNot Nothing Then
                    _notify.Icon = New Icon(info.Stream)
                End If
            Catch
                _notify.Icon = SystemIcons.Application
            End Try

            Dim menu As New Forms.ContextMenuStrip()
            Dim miShow = menu.Items.Add("显示主窗口")
            AddHandler miShow.Click, Sub() RaiseEvent ShowRequested()

            Dim miStop = menu.Items.Add("紧急停止全部 (Ctrl+Alt+K)")
            AddHandler miStop.Click, Sub() RaiseEvent EmergencyStopRequested()

            menu.Items.Add(New Forms.ToolStripSeparator())

            Dim miExit = menu.Items.Add("退出")
            AddHandler miExit.Click, Sub() RaiseEvent ExitRequested()

            _notify.ContextMenuStrip = menu
            AddHandler _notify.DoubleClick, Sub() RaiseEvent ShowRequested()
        End Sub

        Public Sub ShowBalloon(title As String, text As String)
            _notify.ShowBalloonTip(1500, title, text, Forms.ToolTipIcon.Info)
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            _notify.Visible = False
            _notify.Dispose()
        End Sub
    End Class

End Namespace
