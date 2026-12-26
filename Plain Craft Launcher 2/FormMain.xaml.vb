Imports System.ComponentModel
Imports System.Windows.Interop

Public Class FormMain

#Region "基础"

    '窗口加载
    Private IsWindowLoadFinished As Boolean = False
    Public Sub New()
        ApplicationStartTick = GetTimeMs()
        '窗体参数初始化
        FrmMain = Me
        FrmLaunchLeft = New PageLaunchLeft
        FrmLaunchRight = New PageLaunchRight
        '版本号改变
        Dim LastVersion As Integer = Settings.Get(Of Integer)("SystemLastVersionReg")
        If LastVersion < VersionCode Then
            '触发升级
            UpgradeSub(LastVersion)
        ElseIf LastVersion > VersionCode Then
            '触发降级
            DowngradeSub(LastVersion)
        End If
        '版本隔离设置迁移
        If Not Settings.HasSaved("LaunchArgumentIndieV2") Then
            If Settings.HasSaved("LaunchArgumentIndie") Then
                Logger.Info("从老 PCL Linking 迁移版本隔离")
                Settings.Set("LaunchArgumentIndieV2", Settings.Get(Of Integer)("LaunchArgumentIndie"))
            ElseIf HasIniKey("Setup", "LaunchVersionSelect") Then
                Logger.Info("从老 PCL Linking 升级，但此前未调整版本隔离，使用老的版本隔离默认值")
                Settings.Set("LaunchArgumentIndieV2", Settings.GetDefault("LaunchArgumentIndie"))
            Else
                Logger.Info("全新的 PCL Linking，使用新的版本隔离默认值")
                Settings.Set("LaunchArgumentIndieV2", Settings.GetDefault("LaunchArgumentIndieV2"))
            End If
        End If
        '刷新主题
        ThemeCheckAll(False)
        ThemeRefresh(Settings.Get(Of Integer)("UiLauncherTheme"))
        '注册拖拽事件（不能直接加 Handles，否则没用；#6340）
        [AddHandler](DragDrop.DragEnterEvent, New DragEventHandler(AddressOf HandleDrag), handledEventsToo:=True)
        [AddHandler](DragDrop.DragOverEvent, New DragEventHandler(AddressOf HandleDrag), handledEventsToo:=True)
        '加载 UI
        InitializeComponent()
        Opacity = 0
        '开启管理员权限下的文件拖拽
        If WindowsUtils.HasAdminRole() Then
            Static Helper As New DragHelper
            AddHandler SourceInitialized,
            Sub()
                Dim WpfHelper As New WindowInteropHelper(Me)
                Helper.HwndIntPtrSource = HwndSource.FromHwnd(WpfHelper.Handle)
                Helper.AddHook()
            End Sub
            AddHandler Closing, Sub() Helper.RemoveDragHook()
            AddHandler Helper.DragDrop, Sub() FileDrag(Helper.DropFilePaths)
        End If
        '切换到首页
        If Not IsNothing(FrmLaunchLeft.Parent) Then FrmLaunchLeft.SetValue(ContentPresenter.ContentProperty, Nothing)
        If Not IsNothing(FrmLaunchRight.Parent) Then FrmLaunchRight.SetValue(ContentPresenter.ContentProperty, Nothing)
        PanMainLeft.Child = FrmLaunchLeft
        PageLeft = FrmLaunchLeft
        PanMainRight.Child = FrmLaunchRight
        PageRight = FrmLaunchRight
        FrmLaunchRight.PageState = MyPageRight.PageStates.ContentStay
        '模式提醒
        If BuildType = BuildTypes.Debug Then Hint("[开发者模式] PCL Linking 正以开发者模式运行，这可能会造成严重的性能下降，请务必立即向开发者反馈此问题！", HintType.Red)
        If ModeDebug Then Hint("[调试模式] PCL Linking 正以调试模式运行，这可能会导致性能下降，若无必要请不要开启！")
        '尽早执行的加载池
        McFolderListLoader.Start(0) '为了让下载已存在文件检测可以正常运行，必须跑一次；为了让启动按钮尽快可用，需要尽早执行；为了与 PageLaunchLeft 联动，需要为 0 而不是 GetUuid

        Logger.Info($"第二阶段加载用时：{GetTimeMs() - ApplicationStartTick} ms")
    End Sub
    Private Sub FormMain_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        ApplicationStartTick = GetTimeMs()
        Handle = New WindowInteropHelper(Me).Handle
        '读取关键外观设置（阶段 0：仅保留首帧显示所需的轻量状态）
        UpdateBackgroundAndTitleBar()
        'PCL Linking：早期版本曾把联机页与联机设置页强制隐藏，现在它们已恢复，清掉残留的隐藏标记
        If Settings.Get(Of Boolean)("UiHiddenPageLink") Then Settings.Set("UiHiddenPageLink", False)
        If Settings.Get(Of Boolean)("UiHiddenSetupLink") Then Settings.Set("UiHiddenSetupLink", False)
        If {"LML Pro", "LML", "PCL L"}.Contains(Settings.Get(Of String)("UiLogoText")) Then Settings.Set("UiLogoText", "PCL Linking")
        PageSetupUI.HiddenRefresh()
        '扩展按钮
        BtnExtraDownload.ShowCheck = AddressOf BtnExtraDownload_ShowCheck
        BtnExtraBack.ShowCheck = AddressOf BtnExtraBack_ShowCheck
        BtnExtraApril.ShowCheck = AddressOf BtnExtraApril_ShowCheck
        BtnExtraShutdown.ShowCheck = AddressOf BtnExtraShutdown_ShowCheck
        BtnExtraGameLog.ShowCheck = AddressOf BtnExtraGameLog_ShowCheck
        BtnExtraApril.ShowRefresh()
        '初始化尺寸改变
        Dim Resizer As New MyResizer(Me)
        Resizer.addResizerDown(ResizerB)
        Resizer.addResizerLeft(ResizerL)
        Resizer.addResizerLeftDown(ResizerLB)
        Resizer.addResizerLeftUp(ResizerLT)
        Resizer.addResizerRight(ResizerR)
        Resizer.addResizerRightDown(ResizerRB)
        Resizer.addResizerRightUp(ResizerRT)
        Resizer.addResizerUp(ResizerT)
        'PCL Linking：标题栏 Logo 由「PCL Linking」描边路径绘制（原版的 PLC 彩蛋已移除）
        '加载窗口
        ThemeRefreshMain()
        ApplyTypographyAndDensity()
        RefreshBackgroundAutoRotate()
        Try
            Dim MaxWorkW = Math.Max(MinWidth, GetWPFSize(My.Computer.Screen.WorkingArea.Width) - 24)
            Dim MaxWorkH = Math.Max(MinHeight, GetWPFSize(My.Computer.Screen.WorkingArea.Height) - 24)
            Height = Math.Max(MinHeight, Math.Min(MaxWorkH, Settings.Get(Of Integer)("WindowHeight")))
            Width = Math.Max(MinWidth, Math.Min(MaxWorkW, Settings.Get(Of Integer)("WindowWidth")))
        Catch ex As Exception '修复 #2019
            Logger.Error(ex, "读取窗口默认大小失败", LogBehavior.Toast)
            Height = MinHeight + 100
            Width = MinWidth + 100
        End Try
        'MinHeight = 50
        'MinWidth = 50
        Topmost = False
        If FrmStart IsNot Nothing Then FrmStart.Close(New TimeSpan(0, 0, 0, 0, 260 / AniSpeed))
        '更改窗口
        Top = (GetWPFSize(My.Computer.Screen.WorkingArea.Height) - Height) / 2
        Left = (GetWPFSize(My.Computer.Screen.WorkingArea.Width) - Width) / 2
        IsSizeSaveable = True
        ShowWindowToTop()
        Dim HwndSource As Interop.HwndSource = PresentationSource.FromVisual(Me)
        HwndSource.AddHook(New Interop.HwndSourceHook(AddressOf WndProc))
        '阶段 0 轻量丝滑进场动画：取消全窗旋转，降低透明合成帧耗时；非关键项在动画收尾后分步加载
        AniStart({
            AaCode(Sub() AniControlEnabled -= 1, 20),
            AaOpacity(Me, Settings.Get(Of Integer)("UiLauncherTransparent") / 1000 + 0.4, 200, 20),
            AaDouble(Sub(i) TransformPos.Y += i, -TransformPos.Y, 260, 20, New AniEaseOutFluent(AniEasePower.Weak)),
            AaCode(
            Sub()
                PanBack.RenderTransform = Nothing
                IsWindowLoadFinished = True
                Logger.Info($"DPI：{DPI}，系统版本：{Environment.OSVersion.VersionString}，PCL Linking 位置：{PathExe}")
                StartStagedStartupInit()
            End Sub, , True)
        }, "Form Show")
        'Timer 启动
        AniStart()
        TimerMainStart()

        Logger.Info($"第三阶段加载用时：{GetTimeMs() - ApplicationStartTick} ms")
    End Sub

    Private HasStartedStagedInit As Boolean = False
    ''' <summary>
    ''' 分步启动非首帧必需的模块（阶段 1 UI 附属项 + 阶段 2 后台服务与加载池），避免抢占窗口进场动画帧。
    ''' </summary>
    Private Sub StartStagedStartupInit()
        If HasStartedStagedInit Then Return
        HasStartedStagedInit = True

        '阶段 1：低优先级恢复背景、全局热键与好友提醒监听
        Dispatcher.BeginInvoke(Threading.DispatcherPriority.Background,
        New Action(
        Sub()
            Try
                PageSetupUI.BackgroundRefresh(False, True)
            Catch ex As Exception
                Logger.Warn(ex, "分步加载背景失败")
            End Try
            Try
                HotkeysInit(Me)
            Catch ex As Exception
                Logger.Warn(ex, "分步初始化快捷键失败")
            End Try
            Try
                Dim BurstCount As Integer = 0
                Dim BurstResetTick As Long = 0
                AddHandler ModFriends.FriendMessageReceived,
                    Sub(Msg As ModFriends.FriendMessage)
                        If IsProgramEnding Then Return
                        RunInUi(
                            Sub()
                                If IsProgramEnding Then Return
                                Dim NowTk = Environment.TickCount
                                If Math.Abs(NowTk - BurstResetTick) > 1500 Then
                                    BurstCount = 0
                                    BurstResetTick = NowTk
                                End If
                                BurstCount += 1
                                Dim SenderLabel As String
                                If Msg.IsGroup Then
                                    Dim Grp = ModFriends.FindGroup(Msg.PeerId)
                                    Dim GrpTitle = If(Grp Is Nothing OrElse String.IsNullOrWhiteSpace(Grp.Name), Msg.PeerId, Grp.Name)
                                    SenderLabel = $"[群聊 {GrpTitle}] {Msg.SenderName}"
                                Else
                                    Dim F = ModFriends.FindFriend(Msg.PeerId)
                                    SenderLabel = "好友 " & If(F Is Nothing OrElse String.IsNullOrWhiteSpace(F.Remark), Msg.PeerId, F.Remark)
                                End If
                                If BurstCount <= 3 AndAlso (ModWatcher.HasRunningMinecraft OrElse Not Me.IsActive OrElse Me.WindowState = WindowState.Minimized) Then
                                    WinInGameOverlay.ShowMessageToast(Msg)
                                End If
                                If BurstCount > 3 AndAlso Msg.Kind <> "invite" AndAlso Msg.Kind <> "inst_sync" AndAlso Msg.Kind <> "group_invite" Then
                                    If BurstCount = 4 AndAlso Not PageCurrent = PageType.Friends Then
                                        Hint($"收到多条离线好友/群聊消息，请前往「好友」页面查看！", HintType.Blue)
                                    End If
                                ElseIf Msg.Kind = "invite" Then
                                    Hint($"{SenderLabel} 发来联机邀请，请到「好友」页面点击加入！", HintType.Green)
                                ElseIf Msg.Kind = "inst_sync" Then
                                    Hint($"{SenderLabel} 推送了实例同步：{Msg.SyncChannel} (r{Msg.SyncRev})", HintType.Green)
                                ElseIf Msg.Kind = "file" AndAlso Not PageCurrent = PageType.Friends Then
                                    Hint($"{SenderLabel} 发送了加密文件：{Msg.FileName}", HintType.Blue)
                                ElseIf Msg.Kind = "group_invite" Then
                                    Hint($"{SenderLabel} 邀请你加入群聊「{Msg.GroupInviteName}」，请到「好友」页确认！", HintType.Green)
                                ElseIf Not PageCurrent = PageType.Friends Then
                                    Dim Preview = If(Msg.Text, "").Replace(vbCr, " ").Replace(vbLf, " ").Trim()
                                    If Preview.Length > 24 Then Preview = Preview.Substring(0, 24) & "…"
                                    Hint($"{SenderLabel}：{Preview}", HintType.Blue)
                                End If
                            End Sub)
                    End Sub
                AddHandler ModFriends.MessagesChanged,
                    Sub()
                        If IsProgramEnding Then Return
                        RunInUi(AddressOf RefreshFriendsUnreadBadge)
                    End Sub
                RunInNewThread(
                    Sub()
                        Thread.Sleep(600)
                        If IsProgramEnding Then Return
                        Try
                            ModFriends.GetData()
                            ModInstanceSync.Init()
                            RunInUi(AddressOf RefreshFriendsUnreadBadge)
                            ModFriends.StartPolling()
                            ModInstanceSync.RunStartupAutoSyncAsync()
                        Catch ex As Exception
                            Logger.Warn(ex, "分步初始化好友系统失败")
                        End Try
                    End Sub, "Staged Friends & Sync Init")
            Catch ex As Exception
                Logger.Warn(ex, "分步初始化好友系统失败")
            End Try
            Try
                StartLaunchPipeListener()
                If PendingCliLaunch IsNot Nothing Then
                    Dim Req = PendingCliLaunch
                    PendingCliLaunch = Nothing
                    ExecuteCliLaunchRequest(Req)
                End If
            Catch ex As Exception
                Logger.Warn(ex, "初始化命令行快捷启动监听失败")
            End Try
        End Sub))

        '阶段 2：后台低优先级加载音乐、协议检查、Java 搜索与在线清单（错峰 500ms 避免抢占首帧）
        RunInNewThread(
        Sub()
            Thread.Sleep(500)
            RunInUi(Sub()
                        Try
                            MusicRefreshPlay(False, True)
                        Catch ex As Exception
                            Logger.Warn(ex, "分步初始化音乐失败")
                        End Try
                    End Sub)
            'EULA 提示
            Const EulaVersion As Integer = 2
            If Settings.Get(Of Integer)("SystemEulaVersion") < EulaVersion Then
                Select Case MyMsgBox(
                    If(Settings.Get(Of Integer)("SystemEulaVersion") = 0,
                        "在使用 PCL Linking修改版 前，请先阅读用户协议与免责声明。",
                        $"PCL Linking修改版 的用户协议与免责声明已更新。{vbCrLf}请阅读更新后的用户协议与免责声明。"),
                        "协议授权", "同意", "拒绝", "查看用户协议与免责声明",
                        Button3Action:=Sub() MyMsgBox(
                            "PCL Linking修改版 是基于 PCL 2.14.0.0 开源版二次开发的非盈利爱好者增强启动器，可与官方 PCL 共存（日常使用也建议使用官方 PCL）。" & vbCrLf & vbCrLf &
                            "1. 本软件与 Mojang、Microsoft 无官方授权或隶属关系，请支持并持有合法 Minecraft 授权。" & vbCrLf &
                            "2. 联机、好友聊天与公共节点仅作技术辅助，不提供商业稳定性保障；使用联机与社交功能请遵守中国法律法规，风险由用户自行承担。" & vbCrLf &
                            "3. 点击「同意」即表示你已阅读并接受上述协议与免责声明，详情可在「设置 → 版本与关于」中查看。",
                            "用户协议与免责声明", "关闭"))
                    Case 1
                        Settings.Set("SystemEulaVersion", EulaVersion)
                    Case 2
                        EndProgram(False)
                End Select
            End If
            '首次启动提醒 PCL 二次开发说明
            If Not Settings.Get(Of Boolean)("SystemPclNoticeShown") Then
                MyMsgBox("PCL Linking基于PCL2.14.0.0开源版二次开发，建议使用PCL并支持原作者", "关于本分支")
                Settings.Set("SystemPclNoticeShown", True)
            End If
            '启动加载器池
            Try
                JavaInit() '延后到同意协议后再执行，避免在初次启动时进行进程操作
                Thread.Sleep(100)
                DlClientListMojangLoader.Start(1) 'PCL Linking 会同时根据这里的加载结果决定是否使用官方源进行下载
                RunCountSub()
                ServerLoader.Start()
                RunInNewThread(AddressOf TryClearTaskTemp, "TryClearTaskTemp", ThreadPriority.BelowNormal)
            Catch ex As Exception
                Logger.Error(ex, "初始化加载池运行失败")
            End Try
            'PCL Linking：仅在未开启“保留回退备份”时清理上次自动覆盖更新残留的 .old，并清理临时缓存的旧 exe
            Try
                Dim OldSelfExe = PathExe & ".old"
                If Not Settings.Get(Of Boolean)("SystemKeepUpdateBackup") AndAlso IO.File.Exists(OldSelfExe) Then IO.File.Delete(OldSelfExe)
                Dim CacheDir = IO.Path.Combine(PathTemp, "Cache")
                If IO.Directory.Exists(CacheDir) Then
                    For Each OldTmp In IO.Directory.GetFiles(CacheDir, "PCLLK_Old_*.exe")
                        Try : IO.File.Delete(OldTmp) : Catch : End Try
                    Next
                    For Each OldRb In IO.Directory.GetFiles(CacheDir, "PCLLK_Rollback_*.exe")
                        Try : IO.File.Delete(OldRb) : Catch : End Try
                    Next
                End If
            Catch
            End Try
            'PCL Linking：自动更新 / 启动时检查 GitHub Releases 最新版本
            Dim IsSmokeTestMode = Environment.GetCommandLineArgs().Any(Function(a) a.Equals("--test", StringComparison.OrdinalIgnoreCase))
            Dim AutoUpdateEnabled = Settings.Get(Of Boolean)("SystemAutoUpdate")
            If Not IsSmokeTestMode AndAlso (AutoUpdateEnabled OrElse Settings.Get(Of Boolean)("SystemCheckUpdateOnStartup")) Then
                RunInUi(Sub() PageSetupAbout.CheckGitHubUpdateAsync(SilentIfLatest:=True, AutoDownloadAndApply:=AutoUpdateEnabled))
            End If
            If Not IsSmokeTestMode Then
                RunInUi(AddressOf ShowFirstRunGuideIfNeeded)
            End If
            '上报（已禁用）
            Telemetry("启动")
            'PCL Linking：已移除开源版功能缺失提示
        End Sub, "初始化", ThreadPriority.Lowest)
    End Sub
    '根据打开次数触发的事件
    Private Sub RunCountSub()
        Settings.Set("SystemCount", Settings.Get(Of Integer)("SystemCount") + 1)
    End Sub
    '升级与降级事件
    Private Sub UpgradeSub(LastVersionCode As Integer)
        Logger.Info($"版本号从 {LastVersionCode} 升高到 {VersionCode}")
        Settings.Set("SystemLastVersionReg", VersionCode)
        '检查有记录的最高版本号
        Dim HighestVersionCode As Integer
        Const SettingKey = If(BuildType = BuildTypes.Snapshot, "SystemHighestAlphaVersionReg", "SystemHighestBetaVersionReg")
        HighestVersionCode = Settings.Get(Of Integer)(SettingKey)
        If HighestVersionCode < VersionCode Then
            Settings.Set(SettingKey, VersionCode)
            Logger.Info($"最高版本号从 {HighestVersionCode} 升高到 {VersionCode}")
        End If
        '被移除的窗口设置选项
        If Settings.Get(Of Integer)("LaunchArgumentWindowType") = 5 Then Settings.Set("LaunchArgumentWindowType", 1)
        '迁移自定义皮肤到程序同级 PCL Linking 文件夹
        If FileUtils.Exists(Paths.AppDataThenName & "CustomSkin.png") AndAlso Not FileUtils.Exists(Paths.BaseThenName & "CustomSkin.png") Then
            FileUtils.Copy(Paths.AppDataThenName & "CustomSkin.png", Paths.BaseThenName & "CustomSkin.png")
            Logger.Info("已迁移离线自定义皮肤到 PCL Linking 文件夹 (AppData)")
        End If
        If FileUtils.Exists(PathTemp & "CustomSkin.png") AndAlso Not FileUtils.Exists(Paths.BaseThenName & "CustomSkin.png") Then
            FileUtils.Copy(PathTemp & "CustomSkin.png", Paths.BaseThenName & "CustomSkin.png")
            Logger.Info("已迁移离线自定义皮肤到 PCL Linking 文件夹 (Temp)")
        End If
        'Mod 命名设置迁移
        If Settings.HasSaved("ToolDownloadTranslate") AndAlso Not Settings.HasSaved("ToolDownloadTranslateV2") Then
            Settings.Set("ToolDownloadTranslateV2", Settings.Get(Of Integer)("ToolDownloadTranslate") + 1)
            Logger.Info("已从老版本迁移 Mod 命名设置")
        End If
        '重置 JVM 参数设置
        If LastVersionCode <= 381 AndAlso Settings.HasSaved("LaunchAdvanceJvm") AndAlso
           If(Settings.Get(Of String)("LaunchAdvanceJvm"), "").Replace("-XX:+UseG1GC ", "").Replace("-XX:-UseAdaptiveSizePolicy ", "").Trim = Settings.GetDefault("LaunchAdvanceJvm") Then
            Settings.Reset("LaunchAdvanceJvm")
            Logger.Info("已重置 JVM 参数设置")
        End If
    End Sub
    Private Sub DowngradeSub(LastVersionCode As Integer)
        Logger.Info($"版本号从 {LastVersionCode} 降低到 {VersionCode}")
        Settings.Set("SystemLastVersionReg", VersionCode)
    End Sub

#End Region

#Region "自定义窗口"

    '关闭
    Private Sub FormMain_Closing(sender As Object, e As CancelEventArgs) Handles Me.Closing
        EndProgram(True)
        e.Cancel = True
    End Sub
    Private _IsEndProgramEntered As Integer = 0
    ''' <summary>
    ''' 正常关闭程序。程序将在执行此方法后约 0.3s 退出。
    ''' </summary>
    ''' <param name="SendWarning">是否在还有下载任务未完成时发出警告。</param>
    Public Sub EndProgram(SendWarning As Boolean)
        If Threading.Interlocked.Exchange(_IsEndProgramEntered, 1) = 1 Then Return
        '强行结束下载任务？
        If HasDownloadingTask() Then
            If SendWarning AndAlso MyMsgBox("还有下载任务尚未完成，是否确定退出？", "提示", "确定", "取消") = 2 Then
                Threading.Interlocked.Exchange(_IsEndProgramEntered, 0)
                Return
            End If
        End If
        '关闭联机？
        If FrmLinkMain?.TryExit(Not SendWarning, True) Then
            Threading.Interlocked.Exchange(_IsEndProgramEntered, 0)
            Return
        End If
        IsProgramEnding = True
        If _MainAtmosphere IsNot Nothing Then _MainAtmosphere.Dispose()
        If _BgRotateTimer IsNot Nothing Then _BgRotateTimer.Stop()
        If HasDownloadingTask() Then
            RunInNewThread(
            Sub()
                Logger.Info("正在强行停止任务")
                For Each Task As LoaderBase In LoaderTaskbar.ToList()
                    Task.Cancel()
                Next
            End Sub, "强行停止下载任务")
        End If
        ModFriends.StopPolling()
        '注销快捷键与结束本地服务端子进程
        RunInUiWait(Sub() HotkeysDispose())
        WinInGameOverlay.CloseOverlay()
        PageToolsServer.CleanupRunningServer()
        '关闭
        RunInUiWait(
        Sub()
            IsHitTestVisible = False
            If PanBack.RenderTransform Is Nothing Then
                Dim TransformPos As New TranslateTransform(0, 0)
                Dim TransformRotate As New RotateTransform(0)
                Dim TransformScale As New ScaleTransform(1, 1)
                PanBack.RenderTransform = New TransformGroup() With {.Children = New TransformCollection({TransformRotate, TransformPos, TransformScale})}
                AniStart({
                    AaOpacity(Me, -Opacity, 140, 40, New AniEaseOutFluent(AniEasePower.Weak)),
                    AaDouble(
                    Sub(i)
                        TransformScale.ScaleX += i
                        TransformScale.ScaleY += i
                    End Sub, 0.88 - TransformScale.ScaleX, 180),
                    AaDouble(Sub(i) TransformPos.Y += i, 20 - TransformPos.Y, 180, 0, New AniEaseOutFluent(AniEasePower.Weak)),
                    AaDouble(Sub(i) TransformRotate.Angle += i, 0.6 - TransformRotate.Angle, 180, 0, New AniEaseInoutFluent(AniEasePower.Weak)),
                    AaCode(
                    Sub()
                        IsHitTestVisible = False
                        Top = -10000
                        ShowInTaskbar = False
                    End Sub, 210),
                    AaCode(AddressOf EndProgramForce, 230)
                }, "Form Close")
            Else
                EndProgramForce()
            End If
            Logger.Info("收到关闭指令")
        End Sub)
    End Sub
    Private Shared IsLogShown As Boolean = False
    Public Shared Sub EndProgramForce(Optional ReturnCode As ProcessReturnValues = ProcessReturnValues.Success)
        On Error Resume Next
        IsProgramEnding = True
        AniControlEnabled += 1
        ModFriends.StopPolling()
        ModWatcher.FlushActivePlaytimeSessions()
        PageToolsServer.CleanupRunningServer()
        If Windows.Application.Current?.Dispatcher?.CheckAccess() Then HotkeysDispose()
        PageLinkMain.ProcessStop()
        If IsUpdateWaitingRestart Then UpdateRestart(False)
        If ReturnCode = ProcessReturnValues.Exception Then
            If Not IsLogShown Then
                FeedbackInfo()
                Logger.Info("请携带此日志前往 GitHub Issues (https://github.com/Luo-Jacob/PCL-Linking/issues) 反馈此问题！")
                IsLogShown = True
                StartProcess(Paths.Base & "PCL Linking\Log1.txt")
            End If
            Thread.Sleep(500) '防止 PCL Linking 在记事本打开前就被掐掉
        End If
        Logger.Info($"程序已退出，返回值：{ReturnCode}")
        ConfigUtils.SaveAll()
        Logger.Instance.Flush()
        Environment.Exit(ReturnCode)
    End Sub
    Private Sub BtnTitleClose_Click(sender As Object, e As RoutedEventArgs) Handles BtnTitleClose.Click
        EndProgram(True)
    End Sub

    '移动
    Private Sub FormDragMove(sender As Object, e As MouseButtonEventArgs) Handles PanTitle.MouseLeftButtonDown, PanMsg.MouseLeftButtonDown
        On Error Resume Next
        If sender.IsMouseDirectlyOver Then DragMove()
    End Sub

    '改变大小
    ''' <summary>
    ''' 是否可以向注册表储存尺寸改变信息。以此避免初始化时误储存。
    ''' </summary>
    Public IsSizeSaveable As Boolean = False
    Private Sub FormMain_SizeChanged() Handles Me.SizeChanged, Me.Loaded
        If IsSizeSaveable Then
            Settings.Set("WindowHeight", Height)
            Settings.Set("WindowWidth", Width)
        End If
        RectForm.Rect = New Rect(0, 0, BorderForm.ActualWidth, BorderForm.ActualHeight)
        PanForm.Width = BorderForm.ActualWidth + 0.001
        PanForm.Height = BorderForm.ActualHeight + 0.001
        PanMain.Width = PanForm.Width
        PanMain.Height = Math.Max(0, PanForm.Height - PanTitle.ActualHeight)
        UpdateResponsiveNavLayout()
        If WindowState = WindowState.Maximized Then WindowState = WindowState.Normal '修复 #1938
    End Sub

    Public Sub RefreshFriendsUnreadBadge()
        If IsProgramEnding OrElse BtnTitleSelect4 Is Nothing Then Return
        Dim Total = ModFriends.TotalUnread()
        If BadgeFriendsUnread IsNot Nothing AndAlso LabFriendsUnread IsNot Nothing Then
            If Total > 0 Then
                LabFriendsUnread.Text = If(Total > 99, "99+", Total.ToString())
                BadgeFriendsUnread.Visibility = Visibility.Visible
                BtnTitleSelect4.ToolTip = LocalizationCore.TranslateText($"好友（{Total} 条未读消息）")
            Else
                BadgeFriendsUnread.Visibility = Visibility.Collapsed
                BtnTitleSelect4.ToolTip = LocalizationCore.TranslateText("好友")
            End If
        End If
    End Sub

    Public Sub UpdateResponsiveNavLayout()
        If PanTitleSelect Is Nothing Then Return
        Dim CompactIcons = ActualWidth < 790
        Dim TightPadding = ActualWidth < 910
        Dim NavDefs As (Btn As MyRadioButton, Title As String)() = {
            (BtnTitleSelect0, "启动"),
            (BtnTitleSelect1, "下载"),
            (BtnTitleSelect2, "联机"),
            (BtnTitleSelect4, "好友"),
            (BtnTitleSelect5, "更多"),
            (BtnTitleSelect6, "帮助"),
            (BtnTitleSelect3, "设置")
        }
        For Each Entry In NavDefs
            If Entry.Btn Is Nothing Then Continue For
            Entry.Btn.Text = If(CompactIcons, "", LocalizationCore.TranslateText(Entry.Title))
            Entry.Btn.Padding = If(CompactIcons, New Thickness(4, 0, 4, 0), If(TightPadding, New Thickness(1, 0, 1, 0), New Thickness(2, 0, 2, 0)))
            If Entry.Btn IsNot BtnTitleSelect4 Then
                Entry.Btn.ToolTip = If(CompactIcons, LocalizationCore.TranslateText(Entry.Title), Nothing)
            End If
        Next
    End Sub

#Region "全局命令面板 (Ctrl+K) 与首次引导"

    Private Class CmdPaletteEntry
        Public Property Category As String = ""
        Public Property Title As String = ""
        Public Property Keywords As String = ""
        Public Property Action As Action
    End Class

    Private CmdSelectedIndex As Integer = 0
    Private CmdCurrentMatches As New List(Of CmdPaletteEntry)

    Private Function BuildCommandPaletteItems() As List(Of CmdPaletteEntry)
        Dim Items As New List(Of CmdPaletteEntry) From {
            New CmdPaletteEntry With {.Category = "主页面", .Title = "启动主页与仪表盘", .Keywords = "启动 主页 仪表盘 launch home dashboard", .Action = Sub() PageChange(PageType.Launch)},
            New CmdPaletteEntry With {.Category = "主页面", .Title = "下载中心 · 原版安装", .Keywords = "下载 原版 安装 version install download", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadInstall)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "Mod 模组下载", .Keywords = "mod 模组 下载 curseforge modrinth", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadMod)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "整合包下载 (CurseForge / Modrinth / FTB / ATLauncher / Technic)", .Keywords = "整合包 modpack ftb atlauncher technic", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadPack)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "数据包下载 (含 Smithed)", .Keywords = "数据包 datapack smithed", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadDataPack)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "资源包与 CFPA 模组汉化包", .Keywords = "资源包 资源包 汉化 cfpa 字体 声音 resourcepack", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadResourcePack)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "光影包下载", .Keywords = "光影 shader iris optifine", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadShader)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "服务端插件 (Modrinth / CurseForge / BukkitDev / Hangar / Spigot / Polymart)", .Keywords = "插件 plugin spigot bukkit paper hangar polymart", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadPlugin)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "地图存档下载", .Keywords = "地图 map world pmc", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadMap)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "服务端核心 (Paper / Folia / Purpur / Leaf / Arclight / Mohist / Velocity...)", .Keywords = "服务端 核心 开服 paper folia purpur velocity bungeecord arclight mohist", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadServerCore)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "常用配置清单与一键装配", .Keywords = "常用配置 清单 preset", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadPresets)},
            New CmdPaletteEntry With {.Category = "下载", .Title = "下载管理、测速与下载队列", .Keywords = "下载管理 下载队列 测速 cas 去重 历史", .Action = Sub() PageChange(PageType.Download, PageSubType.DownloadManage)},
            New CmdPaletteEntry With {.Category = "社交", .Title = "联机大厅 (EasyTier P2P)", .Keywords = "联机 多人 房间 邀请码 easytier link", .Action = Sub() PageChange(PageType.Link)},
            New CmdPaletteEntry With {.Category = "社交", .Title = "好友与加密文件传输", .Keywords = "好友 聊天 传输 世界存档移交 friends", .Action = Sub() PageChange(PageType.Friends)},
            New CmdPaletteEntry With {.Category = "更多", .Title = "实用工具集 · 崩溃分析 / 常用工具", .Keywords = "实用工具集 更多 崩溃 分析 工具 toolbox crash", .Action = Sub() PageChange(PageType.Tools, PageSubType.ToolsToolbox)},
            New CmdPaletteEntry With {.Category = "更多", .Title = "Java 运行环境管理与下载", .Keywords = "java jdk runtime", .Action = Sub() PageChange(PageType.Tools, PageSubType.ToolsJava)},
            New CmdPaletteEntry With {.Category = "更多", .Title = "本地服务器生成与管理", .Keywords = "本地 开服 服务器 server", .Action = Sub() PageChange(PageType.Tools, PageSubType.ToolsServer)},
            New CmdPaletteEntry With {.Category = "更多", .Title = "皮肤 3D 预览与在线皮肤库", .Keywords = "皮肤 3d 披风 littleskin namemc skin", .Action = Sub() OpenOtherToolByKey("skin3d")},
            New CmdPaletteEntry With {.Category = "更多", .Title = "坐标 / 区块 / 测距 / 箱盒换算", .Keywords = "坐标 测距 区块 潜影盒 箱盒 calc", .Action = Sub() OpenOtherToolByKey("coord")},
            New CmdPaletteEntry With {.Category = "更多", .Title = "图片转地图画 / .litematic 投影生成", .Keywords = "地图画 像素画 litematic mapart", .Action = Sub() OpenOtherToolByKey("mapart")},
            New CmdPaletteEntry With {.Category = "设置", .Title = "个性化、深浅色与主页服务器设置", .Keywords = "设置 个性化 深色 浅色 主页 服务器 theme dark", .Action = Sub() PageChange(PageType.Setup, PageSubType.SetupUI)},
            New CmdPaletteEntry With {.Category = "设置", .Title = "全局启动与下载设置", .Keywords = "设置 启动 下载 内存 代理 isolation", .Action = Sub() PageChange(PageType.Setup, PageSubType.SetupLaunch)},
            New CmdPaletteEntry With {.Category = "快捷动作", .Title = "全节点下载测速并自动择优", .Keywords = "测速 择优 镜像 速度 speedtest", .Action = Sub() RunCommandSpeedTest()},
            New CmdPaletteEntry With {.Category = "快捷动作", .Title = "切换 浅色 / 深色 模式", .Keywords = "深色 浅色 暗黑 dark light", .Action = Sub()
                                                                                                                               Dim Cur = Settings.Get(Of Integer)("UiColorMode")
                                                                                                                               Settings.Set("UiColorMode", If(Cur = 1, 0, 1))
                                                                                                                           End Sub},
            New CmdPaletteEntry With {.Category = "快捷动作", .Title = "检测当前实例可更新 Mod / 资源", .Keywords = "更新 mod update check", .Action = Sub() ResourceBatchUpdaterCore.PromptAndRunBatchUpdate(McInstanceSelected)}
        }
        For Each Inst In McInstanceList.Values.SelectMany(Function(l) l).Distinct().Take(30)
            Dim LocalInst = Inst
            Items.Add(New CmdPaletteEntry With {
                .Category = "快速启动",
                .Title = $"启动实例：{LocalInst.Name} ({LocalInst.Version.VanillaName})",
                .Keywords = $"启动 launch play 实例 {LocalInst.Name} {LocalInst.Version.VanillaName}",
                .Action = Sub()
                              McInstanceSelected = LocalInst
                              FrmLaunchLeft?.RefreshButtonsUI()
                              FrmLaunchLeft?.RefreshPage(False, False)
                              McLaunchStart(New McLaunchOptions With {.Instance = LocalInst})
                          End Sub
            })
            Items.Add(New CmdPaletteEntry With {
                .Category = "实例切换",
                .Title = $"切换到实例：{LocalInst.Name} ({LocalInst.Version.VanillaName})",
                .Keywords = $"实例 切换 {LocalInst.Name} {LocalInst.Version.VanillaName}",
                .Action = Sub()
                              McInstanceSelected = LocalInst
                              FrmLaunchLeft?.RefreshButtonsUI()
                              FrmLaunchLeft?.RefreshPage(False, False)
                              PageChange(PageType.Launch)
                              FrmLaunchRight?.RefreshDashboard(False)
                              Hint($"已切换实例为：{LocalInst.Name}", HintType.Green)
                          End Sub
            })
        Next
        Try
            Dim Servers = McServerPingCore.ParseServerConfigList(Settings.Get(Of String)("UiHomeServers"))
            If Servers IsNot Nothing Then
                For Each Srv In Servers.Take(20)
                    Dim LocalSrv = Srv
                    If String.IsNullOrWhiteSpace(LocalSrv.Address) Then Continue For
                    Dim Label = If(String.IsNullOrWhiteSpace(LocalSrv.Name), LocalSrv.Address, $"{LocalSrv.Name} ({LocalSrv.Address})")
                    Items.Add(New CmdPaletteEntry With {
                        .Category = "快速进服",
                        .Title = $"直连服务器：{Label}",
                        .Keywords = $"服务器 直连 进服 server join {LocalSrv.Name} {LocalSrv.Address}",
                        .Action = Sub()
                                      If McInstanceSelected Is Nothing Then
                                          Hint("请先选择一个游戏实例后再直连服务器！", HintType.Red)
                                          Return
                                      End If
                                      McLaunchStart(New McLaunchOptions With {.Instance = McInstanceSelected, .ServerIp = LocalSrv.Address})
                                  End Sub
                    })
                Next
            End If
        Catch
        End Try
        Return Items
    End Function

    Private Sub OpenOtherToolByKey(Key As String)
        PageChange(PageType.Tools, PageSubType.ToolsOther)
        RunInUi(Sub() FrmToolsOther?.ExpandSection(Key))
    End Sub

    Private Sub RunCommandSpeedTest()
        Hint("正在对所有下载源进行测速并切换最快节点…", HintType.Blue)
        RunInNewThread(
        Sub()
            DownloadHistoryCore.EnsureFastestSourceBeforeDownload(ForceRefresh:=True)
            RunInUi(Sub() Hint("下载源测速已完成并已自动切换到最优线路！", HintType.Green))
        End Sub, "Cmd Palette SpeedTest")
    End Sub

    Public Sub ToggleCommandPalette(Optional ForceOpen As Boolean? = Nothing)
        If PanCommandPalette Is Nothing Then Return
        Dim TargetOpen = If(ForceOpen.HasValue, ForceOpen.Value, PanCommandPalette.Visibility <> Visibility.Visible)
        If TargetOpen Then
            PanCommandPalette.Visibility = Visibility.Visible
            TextCmdSearch.Text = ""
            RefreshCommandPaletteResults("")
            TextCmdSearch.Focus()
        Else
            PanCommandPalette.Visibility = Visibility.Collapsed
        End If
    End Sub

    Private Sub TextCmdSearch_TextChanged() Handles TextCmdSearch.TextChanged
        RefreshCommandPaletteResults(If(TextCmdSearch.Text, ""))
    End Sub

    Private Sub RefreshCommandPaletteResults(Query As String)
        If PanCmdResults Is Nothing Then Return
        PanCmdResults.Children.Clear()
        Dim Tokens = If(Query, "").Trim().ToLowerInvariant().Split({" "c, "　"c}, StringSplitOptions.RemoveEmptyEntries)
        Dim All = BuildCommandPaletteItems()
        Dim Trimmed = If(Query, "").Trim()
        CmdCurrentMatches = All.Where(Function(it) Tokens.Length = 0 OrElse Tokens.All(Function(t) ($"{it.Category} {it.Title} {it.Keywords}").ToLowerInvariant().Contains(t))).Take(12).ToList()
        If Trimmed.Length >= 2 Then
            Dim SearchWord = Trimmed
            CmdCurrentMatches.Add(New CmdPaletteEntry With {
                .Category = "社区搜索",
                .Title = $"在社区资源中搜索「{SearchWord}」",
                .Keywords = SearchWord,
                .Action = Sub()
                              PageChange(PageType.Download, PageSubType.DownloadMod)
                              RunInUi(Sub()
                                          If FrmDownloadMod?.Content IsNot Nothing Then
                                              FrmDownloadMod.Content.TextSearchName.Text = SearchWord
                                              FrmDownloadMod.Content.StartNewSearch()
                                          End If
                                      End Sub)
                          End Sub
            })
        End If
        CmdSelectedIndex = 0
        RenderCommandPaletteList()
    End Sub

    Private Sub RenderCommandPaletteList()
        PanCmdResults.Children.Clear()
        If Not CmdCurrentMatches.Any() Then
            Dim EmptyTb As New TextBlock With {
                .Text = LocalizationCore.TranslateText("未找到匹配的命令或页面，请尝试换个关键词。"),
                .Margin = New Thickness(4, 12, 4, 12)
            }
            EmptyTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
            PanCmdResults.Children.Add(EmptyTb)
            Return
        End If
        For i As Integer = 0 To CmdCurrentMatches.Count - 1
            Dim Idx = i
            Dim Entry = CmdCurrentMatches(i)
            Dim IsSel = (Idx = CmdSelectedIndex)
            Dim Row As New MyListItem With {
                .Title = Entry.Title,
                .Info = Entry.Category,
                .Height = 40,
                .Type = MyListItem.CheckType.Clickable
            }
            If IsSel Then
                Row.SetResourceReference(MyListItem.BackgroundProperty, "ColorBrush7")
            Else
                Row.Background = Brushes.Transparent
            End If
            AddHandler Row.Click, Sub() ExecuteCommandPaletteEntry(Idx)
            PanCmdResults.Children.Add(Row)
        Next
    End Sub

    Private Sub ExecuteCommandPaletteEntry(Idx As Integer)
        If Idx < 0 OrElse Idx >= CmdCurrentMatches.Count Then Return
        Dim TargetAction = CmdCurrentMatches(Idx).Action
        ToggleCommandPalette(False)
        TargetAction?.Invoke()
    End Sub

    Private Sub PanCommandPalette_MouseDown(sender As Object, e As MouseButtonEventArgs) Handles PanCommandPalette.MouseDown
        If e.Source Is PanCommandPalette Then ToggleCommandPalette(False)
    End Sub

    Public Sub ShowFirstRunGuideIfNeeded()
        If PanFirstRunGuide Is Nothing Then Return
        If Settings.Get(Of Boolean)("HintFirstRunGuideDone") Then Return
        PanFirstRunGuide.Visibility = Visibility.Visible
        ChkGuideIndie.Checked = (Settings.Get(Of Integer)("LaunchArgumentIndieV2") <> 0)
        RunInNewThread(
        Sub()
            Thread.Sleep(500)
            Dim Cnt = If(Configs.JavaList.Get()?.Count, 0)
            RunInUi(
            Sub()
                LabGuideJavaStatus.Text = If(Cnt > 0,
                    LocalizationCore.TranslateText($"已自动发现 {Cnt} 个可用 Java 运行环境，可随时启动游戏。"),
                    LocalizationCore.TranslateText("暂未检测到本机 Java，建议点击右侧按钮快速下载或导入。"))
            End Sub)
        End Sub, "FirstRun Guide Java Check")
    End Sub

    Private Sub BtnGuideLangZh_Click() Handles BtnGuideLangZh.Click
        Settings.Set("UiLanguage", 0)
        Hint("界面语言已设为简体中文", HintType.Green)
    End Sub
    Private Sub BtnGuideLangEn_Click() Handles BtnGuideLangEn.Click
        Settings.Set("UiLanguage", 1)
        Hint("Language switched to English", HintType.Green)
    End Sub
    Private Sub BtnGuideOpenJava_Click() Handles BtnGuideOpenJava.Click
        Settings.Set("HintFirstRunGuideDone", True)
        PanFirstRunGuide.Visibility = Visibility.Collapsed
        PageChange(PageType.Tools, PageSubType.ToolsJava)
    End Sub
    Private Sub BtnGuideSpeedTest_Click() Handles BtnGuideSpeedTest.Click
        RunCommandSpeedTest()
    End Sub
    Private Sub BtnGuideSkip_Click() Handles BtnGuideSkip.Click
        Settings.Set("HintFirstRunGuideDone", True)
        PanFirstRunGuide.Visibility = Visibility.Collapsed
    End Sub
    Private Sub BtnGuideFinish_Click() Handles BtnGuideFinish.Click
        Settings.Set("LaunchArgumentIndieV2", If(ChkGuideIndie.Checked, 1, 0))
        Settings.Set("HintFirstRunGuideDone", True)
        PanFirstRunGuide.Visibility = Visibility.Collapsed
        Hint("初始配置已保存，祝你游戏愉快！", HintType.Green)
    End Sub

#End Region

    '最小化
    Private Sub BtnTitleMin_Click() Handles BtnTitleMin.Click
        WindowState = WindowState.Minimized
    End Sub

    '背景图片与标题栏
    Public Shared Sub UpdateBackgroundAndTitleBar(Value) '从设置更新
        If FrmMain Is Nothing OrElse Not FrmMain.IsLoaded Then Return
        FrmMain.UpdateBackgroundAndTitleBar()
    End Sub
    Public Sub UpdateBackgroundAndTitleBar()
        Logger.Info("从设置更新背景图片与标题栏样式")
        '背景图片透明度
        ImgBack.Opacity = Settings.Get(Of Integer)("UiBackgroundOpacity") / 1000
        '背景暗角/亮度遮罩
        If RectBackMask IsNot Nothing Then
            Dim MaskPct As Integer = 0
            Try : MaskPct = Settings.Get(Of Integer)("UiBackgroundMask") : Catch : End Try
            RectBackMask.Opacity = Math.Max(0.0, Math.Min(0.7, MaskPct / 100.0))
        End If
        '背景图片模糊
        Dim BlurRadius As Double = Settings.Get(Of Integer)("UiBackgroundBlur") + 1
        If BlurRadius = 1 Then
            ImgBack.Effect = Nothing
        Else
            ImgBack.Effect = New Effects.BlurEffect With {.Radius = BlurRadius}
        End If
        ImgBack.Margin = New Thickness(-BlurRadius / 1.8)
        '背景图片适应方式
        Dim BackgroundType As Integer = Settings.Get(Of Integer)("UiBackgroundSuit")
        If ImgBack.Background IsNot Nothing Then
            Dim Brush As ImageBrush = CType(ImgBack.Background, ImageBrush)
            If BackgroundType = 0 Then
                '智能：当图片较小时平铺，较大时适应
                If Brush.ImageSource.Width < PanMain.ActualWidth / 2 AndAlso Brush.ImageSource.Height < PanMain.ActualHeight / 2 Then
                    BackgroundType = 4 '平铺
                Else
                    BackgroundType = 2 '适应
                End If
            End If
            Brush.Stretch = Stretch.UniformToFill
            Brush.TileMode = TileMode.None
            Brush.Viewport = New Rect(0, 0, 1, 1)
            Brush.ViewportUnits = BrushMappingMode.RelativeToBoundingBox
            Brush.AlignmentX = AlignmentX.Center
            Brush.AlignmentY = AlignmentY.Center
            Select Case BackgroundType
                Case 1 '中
                    Brush.Stretch = Stretch.None
                Case 3 '拉伸
                    Brush.Stretch = Stretch.Fill
                Case 4 '平铺
                    Brush.Stretch = Stretch.None
                    Brush.TileMode = TileMode.Tile
                    Brush.Viewport = New Rect(0, 0, Brush.ImageSource.Width, Brush.ImageSource.Height)
                    Brush.ViewportUnits = BrushMappingMode.Absolute

                Case 2 '适应
                Case 5 '左上
                    Brush.AlignmentX = AlignmentX.Left
                    Brush.AlignmentY = AlignmentY.Top
                Case 6 '右上
                    Brush.AlignmentX = AlignmentX.Right
                    Brush.AlignmentY = AlignmentY.Top
                Case 7 '左下
                    Brush.AlignmentX = AlignmentX.Left
                    Brush.AlignmentY = AlignmentY.Bottom
                Case 8 '右下
                    Brush.AlignmentX = AlignmentX.Right
                    Brush.AlignmentY = AlignmentY.Bottom
                Case 9 '左
                    Brush.AlignmentX = AlignmentX.Left
                    Brush.AlignmentY = AlignmentY.Center
                Case 10 '右
                    Brush.AlignmentX = AlignmentX.Right
                    Brush.AlignmentY = AlignmentY.Center
                Case 11 '上
                    Brush.AlignmentX = AlignmentX.Center
                    Brush.AlignmentY = AlignmentY.Top
                Case 12 '下
                    Brush.AlignmentX = AlignmentX.Center
                    Brush.AlignmentY = AlignmentY.Bottom
            End Select
        End If
        '标题栏显示类型（PCL Linking：默认改用菱形图标）
        Select Case Settings.Get(Of Integer)("UiLogoType")
            Case 0 '无
                ImageTitleLogoDefault.Visibility = Visibility.Collapsed
                LabTitleLogo.Visibility = Visibility.Collapsed
                ImageTitleLogo.Visibility = Visibility.Collapsed
                If Not IsNothing(FrmSetupUI) Then 'TODO: 和 FrmSetupUI 解耦
                    FrmSetupUI.CheckLogoLeft.Visibility = Visibility.Visible
                    FrmSetupUI.PanLogoText.Visibility = Visibility.Collapsed
                    FrmSetupUI.PanLogoChange.Visibility = Visibility.Collapsed
                End If
            Case 1 '默认
                ImageTitleLogoDefault.Visibility = Visibility.Visible
                LabTitleLogo.Visibility = Visibility.Collapsed
                ImageTitleLogo.Visibility = Visibility.Collapsed
                If Not IsNothing(FrmSetupUI) Then
                    FrmSetupUI.CheckLogoLeft.Visibility = Visibility.Collapsed
                    FrmSetupUI.PanLogoText.Visibility = Visibility.Collapsed
                    FrmSetupUI.PanLogoChange.Visibility = Visibility.Collapsed
                End If
            Case 2 '文本
                ImageTitleLogoDefault.Visibility = Visibility.Collapsed
                LabTitleLogo.Visibility = Visibility.Visible
                ImageTitleLogo.Visibility = Visibility.Collapsed
                If Not IsNothing(FrmSetupUI) Then
                    FrmSetupUI.CheckLogoLeft.Visibility = Visibility.Collapsed
                    FrmSetupUI.PanLogoText.Visibility = Visibility.Visible
                    FrmSetupUI.PanLogoChange.Visibility = Visibility.Collapsed
                End If
            Case 3 '图片
                ImageTitleLogoDefault.Visibility = Visibility.Collapsed
                LabTitleLogo.Visibility = Visibility.Collapsed
                ImageTitleLogo.Visibility = Visibility.Visible
                If Not IsNothing(FrmSetupUI) Then
                    FrmSetupUI.CheckLogoLeft.Visibility = Visibility.Collapsed
                    FrmSetupUI.PanLogoText.Visibility = Visibility.Collapsed
                    FrmSetupUI.PanLogoChange.Visibility = Visibility.Visible
                End If
                Try
                    ImageTitleLogo.Source = Paths.Base & "PCL Linking\Logo.png"
                Catch ex As Exception
                    ImageTitleLogo.Source = Nothing
                    Logger.Error(ex, "显示标题栏图片失败", LogBehavior.Alert)
                End Try
        End Select
        FrmSetupUI?.CardLogo.TriggerForceResize()
        '标题栏文本
        LabTitleLogo.Text = Settings.Get(Of String)("UiLogoText")
        '标题栏文本是否居左
        Dim LogoFlushLeft = Settings.Get(Of Boolean)("UiLogoLeft") AndAlso Settings.Get(Of Integer)("UiLogoType") = 0
        PanTitleMain.ColumnDefinitions(0).MinWidth = If(LogoFlushLeft, 0, 128)
        PanTitleMain.ColumnDefinitions(0).Width = If(LogoFlushLeft, New GridLength(0), GridLength.Auto)
        PanTitleMain.ColumnDefinitions(1).Width = New GridLength(If(LogoFlushLeft, 0, 1), GridUnitType.Star)
    End Sub

#End Region

#Region "窗体事件"

    '按键事件
    Private Sub FormMain_PreviewKeyDown(sender As Object, e As KeyEventArgs) Handles Me.PreviewKeyDown
        If e.Key = Key.K AndAlso Keyboard.Modifiers.HasFlag(ModifierKeys.Control) Then
            e.Handled = True
            ToggleCommandPalette()
            Return
        End If
        If PanCommandPalette IsNot Nothing AndAlso PanCommandPalette.Visibility = Visibility.Visible Then
            If e.Key = Key.Escape Then
                e.Handled = True
                ToggleCommandPalette(False)
                Return
            ElseIf e.Key = Key.Down Then
                e.Handled = True
                If CmdCurrentMatches.Any() Then
                    CmdSelectedIndex = (CmdSelectedIndex + 1) Mod CmdCurrentMatches.Count
                    RenderCommandPaletteList()
                End If
                Return
            ElseIf e.Key = Key.Up Then
                e.Handled = True
                If CmdCurrentMatches.Any() Then
                    CmdSelectedIndex = (CmdSelectedIndex - 1 + CmdCurrentMatches.Count) Mod CmdCurrentMatches.Count
                    RenderCommandPaletteList()
                End If
                Return
            ElseIf e.Key = Key.Enter Then
                e.Handled = True
                ExecuteCommandPaletteEntry(CmdSelectedIndex)
                Return
            End If
        End If
        If ModHotkeys.TryDispatchFocusedHotkey(e) Then Return
    End Sub
    Private Sub FormMain_KeyDown(sender As Object, e As KeyEventArgs) Handles Me.KeyDown
        If e.IsRepeat Then Return
        '修复按下 Alt 后误认为弹出系统菜单导致的冻结
        If e.SystemKey = Key.LeftAlt OrElse e.SystemKey = Key.RightAlt Then e.Handled = True
        '在有弹窗时：回车选择第一个，Esc 选择最后一个
        If PanMsg.Children.Any Then
            If e.Key = Key.Enter Then
                CType(PanMsg.Children(0), Object).Btn1_Click()
            ElseIf e.Key = Key.Escape Then
                Dim Msg As Object = PanMsg.Children(0)
                If TypeOf Msg IsNot MyMsgInput AndAlso TypeOf Msg IsNot MyMsgSelect AndAlso Msg.Btn3.Visibility = Visibility.Visible Then
                    Msg.Btn3_Click()
                ElseIf Msg.Btn2.Visibility = Visibility.Visible Then
                    Msg.Btn2_Click()
                Else
                    Msg.Btn1_Click()
                End If
            End If
            Return
        End If

        '==========================
        ' 在没有弹窗时：继续检查……
        '==========================

        '按 ESC 取消启动，或返回上一级
        If e.Key = Key.Escape Then
            If PageCurrent = FormMain.PageType.Launch AndAlso McLaunchLoader.State = LoadState.Loading Then
                FrmLaunchLeft.BtnCancel_Click()
                Return
            End If
            TriggerPageBack()
        End If
        '更改隐藏版本可见性
        If e.Key = Key.F11 AndAlso PageCurrent = FormMain.PageType.InstanceSelect Then
            FrmSelectRight.ShowHidden = Not FrmSelectRight.ShowHidden
            LoaderFolderRun(McInstanceListLoader, McFolderSelected, LoaderFolderRunType.ForceRun, MaxDepth:=1, ExtraPath:="versions\")
            Return
        End If
        '更改功能隐藏可见性
        If e.Key = Key.F12 Then
            PageSetupUI.HiddenForceShow = Not PageSetupUI.HiddenForceShow
            If PageSetupUI.HiddenForceShow Then
                Hint("功能隐藏设置已暂时关闭！", HintType.Green)
            Else
                Hint("功能隐藏设置已重新开启！", HintType.Green)
            End If
            PageSetupUI.HiddenRefresh()
            Return
        End If
        '按 F5 刷新页面
        If e.Key = Key.F5 Then
            If TypeOf PageLeft Is IRefreshable Then CType(PageLeft, IRefreshable).Refresh()
            If TypeOf PageRight Is IRefreshable Then CType(PageRight, IRefreshable).Refresh()
            Return
        End If
        '调用启动游戏
        If e.Key = Key.Enter AndAlso PageCurrent = FormMain.PageType.Launch Then
            If IsAprilEnabled AndAlso Not IsAprilGiveup Then
                Hint("木大！")
            Else
                FrmLaunchLeft.LaunchButtonClick()
            End If
        End If
    End Sub
    Private Sub FormMain_MouseDown(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseDown
        '鼠标侧键返回上一级
        If FrmMain.PanMsg.Children.Count > 0 OrElse WaitingMyMsgBox.Any Then Return '弹窗中（#5513）
        If e.ChangedButton = MouseButton.XButton1 OrElse e.ChangedButton = MouseButton.XButton2 Then TriggerPageBack()
    End Sub
    Private Sub TriggerPageBack()
        If PageCurrent = PageType.Download AndAlso PageCurrentSub = PageSubType.DownloadInstall AndAlso FrmDownloadInstall.IsInSelectPage Then
            FrmDownloadInstall.ExitSelectPage()
        Else
            PageBack()
        End If
    End Sub

    '切回窗口
    Private Sub FormMain_Activated() Handles Me.Activated
        '切回窗口时自动刷新
        Try
            If PageCurrent = PageType.InstanceSetup AndAlso PageCurrentSub = PageSubType.InstanceMod Then
                'Mod 管理
                FrmInstanceMod.ReloadModList()
            ElseIf PageCurrent = PageType.InstanceSetup AndAlso (PageCurrentSub = PageSubType.InstanceSetup OrElse PageCurrentSub = PageSubType.InstanceExport) Then
                '更新当前选用的 Java
                PageInstanceLeft.ReloadCurrentJava()
            ElseIf PageCurrent = PageType.InstanceSelect Then
                '版本选择
                LoaderFolderRun(McInstanceListLoader, McFolderSelected, LoaderFolderRunType.RunOnUpdated, MaxDepth:=1, ExtraPath:="versions\")
            End If
        Catch ex As Exception
            Logger.Error(ex, "切回窗口时出错")
        End Try
    End Sub

    '文件拖放
    Private Sub HandleDrag(sender As Object, e As DragEventArgs)
        Try
            If e.Handled AndAlso (e.Effects <> DragDropEffects.None) Then Return
            e.Handled = True
            '缓存
            Static PrevData As IDataObject, PrevEffects As DragDropEffects
            If e.Data Is PrevData Then
                e.Effects = PrevEffects
                Return
            End If
            '确定拖放效果
            e.Effects = DragDropEffects.None
            If e.Data.GetDataPresent(DataFormats.Text) Then
                Dim Str As String = e.Data.GetData(DataFormats.Text)
                If Str.StartsWithF("authlib-injector:yggdrasil-server:") Then
                    e.Effects = DragDropEffects.Copy
                ElseIf Str.StartsWithF("file:///") Then
                    e.Effects = DragDropEffects.Copy
                End If
            ElseIf e.Data.GetDataPresent(DataFormats.FileDrop) Then
                Dim Files As String() = e.Data.GetData(DataFormats.FileDrop)
                If Files IsNot Nothing AndAlso Files.Length > 0 Then
                    e.Effects = DragDropEffects.Link
                End If
            End If
            PrevData = e.Data
            PrevEffects = e.Effects
            Logger.Info($"设置拖放类型：{e.Effects}")
        Catch ex As Exception
            Logger.Error(ex, "处理拖放时出错")
        End Try
    End Sub
    Private Sub FrmMain_Drop(sender As Object, e As DragEventArgs) Handles Me.Drop
        Try
            ShowWindowToTop()
            If e.Data.GetDataPresent(DataFormats.Text) Then
                '获取文本
                Try
                    Dim Str As String = e.Data.GetData(DataFormats.Text)
                    Logger.Info($"接受文本拖拽：{Str}")
                    If Str.StartsWithF("authlib-injector:yggdrasil-server:") Then
                        Dim RawServer As String = Net.WebUtility.UrlDecode(Str.Substring("authlib-injector:yggdrasil-server:".Length)).Trim().TrimEnd("/"c)
                        e.Handled = True
                        e.Effects = DragDropEffects.Copy
                        Dim TargetInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
                        If TargetInstance Is Nothing Then
                            Hint("请先选择一个 Minecraft 版本，再拖入外置登录配置！", HintType.Red)
                            Return
                        End If
                        If Not String.IsNullOrEmpty(New ValidateHttp().Validate(RawServer)) Then
                            Hint("拖入的外置登录地址格式无效：" & RawServer, HintType.Red)
                            Return
                        End If
                        If MyMsgBox($"是否为版本「{TargetInstance.Name}」开启第三方外置登录？" & vbCrLf &
                                    $"Yggdrasil API 地址：{RawServer}", "导入外置登录配置", "确定", "取消") = 1 Then
                            Settings.Set("VersionServerLogin", 3, Instance:=TargetInstance)
                            Settings.Set("VersionServerAuthServer", RawServer, Instance:=TargetInstance)
                            If RawServer.Lower.Contains("littleskin.cn") Then
                                Settings.Set("VersionServerAuthName", "LittleSkin", Instance:=TargetInstance)
                                Settings.Set("VersionServerAuthRegister", "https://littleskin.cn/auth/register", Instance:=TargetInstance)
                            End If
                            Settings.Set("CacheAuthAccess", "")
                            Settings.Set("CacheAuthUuid", "")
                            Settings.Set("CacheAuthName", "")
                            If FrmInstanceSetup IsNot Nothing Then FrmInstanceSetup.Reload()
                            If FrmLaunchLeft IsNot Nothing Then FrmLaunchLeft.RefreshPage(True, True)
                            Hint("已成功导入外置登录配置！", HintType.Green)
                        End If
                        Return
                    ElseIf Str.StartsWithF("file:///") Then
                        '文件拖拽（例如从浏览器下载窗口拖入）
                        Dim FilePath = Net.WebUtility.UrlDecode(Str).Substring("file:///".Length).Replace("/", "\")
                        e.Handled = True
                        e.Effects = DragDropEffects.Copy
                        FileDrag(New List(Of String) From {FilePath})
                    End If
                Catch ex As Exception
                    Logger.Warn(ex, "无法接取文本拖拽事件")
                    Return
                End Try
            ElseIf e.Data.GetDataPresent(DataFormats.FileDrop) Then
                '获取文件并检查
                Dim FilePathRaw = e.Data.GetData(DataFormats.FileDrop)
                If FilePathRaw Is Nothing Then '#2690
                    Hint("请将文件解压后再拖入！", HintType.Red)
                    Return
                End If
                e.Handled = True
                e.Effects = DragDropEffects.Link
                FileDrag(CType(FilePathRaw, IEnumerable(Of String)))
            End If
        Catch ex As Exception
            Logger.Error(ex, "接取拖拽事件失败")
        End Try
    End Sub
    Private Function PickTargetInstanceForDrag(TypeDisplay As String) As McInstance
        Dim AllInst = McInstanceList.Values.SelectMany(Function(l) l).Distinct().OrderBy(Function(i) If(McInstanceSelected IsNot Nothing AndAlso i = McInstanceSelected, 0, 1)).ThenBy(Function(i) i.Name).ToList()
        If Not AllInst.Any() Then
            Hint("当前没有可用的游戏实例，请先下载或导入一个游戏实例！", HintType.Red)
            Return Nothing
        End If
        Dim SelIdx As Integer? = Nothing
        RunInUiWait(
            Sub()
                Dim Choices As New List(Of IMyRadio)
                For i As Integer = 0 To AllInst.Count - 1
                    Dim Inst = AllInst(i)
                    Dim IsCur = (McInstanceSelected IsNot Nothing AndAlso Inst = McInstanceSelected)
                    Dim Item As New MyListItem With {
                        .Title = Inst.Name & If(IsCur, "（当前选中）", ""),
                        .Info = $"MC {Inst.Version.VanillaName} · {Inst.Version.ModLoaders}",
                        .Type = MyListItem.CheckType.RadioBox,
                        .Checked = (i = 0)
                    }
                    Choices.Add(Item)
                Next
                SelIdx = MyMsgBoxSelect(Choices, $"选择目标实例（安装{TypeDisplay}）", "安装到此实例", "取消")
            End Sub)
        If Not SelIdx.HasValue OrElse SelIdx.Value < 0 OrElse SelIdx.Value >= AllInst.Count Then Return Nothing
        Dim Chosen = AllInst(SelIdx.Value)
        If Not Chosen.IsLoaded Then Chosen.Load()
        Return Chosen
    End Function

    Private Function SniffZipDropKind(ZipPath As String, ByRef OutWorldTopFolder As String) As String
        OutWorldTopFolder = ""
        Try
            Using Zip = IO.Compression.ZipFile.OpenRead(ZipPath)
                Dim HasPackMcmeta As Boolean = False
                Dim HasDataDir As Boolean = False
                Dim HasAssetsDir As Boolean = False
                Dim HasShadersDir As Boolean = False
                Dim RootLevelDat As Boolean = False
                Dim SubLevelDatFolder As String = Nothing
                For Each Entry In Zip.Entries
                    Dim Fn = Entry.FullName.Replace("\"c, "/"c).TrimStart("/"c)
                    If String.IsNullOrEmpty(Fn) Then Continue For
                    Dim Lower = Fn.ToLowerInvariant()
                    If Lower = "modrinth.index.json" OrElse Lower = "manifest.json" OrElse Lower = "mcbbs.packmeta" OrElse Lower = "mmc-pack.json" OrElse
                       Lower.EndsWith("/modrinth.index.json") OrElse Lower.EndsWith("/manifest.json") Then
                        Return "modpack"
                    End If
                    If Lower = "level.dat" Then RootLevelDat = True
                    If SubLevelDatFolder Is Nothing AndAlso Lower.EndsWith("/level.dat") Then
                        Dim Parts = Fn.Split("/"c)
                        If Parts.Length = 2 Then SubLevelDatFolder = Parts(0)
                    End If
                    If Lower = "pack.mcmeta" Then HasPackMcmeta = True
                    If Lower.StartsWith("data/") Then HasDataDir = True
                    If Lower.StartsWith("assets/") Then HasAssetsDir = True
                    If Lower.StartsWith("shaders/") AndAlso (Lower.EndsWith(".vsh") OrElse Lower.EndsWith(".fsh") OrElse Lower.EndsWith(".glsl") OrElse Lower.EndsWith("shaders.properties")) Then
                        HasShadersDir = True
                    End If
                Next
                If RootLevelDat Then Return "save"
                If SubLevelDatFolder IsNot Nothing Then
                    OutWorldTopFolder = SubLevelDatFolder
                    Return "save"
                End If
                If HasShadersDir Then Return "shader"
                If HasPackMcmeta AndAlso HasDataDir AndAlso Not HasAssetsDir Then Return "datapack"
                If HasPackMcmeta Then Return "resourcepack"
            End Using
        Catch
        End Try
        Return "unknown"
    End Function

    Private Sub CopyDraggedFilesToSubfolder(Files As IEnumerable(Of String), TargetInst As McInstance, SubFolder As String, TypeDisplay As String)
        Dim DestDir = Path.Combine(TargetInst.PathIndie, SubFolder)
        Directory.CreateDirectory(DestDir)
        Dim Copied As Integer = 0
        Dim Skipped As Integer = 0
        For Each Src In Files
            Try
                Dim Fn = Path.GetFileName(Src)
                Dim DestPath = Path.Combine(DestDir, Fn)
                If String.Equals(Path.GetFullPath(Src), Path.GetFullPath(DestPath), StringComparison.OrdinalIgnoreCase) Then
                    Skipped += 1
                    Continue For
                End If
                If File.Exists(DestPath) Then
                    Dim Over = MyMsgBox($"实例「{TargetInst.Name}」的 {SubFolder} 中已存在同名文件：{Fn}{vbCrLf}是否覆盖？", "覆盖确认", "覆盖", "跳过")
                    If Over <> 1 Then
                        Skipped += 1
                        Continue For
                    End If
                End If
                File.Copy(Src, DestPath, True)
                Copied += 1
            Catch exFile As Exception
                Logger.Warn(exFile, $"拖拽复制文件失败：{Src}")
                Skipped += 1
                Hint($"复制 {Path.GetFileName(Src)} 失败：{exFile.Message}", HintType.Red)
            End Try
        Next
        If Copied > 0 OrElse Skipped > 0 Then
            Hint($"已向实例「{TargetInst.Name}」安装 {Copied} 个{TypeDisplay}" & If(Skipped > 0, $"（跳过 {Skipped} 个）", "") & "！", If(Copied > 0, HintType.Green, HintType.Blue))
        End If
    End Sub

    Private Sub FileDrag(FilePathList As IEnumerable(Of String))
        Dim Snapshot = If(FilePathList?.ToList(), New List(Of String))
        If Not Snapshot.Any() Then Return
        RunInNewThread(
        Sub()
            Try
                Dim FilePath As String = Snapshot.First()
                Logger.Warn($"接受文件拖拽：{FilePath}{If(Snapshot.Count > 1, $" 等 {Snapshot.Count} 个文件", "")}")
                '基础检查（逐项校验多文件）
                For Each ItemPath In Snapshot
                    If DirectoryUtils.Exists(ItemPath) AndAlso Not FileUtils.Exists(ItemPath) Then
                        Hint("请拖入文件，而非文件夹！", HintType.Red)
                        Return
                    ElseIf Not FileUtils.Exists(ItemPath) Then
                        Hint("拖入的文件不存在：" & ItemPath, HintType.Red)
                        Return
                    End If
                Next
            Dim ModExts = {"jar", "litemod", "disabled", "old"}
            Dim SchemExts = {"litematic", "schem", "schematic"}
            Dim PathList As List(Of String) = Snapshot
            If PathList.Count > 1 Then
                Dim AllMods = PathList.All(Function(f) ModExts.Contains(PathUtils.GetExtension(f)))
                Dim AllSchems = PathList.All(Function(f) SchemExts.Contains(PathUtils.GetExtension(f)))
                If Not AllMods AndAlso Not AllSchems Then
                    Hint("批量拖入请仅包含同类型文件（Mod 或投影蓝图）！", HintType.Red)
                    Return
                End If
            End If
            Dim Extension As String = PathUtils.GetExtension(FilePath)
            '主页
            If Extension = "xaml" Then
                Logger.Info("文件后缀为 XAML，作为主页加载")
                If FileUtils.Exists(Paths.Base & "PCL Linking\Custom.xaml") Then
                    If MyMsgBox("已存在一个主页文件，是否要将它覆盖？", "覆盖确认", "覆盖", "取消") = 2 Then
                        Return
                    End If
                End If
                FileUtils.Copy(FilePath, Paths.Base & "PCL Linking\Custom.xaml")
                RunInUi(
                Sub()
                    Settings.Set("UiCustomType", 1)
                    FrmLaunchRight.ForceRefresh()
                    Hint("已加载主页自定义文件！", HintType.Green)
                End Sub)
                Return
            End If
            '安装 Mod（始终弹窗选择目标实例）
            If ModExts.Contains(Extension) Then
                Dim TargetInst = PickTargetInstanceForDrag("Mod 模组")
                If TargetInst Is Nothing Then Return
                CopyDraggedFilesToSubfolder(PathList, TargetInst, "mods", "Mod")
                RunInUi(Sub()
                            If PageCurrent = PageType.InstanceSetup AndAlso PageInstanceLeft.Instance = TargetInst Then
                                FrmInstanceMod?.ReloadModList()
                            End If
                        End Sub)
                Return
            End If
            '安装投影蓝图（始终弹窗选择目标实例）
            If SchemExts.Contains(Extension) Then
                Dim TargetInst = PickTargetInstanceForDrag("投影蓝图")
                If TargetInst Is Nothing Then Return
                CopyDraggedFilesToSubfolder(PathList, TargetInst, "schematics", "投影蓝图")
                Return
            End If
            '压缩包智能识别：整合包直接独立安装；存档/光影/数据包/资源包均弹窗选择目标实例
            If {"zip", "rar", "mrpack"}.Any(Function(t) t = Extension) Then
                If Extension = "rar" Then
                    Hint("PCL Linking 无法处理 rar 格式的压缩包，请在解压后重新压缩为 zip 格式再试！", HintType.Red)
                    Return
                End If
                If Extension = "mrpack" Then
                    Hint("正在读取整合包……")
                    Try
                        ModpackInstall(FilePath)
                        RunInUi(Sub() FrmMain.PageChange(FormMain.PageType.TaskManager))
                    Catch ex As Exception
                        If Not ex.IsCanceled Then Hint($"安装整合包失败：{ex.Message}", HintType.Red)
                    End Try
                    Return
                End If
                Dim WorldTopFolder As String = ""
                Dim ZipKind = SniffZipDropKind(FilePath, WorldTopFolder)
                Select Case ZipKind
                    Case "modpack"
                        Hint("正在读取整合包……")
                        Try
                            ModpackInstall(FilePath)
                            RunInUi(Sub() FrmMain.PageChange(FormMain.PageType.TaskManager))
                            Return
                        Catch ex As Exception
                            If ex.IsCanceled Then Return
                        End Try
                    Case "save"
                        Dim TargetInst = PickTargetInstanceForDrag("世界存档")
                        If TargetInst Is Nothing Then Return
                        Dim WorldName = If(String.IsNullOrWhiteSpace(WorldTopFolder), Path.GetFileNameWithoutExtension(FilePath), WorldTopFolder)
                        Dim SavesDir = Path.Combine(TargetInst.PathIndie, "saves")
                        Dim DestWorld = Path.Combine(SavesDir, WorldName)
                        If Directory.Exists(DestWorld) Then
                            If MyMsgBox($"实例「{TargetInst.Name}」已存在同名存档「{WorldName}」，是否覆盖？", "覆盖确认", "覆盖", "取消", IsWarn:=True) <> 1 Then Return
                            Directory.Delete(DestWorld, True)
                        End If
                        If String.IsNullOrWhiteSpace(WorldTopFolder) Then
                            ZipSafetyCore.ExtractZipFileSafely(FilePath, DestWorld, 20000, 2L * 1024 * 1024 * 1024)
                        Else
                            ZipSafetyCore.ExtractZipFileSafely(FilePath, SavesDir, 20000, 2L * 1024 * 1024 * 1024)
                        End If
                        Hint($"已将存档「{WorldName}」导入至实例「{TargetInst.Name}」！", HintType.Green)
                        Return
                    Case "shader"
                        Dim TargetInst = PickTargetInstanceForDrag("光影包")
                        If TargetInst Is Nothing Then Return
                        CopyDraggedFilesToSubfolder({FilePath}, TargetInst, "shaderpacks", "光影包")
                        Return
                    Case "datapack"
                        Dim TargetInst = PickTargetInstanceForDrag("数据包")
                        If TargetInst Is Nothing Then Return
                        Dim SavesDir = Path.Combine(TargetInst.PathIndie, "saves")
                        Dim Worlds = If(Directory.Exists(SavesDir), Directory.GetDirectories(SavesDir).Select(Function(d) Path.GetFileName(d)).OrderBy(Function(n) n).ToList(), New List(Of String))
                        If Not Worlds.Any() Then
                            Hint($"实例「{TargetInst.Name}」下还没有任何世界存档，请先进入游戏创建世界后再安装数据包！", HintType.Red)
                            Return
                        End If
                        Dim WorldIdx As Integer? = Nothing
                        RunInUiWait(
                            Sub()
                                Dim Choices = Worlds.Select(Function(w, idx) CType(New MyListItem With {.Title = w, .Type = MyListItem.CheckType.RadioBox, .Checked = (idx = 0)}, IMyRadio)).ToList()
                                WorldIdx = MyMsgBoxSelect(Choices, $"选择目标存档（实例：{TargetInst.Name}）", "安装到此存档", "取消")
                            End Sub)
                        If Not WorldIdx.HasValue OrElse WorldIdx.Value < 0 OrElse WorldIdx.Value >= Worlds.Count Then Return
                        Dim DpDir = Path.Combine(SavesDir, Worlds(WorldIdx.Value), "datapacks")
                        Directory.CreateDirectory(DpDir)
                        File.Copy(FilePath, Path.Combine(DpDir, Path.GetFileName(FilePath)), True)
                        Hint($"已将数据包安装至「{TargetInst.Name} / {Worlds(WorldIdx.Value)}」！", HintType.Green)
                        Return
                    Case "resourcepack"
                        Dim TargetInst = PickTargetInstanceForDrag("资源包")
                        If TargetInst Is Nothing Then Return
                        CopyDraggedFilesToSubfolder({FilePath}, TargetInst, "resourcepacks", "资源包")
                        Return
                End Select
                '未知 zip 继续尝试作为整合包安装
                Hint("正在读取压缩包……")
                Try
                    Logger.Info("文件为压缩包，尝试作为整合包安装")
                    ModpackInstall(FilePath)
                    RunInUi(Sub() FrmMain.PageChange(FormMain.PageType.TaskManager))
                    Return
                Catch ex As Exception
                    If ex.IsCanceled Then Return
                End Try
            End If
            '错误报告分析
            Try
                Logger.Info("尝试进行错误报告分析")
                Dim Analyzer As New CrashAnalyzer
                Analyzer.Import(FilePath)
                If Not Analyzer.Prepare() Then Exit Try
                Analyzer.Analyze()
                Analyzer.Output(True, New List(Of String))
                Return
            Catch ex As Exception
                Logger.Error(ex, "自主错误报告分析失败")
            End Try
            '未知操作
            Hint("PCL Linking 无法确定适合的操作……", HintType.Red)
            Catch exDrag As Exception
                Logger.Warn(exDrag, "文件拖拽处理失败")
                Hint($"拖拽安装失败：{exDrag.Message}", HintType.Red)
            End Try
        End Sub, "文件拖拽")
    End Sub

    '接受到 Windows 窗体事件
    Public IsSystemTimeChanged As Boolean = False
    Private Function WndProc(hwnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr, ByRef handled As Boolean) As IntPtr
        If msg = 30 Then
            Dim NowDate = Date.Now
            If NowDate.Date = ApplicationOpenTime.Date Then
                Logger.Info($"系统时间微调为：{NowDate.ToLongDateString} {NowDate.ToLongTimeString}")
                IsSystemTimeChanged = False
            Else
                Logger.Info($"系统时间修改为：{NowDate.ToLongDateString} {NowDate.ToLongTimeString}")
                IsSystemTimeChanged = True
            End If
        ElseIf msg = 400 * 16 + 2 Then
            Logger.Info($"收到置顶信息：{hwnd.ToInt64}")
            If Not IsWindowLoadFinished Then
                Logger.Info("窗口尚未加载完成，忽略置顶请求")
                Return IntPtr.Zero
            End If
            ShowWindowToTop()
            handled = True
        End If
        Return IntPtr.Zero
    End Function

    '窗口隐藏与置顶
    Private _Hidden As Boolean = False
    Public Property Hidden As Boolean
        Get
            Return _Hidden
        End Get
        Set(value As Boolean)
            If _Hidden = value Then Return
            _Hidden = value
            If value Then
                '隐藏
                If _MainAtmosphere IsNot Nothing Then _MainAtmosphere.SetPaused(True)
                Left -= 10000
                ShowInTaskbar = False
                Visibility = Visibility.Hidden
                Logger.Info($"窗口已隐藏，位置：({Left},{Top})")
            Else
                '取消隐藏
                If Left < -2000 Then Left += 10000
                ShowWindowToTop()
                RefreshAtmosphereOverlay()
            End If
        End Set
    End Property
    ''' <summary>
    ''' 把当前窗口拖到最前面。
    ''' </summary>
    Public Sub ShowWindowToTop()
        RunInUi(
        Sub()
            '这一坨乱七八糟的，别改，改了指不定就炸了，自己电脑还复现不出来
            Visibility = Visibility.Visible
            ShowInTaskbar = True
            WindowState = WindowState.Normal
            Hidden = False
            Topmost = True '偶尔 SetForegroundWindow 失效
            Topmost = False
            SetForegroundWindow(Handle)
            Focus()
            Logger.Info($"窗口已置顶，位置：({Left}, {Top}), {Width} x {Height}")
        End Sub)
    End Sub

#End Region

#Region "切换页面"

    '页面种类与属性
    ''' <summary>
    ''' 页面种类。
    ''' 该枚举在自定义事件中使用，是公开 API 的一部分。
    ''' </summary>
    Public Enum PageType
        ''' <summary>
        ''' 启动。
        ''' </summary>
        Launch = 0
        ''' <summary>
        ''' 下载。
        ''' </summary>
        Download = 1
        ''' <summary>
        ''' 联机。
        ''' </summary>
        Link = 2
        ''' <summary>
        ''' 设置。
        ''' </summary>
        Setup = 3
        ''' <summary>
        ''' 好友与私信。
        ''' </summary>
        Friends = 4
        ''' <summary>
        ''' 实用工具集。
        ''' </summary>
        Tools = 5
        ''' <summary>
        ''' 使用帮助与功能指南（已并入实用工具集，保留枚举值以兼容旧入口）。
        ''' </summary>
        Help = 6
        ''' <summary>
        ''' 版本选择。这是一个副页面。
        ''' </summary>
        InstanceSelect = 7
        ''' <summary>
        ''' 任务管理。这是一个副页面。
        ''' </summary>
        TaskManager = 8
        ''' <summary>
        ''' 版本设置。这是一个副页面。
        ''' </summary>
        InstanceSetup = 9
        ''' <summary>
        ''' 社区资源详情。这是一个副页面。
        ''' </summary>
        ResourceDetail = 10
    End Enum
    ''' <summary>
    ''' 次要页面种类。其数值必须与 StackPanel 中的下标一致。
    ''' 该枚举在自定义事件中使用，是公开 API 的一部分。
    ''' </summary>
    Public Enum PageSubType
        [Default] = 0
        DownloadInstall = 0
        DownloadMod = 2
        DownloadPack = 3
        DownloadDataPack = 4
        DownloadResourcePack = 5
        DownloadShader = 6
        DownloadPlugin = 7
        DownloadMap = 8
        DownloadServerCore = 10
        DownloadPresets = 12
        DownloadManage = 13
        LinkMain = 0 'PCL Linking：联机页自身没有子页，仅用于页面切换接口
        '设置页的四个子页面，顺序与左侧导航一致
        SetupLaunch = 0
        SetupLink = 1
        SetupUI = 2
        SetupAbout = 3
        InstanceOverall = 0
        InstanceSetup = 1
        InstanceModify = 2
        InstanceMod = 3
        InstanceModDisabled = 4
        InstanceExport = 5
        InstanceSaves = 6
        InstanceSnapshot = 7
        InstanceAssets = 8
        ToolsToolbox = 0
        ToolsHotkeys = 1
        ToolsServer = 2
        ToolsServerPing = 3
        ToolsJava = 4
        ToolsExtensions = 5
        ToolsOther = 6
    End Enum
    ''' <summary>
    ''' 获取次级页面的名称。若并非次级页面则返回空字符串，故可以以此判断是否为次级页面。
    ''' </summary>
    Private Function PageNameGet(Stack As PageStackData) As String
        Select Case Stack.Page
            Case PageType.InstanceSelect
                Return LocalizationCore.TranslateText("实例选择")
            Case PageType.TaskManager
                Return LocalizationCore.TranslateText("任务管理")
            Case PageType.InstanceSetup
                Dim InstName = If(PageInstanceLeft.Instance Is Nothing, LocalizationCore.TranslateText("未知实例"), PageInstanceLeft.Instance.Name)
                Return LocalizationCore.TranslateText("实例设置 - ") & InstName
            Case PageType.ResourceDetail
                Return CType(Stack.Additional(0), ResourceProject).TranslatedName
            Case Else
                Return ""
        End Select
    End Function
    ''' <summary>
    ''' 刷新次级页面的名称。
    ''' </summary>
    Public Sub PageNameRefresh(Type As PageStackData)
        LabTitleInner.Text = PageNameGet(Type)
    End Sub
    ''' <summary>
    ''' 刷新次级页面的名称。
    ''' </summary>
    Public Sub PageNameRefresh()
        PageNameRefresh(PageCurrent)
    End Sub

    '页面状态存储
    ''' <summary>
    ''' 当前的主页面。
    ''' </summary>
    Public PageCurrent As PageStackData = PageType.Launch
    ''' <summary>
    ''' 上一个主页面。
    ''' </summary>
    Public PageLast As PageStackData = PageType.Launch
    ''' <summary>
    ''' 当前的子页面。
    ''' </summary>
    Public ReadOnly Property PageCurrentSub As PageSubType
        Get
            Select Case PageCurrent
                Case PageType.Download
                    If FrmDownloadLeft Is Nothing Then FrmDownloadLeft = New PageDownloadLeft
                    Return FrmDownloadLeft.PageID
                Case PageType.InstanceSetup
                    If FrmInstanceLeft Is Nothing Then FrmInstanceLeft = New PageInstanceLeft
                    Return FrmInstanceLeft.PageID
                Case PageType.Setup
                    If FrmSetupLeft Is Nothing Then FrmSetupLeft = New PageSetupLeft
                    Return FrmSetupLeft.PageID
                Case PageType.Tools
                    If FrmToolsLeft Is Nothing Then FrmToolsLeft = New PageToolsLeft
                    Return FrmToolsLeft.PageID
                Case Else
                    Return 0 '没有子页面
            End Select
        End Get
    End Property
    ''' <summary>
    ''' 上层页面的编号堆栈，用于返回。
    ''' </summary>
    Public PageStack As New List(Of PageStackData)
    Public Class PageStackData

        Public Page As PageType
        Public Additional As Object

        Public Overrides Function Equals(other As Object) As Boolean
            If other Is Nothing Then Return False
            If TypeOf other Is PageStackData Then
                Dim OtherData As PageStackData = other
                If Page <> OtherData.Page Then Return False
                If Additional Is Nothing Then
                    Return OtherData.Additional Is Nothing
                Else
                    Return OtherData.Additional IsNot Nothing AndAlso Additional.Equals(OtherData.Additional)
                End If
            ElseIf TypeOf other Is Integer Then
                If Page <> other Then Return False
                Return Additional Is Nothing
            Else
                Return False
            End If
        End Function
        Public Shared Operator =(left As PageStackData, right As PageStackData) As Boolean
            Return EqualityComparer(Of PageStackData).Default.Equals(left, right)
        End Operator
        Public Shared Operator <>(left As PageStackData, right As PageStackData) As Boolean
            Return Not left = right
        End Operator
        Public Shared Widening Operator CType(Value As PageType) As PageStackData
            Return New PageStackData With {.Page = Value}
        End Operator
        Public Shared Widening Operator CType(Value As PageStackData) As PageType
            Return Value.Page
        End Operator
    End Class
    Public PageLeft As MyPageLeft, PageRight As MyPageRight

    '引发实际页面切换的入口
    Private IsChangingPage As Boolean = False
    ''' <summary>
    ''' 切换页面，并引起对应选择 UI 的改变。
    ''' </summary>
    Public Sub PageChange(Stack As PageStackData, Optional SubType As PageSubType = PageSubType.Default)
        If PageNameGet(Stack) = "" Then
            '切换到主页面
            PageChangeExit()
            IsChangingPage = True '防止下面的勾选直接触发了 PageChangeActual
            Dim TopNavButtons As MyRadioButton() = {
                BtnTitleSelect0, BtnTitleSelect1, BtnTitleSelect2, BtnTitleSelect4,
                BtnTitleSelect5, BtnTitleSelect6, BtnTitleSelect3
            }
            TopNavButtons.FirstOrDefault(Function(b) b IsNot Nothing AndAlso CInt(Val(b.Tag)) = Stack.Page)?.SetChecked(True, True, PageNameGet(PageCurrent) = "")
            IsChangingPage = False
            Select Case Stack.Page
                Case PageType.Download
                    If FrmDownloadLeft Is Nothing Then FrmDownloadLeft = New PageDownloadLeft
                    CType(FrmDownloadLeft.PanItem.Children(SubType), MyListItem).SetChecked(True, True, Stack = PageCurrent)
                Case PageType.Setup
                    'PCL Linking：联机页会跳到指定的设置子页，需要同步左侧导航的勾选状态
                    If FrmSetupLeft Is Nothing Then FrmSetupLeft = New PageSetupLeft
                    CType(FrmSetupLeft.PanItem.Children(SubType), MyListItem).SetChecked(True, True, Stack = PageCurrent)
                Case PageType.Tools
                    If FrmToolsLeft Is Nothing Then FrmToolsLeft = New PageToolsLeft
                    CType(FrmToolsLeft.PanItem.Children(SubType), MyListItem).SetChecked(True, True, Stack = PageCurrent)
            End Select
            PageChangeActual(Stack, SubType)
        Else
            '切换到次页面
            Select Case Stack.Page
                Case PageType.InstanceSetup
                    If FrmInstanceLeft Is Nothing Then FrmInstanceLeft = New PageInstanceLeft
                    CType(FrmInstanceLeft.PanItem.Children(SubType), MyListItem).SetChecked(True, True, Stack = PageCurrent)
            End Select
            PageChangeActual(Stack, SubType)
        End If
    End Sub
    ''' <summary>
    ''' 通过点击导航栏改变页面。
    ''' </summary>
    Private Sub BtnTitleSelect_Click(sender As MyRadioButton, raiseByMouse As Boolean) Handles BtnTitleSelect0.Check, BtnTitleSelect1.Check, BtnTitleSelect2.Check, BtnTitleSelect3.Check, BtnTitleSelect4.Check, BtnTitleSelect5.Check, BtnTitleSelect6.Check
        If IsChangingPage Then Return
        PageChangeActual(Val(sender.Tag))
    End Sub
    ''' <summary>
    ''' 通过点击返回按钮或手动触发返回来改变页面。
    ''' </summary>
    Public Sub PageBack() Handles BtnTitleInner.Click
        If PageStack.Any() Then
            PageChangeActual(PageStack(0))
        Else
            PageChange(PageType.Launch)
        End If
    End Sub

    '实际处理页面切换
    ''' <summary>
    ''' 切换现有页面的实际方法。
    ''' </summary>
    Private Sub PageChangeActual(Stack As PageStackData, Optional SubType As PageSubType = -1)
        If PageCurrent = Stack AndAlso (PageCurrentSub = SubType OrElse SubType = -1) Then Return
        If Stack.Page = PageType.InstanceSetup AndAlso PageInstanceLeft.Instance IsNot Nothing AndAlso McInstanceLock.IsLocked(PageInstanceLeft.Instance) Then
            Hint("该实例正在被修改，暂时无法进入实例设置！", HintType.Red)
            Return
        End If
        AniControlEnabled += 1
        Try

#Region "子页面处理"
            Dim PageName As String = PageNameGet(Stack)
            If PageName = "" Then
                '即将切换到一个顶级页面
                PageChangeExit()
            Else
                '即将切换到一个子页面
                If PageStack.Any Then
                    '子页面 → 另一个子页面，更新
                    AniStart({
                        AaOpacity(LabTitleInner, -LabTitleInner.Opacity, 130),
                        AaCode(Sub() LabTitleInner.Text = LocalizationCore.TranslateText(PageName),, True),
                        AaOpacity(LabTitleInner, 1, 150, 30)
                    }, "FrmMain Titlebar SubLayer")
                    If PageStack.Contains(Stack) Then
                        '返回到更上层的子页面
                        Do While PageStack.Contains(Stack)
                            PageStack.RemoveAt(0)
                        Loop
                    Else
                        '进入更深层的子页面
                        PageStack.Insert(0, PageCurrent)
                    End If
                Else
                    '主页面 → 子页面，进入
                    PanTitleInner.Visibility = Visibility.Visible
                    PanTitleMain.IsHitTestVisible = False
                    PanTitleInner.IsHitTestVisible = True
                    PageNameRefresh(Stack)
                    AniStart({
                        AaOpacity(PanTitleMain, -PanTitleMain.Opacity, 150),
                        AaX(PanTitleMain, 12 - PanTitleMain.Margin.Left, 150,, New AniEaseInFluent(AniEasePower.Weak)),
                        AaOpacity(PanTitleInner, 1 - PanTitleInner.Opacity, 150, 200),
                        AaX(PanTitleInner, -PanTitleInner.Margin.Left, 350, 200, New AniEaseOutBack),
                        AaCode(Sub() PanTitleMain.Visibility = Visibility.Collapsed,, True)
                    }, "FrmMain Titlebar FirstLayer")
                    PageStack.Insert(0, PageCurrent)
                End If
            End If
#End Region

#Region "实际更改页面框架 UI"
            PageLast = PageCurrent
            PageCurrent = Stack
            Select Case Stack.Page
                Case PageType.Launch '启动
                    PageChangeAnim(FrmLaunchLeft, FrmLaunchRight)
                Case PageType.Download '下载
                    If FrmDownloadLeft Is Nothing Then FrmDownloadLeft = New PageDownloadLeft
                    'PageGet 方法会在未设置 SubType 时指定默认值，并建立相关页面的实例
                    PageChangeAnim(FrmDownloadLeft, FrmDownloadLeft.PageGet(SubType))
                Case PageType.Link '联机
                    If FrmLinkMain Is Nothing Then FrmLinkMain = New PageLinkMain
                    PageChangeAnim(New MyPageLeft, FrmLinkMain)
                Case PageType.Friends '好友与私信
                    If FrmFriends Is Nothing Then FrmFriends = New PageFriends
                    PageChangeAnim(New MyPageLeft, FrmFriends)
                Case PageType.Tools '实用工具集
                    If FrmToolsLeft Is Nothing Then FrmToolsLeft = New PageToolsLeft
                    PageChangeAnim(FrmToolsLeft, FrmToolsLeft.PageGet(SubType))
                Case PageType.Help '使用帮助（独立顶部栏页面）
                    If FrmHelp Is Nothing Then FrmHelp = New PageHelp
                    PageChangeAnim(New MyPageLeft, FrmHelp)
                Case PageType.Setup '设置
                    If FrmSetupLeft Is Nothing Then FrmSetupLeft = New PageSetupLeft
                    PageChangeAnim(FrmSetupLeft, FrmSetupLeft.PageGet(SubType))
                Case PageType.InstanceSelect '版本选择
                    If FrmSelectLeft Is Nothing Then FrmSelectLeft = New PageSelectLeft
                    If FrmSelectRight Is Nothing Then FrmSelectRight = New PageSelectRight
                    PageChangeAnim(FrmSelectLeft, FrmSelectRight)
                Case PageType.TaskManager '任务管理
                    If FrmSpeedLeft Is Nothing Then FrmSpeedLeft = New PageSpeedLeft
                    If FrmSpeedRight Is Nothing Then FrmSpeedRight = New PageSpeedRight
                    PageChangeAnim(FrmSpeedLeft, FrmSpeedRight)
                Case PageType.InstanceSetup '版本设置
                    If FrmInstanceLeft Is Nothing Then FrmInstanceLeft = New PageInstanceLeft
                    PageChangeAnim(FrmInstanceLeft, FrmInstanceLeft.PageGet(SubType))
                Case PageType.ResourceDetail '社区资源详情
                    If FrmDownloadResourceDetail Is Nothing Then FrmDownloadResourceDetail = New PageDownloadResourceDetail
                    PageChangeAnim(New MyPageLeft, FrmDownloadResourceDetail)
            End Select
#End Region

#Region "设置为最新状态"
            BtnExtraDownload.ShowRefresh()
            BtnExtraApril.ShowRefresh()
#End Region

            Logger.Info($"切换主要页面：{Stack.Page}, {SubType}")
        Catch ex As Exception
            Logger.Error(ex, $"切换主要页面失败（ID {PageCurrent.Page}）")
        Finally
            AniControlEnabled -= 1
        End Try
    End Sub
    Private Sub PageChangeAnim(TargetLeft As FrameworkElement, TargetRight As FrameworkElement)
        AniStop("FrmMain LeftChange")
        AniStop("PageLeft PageChange") '停止左边栏变更导致的右页面切换动画，防止它与本动画一起触发多次 PageOnEnter
        AniControlEnabled += 1
        '清除新页面关联性
        If TargetLeft.Parent IsNot Nothing Then TargetLeft.SetValue(ContentPresenter.ContentProperty, Nothing)
        If TargetRight IsNot Nothing AndAlso TargetRight.Parent IsNot Nothing Then TargetRight.SetValue(ContentPresenter.ContentProperty, Nothing)
        PageLeft = TargetLeft
        PageRight = TargetRight
        '检查是否切入无左侧边栏的全宽页（如好友 / 帮助 / 联机 / 资源详情），提前收起左栏背景与阴影避免透出
        Dim IsTargetFullWidth As Boolean = (TargetLeft.GetType() Is GetType(MyPageLeft))
        If IsTargetFullWidth AndAlso (RectLeftBackground.Width > 0.1 OrElse RectLeftShadow.Opacity > 0.01) Then
            AniStart({
                AaWidth(RectLeftBackground, -RectLeftBackground.Width, 160,, New AniEaseOutFluent),
                AaOpacity(RectLeftShadow, -RectLeftShadow.Opacity, 140),
                AaCode(Sub() PanMainLeft.IsHitTestVisible = True, 160)
            }, "FrmMain LeftChange", True)
        End If
        CType(PanMainLeft.Child, MyPageLeft).TriggerHideAnimation()
        CType(PanMainRight.Child, MyPageRight).PageOnExit()
        AniControlEnabled -= 1
        '执行动画
        AniStart({
            AaCode(
            Sub()
                AniControlEnabled += 1
                '把新页面添加进容器
                PanMainLeft.Child = PageLeft
                PageLeft.Opacity = 0
                PanMainLeft.Background = Nothing
                AniControlEnabled -= 1
                RunInUi(Sub() PanMainLeft_Resize(PanMainLeft.ActualWidth), True)
            End Sub, 110),
            AaCode(
            Sub()
                '延迟触发页面通用动画，以使得在 Loaded 事件中加载的控件得以处理
                PageLeft.Opacity = 1
                PageLeft.TriggerShowAnimation()
            End Sub, 30, True)
        }, "FrmMain PageChangeLeft")
        AniStart({
            AaCode(
            Sub()
                AniControlEnabled += 1
                CType(PanMainRight.Child, MyPageRight).PageOnForceExit()
                '把新页面添加进容器
                PanMainRight.Child = PageRight
                PageRight.Opacity = 0
                PanMainRight.Background = Nothing
                AniControlEnabled -= 1
                RunInUi(Sub() BtnExtraBack.ShowRefresh(), True)
            End Sub, 110),
            AaCode(
            Sub()
                '延迟触发页面通用动画，以使得在 Loaded 事件中加载的控件得以处理
                PageRight.Opacity = 1
                PageRight.PageOnEnter()
            End Sub, 30, True)
        }, "FrmMain PageChangeRight")
    End Sub
    ''' <summary>
    ''' 退出子界面。
    ''' </summary>
    Private Sub PageChangeExit()
        If PageStack.Any Then
            '子页面 → 主页面，退出
            PanTitleMain.Visibility = Visibility.Visible
            PanTitleMain.IsHitTestVisible = True
            PanTitleInner.IsHitTestVisible = False
            AniStart({
                AaOpacity(PanTitleInner, -PanTitleInner.Opacity, 150),
                AaX(PanTitleInner, -18 - PanTitleInner.Margin.Left, 150,, New AniEaseInFluent),
                AaOpacity(PanTitleMain, 1 - PanTitleMain.Opacity, 150, 200),
                AaX(PanTitleMain, -PanTitleMain.Margin.Left, 350, 200, New AniEaseOutBack(AniEasePower.Weak)),
                AaCode(Sub() PanTitleInner.Visibility = Visibility.Collapsed,, True)
            }, "FrmMain Titlebar FirstLayer")
            PageStack.Clear()
        Else
            '主页面 → 主页面，无事发生
        End If
    End Sub

    '左边栏改变
    Private Sub PanMainLeft_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles PanMainLeft.SizeChanged
        If Not e.WidthChanged Then Return
        PanMainLeft_Resize(e.NewSize.Width)
    End Sub
    Private Sub PanMainLeft_Resize(NewWidth As Double)
        Dim Delta As Double = NewWidth - RectLeftBackground.Width
        If Math.Abs(Delta) > 0.1 AndAlso AniControlEnabled = 0 Then
            If PanMain.Opacity < 0.1 Then PanMainLeft.IsHitTestVisible = False '避免左边栏指向背景未能完美覆盖左边栏
            If NewWidth > 0 Then
                '宽度足够，显示
                AniStart({
                    AaWidth(RectLeftBackground, NewWidth - RectLeftBackground.Width, 180,, New AniEaseOutFluent(AniEasePower.ExtraStrong)),
                    AaOpacity(RectLeftShadow, 1 - RectLeftShadow.Opacity, 180),
                    AaCode(Sub() PanMainLeft.IsHitTestVisible = True, 150)
                }, "FrmMain LeftChange", True)
            Else
                '宽度不足，隐藏
                AniStart({
                    AaWidth(RectLeftBackground, -RectLeftBackground.Width, 180,, New AniEaseOutFluent),
                    AaOpacity(RectLeftShadow, -RectLeftShadow.Opacity, 180),
                    AaCode(Sub() PanMainLeft.IsHitTestVisible = True, 150)
                }, "FrmMain LeftChange", True)
            End If
        Else
            RectLeftBackground.Width = NewWidth
            RectLeftShadow.Opacity = If(NewWidth > 0.1, 1, 0)
            PanMainLeft.IsHitTestVisible = True
            AniStop("FrmMain LeftChange")
        End If
    End Sub

#End Region

#Region "控件拖动"

    '在时钟中调用，使得即使鼠标在窗口外松开，也可以释放控件
    Public Sub DragTick()
        If DragControl Is Nothing Then Return
        If Not Mouse.LeftButton = MouseButtonState.Pressed Then
            DragStop()
        End If
    End Sub
    '在鼠标移动时调用，以改变 Slider 位置
    Public Sub DragDoing() Handles PanBack.MouseMove
        If DragControl Is Nothing Then Return
        If Mouse.LeftButton = MouseButtonState.Pressed Then
            DragControl.DragDoing()
        Else
            DragStop()
        End If
    End Sub
    Public Sub DragStop()
        '存在其他线程调用的可能性，因此需要确保在 UI 线程运行
        RunInUi(Sub()
                    If DragControl Is Nothing Then Return
                    Dim Control = DragControl
                    DragControl = Nothing
                    Control.DragStop() '控件会在该事件中判断 DragControl，所以得放在后面
                End Sub)
    End Sub

#End Region

#Region "附加按钮"

    '音乐
    Private Sub BtnExtraMusic_Click(sender As Object, e As EventArgs) Handles BtnExtraMusic.Click
        MusicControlPause()
    End Sub
    Private Sub BtnExtraMusic_RightClick(sender As Object, e As EventArgs) Handles BtnExtraMusic.RightClick
        MusicControlNext()
    End Sub

    '任务管理
    Private Sub BtnExtraDownload_Click(sender As Object, e As EventArgs) Handles BtnExtraDownload.Click
        PageChange(PageType.TaskManager)
    End Sub
    Private Function BtnExtraDownload_ShowCheck() As Boolean
        Return HasDownloadingTask() AndAlso Not PageCurrent = PageType.TaskManager
    End Function

    '投降
    Public Sub AprilGiveup() Handles BtnExtraApril.Click
        If IsAprilEnabled AndAlso Not IsAprilGiveup Then
            Hint("=D", HintType.Green)
            IsAprilGiveup = True
            FrmLaunchLeft.AprilScaleTrans.ScaleX = 1
            FrmLaunchLeft.AprilScaleTrans.ScaleY = 1
            BtnExtraApril.ShowRefresh()
        End If
    End Sub
    Public Function BtnExtraApril_ShowCheck() As Boolean
        Return IsAprilEnabled AndAlso Not IsAprilGiveup AndAlso PageCurrent = PageType.Launch
    End Function

    '关闭 Minecraft
    Public Sub BtnExtraShutdown_Click() Handles BtnExtraShutdown.Click
        Try
            If McLaunchLoaderReal IsNot Nothing Then McLaunchLoaderReal.Cancel()
            For Each Watcher In McWatcherList
                Watcher.Kill()
            Next
            Hint("已关闭运行中的 Minecraft！", HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "强制关闭所有 Minecraft 失败")
        End Try
    End Sub
    Public Function BtnExtraShutdown_ShowCheck() As Boolean
        Return HasRunningMinecraft
    End Function

    '游戏实时日志窗口
    Public Sub BtnExtraGameLog_Click() Handles BtnExtraGameLog.Click
        WinGameLog.ShowOrActivate()
    End Sub
    Public Function BtnExtraGameLog_ShowCheck() As Boolean
        Return HasRunningMinecraft OrElse McWatcherList.Any()
    End Function

    ''' <summary>
    ''' 返回顶部。
    ''' </summary>
    Public Sub BackToTop() Handles BtnExtraBack.Click
        Dim RealScroll As MyScrollViewer = BtnExtraBack_GetRealChild()
        If RealScroll IsNot Nothing Then
            RealScroll.PerformVerticalOffsetDelta(-RealScroll.VerticalOffset)
        Else
            Logger.Error("无法返回顶部，未找到合适的 RealScroll", LogBehavior.Toast)
        End If
    End Sub
    Private Function BtnExtraBack_ShowCheck() As Boolean
        Dim RealScroll As MyScrollViewer = BtnExtraBack_GetRealChild()
        Return RealScroll IsNot Nothing AndAlso RealScroll.Visibility = Visibility.Visible AndAlso RealScroll.VerticalOffset > Height + If(BtnExtraBack.Show, 0, 700)
    End Function
    Private Function BtnExtraBack_GetRealChild() As MyScrollViewer
        If PanMainRight.Child Is Nothing OrElse TypeOf PanMainRight.Child IsNot MyPageRight Then Return Nothing
        Dim Page As MyPageRight = PanMainRight.Child
        Return Page.FindName(Page.PanScroll)
    End Function

#End Region

    '愚人节鼠标位置
    Public lastMouseArg As MouseEventArgs = Nothing
    Private Sub FormMain_MouseMove(sender As Object, e As MouseEventArgs) Handles Me.MouseMove
        lastMouseArg = e
    End Sub

#Region "动态氛围、天气更替、背景轮换与字体排版"

    Private _MainAtmosphere As AtmosphereCanvasController
    Private _BgRotateTimer As System.Windows.Threading.DispatcherTimer
    Private _IsUpdatingAtmosphereOverlay As Boolean = False

    Public Sub RefreshAtmosphereOverlay()
        If CanvasWinterSnow Is Nothing OrElse _IsUpdatingAtmosphereOverlay Then Return
        _IsUpdatingAtmosphereOverlay = True
        Try
            If _MainAtmosphere Is Nothing Then
                _MainAtmosphere = New AtmosphereCanvasController(CanvasWinterSnow, IsPreview:=False) With {
                    .OnActiveWeatherChanged = Sub(ActiveMode, Label)
                                                  If CurrentActiveWeather <> ActiveMode Then
                                                      CurrentActiveWeather = ActiveMode
                                                      ThemeRefresh()
                                                  End If
                                              End Sub
                }
            End If
            Dim ModeVal As Integer = 0
            Dim WeatherCycle As Boolean = False
            Dim DensityVal As Integer = 2
            Dim PauseInGame As Boolean = True
            Try
                If Settings.Get(Of Integer)("UiColorMode") = 3 Then Settings.Set("UiColorMode", 0)
                ModeVal = Settings.Get(Of Integer)("UiAtmosphereMode")
                WeatherCycle = Settings.Get(Of Boolean)("UiAtmosphereWeatherCycle")
                DensityVal = Settings.Get(Of Integer)("UiAtmosphereDensity")
                PauseInGame = Settings.Get(Of Boolean)("UiAtmospherePauseInGame")
            Catch
            End Try
            Dim ShouldPause As Boolean = _Hidden OrElse WindowState = WindowState.Minimized OrElse (PauseInGame AndAlso HasRunningMinecraft)
            _MainAtmosphere.Configure(CType(Math.Max(0, Math.Min(7, ModeVal)), AtmosphereMode), WeatherCycle, DensityVal, IsThemeDark(), ShouldPause)
        Finally
            _IsUpdatingAtmosphereOverlay = False
        End Try
    End Sub

    Public Sub TriggerNextWeather()
        _MainAtmosphere?.NextWeather()
    End Sub

    Private Sub FormMain_AtmosphereStateChanged(sender As Object, e As EventArgs) Handles Me.StateChanged
        If _MainAtmosphere Is Nothing Then Return
        If WindowState = WindowState.Minimized OrElse _Hidden Then
            _MainAtmosphere.SetPaused(True)
        Else
            RefreshAtmosphereOverlay()
        End If
    End Sub

    Public Shared Sub RefreshBackgroundAutoRotate()
        If FrmMain Is Nothing OrElse Not FrmMain.IsLoaded Then Return
        FrmMain.ApplyBackgroundAutoRotate()
    End Sub

    Private Sub ApplyBackgroundAutoRotate()
        Dim Minutes As Integer = 0
        Try : Minutes = Settings.Get(Of Integer)("UiBackgroundAutoRotate") : Catch : End Try
        If _BgRotateTimer Is Nothing Then
            _BgRotateTimer = New System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background)
            AddHandler _BgRotateTimer.Tick, Sub()
                                                Try
                                                    PageSetupUI.BackgroundRefresh(False, True)
                                                Catch
                                                End Try
                                            End Sub
        End If
        If Minutes <= 0 Then
            _BgRotateTimer.Stop()
        Else
            _BgRotateTimer.Interval = TimeSpan.FromMinutes(Math.Max(1, Minutes))
            _BgRotateTimer.Start()
        End If
    End Sub

    Public Shared Sub ApplyTypographyAndDensity()
        If FrmMain Is Nothing OrElse Not FrmMain.IsLoaded Then Return
        RunInUi(
        Sub()
            Try
                Dim FontName = If(Settings.Get(Of String)("UiFontFamily"), "").Trim()
                If String.IsNullOrEmpty(FontName) Then
                    FrmMain.ClearValue(Control.FontFamilyProperty)
                Else
                    FrmMain.FontFamily = New FontFamily(FontName)
                End If
                Dim ScaleIdx As Integer = Settings.Get(Of Integer)("UiFontScale")
                Dim ScaleVal As Double = 1.0
                Select Case ScaleIdx
                    Case 0 : ScaleVal = 0.92
                    Case 2 : ScaleVal = 1.08
                    Case 3 : ScaleVal = 1.16
                    Case Else : ScaleVal = 1.0
                End Select
                Dim Compact As Boolean = Settings.Get(Of Boolean)("UiCompactMode")
                If Compact Then ScaleVal *= 0.95
                If Math.Abs(ScaleVal - 1.0) < 0.005 Then
                    FrmMain.PanMain.LayoutTransform = Transform.Identity
                Else
                    Dim St As New ScaleTransform(ScaleVal, ScaleVal)
                    St.Freeze()
                    FrmMain.PanMain.LayoutTransform = St
                End If
            Catch ex As Exception
                Logger.Warn(ex, "应用字体与信息密度设置失败")
            End Try
        End Sub)
    End Sub

    Public Shared Sub ApplyCustomLaunchButtonText()
        If FrmLaunchLeft Is Nothing OrElse FrmLaunchLeft.BtnLaunch Is Nothing Then Return
        RunInUi(
        Sub()
            Try
                If FrmLaunchLeft.BtnLaunchState <> 3 Then Return
                Dim Custom = If(Settings.Get(Of String)("UiHomeLaunchBtnText"), "").Trim()
                FrmLaunchLeft.BtnLaunch.Text = If(Not String.IsNullOrEmpty(Custom), Custom, LocalizationCore.TranslateText("启动游戏"))
            Catch
            End Try
        End Sub)
    End Sub

#End Region

End Class
