Public Class PageDownloadManage
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False
    Private IsSyncingHistoryToggle As Boolean = False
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

        If Not IsFirstLoaded Then
            IsFirstLoaded = True
        End If
        RefreshAllSections()
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        RefreshAllSections()
        Hint("已刷新下载管理与工具面板", Log:=False)
    End Sub

    Private Sub RefreshAllSections()
        RefreshInstanceDropdown()
        RefreshCartList()
        RefreshUpdatablePacksList()
        RefreshHistoryList()
    End Sub

    Private Sub OnCartChanged()
        RunInUi(Sub() RefreshCartList())
    End Sub

    Private Sub OnHistoryChanged()
        RunInUi(Sub() RefreshHistoryList())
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

    Private Sub RefreshCartList()
        PanCartItems.Children.Clear()
        Dim Items = DownloadCartCore.GetItems()
        CardCart.Title = LocalizationCore.TranslateText($"批量待装队列（{Items.Count} 项）")
        HintCartEmpty.Visibility = If(Items.Any(), Visibility.Collapsed, Visibility.Visible)
        BtnCartInstallAll.IsEnabled = Items.Any() AndAlso AllInstances.Any()
        BtnCartClearAll.IsEnabled = Items.Any()

        For Each Entry In Items
            Dim LocalEntry = Entry
            Dim PlatLabel = If(LocalEntry.Project.Platform = ResourcePlatforms.CurseForge, "CurseForge", "Modrinth")
            Dim TypeLabel = "Mod"
            Select Case LocalEntry.ResourceType
                Case ResourceTypes.ResourcePack : TypeLabel = "资源包"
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
            Dim BtnOpen As New MyIconButton With {.ToolTip = "查看资源详情", .Logo = Logo.IconButtonOpen}
            AddHandler BtnOpen.Click,
            Sub()
                FrmMain.PageChange(New FormMain.PageStackData With {
                    .Page = FormMain.PageType.ResourceDetail,
                    .Additional = {LocalEntry.Project, New List(Of String), Nothing, ModLoaders.None, LocalEntry.ResourceType}
                })
            End Sub
            Dim BtnRemove As New MyIconButton With {.ToolTip = "移出待装队列", .Logo = Logo.IconButtonDelete}
            AddHandler BtnRemove.Click,
            Sub()
                DownloadCartCore.RemoveItem(LocalEntry.Project.Id, LocalEntry.Project.Platform)
            End Sub
            Row.Buttons = {BtnOpen, BtnRemove}
            PanCartItems.Children.Add(Row)
        Next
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

End Class
