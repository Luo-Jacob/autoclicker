Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports AutoClicker.Native

Namespace Views

    Public Class CoordPickerOverlay
        Inherits Window

        Public Property PickedX As Integer
        Public Property PickedY As Integer
        Public Property PickedColorHex As String = "#FFFFFF"

        Public Sub New()
            InitializeComponent()
            Left = SystemParameters.VirtualScreenLeft
            Top = SystemParameters.VirtualScreenTop
            Width = SystemParameters.VirtualScreenWidth
            Height = SystemParameters.VirtualScreenHeight
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim sx As Integer, sy As Integer
            CoreNative.ac_get_cursor_pos(sx, sy)
            Dim rgb = CoreNative.ac_get_pixel_rgb(sx, sy)
            Dim hex = $"#{rgb:X6}"
            TxtCoord.Text = $"X: {sx}, Y: {sy} · {hex}"
            ColorSwatch.Background = New SolidColorBrush(Color.FromRgb(CByte((rgb >> 16) And &HFF), CByte((rgb >> 8) And &HFF), CByte(rgb And &HFF)))

            Dim pos = e.GetPosition(RootCanvas)
            Dim src = PresentationSource.FromVisual(Me)
            If src IsNot Nothing AndAlso src.CompositionTarget IsNot Nothing Then
                Dim pt = src.CompositionTarget.TransformFromDevice.Transform(New Point(sx, sy))
                Dim origin = PointFromScreen(New Point(sx, sy))
                If Not Double.IsNaN(origin.X) AndAlso Not Double.IsNaN(origin.Y) Then
                    pos = origin
                End If
            End If

            LineH.X1 = 0 : LineH.X2 = ActualWidth : LineH.Y1 = pos.Y : LineH.Y2 = pos.Y
            LineV.Y1 = 0 : LineV.Y2 = ActualHeight : LineV.X1 = pos.X : LineV.X2 = pos.X

            Canvas.SetLeft(CoordPill, Math.Min(ActualWidth - 230, pos.X + 16))
            Canvas.SetTop(CoordPill, Math.Min(ActualHeight - 66, pos.Y + 16))
        End Sub

        Protected Overrides Sub OnMouseLeftButtonDown(e As MouseButtonEventArgs)
            MyBase.OnMouseLeftButtonDown(e)
            CoreNative.ac_get_cursor_pos(PickedX, PickedY)
            Dim rgb = CoreNative.ac_get_pixel_rgb(PickedX, PickedY)
            PickedColorHex = $"#{rgb:X6}"
            DialogResult = True
            Close()
        End Sub

        Protected Overrides Sub OnMouseRightButtonDown(e As MouseButtonEventArgs)
            MyBase.OnMouseRightButtonDown(e)
            DialogResult = False
            Close()
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.Key = Key.Escape Then
                DialogResult = False
                Close()
            End If
        End Sub
    End Class

End Namespace
