Imports System.Net.Http
Imports System.Security.Cryptography
Imports System.Text
Imports System.Windows.Documents
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports Newtonsoft.Json.Linq

Public Class PageToolsMcCalc
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False
    Private IsUpdatingCoords As Boolean = False
    Private IsUpdatingStorage As Boolean = False
    Private LastOnlineUuid As String = ""
    Private LastSkinUrl As String = ""

    Private ReadOnly McColors As (Code As Char, Hex As String, Name As String)() = {
        ("0"c, "#000000", "黑"), ("1"c, "#0000AA", "深蓝"), ("2"c, "#00AA00", "深绿"), ("3"c, "#00AAAA", "湖蓝"),
        ("4"c, "#AA0000", "深红"), ("5"c, "#AA00AA", "深紫"), ("6"c, "#FFAA00", "金色"), ("7"c, "#AAAAAA", "灰"),
        ("8"c, "#555555", "深灰"), ("9"c, "#5555FF", "亮蓝"), ("a"c, "#55FF55", "亮绿"), ("b"c, "#55FFFF", "天蓝"),
        ("c"c, "#FF5555", "亮红"), ("d"c, "#FF55FF", "粉紫"), ("e"c, "#FFFF55", "亮黄"), ("f"c, "#FFFFFF", "白"),
        ("l"c, "#CCCCCC", "粗"), ("o"c, "#CCCCCC", "斜"), ("n"c, "#CCCCCC", "线"), ("r"c, "#CCCCCC", "清")
    }

    Private Sub PageToolsMcCalc_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        EnsureInitialized()
    End Sub

    Public Sub EnsureInitialized()
        If IsFirstLoaded Then Return
        IsFirstLoaded = True
        InitColorPaletteButtons()
        UpdateDistanceResult(False)
        UpdateBlockBreakdown()
        RenderCircleGrid()
        UpdateMotdPreview()
        UpdateOfflineUuid()
    End Sub

    Public Function DetachCardBody(Key As String) As FrameworkElement
        EnsureInitialized()
        Dim Body As FrameworkElement = Nothing
        Select Case If(Key, "").Trim().ToLowerInvariant()
            Case "coord" : Body = PanCoordBody
            Case "distance" : Body = PanDistanceBody
            Case "storage" : Body = PanStorageBody
            Case "circle" : Body = PanCircleBody
            Case "motd" : Body = PanMotdBody
            Case "uuid" : Body = PanUuidBody
        End Select
        If Body IsNot Nothing Then
            Dim OldParent = TryCast(Body.Parent, System.Windows.Controls.Panel)
            If OldParent IsNot Nothing Then OldParent.Children.Remove(Body)
        End If
        Return Body
    End Function

    Public Sub Refresh() Implements IRefreshable.Refresh
        RenderCircleGrid()
        UpdateMotdPreview()
        UpdateOfflineUuid()
    End Sub

#Region "1. 坐标与建材换算"

    Private Sub ConvertOverToNether() Handles BtnOverToNether.Click
        If IsUpdatingCoords Then Return
        Dim Ox As Double, Oz As Double
        If Not Double.TryParse(TextOverX.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Ox) OrElse
           Not Double.TryParse(TextOverZ.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Oz) OrElse
           Double.IsNaN(Ox) OrElse Double.IsInfinity(Ox) OrElse Double.IsNaN(Oz) OrElse Double.IsInfinity(Oz) Then
            Hint("请输入有效的数字坐标！", HintType.Red)
            Return
        End If
        If Math.Abs(Ox) > 1000000000000.0 OrElse Math.Abs(Oz) > 1000000000000.0 Then
            Hint("坐标数值过大（建议在 ±10^12 范围内）！", HintType.Red)
            Return
        End If
        IsUpdatingCoords = True
        TextNetherX.Text = Math.Round(Ox / 8.0, 1).ToString()
        TextNetherZ.Text = Math.Round(Oz / 8.0, 1).ToString()
        IsUpdatingCoords = False
        UpdateChunkInfo(CLng(Math.Floor(Ox)), CLng(Math.Floor(Oz)))
    End Sub

    Private Sub ConvertNetherToOver() Handles BtnNetherToOver.Click
        If IsUpdatingCoords Then Return
        Dim Nx As Double, Nz As Double
        If Not Double.TryParse(TextNetherX.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Nx) OrElse
           Not Double.TryParse(TextNetherZ.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Nz) OrElse
           Double.IsNaN(Nx) OrElse Double.IsInfinity(Nx) OrElse Double.IsNaN(Nz) OrElse Double.IsInfinity(Nz) Then
            Hint("请输入有效的数字坐标！", HintType.Red)
            Return
        End If
        If Math.Abs(Nx) > 100000000000.0 OrElse Math.Abs(Nz) > 100000000000.0 Then
            Hint("下界坐标数值过大（换算后超出范围）！", HintType.Red)
            Return
        End If
        Dim Ox = Math.Round(Nx * 8.0, 1)
        Dim Oz = Math.Round(Nz * 8.0, 1)
        IsUpdatingCoords = True
        TextOverX.Text = Ox.ToString()
        TextOverZ.Text = Oz.ToString()
        IsUpdatingCoords = False
        UpdateChunkInfo(CLng(Math.Floor(Ox)), CLng(Math.Floor(Oz)))
    End Sub

    Private Sub UpdateChunkInfo(BlockX As Long, BlockZ As Long)
        Dim ChunkX = BlockX >> 4
        Dim ChunkZ = BlockZ >> 4
        Dim RegionX = BlockX >> 9
        Dim RegionZ = BlockZ >> 9
        LabCoordInfo.Text = $"区块：({ChunkX}, {ChunkZ})  |  区域文件：r.{RegionX}.{RegionZ}.mca  |  提示：在主世界与下界按此比例建门可精准对齐"
    End Sub

    Private Sub BtnCalcDistance_Click() Handles BtnCalcDistance.Click
        UpdateDistanceResult(True)
    End Sub

    Private Sub DistInputs_TextChanged() Handles TextDistX1.TextChanged, TextDistY1.TextChanged, TextDistZ1.TextChanged, TextDistX2.TextChanged, TextDistY2.TextChanged, TextDistZ2.TextChanged
        If IsFirstLoaded Then UpdateDistanceResult(False)
    End Sub

    Private Sub UpdateDistanceResult(ShowErrorHint As Boolean)
        Dim X1 As Double, Y1 As Double, Z1 As Double
        Dim X2 As Double, Y2 As Double, Z2 As Double
        If Not Double.TryParse(TextDistX1.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, X1) OrElse
           Not Double.TryParse(TextDistY1.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Y1) OrElse
           Not Double.TryParse(TextDistZ1.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Z1) OrElse
           Not Double.TryParse(TextDistX2.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, X2) OrElse
           Not Double.TryParse(TextDistY2.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Y2) OrElse
           Not Double.TryParse(TextDistZ2.Text.Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Z2) Then
            LabDistanceResult.Text = "请输入有效的起点与终点数字坐标。"
            If ShowErrorHint Then Hint("请输入有效的起点与终点数字坐标！", HintType.Red)
            Return
        End If
        Dim M = ComputeDistanceMetrics(X1, Y1, Z1, X2, Y2, Z2)
        If Double.IsNaN(M.Dist3D) OrElse Double.IsInfinity(M.Dist3D) Then
            LabDistanceResult.Text = "坐标差值过大，无法计算距离。"
            If ShowErrorHint Then Hint("坐标差值过大，无法计算距离！", HintType.Red)
            Return
        End If
        LabDistanceResult.Text = $"水平距离：{M.Dist2D:F2} 格  |  3D 直线：{M.Dist3D:F2} 格  |  曼哈顿：{M.Manhattan2D:F1} 格  |  差值 (ΔX/ΔY/ΔZ)：{M.Dx:+#.##;-#.##;0} / {M.Dy:+#.##;-#.##;0} / {M.Dz:+#.##;-#.##;0}  |  等效下界距离：{M.Nether2D:F2} 格"
    End Sub

    Public Shared Function ComputeDistanceMetrics(X1 As Double, Y1 As Double, Z1 As Double, X2 As Double, Y2 As Double, Z2 As Double) As (Dist2D As Double, Dist3D As Double, Manhattan2D As Double, Nether2D As Double, Dx As Double, Dy As Double, Dz As Double)
        Dim Dx = X2 - X1
        Dim Dy = Y2 - Y1
        Dim Dz = Z2 - Z1
        Dim Dist2D = Math.Sqrt(Dx * Dx + Dz * Dz)
        Dim Dist3D = Math.Sqrt(Dx * Dx + Dy * Dy + Dz * Dz)
        Dim Manhattan2D = Math.Abs(Dx) + Math.Abs(Dz)
        Dim Nether2D = Dist2D / 8.0
        Return (Dist2D, Dist3D, Manhattan2D, Nether2D, Dx, Dy, Dz)
    End Function

    Public Const BlocksPerStack As Long = 64L
    Public Const ShulkerSlots As Long = 27L
    Public Const DoubleChestSlots As Long = 54L
    Public Const BlocksPerShulker As Long = ShulkerSlots * BlocksPerStack '1728
    Public Const BlocksPerChestBox As Long = DoubleChestSlots * BlocksPerShulker '93312（1 大箱子装满 54 潜影盒）
    Public Const BlocksPerPlainDoubleChest As Long = DoubleChestSlots * BlocksPerStack '3456

    Public Shared Function DecomposeStorageBlocks(Total As Long) As (Boxes As Long, Shulkers As Long, Stacks As Long, Singles As Long)
        If Total < 0 Then Throw New ArgumentOutOfRangeException(NameOf(Total), "方块数量不能为负数")
        Dim Boxes = Total \ BlocksPerChestBox
        Dim AfterBoxes = Total Mod BlocksPerChestBox
        Dim Shulkers = AfterBoxes \ BlocksPerShulker
        Dim AfterShulkers = AfterBoxes Mod BlocksPerShulker
        Dim Stacks = AfterShulkers \ BlocksPerStack
        Dim RemBlocks = AfterShulkers Mod BlocksPerStack
        Return (Boxes, Shulkers, Stacks, RemBlocks)
    End Function

    Public Shared Function ComposeStorageBlocks(Boxes As Long, Shulkers As Long, Stacks As Long, Singles As Long) As Long
        If Boxes < 0 OrElse Shulkers < 0 OrElse Stacks < 0 OrElse Singles < 0 Then
            Throw New ArgumentOutOfRangeException("Storage units must be non-negative")
        End If
        If Boxes > (Long.MaxValue \ BlocksPerChestBox) - 1000L OrElse
           Shulkers > (Long.MaxValue \ BlocksPerShulker) - 1000L OrElse
           Stacks > (Long.MaxValue \ BlocksPerStack) - 1000L Then
            Throw New OverflowException("输入数值超出整数上限")
        End If
        Return Boxes * BlocksPerChestBox + Shulkers * BlocksPerShulker + Stacks * BlocksPerStack + Singles
    End Function

    Private Sub TextTotalBlocks_TextChanged() Handles TextTotalBlocks.TextChanged
        If IsFirstLoaded AndAlso Not IsUpdatingStorage Then UpdateBlockBreakdown()
    End Sub

    Private Sub StorageUnits_TextChanged() Handles TextBoxChestBoxes.TextChanged, TextBoxShulkers.TextChanged, TextBoxStacks.TextChanged, TextBoxSingles.TextChanged
        If IsFirstLoaded AndAlso Not IsUpdatingStorage Then UpdateTotalFromStorage(False, False)
    End Sub

    Private Sub BtnStorageToBlocks_Click() Handles BtnStorageToBlocks.Click
        UpdateTotalFromStorage(True, True)
    End Sub

    Private Sub UpdateStorageLabels(Total As Long)
        Dim Parts = DecomposeStorageBlocks(Total)
        LabBlocksBreakdown.Text = $"= {Parts.Boxes} 箱盒  {Parts.Shulkers} 潜影盒  {Parts.Stacks} 组  {Parts.Singles} 个"
        Dim TotalShulkers = Total / CDbl(BlocksPerShulker)
        Dim TotalPlainChests = Total / CDbl(BlocksPerPlainDoubleChest)
        Dim TotalStacks = Total / CDbl(BlocksPerStack)
        LabStorageSummary.Text = $"合计：约 {TotalShulkers:F2} 潜影盒（{TotalStacks:F1} 组），若改用普通大箱直接存放约 {TotalPlainChests:F2} 个大箱  |  换算基准：1 箱盒 = 54 潜影盒 = 93,312 个方块"
    End Sub

    Private Sub UpdateBlockBreakdown()
        Dim Total As Long = 0
        If Not Long.TryParse(TextTotalBlocks.Text.Trim(), Total) OrElse Total < 0 Then
            LabBlocksBreakdown.Text = "请输入非负整数"
            LabStorageSummary.Text = "换算基准：1 箱盒 = 54 潜影盒 = 93,312 个方块（每潜影盒 27 组，每组 64 个）"
            Return
        End If
        Dim Parts = DecomposeStorageBlocks(Total)

        UpdateStorageLabels(Total)
        IsUpdatingStorage = True
        Try
            TextBoxChestBoxes.Text = Parts.Boxes.ToString()
            TextBoxShulkers.Text = Parts.Shulkers.ToString()
            TextBoxStacks.Text = Parts.Stacks.ToString()
            TextBoxSingles.Text = Parts.Singles.ToString()
        Finally
            IsUpdatingStorage = False
        End Try
    End Sub

    Private Function ParseNonNegativeOrZero(Raw As String, ByRef Value As Long) As Boolean
        Dim Trimmed = If(Raw, "").Trim()
        If String.IsNullOrEmpty(Trimmed) Then
            Value = 0
            Return True
        End If
        Return Long.TryParse(Trimmed, Value) AndAlso Value >= 0
    End Function

    Private Sub UpdateTotalFromStorage(NormalizeUnits As Boolean, ShowErrorHint As Boolean)
        Dim Boxes As Long, Shulkers As Long, Stacks As Long, Singles As Long
        If Not ParseNonNegativeOrZero(TextBoxChestBoxes.Text, Boxes) OrElse
           Not ParseNonNegativeOrZero(TextBoxShulkers.Text, Shulkers) OrElse
           Not ParseNonNegativeOrZero(TextBoxStacks.Text, Stacks) OrElse
           Not ParseNonNegativeOrZero(TextBoxSingles.Text, Singles) Then
            LabBlocksBreakdown.Text = "请输入非负整数"
            If ShowErrorHint Then Hint("箱盒、潜影盒、组、个均需输入非负整数！", HintType.Red)
            Return
        End If
        Dim Total As Long = 0
        Try
            Total = ComposeStorageBlocks(Boxes, Shulkers, Stacks, Singles)
        Catch ex As OverflowException
            LabBlocksBreakdown.Text = "数值超出范围"
            If ShowErrorHint Then Hint("输入数值过大，超出整数上限！", HintType.Red)
            Return
        End Try

        IsUpdatingStorage = True
        Try
            TextTotalBlocks.Text = Total.ToString()
        Finally
            IsUpdatingStorage = False
        End Try
        If NormalizeUnits Then
            UpdateBlockBreakdown()
        Else
            UpdateStorageLabels(Total)
        End If
    End Sub

#End Region

#Region "2. 圆/椭圆像素生成"

    Private Sub BtnRenderCircle_Click() Handles BtnRenderCircle.Click
        RenderCircleGrid()
    End Sub

    Private Sub RenderCircleGrid()
        Dim Rx As Integer = 12, Rz As Integer = 12
        If Not Integer.TryParse(TextCircleRx.Text.Trim(), Rx) Then Rx = 12
        If Not Integer.TryParse(TextCircleRz.Text.Trim(), Rz) Then Rz = 12
        Rx = Math.Max(2, Math.Min(64, Rx))
        Rz = Math.Max(2, Math.Min(64, Rz))
        Dim Filled = CheckCircleFilled.Checked

        Dim W = Rx * 2 + 1
        Dim H = Rz * 2 + 1
        Dim Matrix(W - 1, H - 1) As Boolean
        Dim BlockCount As Integer = 0

        Dim IsInside =
        Function(px As Integer, pz As Integer) As Boolean
            Dim dx = (px - Rx) / CDbl(Rx + 0.35)
            Dim dz = (pz - Rz) / CDbl(Rz + 0.35)
            Return dx * dx + dz * dz <= 1.0
        End Function

        For z As Integer = 0 To H - 1
            For x As Integer = 0 To W - 1
                If Not IsInside(x, z) Then Continue For
                If Filled Then
                    Matrix(x, z) = True
                    BlockCount += 1
                Else
                    Dim Edge = Not IsInside(x + 1, z) OrElse Not IsInside(x - 1, z) OrElse Not IsInside(x, z + 1) OrElse Not IsInside(x, z - 1)
                    If Edge Then
                        Matrix(x, z) = True
                        BlockCount += 1
                    End If
                End If
            Next
        Next

        Const Scale As Integer = 6
        Dim ImgW = W * Scale
        Dim ImgH = H * Scale
        Dim Wb As New WriteableBitmap(ImgW, ImgH, 96, 96, PixelFormats.Bgra32, Nothing)
        Dim Pixels(ImgW * ImgH * 4 - 1) As Byte
        For z As Integer = 0 To H - 1
            For x As Integer = 0 To W - 1
                Dim OnBlock = Matrix(x, z)
                Dim IsCenter = (x = Rx AndAlso z = Rz)
                Dim Cr As Byte = If(IsCenter, CByte(239), If(OnBlock, CByte(56), CByte(28)))
                Dim Cg As Byte = If(IsCenter, CByte(68), If(OnBlock, CByte(189), CByte(32)))
                Dim Cb As Byte = If(IsCenter, CByte(68), If(OnBlock, CByte(248), CByte(42)))
                For sy As Integer = 0 To Scale - 1
                    For sx As Integer = 0 To Scale - 1
                        Dim GridLine = (sx = 0 OrElse sy = 0)
                        Dim Off = ((z * Scale + sy) * ImgW + (x * Scale + sx)) * 4
                        Pixels(Off + 0) = If(GridLine, CByte(16), Cb)
                        Pixels(Off + 1) = If(GridLine, CByte(18), Cg)
                        Pixels(Off + 2) = If(GridLine, CByte(24), Cr)
                        Pixels(Off + 3) = 255
                    Next
                Next
            Next
        Next
        Wb.WritePixels(New Int32Rect(0, 0, ImgW, ImgH), Pixels, ImgW * 4, 0)
        Wb.Freeze()
        ImgCirclePreview.Source = Wb
        LabCircleStats.Text = $"网格尺寸 {W} × {H}，共需 {BlockCount} 块（约 {BlockCount \ 64} 组 {BlockCount Mod 64} 个）"
    End Sub

#End Region

#Region "3. 彩色文字 / MOTD / 渐变"

    Private Sub InitColorPaletteButtons()
        PanColorButtons.Children.Clear()
        For Each Entry In McColors
            Dim LocalCode = Entry.Code
            Dim Btn As New MyButton With {
                .Text = $"§{LocalCode} {Entry.Name}",
                .Height = 24,
                .Padding = New Thickness(7, 0, 7, 0),
                .Margin = New Thickness(0, 0, 5, 5)
            }
            AddHandler Btn.Click,
            Sub()
                Dim Caret = TextStyledInput.CaretIndex
                Dim CurText = If(TextStyledInput.Text, "")
                TextStyledInput.Text = CurText.Insert(Math.Min(Caret, CurText.Length), "§" & LocalCode)
                TextStyledInput.Focus()
                TextStyledInput.CaretIndex = Math.Min(Caret + 2, TextStyledInput.Text.Length)
            End Sub
            PanColorButtons.Children.Add(Btn)
        Next
    End Sub

    Private Function ParseHexColor(Hex As String, Fallback As Color) As Color
        Try
            Dim Clean = If(Hex, "").Trim().TrimStart("#"c)
            If Clean.Length <> 6 Then Return Fallback
            Return Color.FromRgb(Convert.ToByte(Clean.Substring(0, 2), 16), Convert.ToByte(Clean.Substring(2, 2), 16), Convert.ToByte(Clean.Substring(4, 2), 16))
        Catch
            Return Fallback
        End Try
    End Function

    Private Sub OnMotdInputsChanged() Handles TextStyledInput.TextChanged, TextGradStart.TextChanged, TextGradEnd.TextChanged
        If IsFirstLoaded Then UpdateMotdPreview()
    End Sub

    Private Sub CheckUseGradient_Change() Handles CheckUseGradient.Change
        If IsFirstLoaded Then UpdateMotdPreview()
    End Sub

    Private Sub UpdateMotdPreview()
        LabMotdPreview.Inlines.Clear()
        Dim Raw = If(TextStyledInput.Text, "")
        If CheckUseGradient.Checked Then
            Dim Plain = Text.RegularExpressions.Regex.Replace(Raw, "§[0-9a-fA-FlonmrLONMR]", "")
            If Plain.Length = 0 Then Return
            Dim C1 = ParseHexColor(TextGradStart.Text, Color.FromRgb(56, 189, 248))
            Dim C2 = ParseHexColor(TextGradEnd.Text, Color.FromRgb(168, 85, 247))
            For i As Integer = 0 To Plain.Length - 1
                Dim T = If(Plain.Length = 1, 0.0, i / CDbl(Plain.Length - 1))
                Dim R = CByte(Math.Round(C1.R + (C2.R - C1.R) * T))
                Dim G = CByte(Math.Round(C1.G + (C2.G - C1.G) * T))
                Dim B = CByte(Math.Round(C1.B + (C2.B - C1.B) * T))
                LabMotdPreview.Inlines.Add(New Run(Plain(i).ToString()) With {.Foreground = New SolidColorBrush(Color.FromRgb(R, G, B)), .FontWeight = FontWeights.SemiBold})
            Next
            Return
        End If

        Dim CurColor As Color = Colors.White
        Dim IsBold As Boolean = False
        Dim IsItalic As Boolean = False
        Dim IsUnderline As Boolean = False
        Dim Sb As New StringBuilder()
        Dim FlushRun =
        Sub()
            If Sb.Length = 0 Then Return
            Dim R As New Run(Sb.ToString()) With {
                .Foreground = New SolidColorBrush(CurColor),
                .FontWeight = If(IsBold, FontWeights.Bold, FontWeights.Normal),
                .FontStyle = If(IsItalic, FontStyles.Italic, FontStyles.Normal)
            }
            If IsUnderline Then R.TextDecorations = TextDecorations.Underline
            LabMotdPreview.Inlines.Add(R)
            Sb.Clear()
        End Sub

        Dim idx As Integer = 0
        While idx < Raw.Length
            If Raw(idx) = "§"c AndAlso idx + 1 < Raw.Length Then
                Dim Code = Char.ToLowerInvariant(Raw(idx + 1))
                FlushRun()
                Select Case Code
                    Case "l"c : IsBold = True
                    Case "o"c : IsItalic = True
                    Case "n"c : IsUnderline = True
                    Case "r"c : CurColor = Colors.White : IsBold = False : IsItalic = False : IsUnderline = False
                    Case Else
                        Dim Match = McColors.FirstOrDefault(Function(c) c.Code = Code)
                        If Match.Hex IsNot Nothing Then
                            CurColor = CType(ColorConverter.ConvertFromString(Match.Hex), Color)
                            IsBold = False : IsItalic = False : IsUnderline = False
                        End If
                End Select
                idx += 2
            Else
                Sb.Append(Raw(idx))
                idx += 1
            End If
        End While
        FlushRun()
    End Sub

    Private Sub BtnCopyLegacy_Click() Handles BtnCopyLegacy.Click
        ClipboardSet(If(TextStyledInput.Text, ""), False)
        Hint("已复制 § 格式化文本（可直接粘贴至 server.properties 的 motd）！", HintType.Green)
    End Sub

    Private Sub BtnCopyTellraw_Click() Handles BtnCopyTellraw.Click
        Dim Raw = If(TextStyledInput.Text, "")
        Dim Parts As New JArray
        If CheckUseGradient.Checked Then
            Dim Plain = Text.RegularExpressions.Regex.Replace(Raw, "§[0-9a-fA-FlonmrLONMR]", "")
            Dim C1 = ParseHexColor(TextGradStart.Text, Color.FromRgb(56, 189, 248))
            Dim C2 = ParseHexColor(TextGradEnd.Text, Color.FromRgb(168, 85, 247))
            For i As Integer = 0 To Plain.Length - 1
                Dim T = If(Plain.Length = 1, 0.0, i / CDbl(Plain.Length - 1))
                Dim Hex = $"#{CByte(C1.R + (C2.R - C1.R) * T):X2}{CByte(C1.G + (C2.G - C1.G) * T):X2}{CByte(C1.B + (C2.B - C1.B) * T):X2}"
                Parts.Add(New JObject From {{"text", Plain(i).ToString()}, {"color", Hex}})
            Next
        Else
            Parts.Add(New JObject From {{"text", Raw}})
        End If
        ClipboardSet("/tellraw @a " & Parts.ToString(Newtonsoft.Json.Formatting.None), False)
        Hint("已复制 /tellraw JSON 指令到剪贴板！", HintType.Green)
    End Sub

    Private Sub BtnCopyMiniMsg_Click() Handles BtnCopyMiniMsg.Click
        Dim Raw = If(TextStyledInput.Text, "")
        If CheckUseGradient.Checked Then
            Dim Plain = Text.RegularExpressions.Regex.Replace(Raw, "§[0-9a-fA-FlonmrLONMR]", "")
            Dim S = TextGradStart.Text.Trim().TrimStart("#"c)
            Dim E = TextGradEnd.Text.Trim().TrimStart("#"c)
            ClipboardSet($"<gradient:#{S}:#{E}>{Plain}</gradient>", False)
        Else
            ClipboardSet(Raw.Replace("§", "&"), False)
        End If
        Hint("已复制 MiniMessage 格式文本！", HintType.Green)
    End Sub

#End Region

#Region "4. UUID 与玩家名查询"

    Private Function ComputeOfflineUuid(PlayerName As String) As String
        Using Md5Algo = MD5.Create()
            Dim Hash = Md5Algo.ComputeHash(Encoding.UTF8.GetBytes("OfflinePlayer:" & PlayerName))
            Hash(6) = CByte((Hash(6) And &HF) Or &H30) 'Version 3
            Hash(8) = CByte((Hash(8) And &H3F) Or &H80) 'Variant RFC4122
            Dim Hex = BitConverter.ToString(Hash).Replace("-", "").ToLowerInvariant()
            Return $"{Hex.Substring(0, 8)}-{Hex.Substring(8, 4)}-{Hex.Substring(12, 4)}-{Hex.Substring(16, 4)}-{Hex.Substring(20, 12)}"
        End Using
    End Function

    Private Sub TextPlayerName_TextChanged() Handles TextPlayerName.TextChanged
        If IsFirstLoaded Then UpdateOfflineUuid()
    End Sub

    Private Sub UpdateOfflineUuid()
        Dim Name = If(TextPlayerName.Text, "").Trim()
        If String.IsNullOrEmpty(Name) Then
            LabOfflineUuid.Text = "离线 UUIDv3：-"
            Return
        End If
        LabOfflineUuid.Text = $"离线 UUIDv3：{ComputeOfflineUuid(Name)}"
    End Sub

    Private Sub BtnCopyOfflineUuid_Click() Handles BtnCopyOfflineUuid.Click
        Dim Name = If(TextPlayerName.Text, "").Trim()
        If String.IsNullOrEmpty(Name) Then Return
        ClipboardSet(ComputeOfflineUuid(Name), False)
        Hint("已复制离线 UUID（标准连字符版）！", HintType.Green)
    End Sub

    Private Sub BtnCopyOfflineCompact_Click() Handles BtnCopyOfflineCompact.Click
        Dim Name = If(TextPlayerName.Text, "").Trim()
        If String.IsNullOrEmpty(Name) Then Return
        ClipboardSet(ComputeOfflineUuid(Name).Replace("-", ""), False)
        Hint("已复制离线 UUID（无连字符版）！", HintType.Green)
    End Sub

    Private Sub BtnQueryMojang_Click() Handles BtnQueryMojang.Click
        Dim Name = If(TextPlayerName.Text, "").Trim()
        If String.IsNullOrEmpty(Name) Then
            Hint("请输入要查询的玩家名称！", HintType.Red)
            Return
        End If
        BtnQueryMojang.IsEnabled = False
        LabMojangResult.Text = $"正在查询 Mojang 正版档案：{Name}…"
        BtnCopyOnlineUuid.Visibility = Visibility.Collapsed
        BtnOpenSkinUrl.Visibility = Visibility.Collapsed

        RunInNewThread(
        Sub()
            Try
                Dim ProfileRaw = NetRequestByClient($"https://api.mojang.com/users/profiles/minecraft/{Uri.EscapeDataString(Name)}", HttpMethod.Get, Timeout:=12000, Accept:="application/json")
                Dim ProfileJson = JObject.Parse(ProfileRaw)
                Dim RawId = ProfileJson("id").ToString()
                Dim FormalName = ProfileJson("name").ToString()
                Dim FormattedUuid = If(RawId.Length = 32, $"{RawId.Substring(0, 8)}-{RawId.Substring(8, 4)}-{RawId.Substring(12, 4)}-{RawId.Substring(16, 4)}-{RawId.Substring(20, 12)}", RawId)

                Dim SkinUrl As String = ""
                Dim CapeUrl As String = ""
                Try
                    Dim SessRaw = NetRequestByClient($"https://sessionserver.mojang.com/session/minecraft/profile/{RawId}", HttpMethod.Get, Timeout:=12000, Accept:="application/json")
                    Dim SessJson = JObject.Parse(SessRaw)
                    Dim TexProp = TryCast(SessJson("properties"), JArray)?.FirstOrDefault(Function(p) p("name")?.ToString() = "textures")
                    If TexProp IsNot Nothing Then
                        Dim B64 = TexProp("value").ToString()
                        Dim TexJson = JObject.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(B64)))
                        SkinUrl = If(TexJson("textures")?("SKIN")?("url")?.ToString(), "")
                        CapeUrl = If(TexJson("textures")?("CAPE")?("url")?.ToString(), "")
                    End If
                Catch
                End Try

                RunInUi(
                Sub()
                    BtnQueryMojang.IsEnabled = True
                    LastOnlineUuid = FormattedUuid
                    LastSkinUrl = SkinUrl
                    Dim Sb As New StringBuilder()
                    Sb.AppendLine($"正版名称：{FormalName}")
                    Sb.AppendLine($"正版 UUID：{FormattedUuid}")
                    If Not String.IsNullOrEmpty(SkinUrl) Then Sb.AppendLine($"皮肤链接：{SkinUrl}")
                    If Not String.IsNullOrEmpty(CapeUrl) Then Sb.AppendLine($"披风链接：{CapeUrl}")
                    LabMojangResult.Text = Sb.ToString().TrimEnd()
                    BtnCopyOnlineUuid.Visibility = Visibility.Visible
                    BtnOpenSkinUrl.Visibility = If(String.IsNullOrEmpty(SkinUrl), Visibility.Collapsed, Visibility.Visible)
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnQueryMojang.IsEnabled = True
                    LabMojangResult.Text = $"未找到正版账号或请求失败：{ex.Message}"
                End Sub)
            End Try
        End Sub, "Mojang UUID Lookup")
    End Sub

    Private Sub BtnCopyOnlineUuid_Click() Handles BtnCopyOnlineUuid.Click
        If String.IsNullOrEmpty(LastOnlineUuid) Then Return
        ClipboardSet(LastOnlineUuid, False)
        Hint("已复制正版 UUID！", HintType.Green)
    End Sub

    Private Sub BtnOpenSkinUrl_Click() Handles BtnOpenSkinUrl.Click
        Dim SkinUri As Uri = Nothing
        If Uri.TryCreate(LastSkinUrl, UriKind.Absolute, SkinUri) AndAlso
           (SkinUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) OrElse SkinUri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)) Then
            OpenWebsite(SkinUri.AbsoluteUri)
        End If
    End Sub

#End Region

End Class
