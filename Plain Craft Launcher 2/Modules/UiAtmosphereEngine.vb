Imports System.IO
Imports System.Media
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Shapes
Imports System.Windows.Threading

''' <summary>
''' 动态氛围与天气特效模式（默认无特效）。
''' </summary>
Public Enum AtmosphereMode
    None = 0
    Snow = 1
    LightRain = 2
    HeavyRain = 3
    FallingLeaves = 4
    Starfield = 5
    Fireflies = 6
    Bubbles = 7
End Enum

''' <summary>
''' 通用轻量级动态氛围与天气粒子控制器（点击穿透、可暂停、支持预览卡片与主窗口复用）。
''' </summary>
Public Class AtmosphereCanvasController
    Private Class ParticleItem
        Public Elem As UIElement
        Public X As Double
        Public Y As Double
        Public SpeedX As Double
        Public SpeedY As Double
        Public DriftAmp As Double
        Public DriftFreq As Double
        Public Phase As Double
        Public BaseOpacity As Double
        Public Angle As Double
        Public SpinSpeed As Double
        Public Rotate As RotateTransform
        Public Translate As TranslateTransform
        Public IsGroundSplash As Boolean
    End Class

    Private Shared ReadOnly _SnowCrystalGeo As Geometry = FreezeGeo(Geometry.Parse(
        "M 12,1 L 12,23 M 1,12 L 23,12 M 4.2,4.2 L 19.8,19.8 M 19.8,4.2 L 4.2,19.8 " &
        "M 10,4 L 12,6 L 14,4 M 10,20 L 12,18 L 14,20 M 4,10 L 6,12 L 4,14 M 20,10 L 18,12 L 20,14"))

    Private Shared ReadOnly _LeafGeo As Geometry = FreezeGeo(Geometry.Parse(
        "M 12,2 C 18,5 20,12 12,22 C 4,12 6,5 12,2 Z M 12,5 L 12,20"))

    Private Shared ReadOnly _CycleSequence As AtmosphereMode() = {
        AtmosphereMode.Snow,
        AtmosphereMode.LightRain,
        AtmosphereMode.HeavyRain,
        AtmosphereMode.FallingLeaves,
        AtmosphereMode.Starfield,
        AtmosphereMode.Fireflies,
        AtmosphereMode.Bubbles
    }

    Private ReadOnly _TargetCanvas As Canvas
    Private ReadOnly _Particles As New List(Of ParticleItem)()
    Private ReadOnly _Rng As New Random()
    Private _Timer As DispatcherTimer
    Private _ConfiguredMode As AtmosphereMode = AtmosphereMode.None
    Private _WeatherCycleEnabled As Boolean = False
    Private _ActiveVisualMode As AtmosphereMode = AtmosphereMode.None
    Private _Density As Integer = 2
    Private _CycleIndex As Integer = 0
    Private _Tick As Double = 0
    Private _CycleTick As Integer = 0
    Private _IsPaused As Boolean = False
    Private _IsDarkBackdrop As Boolean = False
    Private _IsPreview As Boolean = False

    Public Property OnActiveWeatherChanged As Action(Of AtmosphereMode, String)

    Public Sub New(TargetCanvas As Canvas, Optional IsPreview As Boolean = False)
        _TargetCanvas = TargetCanvas
        _IsPreview = IsPreview
    End Sub

    Public Shared Function GetModeDisplayName(Mode As AtmosphereMode) As String
        Select Case Mode
            Case AtmosphereMode.Snow : Return "飘雪"
            Case AtmosphereMode.LightRain : Return "细雨"
            Case AtmosphereMode.HeavyRain : Return "大雨"
            Case AtmosphereMode.FallingLeaves : Return "落叶纷纷"
            Case AtmosphereMode.Starfield : Return "星空"
            Case AtmosphereMode.Fireflies : Return "冰蓝萤火"
            Case AtmosphereMode.Bubbles : Return "冰晶气泡"
            Case Else : Return "无特效"
        End Select
    End Function

    Public Shared Function GetPreviewBackdropBrush(Mode As AtmosphereMode, IsDark As Boolean) As LinearGradientBrush
        Dim C0 As Color, C1 As Color, C2 As Color
        Select Case Mode
            Case AtmosphereMode.Snow
                C0 = Color.FromRgb(42, 95, 145) : C1 = Color.FromRgb(82, 146, 198) : C2 = Color.FromRgb(36, 74, 118)
            Case AtmosphereMode.LightRain
                C0 = Color.FromRgb(38, 66, 98) : C1 = Color.FromRgb(58, 96, 134) : C2 = Color.FromRgb(28, 48, 74)
            Case AtmosphereMode.HeavyRain
                C0 = Color.FromRgb(26, 42, 64) : C1 = Color.FromRgb(40, 62, 92) : C2 = Color.FromRgb(18, 28, 46)
            Case AtmosphereMode.FallingLeaves
                C0 = Color.FromRgb(46, 78, 114) : C1 = Color.FromRgb(74, 112, 148) : C2 = Color.FromRgb(36, 58, 86)
            Case AtmosphereMode.Starfield
                C0 = Color.FromRgb(16, 26, 52) : C1 = Color.FromRgb(26, 44, 82) : C2 = Color.FromRgb(12, 18, 38)
            Case AtmosphereMode.Fireflies
                C0 = Color.FromRgb(18, 56, 86) : C1 = Color.FromRgb(28, 86, 122) : C2 = Color.FromRgb(14, 38, 62)
            Case AtmosphereMode.Bubbles
                C0 = Color.FromRgb(36, 102, 158) : C1 = Color.FromRgb(64, 142, 202) : C2 = Color.FromRgb(28, 78, 128)
            Case Else
                If IsDark Then
                    C0 = Color.FromRgb(28, 34, 46) : C1 = Color.FromRgb(38, 48, 66) : C2 = Color.FromRgb(22, 26, 36)
                Else
                    C0 = Color.FromRgb(54, 108, 166) : C1 = Color.FromRgb(82, 138, 196) : C2 = Color.FromRgb(44, 88, 142)
                End If
        End Select
        Dim Brush As New LinearGradientBrush With {.StartPoint = New Point(0, 0), .EndPoint = New Point(1, 1)}
        Brush.GradientStops.Add(New GradientStop(C0, 0))
        Brush.GradientStops.Add(New GradientStop(C1, 0.55))
        Brush.GradientStops.Add(New GradientStop(C2, 1))
        Brush.Freeze()
        Return Brush
    End Function

    Public ReadOnly Property ActiveMode As AtmosphereMode
        Get
            Return _ActiveVisualMode
        End Get
    End Property

    Public Sub Configure(Mode As AtmosphereMode, WeatherCycle As Boolean, Density As Integer, IsDark As Boolean, Paused As Boolean)
        Dim OldDensity = _Density
        Dim OldIsDark = _IsDarkBackdrop
        _ConfiguredMode = Mode
        _WeatherCycleEnabled = WeatherCycle
        _Density = Math.Max(0, Math.Min(3, Density))
        _IsDarkBackdrop = IsDark
        _IsPaused = Paused

        Dim DesiredVisual As AtmosphereMode = If(WeatherCycle, _CycleSequence(_CycleIndex Mod _CycleSequence.Length), Mode)
        If _Density = 0 OrElse DesiredVisual = AtmosphereMode.None Then
            _ActiveVisualMode = AtmosphereMode.None
            StopAndClear()
            _TargetCanvas.Visibility = Visibility.Collapsed
            OnActiveWeatherChanged?.Invoke(AtmosphereMode.None, "无特效")
            Return
        End If

        _TargetCanvas.Visibility = Visibility.Visible
        Dim NeedRebuild As Boolean = (_Particles.Count = 0) OrElse (DesiredVisual <> _ActiveVisualMode) OrElse (_Density <> OldDensity) OrElse (_IsDarkBackdrop <> OldIsDark)
        _ActiveVisualMode = DesiredVisual
        If NeedRebuild Then
            RebuildParticles()
        End If

        Dim Label = If(WeatherCycle, $"天气更替 · {GetModeDisplayName(_ActiveVisualMode)}", GetModeDisplayName(_ActiveVisualMode))
        OnActiveWeatherChanged?.Invoke(_ActiveVisualMode, Label)

        EnsureTimer()
        If _IsPaused Then
            _Timer.Stop()
        Else
            _Timer.Start()
        End If
    End Sub

    Public Sub SetPaused(Paused As Boolean)
        _IsPaused = Paused
        If _Timer Is Nothing Then Return
        If Paused Then
            _Timer.Stop()
        ElseIf _Density > 0 AndAlso _ActiveVisualMode <> AtmosphereMode.None AndAlso _Particles.Count > 0 Then
            _Timer.Start()
        End If
    End Sub

    Public Sub NextWeather()
        If Not _WeatherCycleEnabled Then Return
        _CycleIndex = (_CycleIndex + 1) Mod _CycleSequence.Length
        _ActiveVisualMode = _CycleSequence(_CycleIndex)
        _CycleTick = 0
        If _Density <= 0 Then _Density = 2
        _TargetCanvas.Visibility = Visibility.Visible
        RebuildParticles()
        OnActiveWeatherChanged?.Invoke(_ActiveVisualMode, $"天气更替 · {GetModeDisplayName(_ActiveVisualMode)}")
        If Not _IsPaused Then
            EnsureTimer()
            _Timer.Start()
        End If
    End Sub

    Public Sub SyncCycleIndex(TargetMode As AtmosphereMode)
        Dim Idx = Array.IndexOf(_CycleSequence, TargetMode)
        If Idx >= 0 AndAlso Idx <> _CycleIndex Then
            _CycleIndex = Idx
            If _WeatherCycleEnabled AndAlso _Density > 0 Then
                _ActiveVisualMode = _CycleSequence(_CycleIndex)
                _CycleTick = 0
                RebuildParticles()
                OnActiveWeatherChanged?.Invoke(_ActiveVisualMode, $"天气更替 · {GetModeDisplayName(_ActiveVisualMode)}")
            End If
        End If
    End Sub

    Public Sub StopAndClear()
        If _Timer IsNot Nothing Then _Timer.Stop()
        _Particles.Clear()
        If _TargetCanvas IsNot Nothing Then
            _TargetCanvas.Children.Clear()
        End If
    End Sub

    Public Sub Dispose()
        StopAndClear()
        If _Timer IsNot Nothing Then
            RemoveHandler _Timer.Tick, AddressOf Timer_Tick
            _Timer = Nothing
        End If
    End Sub

    Private Function GetParticleCount() As Integer
        Dim BaseCount As Integer
        Select Case _Density
            Case 1 : BaseCount = 16
            Case 3 : BaseCount = 46
            Case Else : BaseCount = 28
        End Select
        If _ActiveVisualMode = AtmosphereMode.HeavyRain Then BaseCount = CInt(Math.Round(BaseCount * 1.65))
        If _IsPreview Then BaseCount = Math.Max(10, CInt(Math.Round(BaseCount * 0.68)))
        Return BaseCount
    End Function

    Private Sub EnsureTimer()
        If _Timer IsNot Nothing Then Return
        _Timer = New DispatcherTimer(DispatcherPriority.Background) With {
            .Interval = TimeSpan.FromMilliseconds(33)
        }
        AddHandler _Timer.Tick, AddressOf Timer_Tick
    End Sub

    Private Sub RebuildParticles()
        _Particles.Clear()
        _TargetCanvas.Children.Clear()

        Dim W As Double = Math.Max(_TargetCanvas.ActualWidth, If(_IsPreview, 420.0, 1060.0))
        Dim H As Double = Math.Max(_TargetCanvas.ActualHeight, If(_IsPreview, 132.0, 650.0))
        Dim Count As Integer = GetParticleCount()

        Select Case _ActiveVisualMode
            Case AtmosphereMode.Snow : BuildSnow(W, H, Count)
            Case AtmosphereMode.LightRain : BuildRain(W, H, Count, Heavy:=False)
            Case AtmosphereMode.HeavyRain : BuildRain(W, H, Count, Heavy:=True)
            Case AtmosphereMode.FallingLeaves : BuildFallingLeaves(W, H, Count)
            Case AtmosphereMode.Starfield : BuildStarfield(W, H, Count)
            Case AtmosphereMode.Fireflies : BuildFireflies(W, H, Count)
            Case AtmosphereMode.Bubbles : BuildBubbles(W, H, Count)
        End Select
    End Sub

    Private Sub BuildSnow(W As Double, H As Double, Count As Integer)
        Dim BrushLight = FreezeBrush(Color.FromRgb(186, 224, 252))
        Dim BrushWhite = FreezeBrush(Color.FromRgb(255, 255, 255))
        For i As Integer = 0 To Count - 1
            Dim IsCrystal As Boolean = (i Mod 2 = 0)
            Dim Size As Double = If(IsCrystal, 8.5 + _Rng.NextDouble() * 8.0, 3.5 + _Rng.NextDouble() * 4.5)
            Dim Rot As New RotateTransform(_Rng.NextDouble() * 360.0)
            Dim Op As Double = If(_IsDarkBackdrop, 0.48, 0.54) + _Rng.NextDouble() * 0.34
            Dim Elem As UIElement
            If IsCrystal Then
                Elem = New System.Windows.Shapes.Path With {
                    .Data = _SnowCrystalGeo,
                    .Width = Size,
                    .Height = Size,
                    .Stretch = Stretch.Uniform,
                    .Stroke = If(i Mod 4 = 0, BrushWhite, BrushLight),
                    .StrokeThickness = 1.4,
                    .StrokeStartLineCap = PenLineCap.Round,
                    .StrokeEndLineCap = PenLineCap.Round,
                    .Opacity = Op,
                    .RenderTransformOrigin = New Point(0.5, 0.5),
                    .RenderTransform = Rot,
                    .IsHitTestVisible = False
                }
            Else
                Elem = New Ellipse With {
                    .Width = Size,
                    .Height = Size,
                    .Fill = If(i Mod 3 = 0, BrushWhite, BrushLight),
                    .Opacity = Op * 0.9,
                    .IsHitTestVisible = False
                }
            End If
            AddParticle(Elem, _Rng.NextDouble() * W, _Rng.NextDouble() * H, 0,
                        0.65 + _Rng.NextDouble() * 1.15, 0.25 + _Rng.NextDouble() * 0.55,
                        0.018 + _Rng.NextDouble() * 0.025, Op, Rot, (_Rng.NextDouble() - 0.5) * 1.6)
        Next
    End Sub

    Private Sub BuildRain(W As Double, H As Double, Count As Integer, Heavy As Boolean)
        Dim RainBrush = FreezeBrush(If(_IsDarkBackdrop OrElse _IsPreview,
                                       If(Heavy, Color.FromArgb(185, 175, 220, 255), Color.FromArgb(145, 160, 210, 255)),
                                       If(Heavy, Color.FromArgb(175, 80, 145, 215), Color.FromArgb(140, 100, 168, 232))))
        For i As Integer = 0 To Count - 1
            Dim Len As Double = If(Heavy, 20.0 + _Rng.NextDouble() * 18.0, 12.0 + _Rng.NextDouble() * 12.0)
            Dim Slant As Double = If(Heavy, -5.5, -2.8)
            Dim Op As Double = If(Heavy, 0.45, 0.32) + _Rng.NextDouble() * 0.35
            Dim Line As New Line With {
                .X1 = 0,
                .Y1 = 0,
                .X2 = Slant,
                .Y2 = Len,
                .Stroke = RainBrush,
                .StrokeThickness = If(Heavy, 1.6, 1.2),
                .Opacity = Op,
                .IsHitTestVisible = False
            }
            Dim SpeedX = If(Heavy, -3.2 - _Rng.NextDouble() * 1.4, -1.4 - _Rng.NextDouble() * 0.7)
            Dim SpeedY = If(Heavy, 11.5 + _Rng.NextDouble() * 6.5, 6.2 + _Rng.NextDouble() * 3.8)
            AddParticle(Line, _Rng.NextDouble() * W, _Rng.NextDouble() * H, SpeedX, SpeedY, 0, 0, Op, Nothing, 0)
        Next
        If Heavy Then
            Dim SplashCount As Integer = Math.Max(4, Count \ 6)
            Dim SplashBrush = FreezeBrush(If(_IsDarkBackdrop OrElse _IsPreview, Color.FromArgb(145, 186, 226, 255), Color.FromArgb(130, 96, 165, 230)))
            For j As Integer = 0 To SplashCount - 1
                Dim Ring As New Ellipse With {
                    .Width = 10 + _Rng.NextDouble() * 8,
                    .Height = 3.2,
                    .Stroke = SplashBrush,
                    .StrokeThickness = 1.1,
                    .Opacity = 0.5,
                    .IsHitTestVisible = False
                }
                AddParticle(Ring, _Rng.NextDouble() * W, Math.Max(8, H - 8 - _Rng.NextDouble() * 12), 0, 0, 0,
                            0.12 + _Rng.NextDouble() * 0.1, 0.55, Nothing, 0, IsGroundSplash:=True)
            Next
        End If
    End Sub

    Private Sub BuildFallingLeaves(W As Double, H As Double, Count As Integer)
        Dim LeafFills = {
            FreezeBrush(Color.FromArgb(205, 232, 152, 76)),
            FreezeBrush(Color.FromArgb(195, 214, 116, 68)),
            FreezeBrush(Color.FromArgb(195, 238, 186, 92)),
            FreezeBrush(Color.FromArgb(185, 198, 134, 82))
        }
        Dim LeafVein = FreezeBrush(Color.FromArgb(110, 120, 62, 28))
        For i As Integer = 0 To Count - 1
            Dim Size As Double = 9.0 + _Rng.NextDouble() * 8.5
            Dim Rot As New RotateTransform(_Rng.NextDouble() * 360.0)
            Dim Op As Double = 0.52 + _Rng.NextDouble() * 0.35
            Dim Leaf As New System.Windows.Shapes.Path With {
                .Data = _LeafGeo,
                .Width = Size,
                .Height = Size,
                .Stretch = Stretch.Uniform,
                .Fill = LeafFills(i Mod LeafFills.Length),
                .Stroke = LeafVein,
                .StrokeThickness = 0.8,
                .Opacity = Op,
                .RenderTransformOrigin = New Point(0.5, 0.5),
                .RenderTransform = Rot,
                .IsHitTestVisible = False
            }
            AddParticle(Leaf, _Rng.NextDouble() * W, _Rng.NextDouble() * H, 0.25 + _Rng.NextDouble() * 0.35,
                        0.75 + _Rng.NextDouble() * 1.15, 0.65 + _Rng.NextDouble() * 0.9,
                        0.02 + _Rng.NextDouble() * 0.025, Op, Rot, (_Rng.NextDouble() - 0.5) * 3.2)
        Next
    End Sub

    Private Sub BuildStarfield(W As Double, H As Double, Count As Integer)
        Dim StarColors = {
            FreezeBrush(Color.FromRgb(226, 242, 255)),
            FreezeBrush(Color.FromRgb(165, 212, 255)),
            FreezeBrush(Color.FromRgb(255, 255, 255))
        }
        For i As Integer = 0 To Count - 1
            Dim Size As Double = 2.0 + _Rng.NextDouble() * 3.8
            Dim Op As Double = If(_IsDarkBackdrop OrElse _IsPreview, 0.38, 0.55) + _Rng.NextDouble() * 0.42
            Dim Elem As New Ellipse With {
                .Width = Size,
                .Height = Size,
                .Fill = StarColors(i Mod StarColors.Length),
                .Opacity = Op,
                .IsHitTestVisible = False
            }
            AddParticle(Elem, _Rng.NextDouble() * W, _Rng.NextDouble() * H, -0.15 - _Rng.NextDouble() * 0.2,
                        0.05 + _Rng.NextDouble() * 0.12, 0.08, 0.03 + _Rng.NextDouble() * 0.04, Op, Nothing, 0)
        Next
    End Sub

    Private Sub BuildFireflies(W As Double, H As Double, Count As Integer)
        Dim GlowBlue = FreezeBrush(Color.FromRgb(110, 210, 255))
        Dim GlowCyan = FreezeBrush(Color.FromRgb(168, 245, 255))
        For i As Integer = 0 To Count - 1
            Dim Size As Double = 4.5 + _Rng.NextDouble() * 5.5
            Dim Op As Double = 0.28 + _Rng.NextDouble() * 0.45
            Dim FillBrush As New RadialGradientBrush With {
                .GradientStops = New GradientStopCollection From {
                    New GradientStop(If(i Mod 2 = 0, Color.FromArgb(220, 168, 245, 255), Color.FromArgb(215, 110, 200, 255)), 0),
                    New GradientStop(Color.FromArgb(0, 110, 200, 255), 1)
                }
            }
            FillBrush.Freeze()
            Dim Elem As New Ellipse With {
                .Width = Size * 2.1,
                .Height = Size * 2.1,
                .Fill = If(_IsPreview OrElse _IsDarkBackdrop, CType(FillBrush, Brush), CType(If(i Mod 2 = 0, GlowBlue, GlowCyan), Brush)),
                .Opacity = Op,
                .IsHitTestVisible = False
            }
            AddParticle(Elem, _Rng.NextDouble() * W, _Rng.NextDouble() * H, (_Rng.NextDouble() - 0.5) * 0.45,
                        -0.25 - _Rng.NextDouble() * 0.35, 0.35 + _Rng.NextDouble() * 0.4,
                        0.025 + _Rng.NextDouble() * 0.03, Op, Nothing, 0)
        Next
    End Sub

    Private Sub BuildBubbles(W As Double, H As Double, Count As Integer)
        Dim StrokeB = FreezeBrush(If(_IsDarkBackdrop OrElse _IsPreview, Color.FromArgb(145, 175, 228, 255), Color.FromArgb(140, 100, 180, 240)))
        Dim FillB = FreezeBrush(Color.FromArgb(32, 186, 230, 253))
        For i As Integer = 0 To Count - 1
            Dim Size As Double = 6.0 + _Rng.NextDouble() * 12.0
            Dim Op As Double = 0.35 + _Rng.NextDouble() * 0.38
            Dim Elem As New Ellipse With {
                .Width = Size,
                .Height = Size,
                .Stroke = StrokeB,
                .StrokeThickness = 1.2,
                .Fill = FillB,
                .Opacity = Op,
                .IsHitTestVisible = False
            }
            AddParticle(Elem, _Rng.NextDouble() * W, _Rng.NextDouble() * H, 0,
                        -0.6 - _Rng.NextDouble() * 0.9, 0.3 + _Rng.NextDouble() * 0.4,
                        0.02 + _Rng.NextDouble() * 0.02, Op, Nothing, 0)
        Next
    End Sub

    Private Sub AddParticle(Elem As UIElement, X As Double, Y As Double, SpeedX As Double, SpeedY As Double,
                            DriftAmp As Double, DriftFreq As Double, BaseOpacity As Double,
                            Rot As RotateTransform, SpinSpeed As Double, Optional IsGroundSplash As Boolean = False)
        Dim Tr As New TranslateTransform(X, Y)
        If Rot IsNot Nothing Then
            Dim Tg As New TransformGroup()
            Tg.Children.Add(Rot)
            Tg.Children.Add(Tr)
            Elem.RenderTransform = Tg
        Else
            Elem.RenderTransform = Tr
        End If
        Dim P As New ParticleItem With {
            .Elem = Elem,
            .X = X,
            .Y = Y,
            .SpeedX = SpeedX,
            .SpeedY = SpeedY,
            .DriftAmp = DriftAmp,
            .DriftFreq = DriftFreq,
            .Phase = _Rng.NextDouble() * Math.PI * 2,
            .BaseOpacity = BaseOpacity,
            .Angle = If(Rot IsNot Nothing, Rot.Angle, 0),
            .SpinSpeed = SpinSpeed,
            .Rotate = Rot,
            .Translate = Tr,
            .IsGroundSplash = IsGroundSplash
        }
        Canvas.SetLeft(Elem, 0)
        Canvas.SetTop(Elem, 0)
        _TargetCanvas.Children.Add(Elem)
        _Particles.Add(P)
    End Sub

    Private Sub Timer_Tick(sender As Object, e As EventArgs)
        If _IsPaused OrElse _TargetCanvas Is Nothing Then Return
        Dim W As Double = _TargetCanvas.ActualWidth
        Dim H As Double = _TargetCanvas.ActualHeight
        If W <= 0 OrElse H <= 0 Then Return

        _Tick += 1
        If _WeatherCycleEnabled Then
            _CycleTick += 1
            Dim CycleFrames As Integer = If(_IsPreview, 300, 540) '预览约 10 秒 / 主窗口约 18 秒更替
            If _CycleTick >= CycleFrames Then
                NextWeather()
                Return
            End If
        End If
        '页面切换动画进行期间隔帧刷新粒子，确保主动画帧预算充足
        If ModAnimation.AniHasActive AndAlso (CInt(_Tick) Mod 2 = 0) Then Return

        For Each P In _Particles
            If P.IsGroundSplash Then
                Dim Wave = (Math.Sin(_Tick * P.DriftFreq + P.Phase) + 1.0) * 0.5
                P.Elem.Opacity = Wave * P.BaseOpacity
                If Wave < 0.05 Then
                    P.X = _Rng.NextDouble() * W
                    P.Y = Math.Max(8, H - 6 - _Rng.NextDouble() * 14)
                    P.Translate.X = P.X
                    P.Translate.Y = P.Y
                End If
                Continue For
            End If

            P.X += P.SpeedX
            P.Y += P.SpeedY
            If P.DriftAmp > 0 Then
                P.X += Math.Sin(_Tick * P.DriftFreq + P.Phase) * P.DriftAmp
            End If

            If P.SpeedY > 0 AndAlso P.Y > H + 24 Then
                P.Y = -20
                P.X = (P.X + W * 0.37) Mod W
            ElseIf P.SpeedY < 0 AndAlso P.Y < -24 Then
                P.Y = H + 20
                P.X = (P.X + W * 0.29) Mod W
            End If
            If P.X < -24 Then
                P.X = W + 18
            ElseIf P.X > W + 24 Then
                P.X = -18
            End If

            If _ActiveVisualMode = AtmosphereMode.Starfield OrElse _ActiveVisualMode = AtmosphereMode.Fireflies Then
                P.Elem.Opacity = Math.Max(0.12, P.BaseOpacity * (0.55 + 0.45 * Math.Sin(_Tick * P.DriftFreq + P.Phase)))
            End If

            P.Translate.X = P.X
            P.Translate.Y = P.Y
            If P.Rotate IsNot Nothing Then
                P.Angle = (P.Angle + P.SpinSpeed) Mod 360.0
                P.Rotate.Angle = P.Angle
            End If
        Next
    End Sub

    Private Shared Function FreezeBrush(C As Color) As SolidColorBrush
        Dim B As New SolidColorBrush(C)
        B.Freeze()
        Return B
    End Function

    Private Shared Function FreezeGeo(G As Geometry) As Geometry
        If G IsNot Nothing AndAlso G.CanFreeze Then G.Freeze()
        Return G
    End Function
End Class

''' <summary>
''' 轻量化交互与通知音效辅助模块。
''' </summary>
Public Module UiSoundHelper
    Public Sub PlayNotifySound(Optional ForcePreview As Boolean = False)
        Try
            If Not ForcePreview AndAlso Not Settings.Get(Of Boolean)("UiSoundEnabled") Then Return
            Dim CustomPath = If(Settings.Get(Of String)("UiSoundCustomWav"), "").Trim()
            If Not String.IsNullOrEmpty(CustomPath) AndAlso File.Exists(CustomPath) AndAlso
               CustomPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) Then
                Using Player As New SoundPlayer(CustomPath)
                    Player.Play()
                End Using
            Else
                SystemSounds.Asterisk.Play()
            End If
        Catch
        End Try
    End Sub
End Module
