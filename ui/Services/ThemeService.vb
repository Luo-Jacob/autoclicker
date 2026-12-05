Imports System.Windows
Imports System.Windows.Media
Imports System.Windows.Media.Animation
Imports AutoClicker.Models

Namespace Services

    Public NotInheritable Class ThemeService

        Public Shared ReadOnly AccentColors As Color() = {
            Color.FromRgb(&H3B, &H82, &HF6), ' 0: Ocean Blue
            Color.FromRgb(&H10, &HB9, &H81), ' 1: Emerald
            Color.FromRgb(&H8B, &H5C, &HF6), ' 2: Violet
            Color.FromRgb(&HF5, &H9E, &HB),  ' 3: Amber
            Color.FromRgb(&HF4, &H3F, &H5E)  ' 4: Rose
        }

        Public Shared ReadOnly AccentNames As String() = {
            "海蓝 (Ocean)",
            "翠绿 (Emerald)",
            "紫罗兰 (Violet)",
            "琥珀 (Amber)",
            "玫瑰红 (Rose)"
        }

        Public Shared Sub ApplyTheme(settings As AppSettings, Optional animate As Boolean = True)
            Dim res = Application.Current.Resources
            Dim dark = settings.DarkTheme
            Dim hasBg = Not String.IsNullOrWhiteSpace(settings.BackgroundImagePath) AndAlso IO.File.Exists(settings.BackgroundImagePath)
            Dim alpha As Byte = If(hasBg, CByte(Math.Clamp(settings.PanelOpacity, 0.1, 0.95) * 255), CByte(255))
            Dim cardAlpha As Byte = If(hasBg, CByte(Math.Clamp(settings.PanelOpacity * 0.92, 0.08, 0.92) * 255), CByte(255))

            Dim idx = Math.Clamp(settings.AccentIndex, 0, AccentColors.Length - 1)
            Dim accent = AccentColors(idx)
            Dim accentHover = Color.FromRgb(
                CByte(Math.Min(255, CInt(accent.R) + 18)),
                CByte(Math.Min(255, CInt(accent.G) + 18)),
                CByte(Math.Min(255, CInt(accent.B) + 18)))

            Dim bg = If(dark, Color.FromArgb(alpha, &H11, &H14, &H1C), Color.FromArgb(alpha, &HF3, &HF6, &HFA))
            Dim card = If(dark, Color.FromArgb(cardAlpha, &H1A, &H1F, &H2B), Color.FromArgb(cardAlpha, &HFF, &HFF, &HFF))
            Dim card2 = If(dark, Color.FromArgb(cardAlpha, &H23, &H29, &H38), Color.FromArgb(cardAlpha, &HF8, &HFA, &HFC))
            Dim border = If(dark, Color.FromArgb(&H70, &H3B, &H45, &H59), Color.FromArgb(&H90, &HCB, &HD5, &HE1))
            Dim text1 = If(dark, Color.FromRgb(&HF1, &HF5, &HF9), Color.FromRgb(&H0F, &H17, &H2A))
            Dim text2 = If(dark, Color.FromRgb(&H94, &HA3, &HB8), Color.FromRgb(&H64, &H74, &H8B))
            Dim hover = If(dark, Color.FromArgb(&H44, accent.R, accent.G, accent.B), Color.FromArgb(&H26, accent.R, accent.G, accent.B))

            Dim doAnim = animate AndAlso settings.EnableAnimations
            SetBrush(res, "BgBrush", bg, doAnim)
            SetBrush(res, "CardBrush", card, doAnim)
            SetBrush(res, "Card2Brush", card2, doAnim)
            SetBrush(res, "BorderBrushTheme", border, doAnim)
            SetBrush(res, "TextPrimaryBrush", text1, doAnim)
            SetBrush(res, "TextSecondaryBrush", text2, doAnim)
            SetBrush(res, "AccentBrush", accent, doAnim)
            SetBrush(res, "AccentHoverBrush", accentHover, doAnim)
            SetBrush(res, "RowHoverBrush", hover, doAnim)

            res("CardRadius") = New CornerRadius(Math.Clamp(settings.CornerRadius, 6, 26))
            res("PillRadius") = New CornerRadius(Math.Clamp(settings.CornerRadius + 6, 10, 32))
        End Sub

        Private Shared Sub SetBrush(res As ResourceDictionary, key As String, target As Color, animate As Boolean)
            Dim existing = TryCast(res(key), SolidColorBrush)
            If existing Is Nothing OrElse existing.IsFrozen Then
                res(key) = New SolidColorBrush(target)
                Return
            End If

            If animate Then
                Dim anim As New ColorAnimation With {
                    .To = target,
                    .Duration = TimeSpan.FromMilliseconds(240),
                    .EasingFunction = New CubicEase With {.EasingMode = EasingMode.EaseOut}
                }
                existing.BeginAnimation(SolidColorBrush.ColorProperty, anim)
            Else
                existing.BeginAnimation(SolidColorBrush.ColorProperty, Nothing)
                existing.Color = target
            End If
        End Sub

    End Class

End Namespace
