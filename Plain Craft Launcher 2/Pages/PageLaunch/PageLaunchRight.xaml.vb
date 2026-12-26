Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Threading

Public Class PageLaunchRight
    Implements IRefreshable, IDispatcherUnhandledException

    Private LatestScreenshotPath As String = Nothing
    Private LastTipRaw As String = ""
    Private CachedServerProbeMap As New Dictionary(Of String, SlpProbeEngine.ServerProbeResult)(StringComparer.OrdinalIgnoreCase)
    Private IsProbingServers As Boolean = False

    Private Sub Init() Handles Me.Loaded
        PanBack.ScrollToHome()
        PanLog.Visibility = ModeDebug.ToVisibility
        Dispatcher.BeginInvoke(DispatcherPriority.Background, New Action(Sub() RefreshDashboardVisibility()))
    End Sub

#Region "默认仪表盘与服务器展示"

    Public Sub RefreshDashboardVisibility()
        If PanDashboard Is Nothing Then Return
        Dim Mode = Settings.Get(Of Integer)("UiCustomType")
        If Mode = 0 OrElse Mode = 5 Then
            PanDashboard.Visibility = Visibility.Visible
            PanCustom.Visibility = Visibility.Collapsed
            If Mode = 5 Then
                '仅展示服务器探测面板且默认展开
                CardDashInstance.Visibility = Visibility.Collapsed
                CardDashRecent.Visibility = Visibility.Collapsed
                CardDashSocial.Visibility = Visibility.Collapsed
                CardDashHealth.Visibility = Visibility.Collapsed
                CardDashTips.Visibility = Visibility.Collapsed
                CardDashRecentDownloads.Visibility = Visibility.Collapsed
                CardDashServers.Visibility = Visibility.Visible
                CardDashServers.IsSwapped = False
                CardDashServers.TriggerForceResize()
                RefreshDashboard(ForceProbeServers:=True)
            Else
                '默认仪表盘：仅卡片 1 展开，其余全部默认折叠并按需懒加载
                CardDashInstance.Visibility = Visibility.Visible
                CardDashRecent.Visibility = Visibility.Visible
                CardDashSocial.Visibility = Visibility.Visible
                CardDashServers.Visibility = Visibility.Visible
                CardDashHealth.Visibility = Visibility.Visible
                CardDashTips.Visibility = Visibility.Visible
                CardDashRecentDownloads.Visibility = Visibility.Visible
                RefreshDashboard(ForceProbeServers:=False)
            End If
        ElseIf Mode = 4 Then
            PanDashboard.Visibility = Visibility.Collapsed
            PanCustom.Visibility = Visibility.Collapsed
        Else
            PanDashboard.Visibility = Visibility.Collapsed
            PanCustom.Visibility = Visibility.Visible
        End If
    End Sub

    Public Sub RefreshDashboard(Optional ForceProbeServers As Boolean = False)
        If PanDashboard Is Nothing OrElse PanDashboard.Visibility <> Visibility.Visible Then Return
        Dim Mode = Settings.Get(Of Integer)("UiCustomType")
        If Mode = 0 Then
            RefreshInstanceOverviewCard()
            If Not CardDashRecent.IsSwapped Then RefreshRecentInstancesCard()
            If Not CardDashSocial.IsSwapped Then RefreshSocialCard()
            If Not CardDashServers.IsSwapped Then RefreshServersCard(ForceProbeServers)
            If Not CardDashHealth.IsSwapped Then RefreshHealthCard()
            If Not CardDashTips.IsSwapped Then RefreshTipsCard()
            If Not CardDashRecentDownloads.IsSwapped Then RefreshRecentDownloadsCard()
        ElseIf Mode = 5 Then
            RefreshServersCard(ForceProbeServers OrElse Not CachedServerProbeMap.Any())
        End If
    End Sub

    Private Shared Function SafeLoadBitmapOnLoad(FilePath As String, DecodeWidth As Integer) As BitmapImage
        If String.IsNullOrWhiteSpace(FilePath) OrElse Not File.Exists(FilePath) Then Return Nothing
        Using Fs As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim Bmp As New BitmapImage()
            Bmp.BeginInit()
            Bmp.CacheOption = BitmapCacheOption.OnLoad
            If DecodeWidth > 0 Then Bmp.DecodePixelWidth = DecodeWidth
            Bmp.StreamSource = Fs
            Bmp.EndInit()
            Bmp.Freeze()
            Return Bmp
        End Using
    End Function

    Private Sub RefreshInstanceOverviewCard()
        If CardDashInstance IsNot Nothing Then
            Dim CustomGreeting As String = ""
            Try : CustomGreeting = If(Settings.Get(Of String)("UiHomeWelcomeText"), "").Trim() : Catch : End Try
            CardDashInstance.Title = If(String.IsNullOrEmpty(CustomGreeting), LocalizationCore.TranslateText("当前实例概览"), CustomGreeting)
        End If
        Dim Inst = McInstanceSelected
        If Inst Is Nothing Then
            LabDashInstTitle.Text = LocalizationCore.TranslateText("暂未选择游戏实例")
            LabDashInstMeta.Text = LocalizationCore.TranslateText("点击左下角「实例选择」切换已有版本，或前往「下载」安装新版本。")
            LabDashInstTags.Visibility = Visibility.Collapsed
            BorderDashScreenshot.Visibility = Visibility.Collapsed
            LatestScreenshotPath = Nothing
            Return
        End If
        If Not Inst.IsLoaded Then Inst.Load()

        Dim LoaderParts As New List(Of String)
        If Inst.Version.ModLoaders.HasFlagF(ModLoaders.Forge) Then LoaderParts.Add("Forge")
        If Inst.Version.ModLoaders.HasFlagF(ModLoaders.NeoForge) Then LoaderParts.Add("NeoForge")
        If Inst.Version.ModLoaders.HasFlagF(ModLoaders.Fabric) Then LoaderParts.Add("Fabric")
        If Inst.Version.ModLoaders.HasFlagF(ModLoaders.Quilt) Then LoaderParts.Add("Quilt")
        If Inst.Version.HasOptiFine Then LoaderParts.Add("OptiFine")
        Dim IsEn = LocalizationCore.IsEnglishActive()
        Dim LoaderDesc = If(LoaderParts.Any(), String.Join("+", LoaderParts), If(IsEn, "Vanilla", "原版"))

        Dim ModsCnt = If(Directory.Exists(Path.Combine(Inst.PathIndie, "mods")), Directory.GetFiles(Path.Combine(Inst.PathIndie, "mods"), "*.jar").Length, 0)
        Dim RpCnt = If(Directory.Exists(Path.Combine(Inst.PathIndie, "resourcepacks")), Directory.GetFiles(Path.Combine(Inst.PathIndie, "resourcepacks")).Length, 0)
        Dim ShCnt = If(Directory.Exists(Path.Combine(Inst.PathIndie, "shaderpacks")), Directory.GetFiles(Path.Combine(Inst.PathIndie, "shaderpacks")).Length, 0)
        Dim RamGb = PageInstanceSetup.GetRam(Inst)
        Dim PlayRec = ModPlaytime.GetRecord(Inst)
        Dim StartupHint = If(PlayRec IsNot Nothing AndAlso PlayRec.LastStartupSeconds > 0,
            If(IsEn, $"  ·  Last boot {PlayRec.LastStartupSeconds:0.#}s", $"  ·  上次启动 {PlayRec.LastStartupSeconds:0.#}s"),
            "")
        Dim PlayStr = If(PlayRec IsNot Nothing AndAlso PlayRec.SessionCount > 0,
            If(IsEn,
                $"{ModPlaytime.FormatDuration(PlayRec.TotalSeconds)} ({PlayRec.SessionCount} runs, last: {ModPlaytime.FormatLastPlayed(PlayRec.LastPlayedUtc)}){StartupHint}",
                $"{ModPlaytime.FormatDuration(PlayRec.TotalSeconds)}（{PlayRec.SessionCount} 次，最近：{ModPlaytime.FormatLastPlayed(PlayRec.LastPlayedUtc)}）{StartupHint}"),
            If(IsEn, "Not played yet", "尚未游玩") & StartupHint)

        Dim IsPinned = Settings.Get(Of Boolean)("VersionPinned", Instance:=Inst)
        Dim TagsRaw = If(Settings.Get(Of String)("VersionCustomTags", Instance:=Inst), "").Trim()
        BtnDashTogglePin.Text = LocalizationCore.TranslateText(If(IsPinned, "已置顶 ★", "置顶收藏"))
        LabDashInstTitle.Text = If(IsPinned, "★ " & Inst.Name, Inst.Name)
        LabDashInstMeta.Text = If(IsEn,
            $"MC {Inst.Version.VanillaName}  ·  {LoaderDesc}  ·  RAM {RamGb:0.#} GB  ·  Mods {ModsCnt} / Packs {RpCnt} / Shaders {ShCnt}{vbCrLf}Playtime: {PlayStr}",
            $"MC {Inst.Version.VanillaName}  ·  {LoaderDesc}  ·  内存 {RamGb:0.#} GB  ·  Mod {ModsCnt} / 资源包 {RpCnt} / 光影 {ShCnt}{vbCrLf}游玩统计：{PlayStr}")
        If Not String.IsNullOrWhiteSpace(TagsRaw) Then
            LabDashInstTags.Text = If(IsEn, $"Tags: {TagsRaw}", $"标签：{TagsRaw}")
            LabDashInstTags.Visibility = Visibility.Visible
        Else
            LabDashInstTags.Visibility = Visibility.Collapsed
        End If

        '最近截图缩略图
        LatestScreenshotPath = Nothing
        Dim ShotsDir = Path.Combine(Inst.PathIndie, "screenshots")
        If Directory.Exists(ShotsDir) Then
            Try
                Dim LatestShot = New DirectoryInfo(ShotsDir).GetFiles("*.png").
                    OrderByDescending(Function(f) f.LastWriteTime).FirstOrDefault()
                If LatestShot IsNot Nothing Then
                    Dim Bmp = SafeLoadBitmapOnLoad(LatestShot.FullName, 260)
                    If Bmp IsNot Nothing Then
                        LatestScreenshotPath = LatestShot.FullName
                        ImgDashLatestScreenshot.Source = Bmp
                        LabDashShotName.Text = LatestShot.Name
                        LabDashShotMeta.Text = $"{LatestShot.LastWriteTime:yyyy-MM-dd HH:mm}  ·  {Math.Max(1, CInt(Math.Ceiling(LatestShot.Length / 1024.0)))} KB"
                        BorderDashScreenshot.Visibility = Visibility.Visible
                    Else
                        BorderDashScreenshot.Visibility = Visibility.Collapsed
                    End If
                Else
                    BorderDashScreenshot.Visibility = Visibility.Collapsed
                End If
            Catch
                BorderDashScreenshot.Visibility = Visibility.Collapsed
            End Try
        Else
            BorderDashScreenshot.Visibility = Visibility.Collapsed
        End If
        CardDashInstance.TriggerForceResize()
    End Sub

    Private Sub CardDashRecent_Swap(sender As Object, e As RouteEventArgs) Handles CardDashRecent.Swap
        If Not CardDashRecent.IsSwapped Then RefreshRecentInstancesCard()
    End Sub
    Private Sub CardDashSocial_Swap(sender As Object, e As RouteEventArgs) Handles CardDashSocial.Swap
        If Not CardDashSocial.IsSwapped Then RefreshSocialCard()
    End Sub
    Private Sub CardDashServers_Swap(sender As Object, e As RouteEventArgs) Handles CardDashServers.Swap
        If Not CardDashServers.IsSwapped Then RefreshServersCard(Not CachedServerProbeMap.Any())
    End Sub
    Private Sub CardDashHealth_Swap(sender As Object, e As RouteEventArgs) Handles CardDashHealth.Swap
        If Not CardDashHealth.IsSwapped Then RefreshHealthCard()
    End Sub
    Private Sub CardDashTips_Swap(sender As Object, e As RouteEventArgs) Handles CardDashTips.Swap
        If Not CardDashTips.IsSwapped Then RefreshTipsCard()
    End Sub
    Private Sub CardDashRecentDownloads_Swap(sender As Object, e As RouteEventArgs) Handles CardDashRecentDownloads.Swap
        If Not CardDashRecentDownloads.IsSwapped Then RefreshRecentDownloadsCard()
    End Sub

    Private Sub RefreshRecentInstancesCard()
        PanDashRecent.Children.Clear()
        Dim AllInst = McInstanceList.Values.SelectMany(Function(l) l).Distinct().ToList()
        If Not AllInst.Any() Then
            Dim EmptyInstTb As New TextBlock With {.Text = LocalizationCore.TranslateText("暂无已安装的 Minecraft 实例。")}
            EmptyInstTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
            PanDashRecent.Children.Add(EmptyInstTb)
            CardDashRecent.TriggerForceResize()
            Return
        End If
        Dim Sorted = AllInst.OrderByDescending(Function(i) Settings.Get(Of Boolean)("VersionPinned", Instance:=i)).
            ThenByDescending(Function(i) If(ModPlaytime.GetRecord(i)?.LastPlayedUtc, DateTime.MinValue)).
            ThenBy(Function(i) i.Name).Take(5).ToList()
        For Each Inst In Sorted
            Dim LocalInst = Inst
            Dim Rec = ModPlaytime.GetRecord(LocalInst)
            Dim IsPinned = Settings.Get(Of Boolean)("VersionPinned", Instance:=LocalInst)
            Dim Tags = If(Settings.Get(Of String)("VersionCustomTags", Instance:=LocalInst), "").Trim()
            Dim PlayDesc = If(Rec IsNot Nothing AndAlso Rec.TotalSeconds > 0, $" · {ModPlaytime.FormatDuration(Rec.TotalSeconds)} · {ModPlaytime.FormatLastPlayed(Rec.LastPlayedUtc)}", "")
            Dim TagDesc = If(Tags <> "", $" · [{Tags}]", "")
            Dim Row As New MyListItem With {
                .Title = If(IsPinned, "★ ", "") & LocalInst.Name,
                .Info = $"MC {LocalInst.Version.VanillaName}{PlayDesc}{TagDesc}",
                .Height = 42,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = LocalInst.Logo
            }
            AddHandler Row.Click,
            Sub()
                McInstanceSelected = LocalInst
                FrmLaunchLeft.RefreshButtonsUI()
                FrmLaunchLeft.RefreshPage(False, False)
                RefreshInstanceOverviewCard()
                Hint($"已切换当前实例为：{LocalInst.Name}", HintType.Green)
            End Sub
            Dim BtnPlay As New MyIconButton With {.ToolTip = "直接启动此实例", .Logo = Logo.IconButtonOpen}
            AddHandler BtnPlay.Click, Sub() McLaunchStart(New McLaunchOptions With {.Instance = LocalInst})
            Row.Buttons = {BtnPlay}
            PanDashRecent.Children.Add(Row)
        Next
        CardDashRecent.TriggerForceResize()
    End Sub

    Private Sub RefreshSocialCard()
        Dim D = ModFriends.GetData()
        Dim Unread = ModFriends.TotalUnread()
        Dim RoomCode = LocalizationCore.TranslateText(PageLinkMain.CurrentJoinedOrHostedRoomDesc())
        LabDashSocialStatus.Text = If(LocalizationCore.IsEnglishActive(),
            $"Friends: {D.Friends.Count}  ·  Groups: {D.Groups.Count}  ·  Unread: {Unread}{vbCrLf}Multiplayer: {RoomCode}",
            $"好友：{D.Friends.Count} 位  ·  群聊：{D.Groups.Count} 个  ·  未读消息：{Unread} 条{vbCrLf}联机状态：{RoomCode}")
        CardDashSocial.TriggerForceResize()
    End Sub

    Private Sub RefreshServersCard(ForceProbe As Boolean)
        PanDashServers.Children.Clear()
        Dim IsEn = LocalizationCore.IsEnglishActive()
        Dim Servers = McServerPingCore.ParseServerConfigList(Settings.Get(Of String)("UiHomeServers"))
        If Not Servers.Any() Then
            Dim EmptySrvTb As New TextBlock With {
                .Text = LocalizationCore.TranslateText("暂未配置任何服务器。点击上方「前往设置管理服务器」，即可添加服务器 IP 并在此查看在线人数、延迟与版本。"),
                .TextWrapping = TextWrapping.Wrap,
                .Margin = New Thickness(2, 4, 2, 4)
            }
            EmptySrvTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
            PanDashServers.Children.Add(EmptySrvTb)
            CardDashServers.TriggerForceResize()
            Return
        End If
        For Each S In Servers
            Dim LocalS = S
            Dim ProbeRes As SlpProbeEngine.ServerProbeResult = Nothing
            CachedServerProbeMap.TryGetValue(LocalS.Address, ProbeRes)
            Dim DispName = If(String.IsNullOrWhiteSpace(LocalS.Name), LocalS.Address, $"{LocalS.Name}  [{LocalS.Address}]")
            Dim InfoStr As String
            Dim LogoIcon = "pack://application:,,,/images/Blocks/CommandBlock.png"
            If ProbeRes Is Nothing Then
                InfoStr = If(IsProbingServers,
                    If(IsEn, "Probing latency, version and player count...", "正在探测延迟、版本与在线人数…"),
                    If(IsEn, "Click 'Refresh Servers' above to fetch live status", "点击上方「刷新服务器探测」获取实时状态"))
            ElseIf ProbeRes.Online Then
                Dim PlayersPart = If(IsEn, $"{ProbeRes.OnlinePlayers}/{ProbeRes.MaxPlayers} players", $"{ProbeRes.OnlinePlayers}/{ProbeRes.MaxPlayers} 人在线")
                Dim MotdPart = If(String.IsNullOrWhiteSpace(ProbeRes.Motd), "", $"  |  {ProbeRes.Motd}")
                InfoStr = If(IsEn,
                    $"Online  ·  {ProbeRes.LatencyMs} ms  ·  {ProbeRes.VersionName}  ·  {PlayersPart}{MotdPart}",
                    $"在线  ·  {ProbeRes.LatencyMs} ms  ·  {ProbeRes.VersionName}  ·  {PlayersPart}{MotdPart}")
                LogoIcon = "pack://application:,,,/images/Blocks/Grass.png"
            Else
                InfoStr = If(IsEn, $"Offline / Timeout: {ProbeRes.ErrorMessage}", $"离线 / 超时：{ProbeRes.ErrorMessage}")
                LogoIcon = "pack://application:,,,/images/Blocks/RedstoneBlock.png"
            End If
            Dim Row As New MyListItem With {
                .Title = DispName,
                .Info = InfoStr,
                .Height = 46,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = LogoIcon
            }
            Dim BtnCopy As New MyIconButton With {.ToolTip = "复制服务器地址", .Logo = "M224 128h512a64 64 0 0 1 64 64v512h-64V192H224V128z m-64 128h512a64 64 0 0 1 64 64v576a64 64 0 0 1-64 64H160a64 64 0 0 1-64-64V320a64 64 0 0 1 64-64z"}
            AddHandler BtnCopy.Click,
            Sub()
                ClipboardSet(LocalS.Address)
                Hint($"已复制服务器地址：{LocalS.Address}", HintType.Green)
            End Sub
            Dim JoinServerAction =
            Sub()
                If McInstanceSelected Is Nothing Then
                    Hint("请先选择一个游戏实例再直连启动！", HintType.Red)
                    Return
                End If
                McLaunchStart(New McLaunchOptions With {.ServerIp = LocalS.Address})
            End Sub
            Dim BtnJoinLaunch As New MyIconButton With {.ToolTip = "直连该服务器启动游戏", .Logo = Logo.IconButtonOpen}
            AddHandler BtnJoinLaunch.Click, JoinServerAction
            Row.Buttons = {BtnCopy, BtnJoinLaunch}
            AddHandler Row.Click, JoinServerAction
            PanDashServers.Children.Add(Row)
        Next
        CardDashServers.TriggerForceResize()
        If ForceProbe AndAlso Not IsProbingServers Then ProbeServersAsync()
    End Sub

    Private Sub ProbeServersAsync() Handles BtnDashProbeServers.Click
        Dim Servers = McServerPingCore.ParseServerConfigList(Settings.Get(Of String)("UiHomeServers"))
        If Not Servers.Any() Then
            Hint("请先在「设置 → 个性化 → 主页」添加至少一个服务器。", HintType.Blue)
            Return
        End If
        If IsProbingServers Then Return
        IsProbingServers = True
        BtnDashProbeServers.IsEnabled = False
        RefreshServersCard(False)
        RunInNewThread(
        Sub()
            Try
                Dim LocalMap As New Dictionary(Of String, SlpProbeEngine.ServerProbeResult)(StringComparer.OrdinalIgnoreCase)
                System.Threading.Tasks.Parallel.ForEach(Servers, New System.Threading.Tasks.ParallelOptions With {.MaxDegreeOfParallelism = 4},
                Sub(S)
                    Dim Res = McServerPingCore.ProbeServer(S.Address, 3500)
                    SyncLock LocalMap
                        LocalMap(S.Address) = Res
                    End SyncLock
                End Sub)
                CachedServerProbeMap = LocalMap
            Finally
                IsProbingServers = False
                RunInUi(
                Sub()
                    BtnDashProbeServers.IsEnabled = True
                    RefreshServersCard(False)
                End Sub)
            End Try
        End Sub, "Dashboard Probe Servers")
    End Sub

    Private Sub RefreshHealthCard()
        PanDashHealth.Children.Clear()
        Dim IsEn = LocalizationCore.IsEnglishActive()
        Dim Issues As New List(Of String)
        Dim JavaCnt = If(Configs.JavaList.Get()?.Count, 0)
        If JavaCnt = 0 Then
            Issues.Add(If(IsEn,
                "• No usable Java runtime detected. Open 'More → Java Manager' to install or import Java.",
                "• 未检测到可用 Java 运行时，请前往「更多 → Java 管理」安装或导入。"))
        Else
            Issues.Add(If(IsEn,
                $"• Java environment ready ({JavaCnt} Java runtimes detected).",
                $"• Java 环境就绪（已识别 {JavaCnt} 个 Java 安装）。"))
        End If
        Dim Inst = McInstanceSelected
        If Inst IsNot Nothing Then
            Dim CrashDir = Path.Combine(Inst.PathIndie, "crash-reports")
            If Directory.Exists(CrashDir) Then
                Dim LatestCrash = New DirectoryInfo(CrashDir).GetFiles("crash-*.txt").
                    OrderByDescending(Function(f) f.LastWriteTime).FirstOrDefault()
                If LatestCrash IsNot Nothing AndAlso (DateTime.Now - LatestCrash.LastWriteTime).TotalDays < 7 Then
                    Issues.Add(If(IsEn,
                        $"• Recent crash report found: {LatestCrash.Name} ({LatestCrash.LastWriteTime:MM-dd HH:mm}). Click 'Crash Analysis' below to diagnose.",
                        $"• 发现近期崩溃报告：{LatestCrash.Name}（{LatestCrash.LastWriteTime:MM-dd HH:mm}），可点击下方打开崩溃分析排查。"))
                End If
            End If
        End If
        For Each Line In Issues
            Dim IssueTb As New TextBlock With {
                .Text = Line,
                .TextWrapping = TextWrapping.Wrap,
                .FontSize = 12.5,
                .Margin = New Thickness(0, 0, 0, 4)
            }
            IssueTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            PanDashHealth.Children.Add(IssueTb)
        Next
        CardDashHealth.TriggerForceResize()
    End Sub

    Private Sub RefreshTipsCard()
        If String.IsNullOrEmpty(LastTipRaw) Then
            BtnDashNextTip_Click()
        Else
            LabDashTip.Text = LocalizationCore.TranslateText(LastTipRaw)
        End If
        CardDashTips.TriggerForceResize()
    End Sub

    Private Sub RefreshRecentDownloadsCard()
        PanDashRecentDownloads.Children.Clear()
        Dim Hist = DownloadHistoryCore.LoadHistory().Take(4).ToList()
        If Not Hist.Any() Then
            Dim EmptyDlTb As New TextBlock With {
                .Text = LocalizationCore.TranslateText("暂无最近下载记录。"),
                .FontSize = 12
            }
            EmptyDlTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
            PanDashRecentDownloads.Children.Add(EmptyDlTb)
        Else
            For Each H In Hist
                Dim LocalH = H
                Dim Row As New MyListItem With {
                    .Title = LocalH.Title,
                    .Info = $"{LocalH.TimeText} · {LocalH.FileName}",
                    .Height = 38,
                    .Type = MyListItem.CheckType.Clickable,
                    .Logo = "pack://application:,,,/images/Blocks/CommandBlock.png"
                }
                AddHandler Row.Click,
                Sub()
                    If Not String.IsNullOrEmpty(LocalH.TargetPath) AndAlso File.Exists(LocalH.TargetPath) Then
                        OpenExplorer("/select,""" & LocalH.TargetPath & """")
                    Else
                        FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadManage)
                    End If
                End Sub
                PanDashRecentDownloads.Children.Add(Row)
            Next
        End If
        CardDashRecentDownloads.TriggerForceResize()
    End Sub

    Private Sub BtnDashNextTip_Click() Handles BtnDashNextTip.Click
        LastTipRaw = ArgumentReplace("{hint}", Function(s) s)
        LabDashTip.Text = LocalizationCore.TranslateText(LastTipRaw)
        CardDashTips.TriggerForceResize()
    End Sub

    Private Sub BtnDashOpenDir_Click() Handles BtnDashOpenDir.Click
        Dim Dir = If(McInstanceSelected IsNot Nothing, McInstanceSelected.PathIndie, McFolderSelected)
        Directory.CreateDirectory(Dir)
        OpenExplorer("""" & Dir & """")
    End Sub

    Private Sub BtnDashOpenMods_Click() Handles BtnDashOpenMods.Click
        Dim Dir = Path.Combine(If(McInstanceSelected IsNot Nothing, McInstanceSelected.PathIndie, McFolderSelected), "mods")
        Directory.CreateDirectory(Dir)
        OpenExplorer("""" & Dir & """")
    End Sub

    Private Sub BtnDashOpenSaves_Click() Handles BtnDashOpenSaves.Click
        Dim Dir = Path.Combine(If(McInstanceSelected IsNot Nothing, McInstanceSelected.PathIndie, McFolderSelected), "saves")
        Directory.CreateDirectory(Dir)
        OpenExplorer("""" & Dir & """")
    End Sub

    Private Sub BtnDashInstanceSetup_Click() Handles BtnDashInstanceSetup.Click
        If McInstanceSelected Is Nothing Then
            Hint("请先选择一个游戏实例！", HintType.Red)
            Return
        End If
        PageInstanceLeft.Instance = McInstanceSelected
        FrmMain.PageChange(FormMain.PageType.InstanceSetup, FormMain.PageSubType.InstanceOverall)
    End Sub

    Private Sub BtnDashSnapshot_Click() Handles BtnDashSnapshot.Click
        Dim Inst = McInstanceSelected
        If Inst Is Nothing Then
            Hint("请先选择一个游戏实例！", HintType.Red)
            Return
        End If
        Dim SnapName = MyMsgBoxInput("创建实例快速备份快照", "将备份当前实例的 mods、config 与 options.txt：", $"[手动快照] {DateTime.Now:MM-dd HH:mm}", New System.Collections.ObjectModel.Collection(Of Validate) From {New ValidateNullOrWhiteSpace})
        If String.IsNullOrWhiteSpace(SnapName) Then Return
        RunInNewThread(
        Sub()
            Try
                Dim Snap = ModSnapshot.CreateSnapshotCore(Inst, SnapName.Trim(), "仪表盘快捷备份", {"mods", "config", "options"})
                RunInUi(Sub() Hint($"快照创建完成：{Snap.Name}（{Snap.FileCount} 个文件）！", HintType.Green))
            Catch ex As Exception
                RunInUi(Sub() Hint($"创建快照失败：{ex.Message}", HintType.Red))
            End Try
        End Sub, "Dashboard Snapshot")
    End Sub

    Private Sub BtnDashBatchUpdate_Click() Handles BtnDashBatchUpdate.Click, BtnDashScanUpdates.Click
        ResourceBatchUpdaterCore.PromptAndRunBatchUpdate(McInstanceSelected, Sub() RefreshInstanceOverviewCard())
    End Sub

    Private Sub BtnDashTogglePin_Click() Handles BtnDashTogglePin.Click
        If McInstanceSelected Is Nothing Then Return
        Dim Cur = Settings.Get(Of Boolean)("VersionPinned", Instance:=McInstanceSelected)
        Settings.Set("VersionPinned", Not Cur, Instance:=McInstanceSelected)
        RefreshInstanceOverviewCard()
        If Not CardDashRecent.IsSwapped Then RefreshRecentInstancesCard()
        Hint(If(Not Cur, $"已置顶收藏「{McInstanceSelected.Name}」", $"已取消置顶「{McInstanceSelected.Name}」"), HintType.Green)
    End Sub

    Private Sub BtnDashEditTags_Click() Handles BtnDashEditTags.Click
        If McInstanceSelected Is Nothing Then Return
        Dim Cur = If(Settings.Get(Of String)("VersionCustomTags", Instance:=McInstanceSelected), "")
        Dim Updated = MyMsgBoxInput("设置实例自定义标签", "多个标签请用逗号或空格分隔（如：生电, 多人联机, 长期养老）：", Cur)
        If Updated Is Nothing Then Return
        Settings.Set("VersionCustomTags", Updated.Trim(), Instance:=McInstanceSelected)
        RefreshInstanceOverviewCard()
        If Not CardDashRecent.IsSwapped Then RefreshRecentInstancesCard()
        Hint("实例标签已保存！", HintType.Green)
    End Sub

    Private Sub BtnDashCopyShot_Click() Handles BtnDashCopyShot.Click
        CopyScreenshotToClipboard(LatestScreenshotPath)
    End Sub

    Private Sub BtnDashShareShot_Click() Handles BtnDashShareShot.Click
        ShareScreenshotToFriend(LatestScreenshotPath)
    End Sub

    Private Sub BtnDashScreenshots_Click() Handles BtnDashScreenshots.Click
        Dim Inst = McInstanceSelected
        Dim ShotsDir = Path.Combine(If(Inst IsNot Nothing, Inst.PathIndie, McFolderSelected), "screenshots")
        If Not Directory.Exists(ShotsDir) Then
            Hint("当前实例尚未产生任何游戏内截图（screenshots 目录为空）。", HintType.Blue)
            Return
        End If
        Dim AllShots = New DirectoryInfo(ShotsDir).GetFiles("*.png").OrderByDescending(Function(f) f.LastWriteTime).Take(12).ToList()
        If Not AllShots.Any() Then
            Hint("当前实例尚未产生任何游戏内截图。", HintType.Blue)
            Return
        End If
        Dim Container As New StackPanel()
        Dim ScrollHost As New ScrollViewer With {.MaxHeight = 360, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto}
        Dim GridWrap As New WrapPanel()
        For Each F In AllShots
            Dim LocalPath = F.FullName
            Dim CardBorder As New Border With {
                .Width = 220,
                .Margin = New Thickness(0, 0, 10, 10),
                .Padding = New Thickness(8),
                .CornerRadius = New CornerRadius(6),
                .BorderThickness = New Thickness(1)
            }
            CardBorder.SetResourceReference(Border.BackgroundProperty, "ColorBrushHalfWhite")
            CardBorder.SetResourceReference(Border.BorderBrushProperty, "ColorBrush6")
            Dim Inner As New StackPanel()
            Dim ImgBox As New Image With {.Height = 115, .Stretch = Stretch.UniformToFill, .Source = SafeLoadBitmapOnLoad(LocalPath, 320)}
            Inner.Children.Add(ImgBox)
            Inner.Children.Add(New TextBlock With {.Text = F.Name, .FontSize = 11.5, .TextTrimming = TextTrimming.CharacterEllipsis, .Margin = New Thickness(0, 5, 0, 5)})
            Dim BtnBar As New WrapPanel()
            Dim BCopy As New MyButton With {.Text = "复制", .Height = 24, .Padding = New Thickness(8, 0, 8, 0), .Margin = New Thickness(0, 0, 6, 0)}
            AddHandler BCopy.Click, Sub() CopyScreenshotToClipboard(LocalPath)
            Dim BShare As New MyButton With {.Text = "发好友", .Height = 24, .Padding = New Thickness(8, 0, 8, 0), .ColorType = MyButton.ColorState.Highlight}
            AddHandler BShare.Click, Sub() ShareScreenshotToFriend(LocalPath)
            BtnBar.Children.Add(BCopy)
            BtnBar.Children.Add(BShare)
            Inner.Children.Add(BtnBar)
            CardBorder.Child = Inner
            GridWrap.Children.Add(CardBorder)
        Next
        ScrollHost.Content = GridWrap
        Container.Children.Add(ScrollHost)
        Dim Dlg As New Window With {
            .Title = $"游戏截图相册（最近 {AllShots.Count} 张）",
            .Width = 530,
            .SizeToContent = SizeToContent.Height,
            .WindowStartupLocation = WindowStartupLocation.CenterOwner,
            .Owner = FrmMain,
            .ResizeMode = ResizeMode.NoResize
        }
        Dlg.SetResourceReference(Window.BackgroundProperty, "ColorBrushSurface")
        Dim CloseRow As New StackPanel With {.Margin = New Thickness(16)}
        CloseRow.Children.Add(Container)
        Dim BtnCloseDlg As New MyButton With {.Text = "关闭", .Height = 30, .Padding = New Thickness(16, 0, 16, 0), .HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 10, 0, 0)}
        AddHandler BtnCloseDlg.Click, Sub() Dlg.Close()
        CloseRow.Children.Add(BtnCloseDlg)
        Dlg.Content = CloseRow
        Dlg.ShowDialog()
    End Sub

    Private Shared Sub CopyScreenshotToClipboard(ShotPath As String)
        If String.IsNullOrWhiteSpace(ShotPath) OrElse Not File.Exists(ShotPath) Then Return
        Try
            Dim Bmp = SafeLoadBitmapOnLoad(ShotPath, 0)
            If Bmp IsNot Nothing Then
                Clipboard.SetImage(Bmp)
                Hint($"已复制截图「{Path.GetFileName(ShotPath)}」到剪贴板！", HintType.Green)
            End If
        Catch ex As Exception
            Hint($"复制截图失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    Private Shared Sub ShareScreenshotToFriend(ShotPath As String)
        If String.IsNullOrWhiteSpace(ShotPath) OrElse Not File.Exists(ShotPath) Then Return
        Dim FData = ModFriends.GetData()
        Dim Targets As New List(Of (IsGroup As Boolean, Id As String, Label As String))
        For Each F In FData.Friends
            Targets.Add((False, F.Id, $"[好友] {F.DisplayName}"))
        Next
        For Each G In FData.Groups
            Targets.Add((True, G.Id, $"[群聊] {G.DisplayName} ({G.Id})"))
        Next
        If Not Targets.Any() Then
            Hint("暂无已添加的好友或群聊，请先前往「好友」页面添加。", HintType.Blue)
            Return
        End If
        Dim Radios = Targets.Select(Function(t) CType(New MyRadioBox With {.Text = t.Label}, IMyRadio)).ToArray()
        If Radios.Any() Then CType(Radios(0), MyRadioBox).Checked = True
        Dim Sel = MyMsgBoxSelect(Radios, $"选择要将截图「{Path.GetFileName(ShotPath)}」加密发送给哪位好友或群聊：", "加密发送截图", "取消")
        If Not Sel.HasValue Then Return
        Dim Picked = Targets(Sel.Value)
        Dim FileBytes = File.ReadAllBytes(ShotPath)
        Dim SafeName = Path.GetFileName(ShotPath)
        Hint($"正在加密发送截图「{SafeName}」…", HintType.Blue)
        RunInNewThread(
        Sub()
            Dim FileUrl As String = "", FileKey As String = "", FileSha As String = ""
            Dim Err = ModFriends.UploadEncryptedBlob(FileBytes, FileUrl, FileKey, FileSha)
            If Err Is Nothing Then
                Dim Msg As New ModFriends.FriendMessage With {
                    .Kind = "file",
                    .Text = $"发送了游戏截图：{SafeName}",
                    .FileName = SafeName,
                    .FileSize = FileBytes.LongLength,
                    .FileUrl = FileUrl,
                    .FileKey = FileKey,
                    .FileSha256 = FileSha
                }
                Err = ModFriends.SendRichMessage(Picked.Id, Picked.IsGroup, Msg)
            End If
            RunInUi(
            Sub()
                If Err Is Nothing Then
                    Hint($"已向 {Picked.Label} 发送游戏截图！", HintType.Green)
                Else
                    Hint($"发送截图失败：{Err}", HintType.Red)
                End If
            End Sub)
        End Sub, "Share Screenshot Friend")
    End Sub

    Private Sub BtnDashGoLink_Click() Handles BtnDashGoLink.Click
        FrmMain.PageChange(FormMain.PageType.Link)
    End Sub
    Private Sub BtnDashGoFriends_Click() Handles BtnDashGoFriends.Click
        FrmMain.PageChange(FormMain.PageType.Friends)
    End Sub
    Private Sub BtnDashManageServers_Click() Handles BtnDashManageServers.Click
        FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupUI)
    End Sub
    Private Sub BtnDashCheckJava_Click() Handles BtnDashCheckJava.Click
        FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsJava)
    End Sub
    Private Sub BtnDashCheckCrash_Click() Handles BtnDashCheckCrash.Click
        FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsToolbox)
    End Sub

#End Region

    Private Sub InitUnusedPlaceholder()
    End Sub

#Region "主页"

    Private IsFirstHomepageRefresh As Boolean = True

    ''' <summary>
    ''' 刷新主页。
    ''' </summary>
    Private Sub Refresh() Handles Me.Loaded
        Dim DelayMs As Integer = If(IsFirstHomepageRefresh, 180, 0)
        IsFirstHomepageRefresh = False
        RunInThread(
        Sub()
            Try
                If DelayMs > 0 Then Thread.Sleep(DelayMs)
                SyncLock RefreshLock
                    RefreshReal()
                End SyncLock
            Catch ex As Exception
                Logger.Error(ex, "加载 PCL Linking 主页自定义信息失败", If(ModeDebug, LogBehavior.Alert, LogBehavior.Toast))
            End Try
        End Sub)
    End Sub
    Private Sub RefreshReal()
        Dim Content As String = Nothing, Url As String = Nothing
        Select Case Settings.Get(Of Integer)("UiCustomType")
            Case 1
                '加载本地文件
                Logger.Info("主页自定义数据来源：本地文件")
                Content = FileUtils.TryReadAsString(Paths.Base & "PCL Linking\Custom.xaml")
            Case 2
                '联网下载
                Url = Settings.Get(Of String)("UiCustomNet")
            Case 3
                '预设
                Select Case Settings.Get(Of Integer)("UiCustomPreset")
                    Case 0
                        Logger.Info("主页预设：你知道吗")
                        Content = "
                            <local:MyCard Title=""你知道吗？"" Margin=""0,0,0,15"">
                                <TextBlock Margin=""25,38,23,15"" FontSize=""13.5"" IsHitTestVisible=""False"" Text=""{hint}"" TextWrapping=""Wrap"" Foreground=""{DynamicResource ColorBrush1}"" />
                                <local:MyIconButton Height=""22"" Width=""22"" Margin=""9"" VerticalAlignment=""Top"" HorizontalAlignment=""Right"" 
                                    EventType=""刷新主页"" EventData=""/""
                                    Logo=""M512.0 838.3c-80.2 0-153.4-29.3-210.2-77.4l75.5-75.5c11.5-11.5 25.8-22.0 25.8-37.0a27.2 27.2 0 0 0-27.1-27.1H104.0c-27.1 0-27.1 23.9-27.1 27.1v271.9a27.1 27.1 0 0 0 27.1 27.1c15.0 0 27.8-16.6 42.5-31.2l77.9-77.9c76.6 67.7 177.1 108.9 287.4 108.9 221.7 0 404.5-166.0 431.2-380.6h-109.8c-25.9 154.2-159.7 271.9-321.3 271.9zM919.9 76.6c-15.0 0-27.8 16.6-42.5 31.3L799.5 185.8c-76.5-67.7-177.1-108.9-287.4-108.9-221.8 0-404.5 166.1-431.3 380.6H190.6c25.9-154.2 159.7-271.9 321.4-271.9 80.2 0 153.4 29.3 210.1 77.4l-75.5 75.5c-11.6 11.5-25.8 22.0-25.8 37.1a27.2 27.2 0 0 0 27.1 27.1h271.9c27.1 0 27.1-23.9 27.1-27.1V103.8a27.1 27.1 0 0 0-27.1-27.1z"" />
                            </local:MyCard>"
                    Case 1
                        Logger.Info("主页预设：回声洞")
                        Content = "
                            <local:MyCard Title=""回声洞"" Margin=""0,0,0,15"">
                                <TextBlock Margin=""25,38,23,15"" FontSize=""13.5"" IsHitTestVisible=""False"" Text=""{cave}"" TextWrapping=""Wrap"" Foreground=""{DynamicResource ColorBrush1}"" />
                                <local:MyIconButton Height=""22"" Width=""22"" Margin=""9"" VerticalAlignment=""Top"" HorizontalAlignment=""Right"" 
                                    EventType=""刷新主页"" EventData=""/""
                                    Logo=""M512.0 838.3c-80.2 0-153.4-29.3-210.2-77.4l75.5-75.5c11.5-11.5 25.8-22.0 25.8-37.0a27.2 27.2 0 0 0-27.1-27.1H104.0c-27.1 0-27.1 23.9-27.1 27.1v271.9a27.1 27.1 0 0 0 27.1 27.1c15.0 0 27.8-16.6 42.5-31.2l77.9-77.9c76.6 67.7 177.1 108.9 287.4 108.9 221.7 0 404.5-166.0 431.2-380.6h-109.8c-25.9 154.2-159.7 271.9-321.3 271.9zM919.9 76.6c-15.0 0-27.8 16.6-42.5 31.3L799.5 185.8c-76.5-67.7-177.1-108.9-287.4-108.9-221.8 0-404.5 166.1-431.3 380.6H190.6c25.9-154.2 159.7-271.9 321.4-271.9 80.2 0 153.4 29.3 210.1 77.4l-75.5 75.5c-11.6 11.5-25.8 22.0-25.8 37.1a27.2 27.2 0 0 0 27.1 27.1h271.9c27.1 0 27.1-23.9 27.1-27.1V103.8a27.1 27.1 0 0 0-27.1-27.1z"" />
                            </local:MyCard>"
                    Case 2
                        Logger.Info("主页预设：Minecraft 新闻")
                        Url = "https://mcnews.meloong.com"
                    Case 3
                        Logger.Info("主页预设：简单主页")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/d/Homepages/MFn233/Custom.xaml"
                    Case 4
                        Logger.Info("主页预设：每日整合包推荐")
                        Url = "https://pclsub.sodamc.com/"
                    Case 5
                        Logger.Info("主页预设：Minecraft 皮肤推荐")
                        Url = "https://forgepixel.com/pcl_sub_file"
                    Case 6
                        Logger.Info("主页预设：OpenBMCLAPI 仪表盘 Lite")
                        Url = "https://pcl-bmcl.milu.ink/"
                    Case 7
                        Logger.Info("主页预设：主页市场")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/p/Homepages/Homepage.Market/Custom.xaml"
                    Case 8
                        Logger.Info("主页预设：更新日志")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/d/Homepages/Joker2184/UpdateHomepage.xaml"
                    Case 9
                        Logger.Info("主页预设：PCL Linking 新功能说明书")
                        Url = "https://raw.gitcode.com/WForst-Breeze/WhatsNewPCL/raw/main/Custom.xaml"
                    Case 10
                        Logger.Info("主页预设：OpenMCIM Dashboard")
                        Url = "https://files.mcimirror.top/PCL"
                    Case 11
                        Logger.Info("主页预设：杂志主页")
                        Url = "https://gh-proxy.com/https://github.com/Neclyon/Magazine-Homepage-PCL/raw/main/output/Custom.xaml"
                    Case 12
                        Logger.Info("主页预设：PCL Linking GitHub 仪表盘")
                        Url = "https://ddf.pcl-community.top/Custom.xaml"
                    Case 13
                        Logger.Info("主页预设：PCL Linking 更新摘要")
                        Url = "https://raw.gitcode.com/ENC_Euphony/PCL-AI-Summary-HomePage/raw/master/Custom.xaml"
                    Case 14
                        Logger.Info("主页预设：今日新闻热点")
                        Url = "https://pcl.wyc-w.top/index.xaml"
                    Case 15
                        Logger.Info("主页预设：Minecraft 芝士站")
                        Url = "https://mkss-services.awaeric.xyz"
                    Case 16
                        Logger.Info("主页预设：整合包推荐引擎")
                        Url = "https://qawsedrftgyhujiko.fun/pcl2/Custom.xaml"
                    Case 17
                        Logger.Info("主页预设：Bangumi 番剧主页")
                        Url = "https://bangumi.p.kaphia.top"
                    Case 18
                        Logger.Info("主页预设：Bilibili 热门")
                        Url = "https://bilibili.p.kaphia.top"
                    Case 19
                        Logger.Info("主页预设：Music 云音乐热门")
                        Url = "https://cloudmusic.p.kaphia.top"
                    Case 20
                        Logger.Info("主页预设：模组推荐")
                        Url = "https://g-fish.dpdns.org/download/ModPage.xaml"
                    Case 21
                        Logger.Info("主页预设：每日游戏推荐")
                        Url = "https://pcl.xn--9iq209asnop94b.top/download/GamePage.xaml"
                    Case 22
                        Logger.Info("主页预设：Wallpaper 每日壁纸")
                        Url = "https://wallpaper.p.kaphia.top"
                    Case 23
                        Logger.Info("主页预设：Weather 天气预报")
                        Url = "https://weather-p.kaphia.top/{variable:PCLDailyWeatherPage:choose}.xaml"
                    Case 24
                        Logger.Info("主页预设：新一代狗屁王大杂烩主页")
                        Url = "https://end.g-fish.dpdns.org/Custom.xaml"
                End Select
        End Select
        '联网下载
        If Not String.IsNullOrWhiteSpace(Url) Then
            '替换自定义变量与设置
            Url = ArgumentReplace(Url, AddressOf WebUtility.HtmlEncode)
            If Url = Settings.Get(Of String)("CacheSavedPageUrl") AndAlso FileUtils.Exists(PathTemp & "Cache\Custom.xaml") Then
                '缓存可用
                Logger.Info("主页自定义数据来源：联网缓存文件")
                Content = FileUtils.TryReadAsString(PathTemp & "Cache\Custom.xaml")
                '后台更新缓存
                OnlineLoader.Start((Url, False))
            Else
                '缓存不可用
                Logger.Info("主页自定义数据来源：联网全新下载")
                Hint("正在加载主页……")
                RunInUiWait(Sub() LoadContent(Nothing)) '在加载结束前清空页面
                Settings.Set("CacheSavedPageVersion", "")
                OnlineLoader.Start((Url, True)) '下载完成后将会再次触发更新
                Return
            End If
        End If
        '低优先级同步到 UI，避免抢占窗口进场与切换动画帧
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, New Action(Sub() LoadContent(Content)))
    End Sub
    Private RefreshLock As New Object

    '联网获取主页文件
    Private OnlineLoader As New LoaderTask(Of (Address As String, ShouldRefresh As Boolean), Integer)("下载主页", AddressOf OnlineLoaderSub) With {.ReloadTimeout = 10 * 60 * 1000}
    Private Sub OnlineLoaderSub(Task As LoaderTask(Of (Address As String, ShouldRefresh As Boolean), Integer))
        Dim Address As String = Task.Input.Address '#3721 中连续触发两次导致内容变化
        Dim ShouldRefresh As Boolean = Task.Input.ShouldRefresh
        Try
            '获取版本校验地址
            Dim VersionAddress As String
            If Address.Contains(".xaml") Then
                VersionAddress = Address.Replace(".xaml", ".xaml.ini")
            Else
                VersionAddress = Address.BeforeFirst("?")
                If Not VersionAddress.EndsWithF("/") Then VersionAddress += "/"
                VersionAddress += "version"
                If Address.Contains("?") Then VersionAddress += "?" & Address.AfterFirst("?")
            End If
            '校验版本
            Dim Version As String = ""
            Try
                Version = NetRequestByClientRetry(VersionAddress)
                If Version.Length > 1000 Then Throw New Exception($"获取的主页版本过长（{Version.Length} 字符）")
                Dim CurrentVersion As String = Settings.Get(Of String)("CacheSavedPageVersion")
                If Version <> "" AndAlso CurrentVersion <> "" AndAlso Version = CurrentVersion Then
                    Logger.Info($"当前缓存的主页已为最新，当前版本：{Version}，检查源：{VersionAddress}")
                    Return
                End If
                Logger.Info($"需要下载联网主页，当前版本：{Version}，检查源：{VersionAddress}")
            Catch exx As Exception
                Logger.Warn(exx, $"联网获取主页版本失败")
                Logger.Info($"无法检查联网主页版本，将直接下载，检查源：{VersionAddress}")
            End Try
            '实际下载
            Dim FileContent As String = NetRequestByClientRetry(Address)
            Logger.Info($"已联网下载主页，内容长度：{FileContent.Length}，来源：{Address}")
            Settings.Set("CacheSavedPageUrl", Address)
            Settings.Set("CacheSavedPageVersion", Version)
            FileUtils.Write(PathTemp & "Cache\Custom.xaml", FileContent)
            '若内容变更则要求刷新
            If LoadedContentHash <> FileContent.GetStableHashCode() AndAlso ShouldRefresh Then Refresh()
        Catch ex As Exception
            Logger.Error(ex, $"下载主页失败（{Address}）", If(ModeDebug, LogBehavior.Alert, LogBehavior.Toast))
        End Try
    End Sub

    ''' <summary>
    ''' 立即强制刷新主页。
    ''' 必须在 UI 线程调用。
    ''' </summary>
    Public Sub ForceRefresh() Implements IRefreshable.Refresh
        Logger.Info("要求强制刷新主页")
        ClearCache()
        '实际的刷新
        If FrmMain.PageCurrent.Page = FormMain.PageType.Launch Then
            PanBack.ScrollToHome()
            Refresh()
            RefreshDashboard(ForceProbeServers:=True)
        Else
            FrmMain.PageChange(FormMain.PageType.Launch)
        End If
    End Sub

    ''' <summary>
    ''' 清空主页缓存信息。
    ''' </summary>
    Private Sub ClearCache()
        LoadedContentHash = Nothing
        OnlineLoader.Input = ("", True)
        Settings.Set("CacheSavedPageUrl", "")
        Settings.Set("CacheSavedPageVersion", "")
        Logger.Info("已清空主页缓存")
    End Sub

    ''' <summary>
    ''' 从文本内容中加载主页。
    ''' 必须在 UI 线程调用。
    ''' </summary>
    Private Sub LoadContent(Content As String)
        Try
            SyncLock LoadContentLock
                '如果加载目标内容一致则不加载
                Dim Hash = If(Content, "").GetStableHashCode()
                If Hash = LoadedContentHash Then Return
                LoadedContentHash = Hash
                '实际加载内容
                PanCustom.Children.Clear()
                If String.IsNullOrWhiteSpace(Content) Then
                    Logger.Info($"实例化：清空主页 UI，来源为空")
                    Return
                End If
                Dim LoadStartTime As Date = Date.Now
                '修改时应同时修改 PageOtherHelpDetail.Init
                Content = ArgumentReplace(Content, AddressOf StringUtils.XmlEscape)
                Do While Content.Contains("xmlns")
                    Content = Content.RegexReplace("xmlns[^""']*(""|')[^""']*(""|')", "").Replace("xmlns", "") '禁止声明命名空间
                Loop
                Content = "<StackPanel xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:sys=""clr-namespace:System;assembly=mscorlib"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" xmlns:local=""clr-namespace:PCL;assembly=PCLLK"" xmlns:core=""clr-namespace:MeloongCore;assembly=MeloongCore"" xmlns:corewpf=""clr-namespace:MeloongCore.Wpf;assembly=MeloongCore.Wpf"">" & Content & "</StackPanel>"
                Logger.Info($"实例化：加载主页 UI 开始，最终内容长度：{Content.Count}")
                PanCustom.Children.Add(GetObjectFromXML(Content))
                '加载计时
                Dim LoadCostTime = Math.Round((Date.Now - LoadStartTime).TotalMilliseconds)
                Logger.Info($"实例化：加载主页 UI 完成，耗时 {LoadCostTime}ms")
                If LoadCostTime > 3000 Then Hint($"主页加载过于缓慢（花费了 {Math.Round(LoadCostTime / 1000, 1)} 秒），请向主页作者反馈此问题，或暂时停止使用该主页")
            End SyncLock
        Catch ex As Exception
            Logger.Warn(ex, $"加载失败的主页内容：{vbCrLf}{Content}")
            OnLoadContentFailed(ex)
        End Try
    End Sub
    ''' <summary>
    ''' 加载主页失败时调用。
    ''' </summary>
    Private Sub OnLoadContentFailed(ex As Exception)
        If ModeDebug OrElse Settings.Get(Of Integer)("UiCustomType") = 1 Then
            Logger.Warn(ex, "加载主页失败")
            If MyMsgBox(If(TypeOf ex Is UnauthorizedAccessException, ex.Message, $"主页内容编写有误，请根据下列错误信息进行检查：{vbCrLf}{ex.GetDisplay(False)}"),
                        "加载主页失败", "重试", "取消") = 1 Then ForceRefresh()
        Else
            Logger.Error(ex, "加载主页失败", LogBehavior.Toast)
        End If
    End Sub
    ''' <summary>
    ''' 捕获主页在 Measure 和 Arrange 阶段抛出的异常。
    ''' </summary>
    Private Sub DispatcherUnhandledException(sender As Object, e As DispatcherUnhandledExceptionEventArgs) Implements IDispatcherUnhandledException.DispatcherUnhandledException
        If TypeOf e.Exception IsNot Markup.XamlParseException Then Return
        e.Handled = True
        LoadContent(Nothing)
        OnLoadContentFailed(e.Exception)
    End Sub

    Private LoadedContentHash As ULong? = Nothing
    Private LoadContentLock As New Object

#End Region

End Class
