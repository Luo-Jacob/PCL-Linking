Public Class PageSetupUI

    Private Sub PageSetupUI_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        'PCL Linking：标题栏「默认」选项已移除，旧配置值 1 迁移为文本
        If Settings.Get(Of Integer)("UiLogoType") = 1 Then Settings.Set("UiLogoType", 2)
        '重复加载部分
        PanBack.ScrollToHome()
        LabFooterVersion.Text = $"{VersionDisplay} · 基于 PCL 2.14.0.0 开源版二次开发"
        ThemeCheckAll(True)
        BuildThemeCards()
        LoadFontFamilyChoices()
        EnsureAtmospherePreview()
        RefreshAtmospherePreview()

        AniControlEnabled += 1
        Refresh() '#4826
        AniControlEnabled -= 1

        '非重复加载部分
        Static Reloaded As Boolean = False
        If Reloaded Then Return
        Reloaded = True

        SliderLoad()

    End Sub
    Public Sub Refresh()
        Try
            SettingService.RefreshSettings(Me)
            BackgroundRefresh(False, False)

            '标题栏
            CheckLogoLeft.Visibility = If(RadioLogoType0.Checked, Visibility.Visible, Visibility.Collapsed)
            PanLogoText.Visibility = If(RadioLogoType2.Checked, Visibility.Visible, Visibility.Collapsed)
            PanLogoChange.Visibility = If(RadioLogoType3.Checked, Visibility.Visible, Visibility.Collapsed)

            '背景音乐
            MusicRefreshUI()

            '主页
            OnMainPageTypeChanged()
        Catch ex As NullReferenceException
            Logger.Error(ex, "个性化设置项存在异常，已被自动重置", LogBehavior.Alert)
            Reset()
        Catch ex As Exception
            Logger.Error(ex, "重载个性化设置时出错")
        End Try
    End Sub
    Public Sub Reset()
        Try
            SettingService.ResetSettings(Me)
            Settings.Set("UiFontFamily", "")
            Settings.Set("UiSoundCustomWav", "")
            If ComboUiFontFamily IsNot Nothing AndAlso ComboUiFontFamily.Items.Count > 0 Then
                ComboUiFontFamily.SelectedIndex = 0
            End If
            Logger.Info("已初始化个性化设置！")
            Hint("已初始化个性化设置", HintType.Green, False)
        Catch ex As Exception
            Logger.Error(ex, "初始化个性化设置失败", LogBehavior.Alert)
        End Try
        Refresh()
    End Sub

    '背景图片
    Private Sub BtnUIBgOpen_Click(sender As Object, e As EventArgs) Handles BtnBackgroundOpen.Click
        OpenExplorer(Paths.Base & "PCL Linking\Pictures\")
    End Sub
    Private Sub BtnBackgroundRefresh_Click(sender As Object, e As EventArgs) Handles BtnBackgroundRefresh.Click
        BackgroundRefresh(True, True)
    End Sub
    Public Sub BackgroundRefreshUI(Show As Boolean, Count As Integer)
        If IsNothing(PanBackgroundOpacity) Then Return
        If Show Then
            PanBackgroundOpacity.Visibility = Visibility.Visible
            PanBackgroundBlur.Visibility = Visibility.Visible
            PanBackgroundSuit.Visibility = Visibility.Visible
            BtnBackgroundClear.Visibility = Visibility.Visible
            CardBackground.Title = "背景图片（" & Count & " 张）"
        Else
            PanBackgroundOpacity.Visibility = Visibility.Collapsed
            PanBackgroundBlur.Visibility = Visibility.Collapsed
            PanBackgroundSuit.Visibility = Visibility.Collapsed
            BtnBackgroundClear.Visibility = Visibility.Collapsed
            CardBackground.Title = "背景图片"
        End If
        CardBackground.TriggerForceResize()
    End Sub
    Private Sub BtnBackgroundClear_Click(sender As Object, e As EventArgs) Handles BtnBackgroundClear.Click
        If MyMsgBox("即将删除背景图片文件夹中的所有文件。" & vbCrLf & "此操作不可撤销，是否确定？", "警告",, "取消", IsWarn:=True) = 1 Then
            DirectoryUtils.Delete(Paths.Base & "PCL Linking\Pictures")
            BackgroundRefresh(False, True)
            Hint("背景图片已清空！", HintType.Green)
        End If
    End Sub
    ''' <summary>
    ''' 刷新背景图片及设置页 UI。
    ''' </summary>
    ''' <param name="IsHint">是否显示刷新提示。</param>
    ''' <param name="Refresh">是否刷新图片显示。</param>
    Public Shared Sub BackgroundRefresh(IsHint As Boolean, Refresh As Boolean)
        Try

            '获取可用的图片文件
            DirectoryUtils.Create(Paths.Base & "PCL Linking\Pictures\")
            Dim Pic As New List(Of String)
            For Each File In DirectoryUtils.EnumerateFiles(Paths.Base & "PCL Linking\Pictures\", True)
                Dim Extension As String = PathUtils.GetExtension(File)
                If Extension <> "ini" AndAlso Extension <> "db" Then Pic.Add(File) '文件夹可能会被加入 .ini 和 thumbs.db
            Next
            '加载
            If Not Pic.Any() Then
                If Refresh Then
                    If FrmMain.ImgBack.Visibility = Visibility.Collapsed Then
                        If IsHint Then Hint("未检测到可用背景图片！", HintType.Red)
                    Else
                        FrmMain.ImgBack.Visibility = Visibility.Collapsed
                        If IsHint Then Hint("背景图片已清除！", HintType.Green)
                    End If
                End If
                If Not IsNothing(FrmSetupUI) Then FrmSetupUI.BackgroundRefreshUI(False, 0)
            Else
                If Refresh Then
                    Dim Address As String = RandomOne(Pic)
                    Try
                        Logger.Info($"加载背景图片：{Address}")
                        FrmMain.ImgBack.Background = New MyBitmap(Address)
                        FrmMain.ImgBack.Visibility = Visibility.Visible
                        FrmMain.UpdateBackgroundAndTitleBar()
                        If IsHint Then Hint("背景图片已刷新：" & PathUtils.GetLastPart(Address), HintType.Green, False)
                    Catch ex As Exception
                        If ex.Message.Contains("参数无效") Then
                            Logger.Error($"刷新背景图片失败，该图片文件可能并非标准格式。{vbCrLf}你可以尝试使用画图打开该文件并重新保存，这会让图片变为标准格式。{vbCrLf}文件：{Address}", LogBehavior.Alert)
                        Else
                            Logger.Error(ex, $"刷新背景图片失败（{Address}）", LogBehavior.Alert)
                        End If
                    End Try
                End If
                If Not IsNothing(FrmSetupUI) Then FrmSetupUI.BackgroundRefreshUI(True, Pic.Count)
            End If

        Catch ex As Exception
            Logger.Error(ex, "刷新背景图片时出现未知错误")
        End Try
    End Sub

    '顶部栏
    Private Sub BtnLogoChange_Click(sender As Object, e As EventArgs) Handles BtnLogoChange.Click
        Dim FileName As String = Dialogs.SelectFile("选择图片", False, filter:={({"png", "jpg", "jpeg", "gif", "webp"}, "常用图片文件")}).FirstOrDefault()
        If String.IsNullOrEmpty(FileName) Then Return
        Dim TargetPath As String = Paths.Base & "PCL Linking\Logo.png"
        Try
            '复制文件
            FileUtils.Copy(FileName, TargetPath)
            '设置当前显示
            FrmMain.ImageTitleLogo.Source = Nothing '防止因为 Source 属性前后的值相同而不更新 (#5628)
            FrmMain.ImageTitleLogo.Source = TargetPath
        Catch ex As Exception
            If ex.Message.Contains("参数无效") Then
                Logger.Error($"改变标题栏图片失败，该图片文件可能并非标准格式。{vbCrLf}你可以尝试使用画图打开该文件并重新保存，这会让图片变为标准格式。{vbCrLf}文件：{TargetPath}", LogBehavior.Alert)
            Else
                Logger.Error(ex, "设置标题栏图片失败", LogBehavior.Alert)
            End If
            FrmMain.ImageTitleLogo.Source = Nothing
        End Try
    End Sub
    Private Sub RadioLogoType3_Check(sender As Object, e As RouteEventArgs) Handles RadioLogoType3.PreviewCheck
        If Not (AniControlEnabled = 0 AndAlso e.RaiseByMouse) Then Return
Refresh:
        '已有图片则不再选择
        Dim TargetPath As String = Paths.Base & "PCL Linking\Logo.png"
        If FileUtils.Exists(TargetPath) Then
            Try
                FrmMain.ImageTitleLogo.Source = Nothing '防止因为 Source 属性前后的值相同而不更新 (#5628)
                FrmMain.ImageTitleLogo.Source = TargetPath
            Catch ex As Exception
                If ex.Message.Contains("参数无效") Then
                    Logger.Error($"改变标题栏图片失败，该图片文件可能并非标准格式。{vbCrLf}你可以尝试使用画图打开该文件并重新保存，这会让图片变为标准格式。{vbCrLf}文件：{TargetPath}", LogBehavior.Alert)
                Else
                    Logger.Error(ex, "调整标题栏图片失败", LogBehavior.Alert)
                End If
                FrmMain.ImageTitleLogo.Source = Nothing
                e.Handled = True
                Try
                    FileUtils.Delete(TargetPath)
                Catch exx As Exception
                    Logger.Error(exx, "清理错误的标题栏图片失败", LogBehavior.Alert)
                End Try
            End Try
            Return
        End If
        '没有图片则要求选择
        Dim FileName As String = Dialogs.SelectFile("选择图片", False, filter:={({"png", "jpeg", "jpg", "gif", "webp"}, "常用图片文件")}).FirstOrDefault()
        If String.IsNullOrEmpty(FileName) Then
            FrmMain.ImageTitleLogo.Source = Nothing
            e.Handled = True
        Else
            Try
                FileUtils.Copy(FileName, TargetPath)
                GoTo Refresh
            Catch ex As Exception
                Logger.Error(ex, "复制标题栏图片失败", LogBehavior.Alert)
            End Try
        End If
    End Sub
    Private Sub BtnLogoDelete_Click(sender As Object, e As EventArgs) Handles BtnLogoDelete.Click
        Try
            FileUtils.Delete(Paths.Base & "PCL Linking\Logo.png")
            RadioLogoType2.SetChecked(True, True)
            Hint("标题栏图片已清空！", HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "清空标题栏图片失败", LogBehavior.Alert)
        End Try
    End Sub

    '背景音乐
    Private Sub BtnMusicOpen_Click(sender As Object, e As EventArgs) Handles BtnMusicOpen.Click
        OpenExplorer(Paths.Base & "PCL Linking\Musics\")
    End Sub
    Private Sub BtnMusicRefresh_Click(sender As Object, e As EventArgs) Handles BtnMusicRefresh.Click
        MusicRefreshPlay(True)
    End Sub
    Public Sub MusicRefreshUI()
        If PanBackgroundOpacity Is Nothing Then Return
        If MusicAllList.Any Then
            PanMusicVolume.Visibility = Visibility.Visible
            PanMusicDetail.Visibility = Visibility.Visible
            BtnMusicClear.Visibility = Visibility.Visible
            CardMusic.Title = "背景音乐（" &
                DirectoryUtils.EnumerateFiles(Paths.Base & "PCL Linking\Musics\", True).Count(Function(f) Not {"ini", "jpg", "txt", "cfg", "lrc", "db", "png"}.Contains(PathUtils.GetExtension(f))) &
                " 首）"
        Else
            PanMusicVolume.Visibility = Visibility.Collapsed
            PanMusicDetail.Visibility = Visibility.Collapsed
            BtnMusicClear.Visibility = Visibility.Collapsed
            CardMusic.Title = "背景音乐"
        End If
        CardMusic.TriggerForceResize()
    End Sub
    Private Sub BtnMusicClear_Click(sender As Object, e As EventArgs) Handles BtnMusicClear.Click
        If MyMsgBox("即将删除背景音乐文件夹中的所有文件。" & vbCrLf & "此操作不可撤销，是否确定？", "警告",, "取消", IsWarn:=True) = 1 Then
            RunInThread(
            Sub()
                Hint("正在删除背景音乐……")
                '停止播放音乐
                MusicNAudio = Nothing
                MusicWaitingList = New List(Of String)
                MusicAllList = New List(Of String)
                Thread.Sleep(200)
                '删除文件
                Try
                    DirectoryUtils.Delete(Paths.Base & "PCL Linking\Musics")
                    Hint("背景音乐已删除！", HintType.Green)
                Catch ex As Exception
                    Logger.Error(ex, "删除背景音乐失败", LogBehavior.Alert)
                End Try
                Try
                    DirectoryUtils.Create(Paths.Base & "PCL Linking\Musics\")
                    RunInUi(Sub() MusicRefreshPlay(False))
                Catch ex As Exception
                    Logger.Error(ex, "重建背景音乐文件夹失败", LogBehavior.Alert)
                End Try
            End Sub)
        End If
    End Sub
    Private Sub CheckMusicStart_Change() Handles CheckMusicStart.Change
        If AniControlEnabled <> 0 Then Return
        If CheckMusicStart.Checked Then CheckMusicStop.Checked = False
    End Sub
    Private Sub CheckMusicStop_Change() Handles CheckMusicStop.Change
        If AniControlEnabled <> 0 Then Return
        If CheckMusicStop.Checked Then CheckMusicStart.Checked = False
    End Sub

    '主页
    Private Sub BtnCustomFile_Click(sender As Object, e As EventArgs) Handles BtnCustomFile.Click
        Try
            If FileUtils.Exists(Paths.Base & "PCL Linking\Custom.xaml") Then
                If MyMsgBox("当前已存在布局文件，继续生成教学文件将会覆盖现有布局文件！", "覆盖确认", "继续", "取消", IsWarn:=True) = 2 Then Return
            End If
            ExtractResources(Paths.Base & "PCL Linking\Custom.xaml", "Custom")
            Hint("教学文件已生成！", HintType.Green)
            OpenExplorer(Paths.Base & "PCL Linking\Custom.xaml")
        Catch ex As Exception
            Logger.Error(ex, "生成教学文件失败")
        End Try
    End Sub
    Private Sub BtnCustomRefresh_Click() Handles BtnCustomRefresh.Click
        FrmLaunchRight.ForceRefresh()
        Hint("已刷新主页！", HintType.Green)
    End Sub
    Private Sub BtnCustomTutorial_Click(sender As Object, e As EventArgs) Handles BtnCustomTutorial.Click
        MyMsgBox("1. 点击 生成教学文件 按钮，这会在 PCL Linking 文件夹下生成 Custom.xaml 布局文件。" & vbCrLf &
                 "2. 使用记事本等工具打开这个文件并进行修改，修改完记得保存。" & vbCrLf &
                 "3. 点击 刷新主页 按钮，查看主页现在长啥样了。" & vbCrLf &
                 vbCrLf &
                 "你可以在生成教学文件后直接刷新主页，对照着进行修改，更有助于理解。" & vbCrLf &
                 "直接将主页文件拖进 PCL Linking 窗口也可以快捷加载。", "主页自定义教程")
    End Sub
    Public Shared Sub OnMainPageTypeChanged()
        If FrmSetupUI Is Nothing Then Return
        Select Case CInt(Settings.Get(Of Integer)("UiCustomType"))
            Case 0 '默认仪表盘
                FrmSetupUI.PanCustomPreset.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomLocal.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomNet.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomServers.Visibility = Visibility.Visible
                FrmSetupUI.HintCustom.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustomWarn.Visibility = Visibility.Collapsed
                FrmSetupUI.RefreshHomeServersList()
            Case 5 '服务器展示
                FrmSetupUI.PanCustomPreset.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomLocal.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomNet.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomServers.Visibility = Visibility.Visible
                FrmSetupUI.HintCustom.Visibility = Visibility.Visible
                FrmSetupUI.HintCustomWarn.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustom.Text = "在「启动」页以服务器展示模式运行，实时探测下方添加的 Minecraft 服务器状态（IP / 延迟 / 版本 / 在线人数 / MOTD）。"
                CustomEventService.SetEventType(FrmSetupUI.HintCustom, CustomEvent.EventType.None)
                FrmSetupUI.RefreshHomeServersList()
            Case 4 '空白
                FrmSetupUI.PanCustomPreset.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomLocal.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomNet.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomServers.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustom.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustomWarn.Visibility = Visibility.Collapsed
            Case 1 '本地
                FrmSetupUI.PanCustomPreset.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomLocal.Visibility = Visibility.Visible
                FrmSetupUI.PanCustomNet.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomServers.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustom.Visibility = Visibility.Visible
                FrmSetupUI.HintCustomWarn.Visibility = If(Settings.Get(Of Boolean)("HintCustomWarn"), Visibility.Collapsed, Visibility.Visible)
                FrmSetupUI.HintCustom.Text = $"从 PCL Linking 文件夹下的 Custom.xaml 读取主页内容。{vbCrLf}你可以手动编辑该文件，向主页添加文本、图片、常用网站、快捷启动等功能。"
                CustomEventService.SetEventType(FrmSetupUI.HintCustom, CustomEvent.EventType.None)
            Case 2 '联网
                FrmSetupUI.PanCustomPreset.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomLocal.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomNet.Visibility = Visibility.Visible
                FrmSetupUI.PanCustomServers.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustom.Visibility = Visibility.Visible
                FrmSetupUI.HintCustomWarn.Visibility = If(Settings.Get(Of Boolean)("HintCustomWarn"), Visibility.Collapsed, Visibility.Visible)
                FrmSetupUI.HintCustom.Text = $"从指定网址联网获取主页内容。服主也可以用于动态更新服务器公告。{vbCrLf}如果你制作了稳定运行的联网主页，可以点击这条提示前往上游 PCL 仓库投稿！"
                CustomEventService.SetEventType(FrmSetupUI.HintCustom, CustomEvent.EventType.打开网页)
                CustomEventService.SetEventData(FrmSetupUI.HintCustom, "https://github.com/Meloong-Git/PCL/discussions/2528")
            Case 3 '预设
                FrmSetupUI.PanCustomPreset.Visibility = Visibility.Visible
                FrmSetupUI.PanCustomLocal.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomNet.Visibility = Visibility.Collapsed
                FrmSetupUI.PanCustomServers.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustom.Visibility = Visibility.Collapsed
                FrmSetupUI.HintCustomWarn.Visibility = Visibility.Collapsed
        End Select
        FrmSetupUI.CardCustom.TriggerForceResize()
        If FrmLaunchRight IsNot Nothing Then RunInUi(Sub() FrmLaunchRight.RefreshDashboardVisibility())
    End Sub

    Public Sub RefreshHomeServersList(Optional ProbeResults As Dictionary(Of String, SlpProbeEngine.ServerProbeResult) = Nothing)
        If PanHomeServersList Is Nothing Then Return
        PanHomeServersList.Children.Clear()
        Dim Servers = McServerPingCore.ParseServerConfigList(Settings.Get(Of String)("UiHomeServers"))
        If Not Servers.Any() Then
            Dim EmptyHomeSrvTb As New TextBlock With {
                .Text = LocalizationCore.TranslateText("暂未添加服务器，可在上方输入 IP/域名 后点击「添加服务器」。"),
                .FontSize = 12,
                .Margin = New Thickness(2, 2, 0, 2)
            }
            EmptyHomeSrvTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
            PanHomeServersList.Children.Add(EmptyHomeSrvTb)
            CardCustom.TriggerForceResize()
            Return
        End If
        For idx As Integer = 0 To Servers.Count - 1
            Dim LocalIdx = idx
            Dim S = Servers(idx)
            Dim DispTitle = If(String.IsNullOrWhiteSpace(S.Name), S.Address, $"{S.Name}  ({S.Address})")
            Dim ProbeText = "点击右侧「探测全部」检测延迟与人数"
            Dim LogoIcon = "pack://application:,,,/images/Blocks/CommandBlock.png"
            If ProbeResults IsNot Nothing AndAlso ProbeResults.ContainsKey(S.Address) Then
                Dim R = ProbeResults(S.Address)
                If R.Online Then
                    ProbeText = $"在线 · {R.LatencyMs} ms · {R.OnlinePlayers}/{R.MaxPlayers} 人 · {R.VersionName}" &
                                If(String.IsNullOrWhiteSpace(R.Motd), "", $" · {R.Motd}")
                    LogoIcon = "pack://application:,,,/images/Blocks/Grass.png"
                Else
                    ProbeText = $"离线 / 不可达：{R.ErrorMessage}"
                    LogoIcon = "pack://application:,,,/images/Blocks/RedstoneBlock.png"
                End If
            End If
            Dim Row As New MyListItem With {
                .Title = DispTitle,
                .Info = ProbeText,
                .Height = 42,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = LogoIcon
            }
            Dim BtnDel As New MyIconButton With {.ToolTip = "移除此服务器", .Logo = Logo.IconButtonDelete}
            AddHandler BtnDel.Click,
            Sub()
                Dim ListNow = McServerPingCore.ParseServerConfigList(Settings.Get(Of String)("UiHomeServers"))
                If LocalIdx >= 0 AndAlso LocalIdx < ListNow.Count Then
                    ListNow.RemoveAt(LocalIdx)
                    Settings.Set("UiHomeServers", McServerPingCore.SerializeServerConfigList(ListNow))
                    RefreshHomeServersList(ProbeResults)
                    If FrmLaunchRight IsNot Nothing Then FrmLaunchRight.RefreshDashboard(ForceProbeServers:=False)
                End If
            End Sub
            Row.Buttons = {BtnDel}
            PanHomeServersList.Children.Add(Row)
        Next
        CardCustom.TriggerForceResize()
    End Sub

    Private Sub BtnAddHomeServer_Click() Handles BtnAddHomeServer.Click
        Dim Addr = If(TextHomeServerAddr?.Text, "").Trim()
        Dim Host As String = "", Port As Integer = 25565
        If Not SlpProbeEngine.ParseHostAndPort(Addr, Host, Port) Then
            Hint("请输入有效的 Minecraft 服务器 IP 或域名（支持 host:port 格式）！", HintType.Red)
            Return
        End If
        Dim Name = If(TextHomeServerName?.Text, "").Trim()
        Dim ListNow = McServerPingCore.ParseServerConfigList(Settings.Get(Of String)("UiHomeServers"))
        ListNow.Add(New McServerPingCore.ServerConfigEntry With {.Name = Name, .Address = Addr})
        Settings.Set("UiHomeServers", McServerPingCore.SerializeServerConfigList(ListNow))
        TextHomeServerName.Text = ""
        TextHomeServerAddr.Text = ""
        RefreshHomeServersList()
        If FrmLaunchRight IsNot Nothing Then FrmLaunchRight.RefreshDashboard(ForceProbeServers:=True)
        Hint($"已添加主页服务器：{If(String.IsNullOrEmpty(Name), Addr, Name)}", HintType.Green)
    End Sub

    Private Sub BtnProbeHomeServers_Click() Handles BtnProbeHomeServers.Click
        Dim Servers = McServerPingCore.ParseServerConfigList(Settings.Get(Of String)("UiHomeServers"))
        If Not Servers.Any() Then
            Hint("请先添加至少一个服务器地址！", HintType.Blue)
            Return
        End If
        BtnProbeHomeServers.IsEnabled = False
        Hint($"正在探测 {Servers.Count} 个服务器状态…", Log:=False)
        RunInNewThread(
        Sub()
            Dim ResMap As New Dictionary(Of String, SlpProbeEngine.ServerProbeResult)(StringComparer.OrdinalIgnoreCase)
            Threading.Tasks.Parallel.ForEach(Servers, New Threading.Tasks.ParallelOptions With {.MaxDegreeOfParallelism = 4},
            Sub(S)
                Dim R = McServerPingCore.ProbeServer(S.Address, 3500)
                SyncLock ResMap
                    ResMap(S.Address) = R
                End SyncLock
            End Sub)
            RunInUi(
            Sub()
                BtnProbeHomeServers.IsEnabled = True
                RefreshHomeServersList(ResMap)
                Dim OnlineCnt = ResMap.Values.Where(Function(x) x.Online).ToList().Count
                Hint($"服务器探测完成：{OnlineCnt}/{Servers.Count} 台在线。", HintType.Green)
            End Sub)
        End Sub, "Setup Probe Servers")
    End Sub
    Private Sub BtnCustomFolder_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnCustomFolder.Click
        Dim CustomPath As String = Paths.Base & "PCL Linking\Custom.xaml"
        If FileUtils.Exists(CustomPath) Then
            OpenExplorer(CustomPath)
        Else
            OpenExplorer(Paths.Base & "PCL Linking\")
        End If
    End Sub

    Private Sub BuildThemeCards()
        Try
            If PanThemeList IsNot Nothing Then PanThemeList.Children.Clear()
            Settings.Set("UiLauncherTheme", 0)
            RefreshCustomSliders()
        Catch ex As Exception
            Logger.Error(ex, "初始化主题状态失败")
        End Try
    End Sub

    Private Sub RefreshCustomSliders()
        Try
            If LabLauncherHue Is Nothing Then Return
            LabLauncherHue.Visibility = Visibility.Collapsed
            SliderLauncherHue.Visibility = Visibility.Collapsed
            LabLauncherSat.Visibility = Visibility.Collapsed
            SliderLauncherSat.Visibility = Visibility.Collapsed
            LabLauncherDelta.Visibility = Visibility.Collapsed
            SliderLauncherDelta.Visibility = Visibility.Collapsed
            LabLauncherLight.Visibility = Visibility.Collapsed
            SliderLauncherLight.Visibility = Visibility.Collapsed
        Catch ex As Exception
            Logger.Error(ex, "隐藏自定义配色控件失败")
        End Try
    End Sub

#Region "功能隐藏"

    Private Shared _HiddenForceShow As Boolean = False
    ''' <summary>
    ''' 是否强制显示被禁用的功能。
    ''' </summary>
    Public Shared Property HiddenForceShow As Boolean
        Get
            Return _HiddenForceShow
        End Get
        Set(value As Boolean)
            _HiddenForceShow = value
            HiddenRefresh()
        End Set
    End Property

    ''' <summary>
    ''' 更新功能隐藏带来的显示变化。
    ''' </summary>
    Public Shared Sub HiddenRefresh() Handles Me.Loaded
        If FrmMain.PanTitleSelect Is Nothing OrElse Not FrmMain.PanTitleSelect.IsLoaded Then Return
        Try
            '顶部栏
            If Not HiddenForceShow AndAlso Settings.Get(Of Boolean)("UiHiddenPageDownload") AndAlso Settings.Get(Of Boolean)("UiHiddenPageLink") AndAlso Settings.Get(Of Boolean)("UiHiddenPageSetup") Then
                '主功能栏均被隐藏，保留顶部其余可用入口
                FrmMain.PanTitleSelect.Visibility = Visibility.Visible
                FrmMain.BtnTitleSelect1.Visibility = Visibility.Collapsed
                FrmMain.BtnTitleSelect2.Visibility = Visibility.Collapsed
                FrmMain.BtnTitleSelect3.Visibility = Visibility.Collapsed
            Else
                '顶部栏未被全部隐藏
                FrmMain.PanTitleSelect.Visibility = Visibility.Visible
                FrmMain.BtnTitleSelect1.Visibility = If(Not HiddenForceShow AndAlso Settings.Get(Of Boolean)("UiHiddenPageDownload"), Visibility.Collapsed, Visibility.Visible)
                FrmMain.BtnTitleSelect2.Visibility = If(Not HiddenForceShow AndAlso Settings.Get(Of Boolean)("UiHiddenPageLink"), Visibility.Collapsed, Visibility.Visible)
                FrmMain.BtnTitleSelect3.Visibility = If(Not HiddenForceShow AndAlso Settings.Get(Of Boolean)("UiHiddenPageSetup"), Visibility.Collapsed, Visibility.Visible)
            End If
            '功能
            FrmLaunchLeft.RefreshButtonsUI()
            'PCL Linking：「功能隐藏」卡片已删除，不再需要它的显示控制
            '版本设置子页面
            If FrmInstanceLeft IsNot Nothing Then
                FrmInstanceLeft.ItemModify.Visibility = If(Not HiddenForceShow AndAlso Settings.Get(Of Boolean)("UiHiddenFunctionInstanceModify"), Visibility.Collapsed, Visibility.Visible)
            End If
            '各个页面的入口
            If FrmMain.PageCurrent = FormMain.PageType.InstanceSelect Then FrmSelectRight.BtnEmptyDownload_Loaded()
            If FrmMain.PageCurrent = FormMain.PageType.Launch Then FrmLaunchLeft.RefreshButtonsUI()
            If FrmMain.PageCurrent = FormMain.PageType.InstanceSetup AndAlso FrmInstanceModDisabled IsNot Nothing Then FrmInstanceModDisabled.BtnDownload_Loaded()
        Catch ex As Exception
            Logger.Error(ex, "刷新功能隐藏项目失败")
        End Try
    End Sub

    'UI 协同改变
    'PCL Linking：「设置 子页面」已合并为单一的个性化页，不再需要子页面联动逻辑

#End Region

    '滑动条
    Private Sub SliderLoad()
        SliderMusicVolume.GetHintText = Function(v) Math.Ceiling(v * 0.1) & "%"
        SliderLauncherTransparent.GetHintText = Function(v) Math.Round(40 + v * 0.1) & "%"
        SliderLauncherHue.GetHintText = Function(v) v & "°"
        SliderLauncherSat.GetHintText = Function(v) v & "%"
        SliderLauncherDelta.GetHintText =
        Function(Value As Integer) As String
            If Value > 90 Then
                Return "+" & (Value - 90)
            ElseIf Value = 90 Then
                Return 0
            Else
                Return Value - 90
            End If
        End Function
        SliderLauncherLight.GetHintText =
        Function(Value As Integer) As String
            If Value > 20 Then
                Return "+" & (Value - 20)
            ElseIf Value = 20 Then
                Return 0
            Else
                Return Value - 20
            End If
        End Function
        SliderBackgroundOpacity.GetHintText = Function(v) Math.Round(v * 0.1) & "%"
        SliderBackgroundBlur.GetHintText = Function(v) v & " 像素"
        SliderBackgroundMask.GetHintText = Function(v) v & "%"
    End Sub

#Region "动态氛围实时预览、字体与交互音效"

    Private _PreviewAtmosphere As AtmosphereCanvasController
    Private _FontListLoaded As Boolean = False

    Private Sub EnsureAtmospherePreview()
        If CanvasAtmospherePreview Is Nothing Then Return
        If _PreviewAtmosphere Is Nothing Then
            _PreviewAtmosphere = New AtmosphereCanvasController(CanvasAtmospherePreview, IsPreview:=True) With {
                .OnActiveWeatherChanged = Sub(ActiveMode, Label)
                                              If LabAtmospherePreviewState IsNot Nothing Then
                                                  LabAtmospherePreviewState.Text = "实时预览 · " & Label
                                              End If
                                              If BorderAtmospherePreview IsNot Nothing Then
                                                  BorderAtmospherePreview.Background = AtmosphereCanvasController.GetPreviewBackdropBrush(ActiveMode, IsThemeDark())
                                              End If
                                          End Sub
            }
        End If
    End Sub

    Public Sub SyncPreviewWithActiveWeather(ActiveMode As AtmosphereMode, Label As String)
        RunInUi(
        Sub()
            If Not IsVisible Then Return
            If LabAtmospherePreviewState IsNot Nothing Then
                LabAtmospherePreviewState.Text = "实时预览 · " & Label
            End If
            Dim Dark = IsThemeDark()
            If BorderAtmospherePreview IsNot Nothing Then
                BorderAtmospherePreview.Background = AtmosphereCanvasController.GetPreviewBackdropBrush(ActiveMode, Dark)
            End If
            _PreviewAtmosphere?.SyncCycleIndex(ActiveMode)
            RefreshAtmospherePreview()
        End Sub)
    End Sub

    Private Sub UpdateAtmosphereControlsState(ModeVal As Integer, WeatherCycle As Boolean)
        If ComboAtmosphereMode IsNot Nothing Then
            ComboAtmosphereMode.IsEnabled = Not WeatherCycle
        End If
        If ComboAtmosphereDensity IsNot Nothing Then
            ComboAtmosphereDensity.IsEnabled = WeatherCycle OrElse (ModeVal > 0)
        End If
        If BtnNextWeather IsNot Nothing Then
            BtnNextWeather.Visibility = If(WeatherCycle, Visibility.Visible, Visibility.Collapsed)
        End If
    End Sub

    Private Sub RefreshAtmospherePreview()
        EnsureAtmospherePreview()
        If _PreviewAtmosphere Is Nothing Then Return
        Dim ModeVal As Integer = 0
        Dim WeatherCycle As Boolean = False
        Dim DensityVal As Integer = 2
        Try
            ModeVal = Settings.Get(Of Integer)("UiAtmosphereMode")
            WeatherCycle = Settings.Get(Of Boolean)("UiAtmosphereWeatherCycle")
            DensityVal = Settings.Get(Of Integer)("UiAtmosphereDensity")
            If DensityVal <= 0 Then
                DensityVal = 2
                Settings.Set("UiAtmosphereDensity", 2)
            End If
        Catch
        End Try
        UpdateAtmosphereControlsState(ModeVal, WeatherCycle)
        _PreviewAtmosphere.Configure(CType(Math.Max(0, Math.Min(7, ModeVal)), AtmosphereMode), WeatherCycle, DensityVal, IsThemeDark(), Not IsVisible)
    End Sub

    Private Sub ComboAtmosphere_SelectionChanged() Handles ComboAtmosphereMode.SelectionChanged, ComboAtmosphereDensity.SelectionChanged
        RunInUi(Sub() RefreshAtmospherePreview())
    End Sub

    Private Sub CheckAtmosphereWeatherCycle_Change() Handles CheckAtmosphereWeatherCycle.Change
        RunInUi(Sub() RefreshAtmospherePreview())
    End Sub

    Private Sub BtnNextWeather_Click() Handles BtnNextWeather.Click
        EnsureAtmospherePreview()
        If FrmMain IsNot Nothing Then
            FrmMain.TriggerNextWeather()
        Else
            _PreviewAtmosphere?.NextWeather()
        End If
    End Sub

    Private Sub PageSetupUI_IsVisibleChanged(sender As Object, e As DependencyPropertyChangedEventArgs) Handles Me.IsVisibleChanged
        If _PreviewAtmosphere Is Nothing Then Return
        If IsVisible Then
            RefreshAtmospherePreview()
        Else
            _PreviewAtmosphere.SetPaused(True)
        End If
    End Sub

    Private Sub PageSetupUI_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        _PreviewAtmosphere?.SetPaused(True)
    End Sub

    Private Sub LoadFontFamilyChoices()
        If ComboUiFontFamily Is Nothing OrElse _FontListLoaded Then Return
        _FontListLoaded = True
        Dim SavedFont = If(Settings.Get(Of String)("UiFontFamily"), "").Trim()
        Dim Popular = {"Microsoft YaHei UI", "HarmonyOS Sans SC", "MiSans", "LXGW WenKai", "Segoe UI", "SimSun", "KaiTi"}
        Dim InstalledNames = Fonts.SystemFontFamilies.Select(Function(f) f.Source).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Function(s) s).ToList()
        Dim Ordered As New List(Of String) From {""}
        For Each P In Popular
            If InstalledNames.Contains(P, StringComparer.OrdinalIgnoreCase) AndAlso Not Ordered.Contains(P, StringComparer.OrdinalIgnoreCase) Then
                Ordered.Add(P)
            End If
        Next
        For Each FontItem In InstalledNames.Take(40)
            If Not Ordered.Contains(FontItem, StringComparer.OrdinalIgnoreCase) Then Ordered.Add(FontItem)
        Next
        If Not String.IsNullOrEmpty(SavedFont) AndAlso Not Ordered.Contains(SavedFont, StringComparer.OrdinalIgnoreCase) Then
            Ordered.Insert(1, SavedFont)
        End If
        ComboUiFontFamily.Items.Clear()
        Dim SelIdx As Integer = 0
        For i As Integer = 0 To Ordered.Count - 1
            Dim Fn = Ordered(i)
            Dim Item As New MyComboBoxItem With {
                .Content = If(String.IsNullOrEmpty(Fn), "系统默认字体", Fn),
                .Tag = Fn
            }
            ComboUiFontFamily.Items.Add(Item)
            If String.Equals(Fn, SavedFont, StringComparison.OrdinalIgnoreCase) Then SelIdx = i
        Next
        ComboUiFontFamily.SelectedIndex = SelIdx
    End Sub

    Private Sub ComboUiFontFamily_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboUiFontFamily.SelectionChanged
        If Not _FontListLoaded OrElse ComboUiFontFamily.SelectedItem Is Nothing Then Return
        Dim Item = TryCast(ComboUiFontFamily.SelectedItem, MyComboBoxItem)
        Dim FontName = If(Item?.Tag, "").ToString()
        Settings.Set("UiFontFamily", FontName)
    End Sub

    Private Sub BtnSoundPickWav_Click() Handles BtnSoundPickWav.Click
        Dim Files = Dialogs.SelectFile("选择提示音文件 (.wav)", False, filter:={({"wav"}, "WAV 音频文件")})
        If Files Is Nothing OrElse Not Files.Any() Then Return
        Settings.Set("UiSoundCustomWav", Files(0))
        Hint("已设置自定义提示音：" & IO.Path.GetFileName(Files(0)), HintType.Green)
        UiSoundHelper.PlayNotifySound(ForcePreview:=True)
    End Sub

    Private Sub BtnSoundClearWav_Click() Handles BtnSoundClearWav.Click
        Settings.Set("UiSoundCustomWav", "")
        Hint("已恢复系统默认提示音。", HintType.Green)
    End Sub

    Private Sub BtnSoundTest_Click() Handles BtnSoundTest.Click
        UiSoundHelper.PlayNotifySound(ForcePreview:=True)
    End Sub

#End Region

End Class
