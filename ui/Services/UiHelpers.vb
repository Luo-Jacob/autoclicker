Imports System.Diagnostics
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Animation

Namespace Services

    Public NotInheritable Class UiHelpers

        Public Shared Sub AnimateEntrance(win As Window)
            win.CommandBindings.Add(New CommandBinding(SystemCommands.CloseWindowCommand, Sub() win.Close()))
            win.Opacity = 0
            AddHandler win.Loaded,
                Sub()
                    Dim fade As New DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) With {
                        .EasingFunction = New CubicEase With {.EasingMode = EasingMode.EaseOut}
                    }
                    win.BeginAnimation(UIElement.OpacityProperty, fade)
                End Sub
        End Sub

        Public Shared Sub AnimateContentSwap(el As FrameworkElement, animate As Boolean)
            If Not animate Then Return
            Dim tt = TryCast(el.RenderTransform, TranslateTransform)
            If tt Is Nothing Then
                tt = New TranslateTransform()
                el.RenderTransform = tt
            End If
            Dim slide As New DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(220)) With {
                .EasingFunction = New CubicEase With {.EasingMode = EasingMode.EaseOut}
            }
            Dim fade As New DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(220)) With {
                .EasingFunction = New CubicEase With {.EasingMode = EasingMode.EaseOut}
            }
            tt.BeginAnimation(TranslateTransform.XProperty, slide)
            el.BeginAnimation(UIElement.OpacityProperty, fade)
        End Sub

        Public Shared Function PromptText(owner As Window, title As String, prompt As String, Optional defaultText As String = "") As String
            Dim dlg As New Window With {
                .Title = title,
                .Owner = owner,
                .Width = 390,
                .Height = 200,
                .WindowStartupLocation = WindowStartupLocation.CenterOwner,
                .ResizeMode = ResizeMode.NoResize,
                .Style = DirectCast(Application.Current.Resources("ModernDialogStyle"), Style)
            }
            AnimateEntrance(dlg)

            Dim sp As New StackPanel With {.Margin = New Thickness(18)}
            sp.Children.Add(New TextBlock With {
                .Text = prompt,
                .FontSize = 13,
                .Margin = New Thickness(0, 0, 0, 8),
                .Foreground = DirectCast(Application.Current.Resources("TextPrimaryBrush"), Brush)
            })

            Dim tb As New TextBox With {.Text = defaultText, .Margin = New Thickness(0, 0, 0, 14)}
            sp.Children.Add(tb)

            Dim btnRow As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right}
            Dim btnCancel As New Button With {
                .Content = "取消",
                .Style = DirectCast(Application.Current.Resources("SecondaryBtn"), Style),
                .Margin = New Thickness(0, 0, 8, 0),
                .Width = 76
            }
            Dim btnOk As New Button With {
                .Content = "确定",
                .Style = DirectCast(Application.Current.Resources("PrimaryBtn"), Style),
                .Width = 76,
                .IsDefault = True
            }
            AddHandler btnCancel.Click, Sub()
                                            dlg.DialogResult = False
                                            dlg.Close()
                                        End Sub
            AddHandler btnOk.Click, Sub()
                                        dlg.DialogResult = True
                                        dlg.Close()
                                    End Sub
            btnRow.Children.Add(btnCancel)
            btnRow.Children.Add(btnOk)
            sp.Children.Add(btnRow)

            dlg.Content = sp
            AddHandler dlg.Loaded, Sub()
                                       tb.Focus()
                                       tb.SelectAll()
                                   End Sub

            If dlg.ShowDialog() = True Then
                Return tb.Text.Trim()
            End If
            Return Nothing
        End Function

        Public Shared Function PickRunningWindowTitle(owner As Window) As String
            Dim dlg As New Window With {
                .Title = "选择目标窗口（防切屏误点）",
                .Owner = owner,
                .Width = 480,
                .Height = 380,
                .WindowStartupLocation = WindowStartupLocation.CenterOwner,
                .ResizeMode = ResizeMode.NoResize,
                .Style = DirectCast(Application.Current.Resources("ModernDialogStyle"), Style)
            }
            AnimateEntrance(dlg)

            Dim root As New Grid With {.Margin = New Thickness(16)}
            root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
            root.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
            root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})

            Dim lbl As New TextBlock With {
                .Text = "双击或选中需要限定的窗口（保存其进程名或标题关键词）：",
                .Margin = New Thickness(0, 0, 0, 8),
                .Foreground = DirectCast(Application.Current.Resources("TextSecondaryBrush"), Brush)
            }
            Grid.SetRow(lbl, 0)
            root.Children.Add(lbl)

            Dim lb As New ListBox With {
                .Background = Brushes.Transparent,
                .BorderThickness = New Thickness(0),
                .ItemContainerStyle = DirectCast(Application.Current.Resources("CardRowItemStyle"), Style)
            }
            For Each p In Process.GetProcesses()
                Try
                    If Not String.IsNullOrWhiteSpace(p.MainWindowTitle) AndAlso p.Id <> Environment.ProcessId Then
                        lb.Items.Add(New TextBlock With {
                            .Text = $"{p.ProcessName}.exe — {p.MainWindowTitle}",
                            .Tag = p.ProcessName & ".exe",
                            .TextTrimming = TextTrimming.CharacterEllipsis
                        })
                    End If
                Catch
                End Try
            Next
            Grid.SetRow(lb, 1)
            root.Children.Add(lb)

            Dim btnRow As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 12, 0, 0)}
            Dim btnCancel As New Button With {.Content = "取消", .Style = DirectCast(Application.Current.Resources("SecondaryBtn"), Style), .Width = 80, .Margin = New Thickness(0, 0, 8, 0)}
            Dim btnOk As New Button With {.Content = "选择", .Style = DirectCast(Application.Current.Resources("PrimaryBtn"), Style), .Width = 80}
            AddHandler btnCancel.Click, Sub()
                                            dlg.DialogResult = False
                                            dlg.Close()
                                        End Sub
            AddHandler btnOk.Click, Sub()
                                        If lb.SelectedItem IsNot Nothing Then
                                            dlg.DialogResult = True
                                            dlg.Close()
                                        End If
                                    End Sub
            AddHandler lb.MouseDoubleClick, Sub()
                                                If lb.SelectedItem IsNot Nothing Then
                                                    dlg.DialogResult = True
                                                    dlg.Close()
                                                End If
                                            End Sub
            btnRow.Children.Add(btnCancel)
            btnRow.Children.Add(btnOk)
            Grid.SetRow(btnRow, 2)
            root.Children.Add(btnRow)

            dlg.Content = root
            If dlg.ShowDialog() = True Then
                Dim tb = TryCast(lb.SelectedItem, TextBlock)
                If tb IsNot Nothing AndAlso tb.Tag IsNot Nothing Then
                    Return CStr(tb.Tag)
                End If
            End If
            Return Nothing
        End Function

    End Class

End Namespace
