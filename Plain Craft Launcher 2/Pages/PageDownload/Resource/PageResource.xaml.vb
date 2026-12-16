Imports System.Windows.Markup

<ContentProperty("SearchTags")>
Public Class PageResource

#Region "属性"

    ''' <summary>
    ''' 用于 XAML 快速设置的 Tag 下拉框列表。
    ''' </summary>
    Public ReadOnly Property SearchTags As ItemCollection
        Get
            Return ComboSearchTag.Items
        End Get
    End Property

    ''' <summary>
    ''' 英文前后不含空格的可读资源类型名，例如 "Mod"、"整合包"。
    ''' </summary>
    Public Property TypeName As String
        Get
            Return _TypeName
        End Get
        Set(Value As String)
            If _TypeName = Value Then Return
            _TypeName = Value
            Loader.Name = $"社区资源获取：{Value}"
        End Set
    End Property
    Private _TypeName As String = ""

    ''' <summary>
    ''' 英文前后含一个空格的可读资源类型名，例如 " Mod "、"整合包"。
    ''' </summary>
    Public Property TypeNameSpaced As String
        Get
            Return _TypeNameSpaced
        End Get
        Set(Value As String)
            If _TypeNameSpaced = Value Then Return
            _TypeNameSpaced = Value
            PanAlways.Title = LocalizationCore.TranslateText($"搜索{Value}")
            Load.Text = LocalizationCore.TranslateText($"正在获取{Value}列表")
        End Set
    End Property
    Private _TypeNameSpaced As String = ""

    ''' <summary>
    ''' 该页面对应的资源类型。
    ''' </summary>
    Public Property PageType As ResourceTypes
        Get
            Return _Type
        End Get
        Set(Value As ResourceTypes)
            If _Type = Value Then Return
            _Type = Value
            BtnSearchInstallModPack.Visibility = If(Value = ResourceTypes.ModPack, Visibility.Visible, Visibility.Collapsed)
            UpdateQuickActionBar()
            ConfigureSourceOptions()
        End Set
    End Property
    Private _Type As ResourceTypes = -1
    Private _ConfiguredSourceType As ResourceTypes = -1

    Private Sub UpdateQuickActionBar()
        If PanQuickActions Is Nothing Then Return
        BtnQuickMcMod.Visibility = If(_Type = ResourceTypes.Mod OrElse _Type = ResourceTypes.ModPack OrElse _Type = ResourceTypes.DataPack, Visibility.Visible, Visibility.Collapsed)
        BtnQuickCfpaLang.Visibility = If(_Type = ResourceTypes.ResourcePack, Visibility.Visible, Visibility.Collapsed)
        BtnQuickLocale.Visibility = If(_Type = ResourceTypes.ResourcePack, Visibility.Visible, Visibility.Collapsed)
        BtnQuickFonts.Visibility = If(_Type = ResourceTypes.ResourcePack, Visibility.Visible, Visibility.Collapsed)
        BtnQuickAudio.Visibility = If(_Type = ResourceTypes.ResourcePack, Visibility.Visible, Visibility.Collapsed)
        BtnQuickVanillaTweaks.Visibility = If(_Type = ResourceTypes.ResourcePack OrElse _Type = ResourceTypes.DataPack, Visibility.Visible, Visibility.Collapsed)
        BtnQuickBuiltByBit.Visibility = If(_Type = ResourceTypes.Plugin, Visibility.Visible, Visibility.Collapsed)
        Dim AnyVisible = _Type = ResourceTypes.Mod OrElse _Type = ResourceTypes.ModPack OrElse _Type = ResourceTypes.DataPack OrElse _Type = ResourceTypes.ResourcePack OrElse _Type = ResourceTypes.Plugin
        PanQuickActions.Visibility = If(AnyVisible, Visibility.Visible, Visibility.Collapsed)
    End Sub

    Private Sub ConfigureSourceOptions()
        If ComboSearchSource Is Nothing OrElse PageType = -1 OrElse _ConfiguredSourceType = PageType Then Return
        _ConfiguredSourceType = PageType
        ComboSearchSource.Items.Clear()
        If PageType = ResourceTypes.Plugin Then
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部"), .Tag = "2063", .IsSelected = True})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Modrinth", .Tag = "2"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge", .Tag = "1"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "BukkitDev", .Tag = "1024"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Hangar (PaperMC)", .Tag = "4"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "SpigotMC", .Tag = "8"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("Polymart (免费)"), .Tag = "2048"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "GitHub Releases", .Tag = "32"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（含 GitHub）"), .Tag = "2095"})
            ComboSearchSource.ToolTip = LocalizationCore.TranslateText("支持同时搜索 Modrinth、CurseForge、BukkitDev、Hangar (PaperMC)、SpigotMC、Polymart 与 GitHub Releases。" & vbCrLf &
                "可在「设置 → 全局设置 → 下载选项」设置默认列出的社区来源与下载线路。")
        ElseIf PageType = ResourceTypes.ModPack Then
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（官方 + 第三方）"), .Tag = CStr(CInt(ResourcePlatforms.AllModPacks)), .IsSelected = True})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge + Modrinth", .Tag = "3"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Modrinth", .Tag = "2"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge", .Tag = "1"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "FTB (Feed The Beast)", .Tag = "64"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "ATLauncher", .Tag = "128"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Technic", .Tag = "256"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "GitHub Releases", .Tag = "32"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（含 GitHub）"), .Tag = CStr(CInt(ResourcePlatforms.AllModPacks Or ResourcePlatforms.GitHub))})
            ComboSearchSource.ToolTip = LocalizationCore.TranslateText("支持同时搜索 CurseForge、Modrinth、FTB、ATLauncher、Technic 与 GitHub Releases。")
        ElseIf PageType = ResourceTypes.DataPack Then
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（含 Smithed）"), .Tag = CStr(CInt(ResourcePlatforms.AllDataPacks)), .IsSelected = True})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge + Modrinth", .Tag = "3"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Modrinth", .Tag = "2"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge", .Tag = "1"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Smithed", .Tag = "512"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Planet Minecraft (PMC)", .Tag = "16"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "GitHub Releases", .Tag = "32"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（含 PMC / GitHub）"), .Tag = CStr(CInt(ResourcePlatforms.AllDataPacks Or ResourcePlatforms.PlanetMinecraft Or ResourcePlatforms.GitHub))})
            ComboSearchSource.ToolTip = LocalizationCore.TranslateText("支持搜索 Modrinth、CurseForge、Smithed、Planet Minecraft (PMC) 与 GitHub Releases。")
        ElseIf PageType = ResourceTypes.Map Then
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge", .Tag = "1", .IsSelected = True})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Planet Minecraft (PMC)", .Tag = "16"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "GitHub Releases", .Tag = "32"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（含 PMC / GitHub）"), .Tag = "49"})
            ComboSearchSource.ToolTip = LocalizationCore.TranslateText("支持搜索 CurseForge、Planet Minecraft (PMC) 与 GitHub 公开地图仓库。")
        ElseIf PageType = ResourceTypes.ResourcePack OrElse PageType = ResourceTypes.Mod Then
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部"), .Tag = "3", .IsSelected = True})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Modrinth", .Tag = "2"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge", .Tag = "1"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Planet Minecraft (PMC)", .Tag = "16"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "GitHub Releases", .Tag = "32"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（含 PMC / GitHub）"), .Tag = "51"})
            ComboSearchSource.ToolTip = LocalizationCore.TranslateText("支持同时搜索 Modrinth、CurseForge，以及扩展来源 Planet Minecraft (PMC) 与 GitHub Releases。" & vbCrLf &
                "可在「设置 → 全局设置 → 下载选项」设置默认列出的社区来源与下载线路。")
        Else
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部"), .Tag = "3", .IsSelected = True})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "Modrinth", .Tag = "2"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "CurseForge", .Tag = "1"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = "GitHub Releases", .Tag = "32"})
            ComboSearchSource.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("全部（含 GitHub）"), .Tag = "35"})
            ComboSearchSource.ToolTip = LocalizationCore.TranslateText("支持同时搜索 Modrinth、CurseForge 与 GitHub Releases。" & vbCrLf &
                "可在「设置 → 全局设置 → 下载选项」设置默认列出的社区来源与下载线路。")
        End If
    End Sub

#End Region

#Region "加载"

    ''' <summary>
    ''' 在切换到页面时，应自动将筛选项设置为与该目标 MC 版本和加载器相同。
    ''' </summary>
    Public Shared TargetInstance As McInstance = Nothing
    ''' <summary>
    ''' 在切换到该页面时自动设置的搜索框内的内容。
    ''' </summary>
    Public Shared TargetName As String = Nothing

    '在点击 MyResourceItem 时会获取 Loader 的输入，以使资源详情页面可以应用相同的筛选项
    Public Loader As LoaderTask(Of ResourceSearcher.SearchRequest, Integer) = ResourceSearcher.GetLoader(AddressOf LoaderInput)

    Private _IsFirstLoaded As Boolean = False
    Private _IsSyncingLockUi As Boolean = False

    Private Sub ApplyInstanceFilter(Inst As McInstance)
        If Inst Is Nothing Then Return
        If Not Inst.IsLoaded Then Inst.Load()
        TextSearchVersion.Text = Inst.Version.VanillaName
        Dim GetTargetItemByName =
        Function(Name As String) As MyComboBoxItem
            For Each Item As MyComboBoxItem In ComboSearchLoader.Items
                If Item.Content = Name Then Return Item
            Next
            Return ComboSearchLoader.Items(0)
        End Function
        If Inst.Version.ModLoaders.HasFlagF(ModLoaders.Forge) Then
            ComboSearchLoader.SelectedItem = GetTargetItemByName("Forge")
        ElseIf Inst.Version.ModLoaders.HasFlagF(ModLoaders.Fabric) Then
            ComboSearchLoader.SelectedItem = GetTargetItemByName("Fabric")
        ElseIf Inst.Version.ModLoaders.HasFlagF(ModLoaders.NeoForge) Then
            ComboSearchLoader.SelectedItem = GetTargetItemByName("NeoForge")
        ElseIf Inst.Version.ModLoaders.HasFlagF(ModLoaders.LiteLoader) Then
            ComboSearchLoader.SelectedItem = GetTargetItemByName("LiteLoader")
        Else
            ComboSearchLoader.SelectedIndex = 0
        End If
        UpdateSearchLoaderVisibility()
    End Sub

    Private Sub RefreshCartBar()
        If PanProjects IsNot Nothing Then
            For Each ItemUi As MyResourceItem In PanProjects.Children.OfType(Of MyResourceItem)()
                ItemUi.RefreshCartButtonState()
            Next
        End If
        If CardCartBar Is Nothing Then Return
        If Not Settings.Get(Of Boolean)("ToolDownloadEnableCart") Then
            CardCartBar.Visibility = Visibility.Collapsed
            Return
        End If
        Dim Cnt = DownloadCartCore.Count()
        CardCartBar.Visibility = If(Cnt > 0, Visibility.Visible, Visibility.Collapsed)
        If Cnt > 0 Then
            LabCartSummary.Text = LocalizationCore.TranslateText($"批量待装清单：已加入 {Cnt} 项资源（可直接批量装入同一实例并合并前置）")
            CardCartBar.TriggerForceResize()
        End If
    End Sub

    Private Sub OnGlobalCartChanged()
        RunInUi(Sub() RefreshCartBar())
    End Sub

    Private _IsSyncingQuickInst As Boolean = False

    Private Sub RefreshQuickInstanceSelector()
        If ComboQuickInstance Is Nothing OrElse LabTargetInstHint Is Nothing Then Return
        _IsSyncingQuickInst = True
        Try
            ComboQuickInstance.Items.Clear()
            Dim AllInst = McInstanceList.Values.SelectMany(Function(l) l).Distinct().OrderBy(Function(i) i.Name).ToList()
            If Not AllInst.Any() Then
                ComboQuickInstance.Items.Add(New MyComboBoxItem With {.Content = LocalizationCore.TranslateText("暂无可用游戏实例"), .IsSelected = True})
                ComboQuickInstance.IsEnabled = False
                LabTargetInstHint.Text = LocalizationCore.TranslateText("未检测到实例，资源将下载到当前默认目录")
                Return
            End If
            ComboQuickInstance.IsEnabled = True
            Dim SelectedItem As MyComboBoxItem = Nothing
            For Each Inst In AllInst
                Dim It As New MyComboBoxItem With {
                    .Content = $"{Inst.Name} ({Inst.Version.VanillaName})",
                    .Tag = Inst
                }
                If McInstanceSelected IsNot Nothing AndAlso McInstanceSelected = Inst Then
                    It.IsSelected = True
                    SelectedItem = It
                End If
                ComboQuickInstance.Items.Add(It)
            Next
            If SelectedItem Is Nothing AndAlso ComboQuickInstance.Items.Count > 0 Then
                CType(ComboQuickInstance.Items(0), MyComboBoxItem).IsSelected = True
            End If
            If McInstanceSelected IsNot Nothing Then
                LabTargetInstHint.Text = LocalizationCore.TranslateText($"将装入：{McInstanceSelected.Name}（MC {McInstanceSelected.Version.VanillaName}）")
            Else
                LabTargetInstHint.Text = LocalizationCore.TranslateText("未选中实例，可从右侧快速选择目标实例")
            End If
        Finally
            _IsSyncingQuickInst = False
        End Try
    End Sub

    Private Sub ComboQuickInstance_SelectionChanged() Handles ComboQuickInstance.SelectionChanged
        If _IsSyncingQuickInst OrElse ComboQuickInstance Is Nothing Then Return
        Dim SelItem = TryCast(ComboQuickInstance.SelectedItem, MyComboBoxItem)
        Dim Target = TryCast(SelItem?.Tag, McInstance)
        If Target Is Nothing OrElse McInstanceSelected = Target Then Return
        McInstanceSelected = Target
        If Not McInstanceSelected.IsLoaded Then McInstanceSelected.Load()
        LabTargetInstHint.Text = LocalizationCore.TranslateText($"将装入：{Target.Name}（MC {Target.Version.VanillaName}）")
        FrmLaunchLeft?.RefreshButtonsUI()
        FrmLaunchLeft?.RefreshPage(False, False)
        If CheckLockInstance.Checked Then
            ApplyInstanceFilter(Target)
            If _IsFirstLoaded Then StartNewSearch()
        End If
        Hint($"目标安装实例已切换为：{Target.Name}", HintType.Green)
    End Sub

    Private Sub PageResource_Loaded(sender As Object, e As EventArgs) Handles Me.Loaded
        ConfigureSourceOptions()
        RemoveHandler DownloadCartCore.CartChanged, AddressOf OnGlobalCartChanged
        AddHandler DownloadCartCore.CartChanged, AddressOf OnGlobalCartChanged
        RefreshCartBar()
        RefreshQuickInstanceSelector()

        If Not _IsFirstLoaded Then
            _IsSyncingLockUi = True
            Try
                CheckLockInstance.Checked = Settings.Get(Of Boolean)("ToolDownloadLockInstance")
            Finally
                _IsSyncingLockUi = False
            End Try
        End If

        If TargetInstance IsNot Nothing Then
            '设置目标
            ResetFilter() '重置筛选器
            ApplyInstanceFilter(TargetInstance)
            TargetInstance = Nothing
            If TargetName IsNot Nothing Then
                TextSearchName.Text = TargetName
                TargetName = Nothing
            End If
            '如果已经完成请求，则重新开始
            If _IsFirstLoaded Then StartNewSearch()
            ScrollToHome()
        ElseIf CheckLockInstance.Checked AndAlso McInstanceSelected IsNot Nothing Then
            ApplyInstanceFilter(McInstanceSelected)
            If _IsFirstLoaded AndAlso Loader.Input IsNot Nothing AndAlso
               (Loader.Input.GameVersion <> McInstanceSelected.Version.VanillaName OrElse
                Loader.Input.ModLoaders <> If(PageType = ResourceTypes.Mod, Val(ComboSearchLoader.SelectedItem.Tag), ModLoaders.None)) Then
                StartNewSearch()
            End If
        End If

        '加载器初始化
        If _IsFirstLoaded Then Return
        _IsFirstLoaded = True
        ApplyDefaultSourceFilter()
        CType(Parent, MyPageRight).PageLoaderInit(Load, PanLoad, PanContent, PanAlways, Loader, AddressOf Load_OnFinish, AddressOf LoaderInput)
        UpdateSearchLoaderVisibility()
        '将最高 Drop 加入筛选
        If AllDrops IsNot Nothing AndAlso AllDrops.First > 250 Then
            Dim HighestVersion As String = McVersion.DropToVersion(AllDrops.First)
            If CType(TextSearchVersion.Items(1), MyComboBoxItem).Content.ToString <> HighestVersion Then '0 是全部
                TextSearchVersion.Items.Insert(1, New MyComboBoxItem With {.Content = HighestVersion})
            End If
        End If
    End Sub

    Private Sub CheckLockInstance_Change(sender As Object, user As Boolean) Handles CheckLockInstance.Change
        If _IsSyncingLockUi Then Return
        Settings.Set("ToolDownloadLockInstance", CheckLockInstance.Checked)
        If CheckLockInstance.Checked Then
            If McInstanceSelected Is Nothing Then
                Hint("当前未选中任何 Minecraft 实例，请先在主界面选择一个实例。", HintType.Blue)
                Return
            End If
            ApplyInstanceFilter(McInstanceSelected)
            If _IsFirstLoaded Then StartNewSearch()
        End If
    End Sub

    Private Sub BtnSearchParseUrl_Click(sender As Object, e As EventArgs) Handles BtnSearchParseUrl.Click
        ResourceLinkResolver.PromptAndOpenUrlDialog()
    End Sub

    Private Sub BtnCartDeploy_Click(sender As Object, e As EventArgs) Handles BtnCartDeploy.Click
        FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadManage)
    End Sub

    Private Sub BtnCartClear_Click(sender As Object, e As EventArgs) Handles BtnCartClear.Click
        DownloadCartCore.Clear()
        Hint("已清空批量待装清单", HintType.Blue)
    End Sub

    Private Sub BtnQuickMcMod_Click(sender As Object, e As EventArgs) Handles BtnQuickMcMod.Click
        Dim Kw = If(TextSearchName.Text, "").Trim()
        OpenWebsite(If(String.IsNullOrEmpty(Kw), "https://www.mcmod.cn/", "https://search.mcmod.cn/s?key=" & StringUtils.UrlEscape(Kw)))
    End Sub

    Private Sub BtnQuickVanillaTweaks_Click(sender As Object, e As EventArgs) Handles BtnQuickVanillaTweaks.Click
        OpenWebsite(If(PageType = ResourceTypes.DataPack, "https://vanillatweaks.net/picker/datapacks/", "https://vanillatweaks.net/picker/resource-packs/"))
    End Sub

    Private Sub BtnQuickBuiltByBit_Click(sender As Object, e As EventArgs) Handles BtnQuickBuiltByBit.Click
        OpenWebsite("https://builtbybit.com/resources/categories/mc-plugins.1/?price=0")
    End Sub

    Private Sub SelectTagAndSearch(TargetSuffix As String)
        If ComboSearchTag Is Nothing Then Return
        For Each Item As MyComboBoxItem In ComboSearchTag.Items
            Dim TagStr = If(Item.Tag?.ToString(), "")
            If TagStr.EndsWith(TargetSuffix, StringComparison.OrdinalIgnoreCase) Then
                ComboSearchTag.SelectedItem = Item
                StartNewSearch()
                Return
            End If
        Next
        Hint("未找到对应标签，已为你显示搜索列表。", HintType.Blue)
    End Sub

    Private Sub BtnQuickLocale_Click(sender As Object, e As EventArgs) Handles BtnQuickLocale.Click
        SelectTagAndSearch("/locale")
    End Sub

    Private Sub BtnQuickFonts_Click(sender As Object, e As EventArgs) Handles BtnQuickFonts.Click
        SelectTagAndSearch("/fonts")
    End Sub

    Private Sub BtnQuickAudio_Click(sender As Object, e As EventArgs) Handles BtnQuickAudio.Click
        SelectTagAndSearch("/audio")
    End Sub

    Private Sub BtnQuickCfpaLang_Click(sender As Object, e As EventArgs) Handles BtnQuickCfpaLang.Click
        Dim TargetMcVer = If(McInstanceSelected IsNot Nothing, McInstanceSelected.Version.VanillaName, "")
        Dim DestFolder = If(McInstanceSelected IsNot Nothing, $"{McInstanceSelected.PathIndie}resourcepacks\", $"{McFolderSelected}resourcepacks\")
        Hint("正在从 CFPAOrg GitHub 获取最新模组汉化包发布列表...", Log:=False)
        RunInNewThread(
        Sub()
            Try
                Dim RelArr = CType(WikiAndCommunityCore.FetchGitHubJson("https://api.github.com/repos/CFPAOrg/Minecraft-Mod-Language-Package/releases?per_page=8"), JArray)
                Dim Candidates As New List(Of (Tag As String, Name As String, Url As String, Score As Integer))
                Dim MajorMinor = If(TargetMcVer.Count(Function(c) c = "."c) >= 2, TargetMcVer.BeforeLast("."), TargetMcVer)
                For Each Rel As JObject In RelArr
                    Dim TagName = If(Rel("tag_name")?.ToString(), "")
                    Dim Assets = TryCast(Rel("assets"), JArray)
                    If Assets Is Nothing Then Continue For
                    For Each Ast As JObject In Assets
                        Dim AName = If(Ast("name")?.ToString(), "")
                        Dim AUrl = If(Ast("browser_download_url")?.ToString(), "")
                        If String.IsNullOrWhiteSpace(AUrl) OrElse Not AName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) Then Continue For
                        Dim Score As Integer = 0
                        If Not String.IsNullOrEmpty(TargetMcVer) AndAlso AName.Contains(TargetMcVer) Then
                            Score += 100
                        ElseIf Not String.IsNullOrEmpty(MajorMinor) AndAlso MajorMinor.Contains(".") AndAlso AName.Contains(MajorMinor) Then
                            Score += 50
                        End If
                        If AName.IndexOf("update", StringComparison.OrdinalIgnoreCase) < 0 Then Score += 10
                        Candidates.Add((TagName, AName, AUrl, Score))
                    Next
                Next
                If Not Candidates.Any() Then Throw New Exception("GitHub Releases 未返回可下载的 .zip 汉化包。")
                Candidates = Candidates.OrderByDescending(Function(c) c.Score).Take(12).ToList()
                RunInUi(
                Sub()
                    Dim Radios As New List(Of IMyRadio)
                    For Each Cand In Candidates
                        Radios.Add(New MyRadioBox With {.Text = $"{Cand.Name}  (Release: {Cand.Tag})"})
                    Next
                    If Radios.Any() Then CType(Radios(0), MyRadioBox).Checked = True
                    Dim InstLabel = If(McInstanceSelected IsNot Nothing, $"实例「{McInstanceSelected.Name}」(MC {TargetMcVer})", "当前 .minecraft 公共目录")
                    Dim Picked = MyMsgBoxSelect(Radios.ToArray(), $"选择要下载到 {InstLabel} resourcepacks 的 CFPA 汉化包：", "下载并安装", "取消")
                    If Not Picked.HasValue Then Return
                    Dim Chosen = Candidates(Picked.Value)
                    IO.Directory.CreateDirectory(DestFolder)
                    Dim DestPath = IO.Path.Combine(DestFolder, Chosen.Name)
                    Dim Dl As New LoaderDownload($"下载 CFPA 汉化包：{Chosen.Name}", New List(Of NetFile) From {New NetFile({Chosen.Url}, DestPath)}) With {.ProgressWeight = 10, .Block = True}
                    Dim TaskCombo As New LoaderCombo(Of Integer)($"下载 CFPA 汉化包：{Chosen.Name}", New List(Of LoaderBase) From {Dl})
                    TaskCombo.OnStateChanged =
                    Sub(MyLoader)
                        If MyLoader.State = LoadState.Finished Then
                            Hint($"CFPA 模组汉化包「{Chosen.Name}」已安装到 resourcepacks，可在游戏内材质包界面启用！", HintType.Green)
                        ElseIf MyLoader.State = LoadState.Failed Then
                            Hint($"下载 CFPA 汉化包失败：{MyLoader.Error.GetDisplay(False)}", HintType.Red)
                        End If
                    End Sub
                    TaskCombo.Start(1)
                    LoaderTaskbarAdd(TaskCombo)
                    FrmMain.BtnExtraDownload.ShowRefresh()
                    FrmMain.BtnExtraDownload.Ribble()
                    Hint($"已开始下载 CFPA 汉化包：{Chosen.Name}", HintType.Blue)
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "获取 CFPA 模组汉化包失败")
                RunInUi(Sub() Hint($"获取 CFPA 汉化包失败：{ex.Message}", HintType.Red))
            End Try
        End Sub, "Fetch CFPA Lang Pack")
    End Sub

    Private Sub BtnOpenPmcWeb_Click(sender As Object, e As EventArgs) Handles BtnOpenPmcWeb.Click
        Dim Kw = If(TextSearchName.Text, "").Trim()
        Dim PathSeg As String = "texture-packs"
        Select Case PageType
            Case ResourceTypes.Map : PathSeg = "maps"
            Case ResourceTypes.DataPack : PathSeg = "data-packs"
            Case ResourceTypes.Mod : PathSeg = "mods"
        End Select
        Dim Url = If(String.IsNullOrEmpty(Kw),
                     $"https://www.planetminecraft.com/{PathSeg}/",
                     $"https://www.planetminecraft.com/{PathSeg}/?keywords={Uri.EscapeDataString(Kw)}")
        OpenWebsite(Url)
    End Sub
    Private Function LoaderInput() As ResourceSearcher.SearchRequest
        Dim Request As New ResourceSearcher.SearchRequest(PageType, Storage, (Page + 1) * PAGE_SIZE)
        Dim GameVersion As String = If(TextSearchVersion.SelectedIndex = 0 OrElse TextSearchVersion.Text = "全部 (也可自行输入)" OrElse TextSearchVersion.Text = LocalizationCore.TranslateText("全部 (也可自行输入)"), Nothing,
            If(TextSearchVersion.Text.Contains(".") OrElse TextSearchVersion.Text.Contains("w"), TextSearchVersion.Text, Nothing))
        With Request
            .SearchText = TextSearchName.Text
            .GameVersion = GameVersion
            .Tag = TryCast(ComboSearchTag.SelectedItem, MyComboBoxItem)?.Tag
            .ModLoaders = If(PageType = ResourceTypes.Mod, Val(TryCast(ComboSearchLoader.SelectedItem, MyComboBoxItem)?.Tag), ModLoaders.None)
            .PluginLoaders = If(PageType = ResourceTypes.Plugin AndAlso ComboPluginLoader.SelectedItem IsNot Nothing, CStr(TryCast(ComboPluginLoader.SelectedItem, MyComboBoxItem)?.Tag), "")
            .Sources = CType(Val(If(TryCast(ComboSearchSource.SelectedItem, MyComboBoxItem)?.Tag, 3)), ResourcePlatforms)
        End With
        Return Request
    End Function

#End Region

    Public Storage As New ResourceSearcher.SearchResult
    ''' <summary>
    ''' 每页展示的结果数量。
    ''' </summary>
    Public Const PAGE_SIZE = 40
    Public Page As Integer = 0

    Private Function BuildInstalledLookupForSelectedInstance() As (Ids As HashSet(Of String), Names As List(Of String), UpdateIds As HashSet(Of String))
        Dim Ids As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim Names As New List(Of String)
        Dim UpdateIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim Inst = McInstanceSelected
        If Inst Is Nothing Then Return (Ids, Names, UpdateIds)
        Try
            Dim ScanDir As String = Nothing
            Select Case PageType
                Case ResourceTypes.Mod : ScanDir = Inst.PathIndie & "mods\"
                Case ResourceTypes.ResourcePack : ScanDir = Inst.PathIndie & "resourcepacks\"
                Case ResourceTypes.Shader : ScanDir = Inst.PathIndie & "shaderpacks\"
                Case ResourceTypes.Map : ScanDir = Inst.PathIndie & "saves\"
            End Select
            If Not String.IsNullOrEmpty(ScanDir) AndAlso IO.Directory.Exists(ScanDir) Then
                For Each P In If(PageType = ResourceTypes.Map, IO.Directory.GetDirectories(ScanDir), IO.Directory.GetFiles(ScanDir))
                    Dim Fn = IO.Path.GetFileNameWithoutExtension(P).ToLowerInvariant()
                    If Fn.Length >= 3 Then Names.Add(Fn)
                Next
            End If
        Catch
        End Try
        Return (Ids, Names, UpdateIds)
    End Function

    '结果 UI 化
    Private Sub Load_OnFinish()
        Try
            Logger.Info($"开始可视化{TypeNameSpaced}列表，已储藏 {Storage.Results.Count} 个结果，当前在第 {Page + 1} 页")
            '列表项
            PanProjects.Children.Clear()
            If Storage.Results.Count > 0 Then
                Dim Installed = BuildInstalledLookupForSelectedInstance()
                Dim Index As Integer = Math.Min(Page * PAGE_SIZE, Storage.Results.Count - 1)
                For Each Result In Storage.Results.GetRange(Index, Math.Min(Storage.Results.Count - Index, PAGE_SIZE))
                    Dim CaptureProj = Result
                    Dim HasUpdate = Installed.UpdateIds.Contains(CaptureProj.Id)
                    Dim IsInstalled = HasUpdate OrElse Installed.Ids.Contains(CaptureProj.Id) OrElse
                                      (Not String.IsNullOrWhiteSpace(CaptureProj.Slug) AndAlso Installed.Ids.Contains(CaptureProj.Slug)) OrElse
                                      (Not String.IsNullOrWhiteSpace(CaptureProj.Slug) AndAlso CaptureProj.Slug.Length >= 4 AndAlso
                                       Installed.Names.Any(Function(fn) fn.Contains(CaptureProj.Slug.ToLowerInvariant())))
                    PanProjects.Children.Add(Result.ToResourceItem(
                        ShowMcVersionDesc:=Loader.Input.GameVersion Is Nothing,
                        ShowLoaderDesc:=Loader.Input.ModLoaders = ModLoaders.None AndAlso (PageType = ResourceTypes.Mod OrElse PageType = ResourceTypes.ModPack),
                        SetupAction:=
                        Sub(ItemUi As MyResourceItem)
                            If HasUpdate OrElse IsInstalled Then
                                Dim AllTags As New List(Of String) From {If(HasUpdate, "有新版", "已安装")}
                                If CaptureProj.Tags IsNot Nothing Then
                                    AllTags.AddRange(CaptureProj.Tags.Select(Function(t) LocalizationCore.TranslateText(t)))
                                End If
                                ItemUi.Tags = AllTags
                            End If
                            ItemUi.SetupCartButton(CaptureProj, PageType)
                        End Sub))
                Next
                CardProjects.Visibility = Visibility.Visible
                If CardEmptyState IsNot Nothing Then CardEmptyState.Visibility = Visibility.Collapsed
            Else
                CardProjects.Visibility = Visibility.Collapsed
                If CardEmptyState IsNot Nothing Then CardEmptyState.Visibility = Visibility.Visible
            End If
            '页码
            Dim SpigotCanLoadMore As Boolean = PageType = ResourceTypes.Plugin AndAlso Storage.SpigotHasMore AndAlso
                Loader.Input IsNot Nothing AndAlso Loader.Input.Sources.HasFlagF(ResourcePlatforms.SpigotMC)
            Dim PolymartCanLoadMore As Boolean = PageType = ResourceTypes.Plugin AndAlso Storage.PolymartHasMore AndAlso
                Loader.Input IsNot Nothing AndAlso Loader.Input.Sources.HasFlagF(ResourcePlatforms.Polymart)
            Dim HasMoreRemote As Boolean =
                Storage.CurseForgeOffset < Storage.CurseForgeTotal OrElse
                Storage.ModrinthOffset < Storage.ModrinthTotal OrElse
                Storage.HangarOffset < Storage.HangarTotal OrElse
                Storage.BukkitDevOffset < Storage.BukkitDevTotal OrElse
                SpigotCanLoadMore OrElse PolymartCanLoadMore
            CardPages.Visibility = If(Storage.Results.Count > 40 OrElse HasMoreRemote, Visibility.Visible, Visibility.Collapsed)
            LabPage.Text = Page + 1
            BtnPageFirst.IsEnabled = Page > 1
            BtnPageFirst.Opacity = If(Page > 1, 1, 0.2)
            BtnPageLeft.IsEnabled = Page > 0
            BtnPageLeft.Opacity = If(Page > 0, 1, 0.2)
            Dim IsRightEnabled As Boolean = '由于 WPF 的未知 bug，读取到的 IsEnabled 可能是错误的值（#3319）
                Storage.Results.Count > PAGE_SIZE * (Page + 1) OrElse HasMoreRemote
            BtnPageRight.IsEnabled = IsRightEnabled
            BtnPageRight.Opacity = If(IsRightEnabled, 1, 0.2)
            '错误信息
            If Storage.ErrorMessage Is Nothing Then
                HintError.Visibility = Visibility.Collapsed
                If BtnOpenPmcWeb IsNot Nothing Then BtnOpenPmcWeb.Visibility = Visibility.Collapsed
            Else
                HintError.Visibility = Visibility.Visible
                HintError.Text = Storage.ErrorMessage
                If BtnOpenPmcWeb IsNot Nothing Then
                    BtnOpenPmcWeb.Visibility = If(Storage.ErrorMessage.IndexOf("Planet Minecraft", StringComparison.OrdinalIgnoreCase) >= 0, Visibility.Visible, Visibility.Collapsed)
                End If
            End If
            '强制返回顶部
            ScrollToTop()
        Catch ex As Exception
            Logger.Error(ex, $"可视化{TypeNameSpaced}列表出错")
        End Try
    End Sub

    '自动重试
    Private Sub Load_State(sender As Object, state As MyLoading.MyLoadingState, oldState As MyLoading.MyLoadingState) Handles Load.StateChanged
        Select Case Loader.State
            Case LoadState.Failed
                Dim ErrorMessage As String = ""
                If Loader.Error IsNot Nothing Then ErrorMessage = Loader.Error.Message
                If ErrorMessage.Contains("不是有效的 json 文件") Then
                    Logger.Warn($"下载的{TypeNameSpaced}列表 json 文件损坏，已自动重试")
                    CType(Parent, MyPageRight).PageLoaderRestart()
                End If
        End Select
    End Sub

    Private Sub BtnEmptyReset_Click() Handles BtnEmptyReset.Click
        ResetFilter()
        StartNewSearch()
    End Sub
    Private Sub BtnEmptyRetry_Click() Handles BtnEmptyRetry.Click
        Loader.LastFinishedTime = 0
        StartNewSearch()
    End Sub

    '切换页码
    Private Sub BtnPageFirst_Click(sender As Object, e As RoutedEventArgs) Handles BtnPageFirst.Click
        ChangePage(0)
    End Sub
    Private Sub BtnPageLeft_Click(sender As Object, e As RoutedEventArgs) Handles BtnPageLeft.Click
        ChangePage(Page - 1)
    End Sub
    Private Sub BtnPageRight_Click(sender As Object, e As RoutedEventArgs) Handles BtnPageRight.Click
        ChangePage(Page + 1)
    End Sub
    Private Sub ChangePage(NewPage As Integer)
        CardPages.IsEnabled = False
        Page = NewPage
        FrmMain.BackToTop()
        Logger.Info($"{TypeName}：切换到第 {Page + 1} 页")
        RunInThread(
        Sub()
            Thread.Sleep(100) '等待向上滚的动画结束
            RunInUi(Sub() CardPages.IsEnabled = True)
            Loader.Start()
        End Sub)
    End Sub

#Region "搜索"

    '搜索按钮
    Private Sub StartNewSearch() Handles BtnSearchRun.Click
        Page = 0
        If Loader.ShouldStart(LoaderInput()) Then Storage = New ResourceSearcher.SearchResult '避免连续搜索两次导致 ProjectStorage 引用丢失（#1311）
        Loader.Start()
    End Sub
    Private Sub EnterTrigger(sender As Object, e As KeyEventArgs) Handles TextSearchName.KeyDown, TextSearchVersion.KeyDown
        If e.Key = Key.Enter Then StartNewSearch()
    End Sub

    ''' <summary>
    ''' 将来源下拉框恢复为“设置 → 下载选项”中配置的默认社区来源。
    ''' </summary>
    Public Sub ApplyDefaultSourceFilter()
        ConfigureSourceOptions()
        If ComboSearchSource Is Nothing OrElse ComboSearchSource.Items.Count = 0 Then Return
        ComboSearchSource.IsEnabled = True
        If PageType = ResourceTypes.Map Then
            ComboSearchSource.SelectedIndex = 0
            Return
        End If
        Dim TargetTag As Integer = Settings.Get(Of Integer)("ToolDownloadResourceSource")
        If PageType = ResourceTypes.Plugin Then
            If TargetTag = 3 Then TargetTag = 2063
            If TargetTag = 51 Then TargetTag = 2095
        ElseIf PageType = ResourceTypes.ModPack Then
            If TargetTag = 3 Then TargetTag = CInt(ResourcePlatforms.AllModPacks)
            If TargetTag = 51 Then TargetTag = CInt(ResourcePlatforms.AllModPacks Or ResourcePlatforms.GitHub)
        ElseIf PageType = ResourceTypes.DataPack Then
            If TargetTag = 3 Then TargetTag = CInt(ResourcePlatforms.AllDataPacks)
            If TargetTag = 51 Then TargetTag = CInt(ResourcePlatforms.AllDataPacks Or ResourcePlatforms.PlanetMinecraft Or ResourcePlatforms.GitHub)
        End If
        For Each Item As MyComboBoxItem In ComboSearchSource.Items
            If Val(Item.Tag) = TargetTag Then
                ComboSearchSource.SelectedItem = Item
                Return
            End If
        Next
        ComboSearchSource.SelectedIndex = 0
    End Sub
    ''' <summary>
    ''' 在更改全局默认社区来源设置后，同步更新已打开的资源搜索分页。
    ''' </summary>
    Public Shared Sub RefreshAllDefaultSources()
        For Each PageObj In New PageResource() {FrmDownloadMod?.Content, FrmDownloadPack?.Content, FrmDownloadDataPack?.Content, FrmDownloadResourcePack?.Content, FrmDownloadShader?.Content, FrmDownloadPlugin?.Content, FrmDownloadMap?.Content}
            If PageObj Is Nothing Then Continue For
            Dim OldTag = Val(PageObj.ComboSearchSource.SelectedItem?.Tag)
            PageObj.ApplyDefaultSourceFilter()
            Dim NewTag = Val(PageObj.ComboSearchSource.SelectedItem?.Tag)
            If OldTag <> NewTag Then
                PageObj.Page = 0
                PageObj.Storage = New ResourceSearcher.SearchResult
                PageObj.Loader.LastFinishedTime = 0
                PageObj.Loader.Input = Nothing
            End If
        Next
        FrmDownloadPresets?.ApplyDefaultSourceFilter()
    End Sub

    '重置按钮
    Private Sub ResetFilter() Handles BtnSearchReset.Click
        TextSearchName.Text = ""
        TextSearchVersion.Text = "全部 (也可自行输入)"
        TextSearchVersion.SelectedIndex = 0
        ApplyDefaultSourceFilter()
        ComboSearchTag.SelectedIndex = 0
        ComboSearchLoader.SelectedIndex = 0
        If ComboPluginLoader IsNot Nothing Then ComboPluginLoader.SelectedIndex = 0
        Loader.LastFinishedTime = 0 '要求强制重新开始
    End Sub

    '版本选择
    '#3067：当下拉菜单展开时，程序会被 WPF 挂起，因而无法更新 Grid 布局，所以必须延迟到下拉菜单收起后才能更新
    Private Sub TextSearchVersion_TextChanged() Handles TextSearchVersion.TextChanged
        If Not TextSearchVersion.IsDropDownOpen Then UpdateSearchLoaderVisibility()
    End Sub
    Private Sub UpdateSearchLoaderVisibility() Handles TextSearchVersion.DropDownClosed
        If PageType = ResourceTypes.Plugin Then
            ComboSearchLoader.Visibility = Visibility.Collapsed
            ComboPluginLoader.Visibility = Visibility.Visible
            Grid.SetColumnSpan(TextSearchVersion, 1)
        ElseIf PageType = ResourceTypes.Mod AndAlso (TextSearchVersion.Text.Contains(".") OrElse TextSearchVersion.Text.Contains("w")) Then
            ComboPluginLoader.Visibility = Visibility.Collapsed
            ComboSearchLoader.Visibility = Visibility.Visible
            Grid.SetColumnSpan(TextSearchVersion, 1)
        Else
            ComboPluginLoader.Visibility = Visibility.Collapsed
            ComboSearchLoader.Visibility = Visibility.Collapsed
            Grid.SetColumnSpan(TextSearchVersion, 2)
            ComboSearchLoader.SelectedIndex = 0
        End If
    End Sub

#End Region

    '安装已有整合包按钮
    Private Sub BtnSearchInstallModPack_Click(sender As Object, e As EventArgs) Handles BtnSearchInstallModPack.Click
        ModpackInstall()
    End Sub

End Class
