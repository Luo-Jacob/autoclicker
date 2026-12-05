Imports System.IO
Imports System.Threading
Imports System.Windows
Imports AutoClicker.Native
Imports AutoClicker.Services

Public Class App
    Inherits Application

    Private Shared _instanceMutex As Mutex
    Private Shared _showEvent As EventWaitHandle

    Protected Overrides Sub OnStartup(e As StartupEventArgs)
        MyBase.OnStartup(e)

        Dim args = If(e.Args, Array.Empty(Of String)())
        If args.Any(Function(a) a.Equals("--selftest", StringComparison.OrdinalIgnoreCase)) Then
            Dim code = RunSelfTest()
            Shutdown(code)
            Return
        End If

        Dim createdNew As Boolean = False
        _instanceMutex = New Mutex(True, "Global\AutoClicker_VBC_SingleInstance", createdNew)
        If Not createdNew AndAlso args.Any(Function(a) a.Equals("--elevate", StringComparison.OrdinalIgnoreCase)) Then
            For i = 1 To 15
                Thread.Sleep(120)
                _instanceMutex.Dispose()
                _instanceMutex = New Mutex(True, "Global\AutoClicker_VBC_SingleInstance", createdNew)
                If createdNew Then Exit For
            Next
        End If
        If Not createdNew Then
            Try
                Using ev = EventWaitHandle.OpenExisting("Global\AutoClicker_VBC_ShowEvent")
                    ev.Set()
                End Using
            Catch
            End Try
            Shutdown(0)
            Return
        End If

        _showEvent = New EventWaitHandle(False, EventResetMode.AutoReset, "Global\AutoClicker_VBC_ShowEvent")
        Dim startTray = args.Any(Function(a) a.Equals("--tray", StringComparison.OrdinalIgnoreCase))
        Dim win As New Views.MainWindow(startTray)
        MainWindow = win

        Dim wakeThread As New Thread(
            Sub()
                While _showEvent IsNot Nothing
                    Try
                        If _showEvent.WaitOne() Then
                            Dispatcher.BeginInvoke(Sub() win.RestoreFromTray())
                        End If
                    Catch
                        Exit While
                    End Try
                End While
            End Sub) With {.IsBackground = True}
        wakeThread.Start()

        If Not startTray Then
            win.Show()
        End If
    End Sub

    Protected Overrides Sub OnExit(e As ExitEventArgs)
        If _showEvent IsNot Nothing Then
            Dim ev = _showEvent
            _showEvent = Nothing
            Try
                ev.Set()
                ev.Dispose()
            Catch
            End Try
        End If
        If _instanceMutex IsNot Nothing Then
            Try
                _instanceMutex.ReleaseMutex()
            Catch
            End Try
            _instanceMutex.Dispose()
            _instanceMutex = Nothing
        End If
        MyBase.OnExit(e)
    End Sub

    Private Shared Function RunSelfTest() As Integer
        Dim lines As New List(Of String)()
        Dim allOk = True

        Dim check = Sub(name As String, ok As Boolean, detail As String)
                        If Not ok Then allOk = False
                        lines.Add($"{If(ok, "[PASS]", "[FAIL]")} {name}{If(String.IsNullOrEmpty(detail), "", " - " & detail)}")
                    End Sub

        Dim initOk = (CoreNative.ac_init() <> 0)
        check("C Core ac_init", initOk, "")

        Dim valOk As New AcScriptValidation()
        CoreNative.ac_script_validate("hotkey(""Ctrl+Alt+X""); int i; for (i = 0; i < 3; i++) { pause(1); }", valOk)
        check("Script valid syntax", valOk.Valid = 1 AndAlso valOk.DeclaredHotkey = "Ctrl+Alt+X", $"hotkey={valOk.DeclaredHotkey}")

        Dim valExt As New AcScriptValidation()
        CoreNative.ac_script_validate("int c = pixel(0, 0); if (c >= 0) { move(10, 10); wheel(120); }", valExt)
        check("Script new builtins syntax (pixel/move/wheel)", valExt.Valid = 1, "")

        check("Key combo parser (Numpad+ & Ctrl+Shift+A & MouseX1)",
              CoreNative.ac_validate_combo("Numpad+") = 1 AndAlso
              CoreNative.ac_validate_combo("Ctrl+Shift+A") = 1 AndAlso
              CoreNative.ac_validate_combo("MouseX1") = 1 AndAlso
              CoreNative.ac_validate_combo("BadKeyName999") = 0, "")

        Dim valBad As New AcScriptValidation()
        CoreNative.ac_script_validate("int x = ;", valBad)
        check("Script invalid syntax caught", valBad.Valid = 0 AndAlso valBad.ErrorLine = 1, valBad.ErrorMsg)

        Dim runRes As New AcScriptValidation()
        Dim execOk = (CoreNative.ac_script_run_sync("int i; int s = 0; for (i = 1; i <= 5; i++) { s += i; if (s > 100) break; }", 10000, runRes) <> 0)
        check("Script execution", execOk AndAlso runRes.Valid = 1, "")

        Dim x As Integer, y As Integer
        CoreNative.ac_get_cursor_pos(x, y)
        check("Cursor position query", True, $"({x}, {y})")

        Dim cfg = ConfigService.CreateDefault()
        ConfigService.Save(cfg)
        Dim loaded = ConfigService.Load()
        check("Config save/load roundtrip", loaded.Profiles.Count > 0 AndAlso loaded.Profiles(0).Bindings.Count > 0, "")

        CoreNative.ac_shutdown()
        check("C Core ac_shutdown", True, "")

        Try
            Directory.CreateDirectory(ConfigService.AClibDir)
            File.WriteAllLines(Path.Combine(ConfigService.AClibDir, "selftest.txt"), lines)
        Catch
        End Try

        Return If(allOk, 0, 1)
    End Function
End Class
