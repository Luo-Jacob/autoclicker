Imports System.IO
Imports System.Text.Json
Imports System.Text.Json.Serialization
Imports AutoClicker.Models
Imports AutoClicker.Native
Imports Microsoft.Win32

Namespace Services

    Public NotInheritable Class ConfigService
        Private Shared ReadOnly JsonOpts As New JsonSerializerOptions With {
            .WriteIndented = True,
            .PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            .DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        }

        Public Shared ReadOnly Property BaseDir As String
            Get
                Dim p = Environment.ProcessPath
                If Not String.IsNullOrEmpty(p) Then
                    Dim d = Path.GetDirectoryName(p)
                    If Not String.IsNullOrEmpty(d) Then Return d
                End If
                Return AppContext.BaseDirectory
            End Get
        End Property

        Public Shared ReadOnly Property AClibDir As String
            Get
                Return Path.Combine(BaseDir, "AClib")
            End Get
        End Property

        Public Shared ReadOnly Property PicturesDir As String
            Get
                Return Path.Combine(AClibDir, "pictures")
            End Get
        End Property

        Public Shared ReadOnly Property ConfigPath As String
            Get
                Return Path.Combine(AClibDir, "config.json")
            End Get
        End Property

        Public Shared Function Load() As RootConfig
            Directory.CreateDirectory(AClibDir)
            Directory.CreateDirectory(PicturesDir)

            If File.Exists(ConfigPath) Then
                Try
                    Dim json = File.ReadAllText(ConfigPath)
                    Dim cfg = JsonSerializer.Deserialize(Of RootConfig)(json, JsonOpts)
                    If cfg IsNot Nothing AndAlso cfg.Profiles IsNot Nothing AndAlso cfg.Profiles.Count > 0 Then
                        Return cfg
                    End If
                Catch
                End Try
            End If

            Dim defCfg = CreateDefault()
            Save(defCfg)
            Return defCfg
        End Function

        Public Shared Sub Save(cfg As RootConfig)
            Try
                Directory.CreateDirectory(AClibDir)
                Dim tmp = ConfigPath & ".tmp"
                Dim json = JsonSerializer.Serialize(cfg, JsonOpts)
                File.WriteAllText(tmp, json)
                File.Move(tmp, ConfigPath, overwrite:=True)
            Catch
            End Try
        End Sub

        Public Shared Function CreateDefault() As RootConfig
            Dim cfg As New RootConfig()
            Dim prof As New ProfileData With {.Name = "默认方案"}

            Dim b1 As New BindingGroup With {
                .Id = 1,
                .Name = "快速左键连点",
                .Hotkey = "Ctrl+Alt+X"
            }
            b1.Actions.Add(New ActionConfig With {
                .ActionType = AcActionType.MouseLeft,
                .FreqUnit = AcFreqUnit.Ms,
                .FreqN = 100,
                .FreqM = 15,
                .CoordMode = 0,
                .StopMode = AcStopMode.Manual,
                .HoldMs = 10
            })
            prof.Bindings.Add(b1)

            Dim f1 As New FlowItem With {
                .Id = 1001,
                .Name = "示例两步流程",
                .Hotkey = "Ctrl+Alt+J",
                .LoopCount = 3,
                .GlobalIntervalMs = 300
            }
            f1.Nodes.Add(New NodeItem With {
                .ActionType = AcActionType.MouseLeft,
                .Clicks = 2,
                .FreqN = 120,
                .PostIntervalMs = 150
            })
            f1.Nodes.Add(New NodeItem With {
                .ActionType = AcActionType.Key,
                .KeyCombo = "Space",
                .Clicks = 1,
                .FreqN = 100,
                .PostIntervalMs = 100
            })
            prof.Flows.Add(f1)

            prof.Coords.Add(New CoordItem With {.Id = 1, .Name = "屏幕中心示例", .X = 960, .Y = 540})

            cfg.Profiles.Add(prof)
            cfg.ActiveProfileName = prof.Name
            Return cfg
        End Function

        Public Shared Sub ApplyAutoStart(enabled As Boolean, startMinimized As Boolean)
            Const runKeyPath As String = "Software\Microsoft\Windows\CurrentVersion\Run"
            Const appName As String = "AutoClicker"
            Try
                Using key = Registry.CurrentUser.OpenSubKey(runKeyPath, writable:=True)
                    If key Is Nothing Then Return
                    If enabled Then
                        Dim exePath = Environment.ProcessPath
                        If Not String.IsNullOrEmpty(exePath) Then
                            Dim cmd = If(startMinimized, $"""{exePath}"" --tray", $"""{exePath}""")
                            key.SetValue(appName, cmd)
                        End If
                    Else
                        key.DeleteValue(appName, throwOnMissingValue:=False)
                    End If
                End Using
            Catch
            End Try
        End Sub
    End Class

End Namespace
