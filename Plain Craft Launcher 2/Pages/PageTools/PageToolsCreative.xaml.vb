Imports System.IO
Imports System.Windows.Media.Imaging

Public Class PageToolsCreative
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False
    Private IsSyncingSizePreset As Boolean = False
    Private CurrentMapArt As MapArtSchematicCore.MapArtResult = Nothing
    Private ReadOnly AudioTracks As New List(Of AudioResourcePackCore.AudioTrackMapping)

    Private Sub PageToolsCreative_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        EnsureInitialized()
    End Sub

    Public Sub EnsureInitialized()
        If IsFirstLoaded Then Return
        IsFirstLoaded = True
        RefreshFfmpegStatus()
        RefreshAudioTracksUi()
    End Sub

    Public Function DetachCardBody(Key As String) As FrameworkElement
        EnsureInitialized()
        Dim Body As FrameworkElement = Nothing
        Select Case If(Key, "").Trim().ToLowerInvariant()
            Case "mapart" : Body = PanMapArtBody
            Case "audiopack" : Body = PanAudioPackBody
        End Select
        If Body IsNot Nothing Then
            Dim OldParent = TryCast(Body.Parent, System.Windows.Controls.Panel)
            If OldParent IsNot Nothing Then OldParent.Children.Remove(Body)
        End If
        Return Body
    End Function

    Public Sub Refresh() Implements IRefreshable.Refresh
        RefreshFfmpegStatus()
    End Sub

#Region "1. 图片转地图画 / 像素画 / .litematic"

    Private Sub BtnPickMapImg_Click() Handles BtnPickMapImg.Click
        Dim Files = Dialogs.SelectFile("选择源图片文件", False, filter:={({"png", "jpg", "jpeg", "bmp", "webp"}, "图片文件")})
        Dim Picked = Files?.FirstOrDefault()
        If Not String.IsNullOrEmpty(Picked) Then
            TextMapImgPath.Text = Picked
        End If
    End Sub

    Private Sub ComboMapPreset_SelectionChanged() Handles ComboMapPreset.SelectionChanged
        If Not IsFirstLoaded OrElse IsSyncingSizePreset Then Return
        Dim Item = TryCast(ComboMapPreset.SelectedItem, MyComboBoxItem)
        Dim TagStr = If(Item?.Tag?.ToString(), "")
        Select Case TagStr
            Case "64x64" : TextMapWidth.Text = "64" : TextMapHeight.Text = "64"
            Case "128x128" : TextMapWidth.Text = "128" : TextMapHeight.Text = "128"
            Case "128x256" : TextMapWidth.Text = "128" : TextMapHeight.Text = "256"
            Case "256x256" : TextMapWidth.Text = "256" : TextMapHeight.Text = "256"
        End Select
    End Sub

    Private Sub BtnGenerateMapArt_Click() Handles BtnGenerateMapArt.Click
        Dim ImgPath = TextMapImgPath.Text.Trim()
        If String.IsNullOrWhiteSpace(ImgPath) OrElse Not File.Exists(ImgPath) Then
            Hint("请先选择有效的源图片文件！", HintType.Red)
            Return
        End If
        Dim W As Integer = 64, H As Integer = 64
        If Not Integer.TryParse(TextMapWidth.Text.Trim(), W) Then W = 64
        If Not Integer.TryParse(TextMapHeight.Text.Trim(), H) Then H = 64
        W = Math.Max(8, Math.Min(512, W))
        H = Math.Max(8, Math.Min(512, H))
        Dim SurvivalOnly = CheckSurvivalOnly.Checked
        Dim UseDither = CheckUseDither.Checked

        BtnGenerateMapArt.IsEnabled = False
        RunInNewThread(
        Sub()
            Try
                Dim Res = MapArtSchematicCore.ConvertImageToMapArt(ImgPath, W, H, SurvivalOnly, UseDither)
                Dim MatText = MapArtSchematicCore.FormatMaterialListText(Res)
                RunInUi(
                Sub()
                    BtnGenerateMapArt.IsEnabled = True
                    CurrentMapArt = Res
                    ImgMapPreview.Source = Res.PreviewBitmap
                    LabMaterialsPreview.Text = MatText
                    GridMapPreview.Visibility = Visibility.Visible
                    BtnExportLitematic.IsEnabled = True
                    BtnExportNbt.IsEnabled = True
                    BtnExportMaterials.IsEnabled = True
                    BtnSaveMapPng.IsEnabled = True
                    Hint($"已生成 {Res.Width}×{Res.Height} 地图画预览与材料统计！", HintType.Green)
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnGenerateMapArt.IsEnabled = True
                    Hint($"生成地图画失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "MapArt Generate")
    End Sub

    Private Function ResolveDefaultSchematicFolder() As String
        If McInstanceSelected IsNot Nothing Then
            Dim SchDir = Path.Combine(McInstanceSelected.PathIndie, "schematics")
            If Directory.Exists(SchDir) Then Return SchDir & "\"
        End If
        Return ""
    End Function

    Private Sub BtnExportLitematic_Click() Handles BtnExportLitematic.Click
        If CurrentMapArt Is Nothing Then Return
        Dim BaseName = Path.GetFileNameWithoutExtension(TextMapImgPath.Text.Trim())
        If String.IsNullOrWhiteSpace(BaseName) Then BaseName = "mapart"
        Dim OutPath = Dialogs.SaveFile("导出 Litematica 投影文件", $"{BaseName}.litematic", ResolveDefaultSchematicFolder(), {("litematic", "Litematica 投影文件")})
        If String.IsNullOrEmpty(OutPath) Then Return
        Try
            MapArtSchematicCore.ExportToLitematic(CurrentMapArt, OutPath, BaseName)
            Hint($"已成功导出投影文件：{Path.GetFileName(OutPath)}", HintType.Green)
            OpenExplorer(OutPath)
        Catch ex As Exception
            Hint($"导出 .litematic 失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    Private Sub BtnExportNbt_Click() Handles BtnExportNbt.Click
        If CurrentMapArt Is Nothing Then Return
        Dim BaseName = Path.GetFileNameWithoutExtension(TextMapImgPath.Text.Trim())
        If String.IsNullOrWhiteSpace(BaseName) Then BaseName = "mapart"
        Dim OutPath = Dialogs.SaveFile("导出 Minecraft 结构文件", $"{BaseName}.nbt", filter:={("nbt", "Minecraft 结构文件")})
        If String.IsNullOrEmpty(OutPath) Then Return
        Try
            MapArtSchematicCore.ExportToStructureNbt(CurrentMapArt, OutPath)
            Hint($"已导出 .nbt 结构文件：{Path.GetFileName(OutPath)}", HintType.Green)
        Catch ex As Exception
            Hint($"导出 .nbt 失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    Private Sub BtnExportMaterials_Click() Handles BtnExportMaterials.Click
        If CurrentMapArt Is Nothing Then Return
        ClipboardSet(MapArtSchematicCore.FormatMaterialListText(CurrentMapArt), False)
        Hint("已复制完整材料统计清单到剪贴板！", HintType.Green)
    End Sub

    Private Sub BtnSaveMapPng_Click() Handles BtnSaveMapPng.Click
        If CurrentMapArt Is Nothing OrElse CurrentMapArt.PreviewBitmap Is Nothing Then Return
        Dim BaseName = Path.GetFileNameWithoutExtension(TextMapImgPath.Text.Trim())
        If String.IsNullOrWhiteSpace(BaseName) Then BaseName = "mapart"
        Dim OutPath = Dialogs.SaveFile("保存像素预览图", $"{BaseName}_preview.png", filter:={("png", "PNG 图片")})
        If String.IsNullOrEmpty(OutPath) Then Return
        Try
            Dim Enc As New PngBitmapEncoder()
            Enc.Frames.Add(BitmapFrame.Create(CurrentMapArt.PreviewBitmap))
            Using Fs As New FileStream(OutPath, FileMode.Create, FileAccess.Write)
                Enc.Save(Fs)
            End Using
            Hint($"已保存像素预览图：{Path.GetFileName(OutPath)}", HintType.Green)
        Catch ex As Exception
            Hint($"保存 PNG 失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

#End Region

#Region "2. 自定义音频转唱片资源包"

    Private Sub RefreshFfmpegStatus()
        Dim Ff = AudioResourcePackCore.FindFfmpegPath()
        If String.IsNullOrEmpty(Ff) Then
            LabFfmpegStatus.Text = "未检测到 ffmpeg（仅 .ogg 文件可直接打包，如需转码 MP3/WAV/FLAC 请点右侧一键下载）"
            BtnDownloadFfmpeg.Visibility = Visibility.Visible
        Else
            LabFfmpegStatus.Text = $"已就绪 ffmpeg：{Ff}"
            BtnDownloadFfmpeg.Visibility = Visibility.Collapsed
        End If
    End Sub

    Private Sub BtnDownloadFfmpeg_Click() Handles BtnDownloadFfmpeg.Click
        BtnDownloadFfmpeg.IsEnabled = False
        AudioResourcePackCore.DownloadFfmpegAsync(
            OnStatus:=Sub(St) RunInUi(Sub() LabAudioBuildStatus.Text = St),
            OnDone:=
            Sub(Ok As Boolean, Msg As String)
                RunInUi(
                Sub()
                    BtnDownloadFfmpeg.IsEnabled = True
                    LabAudioBuildStatus.Text = Msg
                    RefreshFfmpegStatus()
                    Hint(Msg, If(Ok, HintType.Green, HintType.Red))
                End Sub)
            End Sub)
    End Sub

    Private Sub BtnAddAudioFile_Click() Handles BtnAddAudioFile.Click
        Dim Files = Dialogs.SelectFile("选择音频文件（支持多选）", True, filter:={({"ogg", "mp3", "wav", "flac", "m4a"}, "音频文件")})
        If Files Is Nothing OrElse Not Files.Any() Then Return
        Dim UsedDiscs = New HashSet(Of String)(AudioTracks.Select(Function(t) t.DiscKey), StringComparer.OrdinalIgnoreCase)
        For Each F In Files
            Dim NextDisc = AudioResourcePackCore.MusicDiscChoices.FirstOrDefault(Function(d) Not UsedDiscs.Contains(d.Key)).Key
            If String.IsNullOrEmpty(NextDisc) Then NextDisc = "pigstep"
            UsedDiscs.Add(NextDisc)
            AudioTracks.Add(New AudioResourcePackCore.AudioTrackMapping With {.SourceFilePath = F, .DiscKey = NextDisc})
        Next
        RefreshAudioTracksUi()
    End Sub

    Private Sub BtnClearAudioFiles_Click() Handles BtnClearAudioFiles.Click
        AudioTracks.Clear()
        RefreshAudioTracksUi()
    End Sub

    Private Sub RefreshAudioTracksUi()
        PanAudioTracks.Children.Clear()
        If Not AudioTracks.Any() Then
            PanAudioTracks.Children.Add(New MyHint With {
                .Theme = MyHint.Themes.Blue,
                .Text = "尚未添加音频文件，点击上方「+ 添加音轨文件」并指定要替换的游戏唱片。"
            })
            Return
        End If
        For Each Track In AudioTracks.ToList()
            Dim LocalTrack = Track
            Dim RowGrid As New Grid With {.Margin = New Thickness(0, 0, 0, 6)}
            RowGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
            RowGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(10)})
            RowGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(180)})
            RowGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(8)})
            RowGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

            Dim TbName As New TextBlock With {
                .Text = $"{Path.GetFileName(LocalTrack.SourceFilePath)} ({Path.GetExtension(LocalTrack.SourceFilePath).ToLowerInvariant()})",
                .VerticalAlignment = VerticalAlignment.Center,
                .TextTrimming = TextTrimming.CharacterEllipsis
            }
            Grid.SetColumn(TbName, 0)
            RowGrid.Children.Add(TbName)

            Dim ComboDisc As New MyComboBox With {.Height = 28}
            For Each D In AudioResourcePackCore.MusicDiscChoices
                Dim Ci As New MyComboBoxItem With {.Content = $"替换唱片：{D.Label}", .Tag = D.Key}
                ComboDisc.Items.Add(Ci)
                If D.Key.Equals(LocalTrack.DiscKey, StringComparison.OrdinalIgnoreCase) Then ComboDisc.SelectedItem = Ci
            Next
            AddHandler ComboDisc.SelectionChanged,
            Sub()
                Dim Sel = TryCast(ComboDisc.SelectedItem, MyComboBoxItem)
                If Sel?.Tag IsNot Nothing Then LocalTrack.DiscKey = CStr(Sel.Tag)
            End Sub
            Grid.SetColumn(ComboDisc, 2)
            RowGrid.Children.Add(ComboDisc)

            Dim BtnDel As New MyButton With {.Text = "移除", .Height = 28, .Padding = New Thickness(10, 0, 10, 0), .ColorType = MyButton.ColorState.Red}
            AddHandler BtnDel.Click,
            Sub()
                AudioTracks.Remove(LocalTrack)
                RefreshAudioTracksUi()
            End Sub
            Grid.SetColumn(BtnDel, 4)
            RowGrid.Children.Add(BtnDel)

            PanAudioTracks.Children.Add(RowGrid)
        Next
    End Sub

    Private Sub BtnBuildAudioPack_Click() Handles BtnBuildAudioPack.Click
        If Not AudioTracks.Any() Then
            Hint("请先添加至少一个音频文件！", HintType.Red)
            Return
        End If
        Dim PackName = TextAudioPackName.Text.Trim()
        If String.IsNullOrWhiteSpace(PackName) Then PackName = "CustomDiscs"
        Dim SafePackName = PackName
        For Each Ch In Path.GetInvalidFileNameChars()
            SafePackName = SafePackName.Replace(Ch, "_"c)
        Next
        Dim DefaultDir As String = ""
        If CheckInstallToInstance.Checked AndAlso McInstanceSelected IsNot Nothing Then
            DefaultDir = Path.Combine(McInstanceSelected.PathIndie, "resourcepacks") & "\"
            DirectoryUtils.Create(DefaultDir)
        End If
        Dim OutZip = Dialogs.SaveFile("保存自定义唱片资源包", $"{SafePackName}.zip", DefaultDir, {("zip", "资源包压缩文件 (*.zip)")})
        If String.IsNullOrEmpty(OutZip) Then Return

        Dim PackDesc = TextAudioPackDesc.Text.Trim()
        Dim TracksSnapshot = AudioTracks.ToList()
        BtnBuildAudioPack.IsEnabled = False
        LabAudioBuildStatus.Text = "正在打包自定义唱片资源包…"
        RunInNewThread(
        Sub()
            Try
                AudioResourcePackCore.BuildAudioResourcePack(TracksSnapshot, PackName, PackDesc, OutZip,
                    Sub(St) RunInUi(Sub() LabAudioBuildStatus.Text = St))
                RunInUi(
                Sub()
                    BtnBuildAudioPack.IsEnabled = True
                    LabAudioBuildStatus.Text = $"打包成功：{Path.GetFileName(OutZip)}"
                    Hint($"自定义唱片资源包已生成：{Path.GetFileName(OutZip)}", HintType.Green)
                    OpenExplorer(OutZip)
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnBuildAudioPack.IsEnabled = True
                    LabAudioBuildStatus.Text = $"打包失败：{ex.Message}"
                    Hint($"打包失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "Build Audio ResourcePack")
    End Sub

#End Region

    Private Sub BtnFindLitematica_Click() Handles BtnFindLitematica.Click
        ResourceLinkResolver.ResolveAndOpenUrl("https://modrinth.com/mod/litematica", Sub(Ok, Msg) Hint(Msg, If(Ok, HintType.Green, HintType.Red)))
    End Sub

End Class
