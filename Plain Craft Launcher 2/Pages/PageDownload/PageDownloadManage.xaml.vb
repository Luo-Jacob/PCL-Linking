Public Class PageDownloadManage
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False
    Private IsSyncingHistoryToggle As Boolean = False
    Private IsSyncingQuickToggles As Boolean = False
    Private IsSyncingCasToggle As Boolean = False
    Private LastCasSummary As ModHardlinkPoolCore.CasScanSummary = Nothing
    Private AllInstances As New List(Of McInstance)
    Private UpdatablePacks As New List(Of (Instance As McInstance, Meta As ModpackUpdater.ModpackMeta))
    Private LastSpeedResults As List(Of DownloadHistoryCore.SourceSpeedResult) = Nothing

    Private Sub PageDownloadManage_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        RemoveHandler DownloadCartCore.CartChanged, AddressOf OnCartChanged
        AddHandler DownloadCartCore.CartChanged, AddressOf OnCartChanged
        RemoveHandler DownloadHistoryCore.HistoryChanged, AddressOf OnHistoryChanged
        AddHandler DownloadHistoryCore.HistoryChanged, AddressOf OnHistoryChanged

        IsSyncingHistoryToggle = True
        Try
            CheckRecordHistory.Checked = DownloadHistoryCore.IsHistoryEnabled()
        Finally
            IsSyncingHistoryToggle = False
        End Try
        IsSyncingCasToggle = True
        Try
            CheckEnableCasPool.Checked = Settings.Get(Of Boolean)("ToolModCasPool")
        Finally
            IsSyncingCasToggle = False
        End Try
        SyncQuickDownloadToggles()

        If Not IsFirstLoaded Then
            IsFirstLoaded = True
        End If
        RefreshAllSections()
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        SyncQuickDownloadToggles()
        RefreshAllSections()
        Hint("已刷新下载管理与工具面板", Log:=False)
    End Sub

    Public Sub FocusThirdPartyPacksCard()
        If CardThirdPartyPacks Is Nothing Then Return
        CardThirdPartyPacks.IsSwapped = False
        CardThirdPartyPacks.TriggerForceResize()
        RunInUi(Sub() CardThirdPartyPacks.BringIntoView())
    End Sub

    Private Sub RefreshAllSections()
        RefreshInstanceDropdown()
        RefreshCartList()
        If CardPackUpdate IsNot Nothing AndAlso Not CardPackUpdate.IsSwapped Then RefreshUpdatablePacksList()
        If CardHistory IsNot Nothing AndAlso Not CardHistory.IsSwapped Then RefreshHistoryList()
    End Sub

    Private Sub CardPackUpdate_Swap(sender As Object, e As RouteEventArgs) Handles CardPackUpdate.Swap
        If Not CardPackUpdate.IsSwapped Then RefreshUpdatablePacksList()
    End Sub

    Private Sub CardHistory_Swap(sender As Object, e As RouteEventArgs) Handles CardHistory.Swap
        If Not CardHistory.IsSwapped Then RefreshHistoryList()
    End Sub

    Private Sub CardCasPool_Swap(sender As Object, e As RouteEventArgs) Handles CardCasPool.Swap
        If Not CardCasPool.IsSwapped AndAlso LastCasSummary Is Nothing Then RenderCasModList()
    End Sub

    Private Sub OnCartChanged()
        RunInUi(Sub() RefreshCartList())
    End Sub

    Private Sub OnHistoryChanged()
        RunInUi(Sub() If CardHistory Is Nothing OrElse Not CardHistory.IsSwapped Then RefreshHistoryList())
    End Sub

#Region "1. 批量待装队列（购物车）"

    Private Sub RefreshInstanceDropdown()
        AllInstances.Clear()
        ComboCartInstance.Items.Clear()
        Try
            AllInstances = McInstanceList.Values.SelectMany(Function(l) l).ToList()
        Catch
        End Try
        Dim SelectedIdx As Integer = -1
        For i As Integer = 0 To AllInstances.Count - 1
            Dim Inst = AllInstances(i)
            Try
                If Not Inst.IsLoaded Then Inst.Load()
            Catch
            End Try
            Dim McVerText = If(Inst.Version?.VanillaName, "未知")
            Dim Label = $"{Inst.Name} ({McVerText})"
            ComboCartInstance.Items.Add(New MyComboBoxItem With {.Content = Label, .Tag = Inst})
            If McInstanceSelected IsNot Nothing AndAlso Inst.PathVersion = McInstanceSelected.PathVersion Then
                SelectedIdx = i
            End If
        Next
        If SelectedIdx >= 0 Then
            ComboCartInstance.SelectedIndex = SelectedIdx
        ElseIf ComboCartInstance.Items.Count > 0 Then
            ComboCartInstance.SelectedIndex = 0
        End If
        ComboCartInstance.IsEnabled = AllInstances.Any()
        BtnCartInstallAll.IsEnabled = AllInstances.Any() AndAlso DownloadCartCore.Count() > 0
    End Sub

    Private Sub SyncQuickDownloadToggles()
        IsSyncingQuickToggles = True
        Try
            CheckQuickEnableCart.Checked = Settings.Get(Of Boolean)("ToolDownloadEnableCart")
            CheckQuickShowLatest.Checked = Settings.Get(Of Boolean)("ToolDownloadShowLatestOnly")
            CheckQuickAutoDeps.Checked = Settings.Get(Of Boolean)("ToolDownloadAutoDeps")
            If CheckCartAutoDeps IsNot Nothing Then CheckCartAutoDeps.Checked = CheckQuickAutoDeps.Checked
        Finally
            IsSyncingQuickToggles = False
        End Try
    End Sub

    Private Sub QuickDownloadToggle_Change() Handles CheckQuickEnableCart.Change, CheckQuickShowLatest.Change, CheckQuickAutoDeps.Change
        If IsSyncingQuickToggles Then Return
        Settings.Set("ToolDownloadEnableCart", CheckQuickEnableCart.Checked)
        Settings.Set("ToolDownloadShowLatestOnly", CheckQuickShowLatest.Checked)
        Settings.Set("ToolDownloadAutoDeps", CheckQuickAutoDeps.Checked)
        If CheckCartAutoDeps IsNot Nothing Then CheckCartAutoDeps.Checked = CheckQuickAutoDeps.Checked
        DownloadCartCore.NotifyCartChanged()
        RefreshCartList()
        Hint("下载便捷开关已保存！", HintType.Green)
    End Sub

    Private Sub BtnEnableCartFeature_Click() Handles BtnEnableCartFeature.Click
        Settings.Set("ToolDownloadEnableCart", True)
        SyncQuickDownloadToggles()
        DownloadCartCore.NotifyCartChanged()
        RefreshCartList()
        Hint("已启用「添加到待装清单」！现在去 Mod / 光影 / 材质包页面即可看到「+」加购按钮。", HintType.Green)
    End Sub

    Private Sub RefreshCartList()
        PanCartItems.Children.Clear()
        Dim Items = DownloadCartCore.GetItems()
        Dim CartEnabled = Settings.Get(Of Boolean)("ToolDownloadEnableCart")
        CardCart.Title = LocalizationCore.TranslateText($"批量待装队列（{Items.Count} 项）")
        If PanCartDisabledBanner IsNot Nothing Then
            PanCartDisabledBanner.Visibility = If(Not CartEnabled, Visibility.Visible, Visibility.Collapsed)
        End If
        HintCartEmpty.Visibility = If(CartEnabled AndAlso Not Items.Any(), Visibility.Visible, Visibility.Collapsed)
        BtnCartInstallAll.IsEnabled = Items.Any() AndAlso AllInstances.Any()
        BtnCartClearAll.IsEnabled = Items.Any()

        For Each Entry In Items
            Dim LocalEntry = Entry
            Dim PlatLabel = If(LocalEntry.Project.Platform = ResourcePlatforms.PlanetMinecraft, "PMC", LocalEntry.Project.Platform.ToString())
            Dim TypeLabel = "Mod"
            Select Case LocalEntry.ResourceType
                Case ResourceTypes.ResourcePack : TypeLabel = "材质包"
                Case ResourceTypes.Shader : TypeLabel = "光影包"
                Case ResourceTypes.DataPack : TypeLabel = "数据包"
            End Select
            Dim Row As New MyListItem With {
                .Title = LocalEntry.Project.TranslatedName,
                .Info = $"[{TypeLabel}] 来自 {PlatLabel} · {LocalEntry.Project.Slug}",
                .Height = 44,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = "pack://application:,,,/images/Blocks/CommandBlock.png"
            }
            Dim BtnOpen As New MyIconButton With {.ToolTip = LocalizationCore.TranslateText("查看资源详情"), .Logo = Logo.IconButtonOpen}
            Dim OpenDetailAction =
            Sub()
                FrmMain.PageChange(New FormMain.PageStackData With {
                    .Page = FormMain.PageType.ResourceDetail,
                    .Additional = {LocalEntry.Project, New List(Of String), Nothing, ModLoaders.None, LocalEntry.ResourceType}
                })
            End Sub
            AddHandler BtnOpen.Click, OpenDetailAction
            AddHandler Row.Click, OpenDetailAction
            Dim BtnRemove As New MyIconButton With {.ToolTip = LocalizationCore.TranslateText("移出待装队列"), .Logo = Logo.IconButtonDelete}
            AddHandler BtnRemove.Click,
            Sub()
                DownloadCartCore.RemoveItem(LocalEntry.Project.Id, LocalEntry.Project.Platform)
            End Sub
            Row.Buttons = {BtnOpen, BtnRemove}
            PanCartItems.Children.Add(Row)
        Next
        CardCart.TriggerForceResize()
    End Sub

    Private Sub BtnCartInstallAll_Click() Handles BtnCartInstallAll.Click
        Dim SelItem = TryCast(ComboCartInstance.SelectedItem, MyComboBoxItem)
        Dim TargetInst = TryCast(SelItem?.Tag, McInstance)
        If TargetInst Is Nothing Then
            Hint("请先选择一个目标 Minecraft 实例！", HintType.Red)
            Return
        End If
        BtnCartInstallAll.IsEnabled = False
        BtnCartInstallAll.Text = LocalizationCore.TranslateText("正在解析匹配…")
        DownloadCartCore.DeployCartToInstance(TargetInst, CheckCartAutoDeps.Checked,
        Sub(Ok As Boolean, Msg As String)
            BtnCartInstallAll.IsEnabled = DownloadCartCore.Count() > 0 AndAlso AllInstances.Any()
            BtnCartInstallAll.Text = LocalizationCore.TranslateText("一键全部安装")
            Hint(Msg, If(Ok, HintType.Green, HintType.Red))
        End Sub)
    End Sub

    Private Sub BtnCartClearAll_Click() Handles BtnCartClearAll.Click
        DownloadCartCore.Clear()
        Hint("已清空批量待装队列", HintType.Blue)
    End Sub

#End Region

#Region "2. 外部链接直达"

    Private Sub TextExternalUrl_KeyDown(sender As Object, e As KeyEventArgs) Handles TextExternalUrl.KeyDown
        If e.Key = Key.Enter Then TriggerParseUrl()
    End Sub

    Private Sub BtnParseUrl_Click() Handles BtnParseUrl.Click
        TriggerParseUrl()
    End Sub

    Private Sub TriggerParseUrl()
        BtnParseUrl.IsEnabled = False
        ResourceLinkResolver.ResolveAndOpenUrl(TextExternalUrl.Text,
        Sub(Ok As Boolean, Msg As String)
            BtnParseUrl.IsEnabled = True
            Hint(Msg, If(Ok, HintType.Green, HintType.Red))
        End Sub)
    End Sub

#End Region

#Region "3. 整合包增量更新"

    Private Sub BtnRefreshPacks_Click() Handles BtnRefreshPacks.Click
        RefreshUpdatablePacksList()
        Hint("已刷新可更新整合包实例列表", Log:=False)
    End Sub

    Private Sub RefreshUpdatablePacksList()
        ComboPackInstances.Items.Clear()
        UpdatablePacks = ModpackUpdater.ListUpdatableModpackInstances()
        For Each Pair In UpdatablePacks
            ComboPackInstances.Items.Add(New MyComboBoxItem With {
                .Content = $"{Pair.Instance.Name} · {Pair.Meta.ProjectName} ({Pair.Meta.VersionDisplay})",
                .Tag = Pair
            })
        Next
        Dim HasAny = UpdatablePacks.Any()
        ComboPackInstances.IsEnabled = HasAny
        BtnCheckPackUpdate.IsEnabled = HasAny
        HintNoUpdatablePacks.Visibility = If(HasAny, Visibility.Collapsed, Visibility.Visible)
        If HasAny Then ComboPackInstances.SelectedIndex = 0
    End Sub

    Private Sub BtnCheckPackUpdate_Click() Handles BtnCheckPackUpdate.Click
        Dim Sel = TryCast(ComboPackInstances.SelectedItem, MyComboBoxItem)
        If Sel Is Nothing OrElse Sel.Tag Is Nothing Then Return
        Dim Pair = DirectCast(Sel.Tag, (Instance As McInstance, Meta As ModpackUpdater.ModpackMeta))
        BtnCheckPackUpdate.IsEnabled = False
        LabPackUpdateStatus.Visibility = Visibility.Visible
        LabPackUpdateStatus.Text = $"正在检测「{Pair.Meta.ProjectName}」最新版本…"

        RunInNewThread(
        Sub()
            Try
                Dim Latest = ModpackUpdater.CheckModpackUpdate(Pair.Meta)
                RunInUi(
                Sub()
                    If Latest Is Nothing Then
                        BtnCheckPackUpdate.IsEnabled = True
                        LabPackUpdateStatus.Text = $"「{Pair.Instance.Name}」当前已为最新版本（{Pair.Meta.VersionDisplay}）。"
                        Hint("当前整合包已是最新版本！", HintType.Green)
                        Return
                    End If
                    LabPackUpdateStatus.Text = $"发现新版：{Latest.Display}（更新于 {Latest.ReleaseDate:yyyy-MM-dd}），正在拉取文件对比差异…"
                    ModpackUpdater.ComputeAndApplyIncrementalUpdate(Pair.Instance, Pair.Meta, Latest,
                        OnStatus:=Sub(St) RunInUi(Sub() LabPackUpdateStatus.Text = St),
                        OnFinished:=
                        Sub(Ok As Boolean, Msg As String)
                            BtnCheckPackUpdate.IsEnabled = True
                            LabPackUpdateStatus.Text = Msg
                            Hint(Msg, If(Ok, HintType.Green, HintType.Red))
                            If Ok Then RefreshUpdatablePacksList()
                        End Sub)
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnCheckPackUpdate.IsEnabled = True
                    LabPackUpdateStatus.Text = $"检测整合包更新失败：{ex.Message}"
                    Hint($"检测更新失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "Check Pack Update")
    End Sub

#End Region

#Region "4. 下载源测速择优"

    Private Sub BtnRunSpeedTest_Click() Handles BtnRunSpeedTest.Click
        BtnRunSpeedTest.IsEnabled = False
        BtnApplyFastestSource.IsEnabled = False
        LabSpeedSummary.Text = "正在并发测试各线路响应延迟，请稍候…"
        PanSpeedResults.Children.Clear()

        RunInNewThread(
        Sub()
            Dim Results = DownloadHistoryCore.TestAllDownloadSources()
            RunInUi(
            Sub()
                LastSpeedResults = Results
                BtnRunSpeedTest.IsEnabled = True
                BtnApplyFastestSource.IsEnabled = Results.Any(Function(r) r.IsReachable)
                PanSpeedResults.Children.Clear()
                For Each R In Results.OrderBy(Function(x) x.LatencyMs)
                    Dim Item As New MyListItem With {
                        .Title = R.DisplayName,
                        .Info = $"{R.TestUrl}  |  状态：{R.StatusText}",
                        .Height = 42,
                        .Type = MyListItem.CheckType.Clickable,
                        .Logo = If(R.IsReachable, "pack://application:,,,/images/Blocks/Grass.png", "pack://application:,,,/images/Blocks/RedstoneBlock.png")
                    }
                    PanSpeedResults.Children.Add(Item)
                Next
                Dim ReachCnt = Results.Where(Function(r) r.IsReachable).Count
                LabSpeedSummary.Text = $"测速完成：{ReachCnt}/{Results.Count} 条线路可达。"
            End Sub)
        End Sub, "Download Speed Test")
    End Sub

    Private Sub BtnApplyFastestSource_Click() Handles BtnApplyFastestSource.Click
        If LastSpeedResults Is Nothing Then Return
        Dim Msg = DownloadHistoryCore.ApplyFastestDownloadSource(LastSpeedResults)
        LabSpeedSummary.Text = Msg
        Hint(Msg, HintType.Green)
    End Sub

#End Region

#Region "5. 下载历史与失败重试"

    Private Sub CheckRecordHistory_Change() Handles CheckRecordHistory.Change
        If IsSyncingHistoryToggle Then Return
        Settings.Set("ToolDownloadRecordHistory", CheckRecordHistory.Checked)
        Hint(If(CheckRecordHistory.Checked, "已开启下载历史记录", "已关闭下载历史记录（之后不会保存新记录）"), HintType.Blue)
    End Sub

    Private Sub BtnRefreshHistory_Click() Handles BtnRefreshHistory.Click
        RefreshHistoryList()
    End Sub

    Private Sub BtnClearHistory_Click() Handles BtnClearHistory.Click
        If MyMsgBox("确定要清空全部本地下载历史记录吗？（不会删除已下载的文件）", "清空下载历史", "清空", "取消", IsWarn:=True) <> 1 Then Return
        DownloadHistoryCore.ClearHistory()
        Hint("已清空下载历史记录", HintType.Green)
    End Sub

    Private Sub RefreshHistoryList()
        PanHistoryItems.Children.Clear()
        Dim Entries = DownloadHistoryCore.LoadHistory()
        CardHistory.Title = LocalizationCore.TranslateText($"下载历史记录与失败重试（{Entries.Count} 条）")
        HintHistoryEmpty.Visibility = If(Entries.Any(), Visibility.Collapsed, Visibility.Visible)
        BtnClearHistory.IsEnabled = Entries.Any()

        For Each Entry In Entries.Take(80)
            Dim LocalEntry = Entry
            Dim StatusTag = If(LocalEntry.Status = "success", "成功", "失败")
            Dim ErrPart = If(String.IsNullOrWhiteSpace(LocalEntry.ErrorMessage), "", $" · {LocalEntry.ErrorMessage}")
            Dim Row As New MyListItem With {
                .Title = $"{LocalEntry.Title}  [{StatusTag}]",
                .Info = $"{LocalEntry.TimeText} · {LocalEntry.FileName}{ErrPart}",
                .Height = 44,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = If(LocalEntry.Status = "success", "pack://application:,,,/images/Blocks/Grass.png", "pack://application:,,,/images/Blocks/RedstoneBlock.png")
            }
            Dim BtnRetry As New MyIconButton With {.ToolTip = If(LocalEntry.Status = "success", "重新下载到原位置", "重试下载"), .Logo = Logo.IconButtonRefresh}
            AddHandler BtnRetry.Click, Sub() DownloadHistoryCore.RetryDownload(LocalEntry)

            Dim BtnReinstall As New MyIconButton With {.ToolTip = "安装到其他游戏实例", .Logo = "M469 469V128a43 43 0 0 1 86 0v341h341a43 43 0 0 1 0 86H555v341a43 43 0 0 1-86 0V555H128a43 43 0 0 1 0-86h341z"}
            AddHandler BtnReinstall.Click,
            Sub()
                If Not AllInstances.Any() Then
                    Hint("暂无可选的游戏实例！", HintType.Red)
                    Return
                End If
                Dim Radios = AllInstances.Select(Function(inst) CType(New MyRadioBox With {.Text = $"{inst.Name} ({If(inst.Version?.VanillaName, "未知")})"}, IMyRadio)).ToArray()
                Dim Sel = MyMsgBoxSelect(Radios, $"选择要将「{LocalEntry.Title}」重装到哪个实例：", "安装到此实例", "取消")
                If Sel.HasValue Then DownloadHistoryCore.ReinstallToInstance(LocalEntry, AllInstances(Sel.Value))
            End Sub

            Dim BtnDel As New MyIconButton With {.ToolTip = "删除该条记录", .Logo = Logo.IconButtonDelete}
            AddHandler BtnDel.Click, Sub() DownloadHistoryCore.RemoveEntry(LocalEntry.Id)

            Row.Buttons = {BtnRetry, BtnReinstall, BtnDel}
            PanHistoryItems.Children.Add(Row)
        Next
    End Sub

#End Region

#Region "6. 跨实例 Mod 硬链接去重池 (CAS)"

    Private Function GetCasPoolDir() As String
        Return IO.Path.Combine(McFolderSelected.TrimEnd("\"c), "PCL_ModPool")
    End Function

    Private Sub CheckEnableCasPool_Change() Handles CheckEnableCasPool.Change
        If IsSyncingCasToggle Then Return
        Settings.Set("ToolModCasPool", CheckEnableCasPool.Checked)
        Hint(If(CheckEnableCasPool.Checked, "已启用跨实例 Mod 硬链接去重池（复用或安装 Mod 时自动硬链接节省磁盘空间）", "已关闭跨实例 Mod 硬链接去重池（默认仅复制独立文件）"), HintType.Blue)
    End Sub

    Private Sub BtnCasScan_Click() Handles BtnCasScan.Click
        If String.IsNullOrWhiteSpace(McFolderSelected) Then
            Hint("请先选择一个 Minecraft 文件夹！", HintType.Red)
            Return
        End If
        BtnCasScan.IsEnabled = False
        LabCasSummary.Text = "正在计算跨实例 Mod SHA-256..."
        RunInNewThread(
        Sub()
            Try
                Dim Summary = ModHardlinkPoolCore.ScanAllInstancesMods(McFolderSelected, GetCasPoolDir())
                RunInUi(
                Sub()
                    BtnCasScan.IsEnabled = True
                    LastCasSummary = Summary
                    RenderCasModList()
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnCasScan.IsEnabled = True
                    LabCasSummary.Text = "扫描失败"
                    Hint($"扫描跨实例 Mod 库失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "CAS Mod Scan")
    End Sub

    Private Sub TextCasSearch_TextChanged() Handles TextCasSearch.TextChanged
        RenderCasModList()
    End Sub

    Private Sub RenderCasModList()
        PanCasModList.Children.Clear()
        If LastCasSummary Is Nothing Then Return
        Dim ReclaimMb = LastCasSummary.ReclaimableBytes / (1024.0 * 1024.0)
        LabCasSummary.Text = $"共 {LastCasSummary.TotalModFiles} 个文件，去重后 {LastCasSummary.UniqueModCount} 个独立 Mod，可节省 {ReclaimMb:F1} MB（重复 {LastCasSummary.DuplicateFileCount} 份）"

        Dim Filter = If(TextCasSearch.Text, "").Trim()
        Dim Filtered = LastCasSummary.Entries.Where(Function(e) Filter = "" OrElse e.FileName.IndexOf(Filter, StringComparison.OrdinalIgnoreCase) >= 0).Take(60).ToList()
        For Each Entry In Filtered
            Dim LocalEntry = Entry
            Dim SizeMb = LocalEntry.SizeBytes / (1024.0 * 1024.0)
            Dim Row As New MyListItem With {
                .Title = LocalEntry.FileName,
                .Info = $"{SizeMb:F2} MB · 实例 ({LocalEntry.InstanceNames.Count})：{String.Join(", ", LocalEntry.InstanceNames.Take(4))}{If(LocalEntry.InstanceNames.Count > 4, " 等", "")}",
                .Height = 42,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = "pack://application:,,,/images/Blocks/Anvil.png"
            }
            Dim BtnInstallToInst As New MyIconButton With {
                .ToolTip = "安装此 Mod 到目标实例" & If(Settings.Get(Of Boolean)("ToolModCasPool"), "（硬链接池）", "（独立副本）"),
                .Logo = "M469 469V128a43 43 0 0 1 86 0v341h341a43 43 0 0 1 0 86H555v341a43 43 0 0 1-86 0V555H128a43 43 0 0 1 0-86h341z"
            }
            AddHandler BtnInstallToInst.Click,
            Sub()
                If Not AllInstances.Any() Then
                    Hint("暂无可用的游戏实例！", HintType.Red)
                    Return
                End If
                Dim Radios = AllInstances.Select(Function(inst) CType(New MyRadioBox With {.Text = inst.Name}, IMyRadio)).ToArray()
                Dim Picked = MyMsgBoxSelect(Radios, $"将「{LocalEntry.FileName}」安装到哪个实例？", "安装", "取消")
                If Picked Is Nothing Then Return
                Dim TargetInst = AllInstances(Picked.Value)
                Try
                    Dim UseCas = Settings.Get(Of Boolean)("ToolModCasPool")
                    Dim Dest = ModHardlinkPoolCore.InstallModFromLibrary(LocalEntry.SamplePath, TargetInst.PathIndie & "mods\", UseCas, GetCasPoolDir())
                    Hint($"已安装 {IO.Path.GetFileName(Dest)} 到「{TargetInst.Name}」" & If(UseCas, "（硬链接模式）", ""), HintType.Green)
                Catch ex As Exception
                    Hint($"安装 Mod 失败：{ex.Message}", HintType.Red)
                End Try
            End Sub
            Row.Buttons = {BtnInstallToInst}
            PanCasModList.Children.Add(Row)
        Next
    End Sub

    Private Sub BtnCasDeduplicate_Click() Handles BtnCasDeduplicate.Click
        If Not Settings.Get(Of Boolean)("ToolModCasPool") Then
            If MyMsgBox("跨实例 Mod 硬链接去重池当前处于关闭状态。是否立即开启并对当前所有重复 Mod 执行 NTFS 硬链接去重？", "启用并去重", "开启并去重", "取消") <> 1 Then Return
            Settings.Set("ToolModCasPool", True)
            IsSyncingCasToggle = True
            CheckEnableCasPool.Checked = True
            IsSyncingCasToggle = False
        End If
        BtnCasDeduplicate.IsEnabled = False
        LabCasSummary.Text = "正在创建 NTFS 硬链接去重池..."
        RunInNewThread(
        Sub()
            Try
                Dim PoolDir = GetCasPoolDir()
                Dim Res = ModHardlinkPoolCore.DeduplicateToPool(McFolderSelected, PoolDir)
                Dim Updated = ModHardlinkPoolCore.ScanAllInstancesMods(McFolderSelected, PoolDir)
                RunInUi(
                Sub()
                    BtnCasDeduplicate.IsEnabled = True
                    LastCasSummary = Updated
                    RenderCasModList()
                    Dim SavedMb = Res.SavedBytes / (1024.0 * 1024.0)
                    Hint($"硬链接去重完成：已合并 {Res.HardlinkedCount} 份重复 Mod，节省约 {SavedMb:F1} MB！", HintType.Green)
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnCasDeduplicate.IsEnabled = True
                    Hint($"硬链接去重失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "CAS Deduplicate")
    End Sub

    Private Sub BtnCasRestore_Click() Handles BtnCasRestore.Click
        BtnCasRestore.IsEnabled = False
        LabCasSummary.Text = "正在还原独立文件副本..."
        RunInNewThread(
        Sub()
            Try
                Dim PoolDir = GetCasPoolDir()
                Dim Res = ModHardlinkPoolCore.RestoreIndependentCopies(McFolderSelected, PoolDir)
                Dim Updated = ModHardlinkPoolCore.ScanAllInstancesMods(McFolderSelected, PoolDir)
                RunInUi(
                Sub()
                    BtnCasRestore.IsEnabled = True
                    LastCasSummary = Updated
                    RenderCasModList()
                    Hint($"已还原 {Res.RestoredCount} 个 Mod 为物理独立副本。", HintType.Green)
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnCasRestore.IsEnabled = True
                    Hint($"还原失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "CAS Restore")
    End Sub

#End Region

#Region "7. 第三方整合包源 (FTB / ATLauncher / Technic)"

    Private Sub BtnThirdPackSearch_Click() Handles BtnThirdPackSearch.Click
        Dim Platform = CType(Math.Max(0, ComboThirdPackPlatform.SelectedIndex), ThirdPartyModpackCore.ThirdPartyPackPlatform)
        Dim Query = If(TextThirdPackSearch.Text, "").Trim()
        BtnThirdPackSearch.IsEnabled = False
        LabThirdPackStatus.Visibility = Visibility.Visible
        LabThirdPackStatus.Text = $"正在从 {Platform} 搜索整合包..."
        PanThirdPackResults.Children.Clear()

        RunInNewThread(
        Sub()
            Try
                Dim Results As List(Of ThirdPartyModpackCore.ThirdPartyPackSummary)
                Select Case Platform
                    Case ThirdPartyModpackCore.ThirdPartyPackPlatform.FTB
                        Results = ThirdPartyModpackCore.SearchFtb(Query, 12)
                    Case ThirdPartyModpackCore.ThirdPartyPackPlatform.ATLauncher
                        Results = ThirdPartyModpackCore.SearchAtLauncher(Query, 20)
                    Case Else
                        Results = ThirdPartyModpackCore.SearchTechnic(Query, 12)
                End Select
                RunInUi(
                Sub()
                    BtnThirdPackSearch.IsEnabled = True
                    LabThirdPackStatus.Text = $"共找到 {Results.Count} 个 {Platform} 整合包"
                    PanThirdPackResults.Children.Clear()
                    For Each Pack In Results
                        Dim LocalPack = Pack
                        Dim VerInfo = If(String.IsNullOrEmpty(LocalPack.McVersion), "", $"MC {LocalPack.McVersion} · ") &
                                      If(String.IsNullOrEmpty(LocalPack.LatestVersionName), "", $"v{LocalPack.LatestVersionName} · ")
                        Dim Row As New MyListItem With {
                            .Title = $"{LocalPack.Name}  [{LocalPack.Platform}]",
                            .Info = $"{VerInfo}{If(LocalPack.Summary, "").Replace(vbCr, " ").Replace(vbLf, " ").Trim()}",
                            .Height = 44,
                            .Type = MyListItem.CheckType.Clickable,
                            .Logo = "pack://application:,,,/images/Blocks/Grass.png"
                        }
                        Dim BtnInstallPack As New MyIconButton With {
                            .ToolTip = "下载并安装此整合包",
                            .Logo = "M469 469V128a43 43 0 0 1 86 0v341h341a43 43 0 0 1 0 86H555v341a43 43 0 0 1-86 0V555H128a43 43 0 0 1 0-86h341z"
                        }
                        AddHandler BtnInstallPack.Click, Sub() StartThirdPartyPackInstall(LocalPack)
                        Row.Buttons = {BtnInstallPack}
                        PanThirdPackResults.Children.Add(Row)
                    Next
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    BtnThirdPackSearch.IsEnabled = True
                    LabThirdPackStatus.Text = $"搜索失败：{ex.Message}"
                    Hint($"搜索 {Platform} 整合包失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "Search ThirdParty Packs")
    End Sub

    Private Sub StartThirdPartyPackInstall(Pack As ThirdPartyModpackCore.ThirdPartyPackSummary)
        InstallThirdPartyModpack(Pack)
    End Sub

    Public Shared Sub InstallThirdPartyModpack(Pack As ThirdPartyModpackCore.ThirdPartyPackSummary)
        If Pack Is Nothing Then Return
        Dim DefaultName = Pack.Name.Trim()
        For Each Ch In IO.Path.GetInvalidFileNameChars()
            DefaultName = DefaultName.Replace(Ch, "_"c)
        Next
        Dim InstanceName = MyMsgBoxInput($"安装 {Pack.Platform} 整合包",
            $"整合包：{Pack.Name}{If(String.IsNullOrEmpty(Pack.McVersion), "", $" (MC {Pack.McVersion})")}{vbCrLf}请输入新实例文件夹名称：",
            DefaultInput:=DefaultName,
            ValidateRules:=New ObjectModel.Collection(Of Validate) From {New ValidateFolderName(McFolderSelected & "versions")})
        If String.IsNullOrWhiteSpace(InstanceName) Then Return

        If Pack.Platform = ThirdPartyModpackCore.ThirdPartyPackPlatform.Technic Then
            If String.IsNullOrWhiteSpace(Pack.DownloadUrl) Then
                Hint("该 Technic 整合包未提供直链压缩包（可能使用 Solder 分片格式），请检查作者发布页。", HintType.Red)
                Return
            End If
            Dim ZipDest = IO.Path.Combine(PathTemp, "Cache", $"technic_{GetUuid()}.zip")
            IO.Directory.CreateDirectory(IO.Path.GetDirectoryName(ZipDest))
            Dim DlLoader As New LoaderCombo(Of String)($"下载 Technic 整合包 {Pack.Name}", New List(Of LoaderBase) From {
                New LoaderTask(Of String, String)("测试下载源速度", Sub() DownloadHistoryCore.EnsureFastestSourceBeforeDownload()) With {.ProgressWeight = 5},
                New LoaderDownload("下载整合包压缩包", New List(Of NetFile) From {New NetFile({Pack.DownloadUrl}, ZipDest)}) With {.ProgressWeight = 85},
                New LoaderTask(Of String, String)("启动整合包安装", Sub() RunInUi(Sub() ModpackInstall(ZipDest, InstanceName))) With {.ProgressWeight = 10}
            })
            DlLoader.Start()
            LoaderTaskbarAdd(DlLoader)
            FrmMain.BtnExtraDownload.ShowRefresh()
            FrmMain.BtnExtraDownload.Ribble()
            Hint($"已加入下载队列：{Pack.Name}", HintType.Green)
            Return
        End If

        Hint($"正在解析 {Pack.Platform} 整合包「{Pack.Name}」文件清单...", Log:=False)
        RunInNewThread(
        Sub()
            Try
                '后台执行测速择优，避免阻塞 UI 线程
                DownloadHistoryCore.EnsureFastestSourceBeforeDownload()
                Dim Manifest As ThirdPartyModpackCore.ThirdPartyPackVersionManifest
                If Pack.Platform = ThirdPartyModpackCore.ThirdPartyPackPlatform.FTB Then
                    Manifest = ThirdPartyModpackCore.FetchFtbVersionManifest(Pack.Id, Pack.LatestVersionId, Pack.Name)
                Else
                    Manifest = ThirdPartyModpackCore.FetchAtLauncherManifest(Pack.Id, Pack.LatestVersionId, Pack.Name)
                End If
                If String.IsNullOrWhiteSpace(Manifest.McVersion) Then Throw New Exception("整合包清单未包含 Minecraft 版本号。")

                Dim VersionFolder = $"{McFolderSelected}versions\{InstanceName}\"
                Dim LoaderTypeLower = If(Manifest.LoaderType, "").ToLowerInvariant()
                Dim ForgeVer As String = If(LoaderTypeLower = "forge", Manifest.LoaderVersion, Nothing)
                Dim NeoVer As String = If(LoaderTypeLower = "neoforge", Manifest.LoaderVersion, Nothing)
                Dim FabricVer As String = If(LoaderTypeLower = "fabric", Manifest.LoaderVersion, Nothing)
                Dim QuiltVer As String = If(LoaderTypeLower = "quilt", Manifest.LoaderVersion, Nothing)

                Dim Request As New McInstallRequest With {
                    .NewInstanceName = InstanceName,
                    .InstanceFolder = VersionFolder,
                    .Components = New McComponents(Manifest.McVersion, Nothing, ForgeVer, NeoVer, FabricVer, Nothing, Nothing, Nothing, QuiltVer, Nothing)
                }
                Dim SubLoaders = McInstallLoadersGet(Request)
                '强迫隔离并下载整合包清单文件到实例目录
                Dim NetFiles As New List(Of NetFile)
                Dim VersionFolderFull = IO.Path.GetFullPath(VersionFolder).TrimEnd("\"c) & "\"
                For Each Entry In Manifest.Files
                    Dim RelWin = Entry.RelativePath.Replace("/"c, "\"c).TrimStart("\"c)
                    Dim DestFull = IO.Path.GetFullPath(IO.Path.Combine(VersionFolderFull, RelWin))
                    If Not DestFull.StartsWith(VersionFolderFull, StringComparison.OrdinalIgnoreCase) Then Continue For
                    NetFiles.Add(New NetFile({Entry.DownloadUrl}, DestFull))
                Next
                If NetFiles.Any() Then
                    SubLoaders.Add(New LoaderTask(Of String, String)("开启实例隔离", Sub() Settings.Set("VersionArgumentIndieV2", True, Instance:=New McInstance(VersionFolder))) With {.Show = False})
                    SubLoaders.Add(New LoaderDownload($"下载整合包资源（{NetFiles.Count} 项）", NetFiles) With {.ProgressWeight = 40})
                End If
                RunInUi(
                Sub()
                    Dim Master As New LoaderCombo(Of String)($"{Pack.Name} 安装", SubLoaders) With {.OnStateChanged = AddressOf McInstallState}
                    Master.Start(VersionFolder)
                    LoaderTaskbarAdd(Master)
                    FrmMain.BtnExtraDownload.ShowRefresh()
                    FrmMain.BtnExtraDownload.Ribble()
                    Hint($"已开始下载并安装 {Pack.Platform} 整合包「{Pack.Name}」！", HintType.Green)
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "安装第三方整合包失败")
                RunInUi(Sub() Hint($"安装 {Pack.Platform} 整合包失败：{ex.Message}", HintType.Red))
            End Try
        End Sub, "Install ThirdParty Pack")
    End Sub

#End Region

End Class
