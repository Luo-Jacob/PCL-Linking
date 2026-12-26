Public Class PageInstanceMod
    Implements IRefreshable

#Region "初始化"

    Private IsLoad As Boolean = False
    Public Sub PageOther_Loaded() Handles Me.Loaded

        If FrmMain.PageLast.Page <> FormMain.PageType.ResourceDetail Then PanBack.ScrollToHome()
        AniControlEnabled += 1
        SelectedMods.Clear()
        If ChkAutoUpdateMods IsNot Nothing AndAlso PageInstanceLeft.Instance IsNot Nothing Then
            ChkAutoUpdateMods.Checked = Settings.Get(Of Boolean)("VersionAdvanceAutoModUpdate", Instance:=PageInstanceLeft.Instance)
        End If
        If ChkPrelaunchModCheck IsNot Nothing AndAlso PageInstanceLeft.Instance IsNot Nothing Then
            ChkPrelaunchModCheck.Checked = Settings.Get(Of Boolean)("VersionAdvancePrelaunchModCheck", Instance:=PageInstanceLeft.Instance)
        End If
        ReloadModList()
        ChangeAllSelected(False)
        AniControlEnabled -= 1

        '非重复加载部分
        If IsLoad Then Return
        IsLoad = True

        AddHandler FrmMain.KeyDown, AddressOf FrmMain_KeyDown
        '调整按钮边距（这玩意儿没法从 XAML 改）
        For Each Btn As MyRadioButton In PanFilter.Children
            Btn.LabText.Margin = New Thickness(-2, 0, 8, 0)
        Next

    End Sub
    ''' <summary>
    ''' 刷新 Mod 列表。
    ''' </summary>
    Public Sub ReloadModList(Optional ForceReload As Boolean = False)
        If Not LoaderRun(If(ForceReload, LoaderFolderRunType.ForceRun, LoaderFolderRunType.RunOnUpdated)) Then Return
        Logger.Info("已刷新 Mod 列表")
        Filter = FilterType.All
        PanBack.ScrollToHome()
        SearchBox.Text = ""
    End Sub
    '强制刷新
    Private Sub RefreshSelf() Implements IRefreshable.Refresh
        Refresh()
    End Sub
    Public Shared Sub Refresh()
        Try
            ResourceProject.Cache.Clear()
            ResourceVersion.ProjectFilesCache.Clear()
            FileUtils.Delete(PathTemp & "Cache\LocalMod.json")
            Logger.Info("由于点击刷新按钮，清理本地 Mod 信息缓存")
        Catch ex As Exception
            Logger.Warn(ex, "强制刷新时清理本地 Mod 信息缓存失败")
        End Try
        If FrmInstanceMod IsNot Nothing Then FrmInstanceMod.ReloadModList(True) '无需 Else，还没加载刷个鬼的新
        FrmInstanceLeft.ItemMod.Checked = True
        Hint("正在刷新……", Log:=False)
    End Sub

    Private Sub LoaderInit() Handles Me.Initialized
        PageLoaderInit(Load, PanLoad, PanAllBack, Nothing, LocalResourceLoader, AddressOf LoadUIFromLoaderOutput, AutoRun:=False)
    End Sub
    Private Sub Load_Click(sender As Object, e As MouseButtonEventArgs) Handles Load.Click
        If LocalResourceLoader.State = LoadState.Failed Then LoaderRun(LoaderFolderRunType.ForceRun)
    End Sub
    Public Function LoaderRun(Type As LoaderFolderRunType) As Boolean
        Return LoaderFolderRun(LocalResourceLoader, PageInstanceLeft.Instance.PathIndie & "mods\", Type)
    End Function

#End Region

#Region "UI 化"

    ''' <summary>
    ''' 已加载的 Mod UI 缓存，不确保按显示顺序排列。Key 为 Mod 的 RawFileName。
    ''' </summary>
    Public ModItems As New ConcurrentDictionary(Of String, MyLocalModItem)
    ''' <summary>
    ''' 将加载器结果的 Mod 列表加载为 UI。
    ''' </summary>
    Private Sub LoadUIFromLoaderOutput()
        Try
            '判断应该显示哪一个页面
            If LocalResourceLoader.Output.Any() Then
                PanBack.Visibility = Visibility.Visible
                PanEmpty.Visibility = Visibility.Collapsed
            Else
                PanEmpty.Visibility = Visibility.Visible
                PanBack.Visibility = Visibility.Collapsed
                Return
            End If
            '修改缓存
            ModItems.Clear()
            For Each ModEntity As LocalResourceFile In LocalResourceLoader.Output
                ModItems(ModEntity.EnabledName) = McModListItem(ModEntity)
            Next
            '显示结果
            Filter = FilterType.All
            SearchBox.Text = "" '这会触发结果刷新，所以需要在 ModItems 更新之后，详见 #3124 的视频
            RefreshUI()
        Catch ex As Exception
            Logger.Error(ex, "加载 Mod 列表 UI 失败")
        End Try
    End Sub
    Private Function McModListItem(Entry As LocalResourceFile) As MyLocalModItem
        AniControlEnabled += 1
        Dim NewItem As New MyLocalModItem With {.SnapsToDevicePixels = True, .Entry = Entry,
            .ButtonHandler = AddressOf McModContent, .Checked = SelectedMods.Contains(Entry.EnabledName)}
        AddHandler Entry.OnUpdate, Sub() RunInUi(AddressOf NewItem.Refresh)
        AniControlEnabled -= 1
        Return NewItem
    End Function
    Private Sub McModContent(sender As MyLocalModItem, e As EventArgs)
        '点击事件
        AddHandler sender.Changed, AddressOf CheckChanged
        AddHandler sender.Click, Sub(ss As MyLocalModItem, ee As EventArgs) ss.Checked = Not ss.Checked
        '图标按钮
        Dim BtnOpen As New MyIconButton With {.LogoScale = 1.05, .Logo = Logo.IconButtonOpen, .Tag = sender}
        BtnOpen.ToolTip = "打开文件位置"
        AddHandler BtnOpen.Click, AddressOf Open_Click
        Dim BtnCont As New MyIconButton With {.LogoScale = 1, .Logo = Logo.IconButtonInfo, .Tag = sender}
        BtnCont.ToolTip = "详情"
        AddHandler BtnCont.Click, AddressOf Info_Click
        AddHandler sender.MouseRightButtonUp, AddressOf Info_Click
        Dim BtnDelete As New MyIconButton With {.LogoScale = 1, .Logo = Logo.IconButtonDelete, .Tag = sender}
        BtnDelete.ToolTip = "删除"
        AddHandler BtnDelete.Click, AddressOf Delete_Click
        Dim BtnED As New MyIconButton With {.LogoScale = 1, .Logo = If(sender.Entry.IsEnabled, Logo.IconButtonStop, Logo.IconButtonCheck), .Tag = sender}
        BtnED.ToolTip = If(sender.Entry.IsEnabled, "禁用", "启用")
        AddHandler BtnED.Click, AddressOf ED_Click
        sender.Buttons = {BtnCont, BtnOpen, BtnED, BtnDelete}
    End Sub

    ''' <summary>
    ''' 刷新整个 UI。
    ''' </summary>
    Public Sub RefreshUI()
        If PanList Is Nothing Then Return
        Dim ShowingMods = If(IsSearching, SearchResult, If(LocalResourceLoader.Output, New List(Of LocalResourceFile))).Where(Function(m) CanPassFilter(m)).ToList
        '重新列出列表
        AniControlEnabled += 1
        If ShowingMods.Any() Then
            PanList.Visibility = Visibility.Visible
            PanList.Children.Clear()
            For Each TargetMod In ShowingMods
                Dim Item As MyLocalModItem = Nothing
                If Not ModItems.TryGetValue(TargetMod.EnabledName, Item) Then Continue For
                Item.Checked = SelectedMods.Contains(TargetMod.EnabledName) '更新选中状态
                PanList.Children.Add(Item)
            Next
        Else
            PanList.Visibility = Visibility.Collapsed
        End If
        AniControlEnabled -= 1
        SelectedMods = SelectedMods.Where(Function(m) ShowingMods.Any(Function(s) s.EnabledName = m)).ToList '取消选中已经不显示的 Mod
        RefreshBars()
    End Sub

    ''' <summary>
    ''' 刷新顶栏和底栏显示。
    ''' </summary>
    Public Sub RefreshBars()

        '-----------------
        ' 顶部栏
        '-----------------

        '计数
        Dim AnyCount As Integer = 0
        Dim EnabledCount As Integer = 0
        Dim UpdateCount As Integer = 0
        For Each ModItem In If(IsSearching, SearchResult, If(LocalResourceLoader.Output, New List(Of LocalResourceFile)))
            AnyCount += 1
            If ModItem.HasUpdate Then UpdateCount += 1
            If ModItem.IsEnabled Then EnabledCount += 1
        Next
        Dim DisabledCount As Integer = AnyCount - EnabledCount
        '显示
        BtnFilterAll.Text = If(IsSearching, "搜索结果", "全部") & $" ({AnyCount})"
        BtnFilterCanUpdate.Text = $"可更新 ({UpdateCount})"
        BtnFilterCanUpdate.Visibility = If(Filter = FilterType.CanUpdate OrElse UpdateCount > 0, Visibility.Visible, Visibility.Collapsed)
        BtnFilterEnabled.Text = $"启用 ({EnabledCount})"
        BtnFilterEnabled.Visibility = If(Filter = FilterType.Enabled OrElse (EnabledCount > 0 AndAlso EnabledCount < AnyCount), Visibility.Visible, Visibility.Collapsed)
        BtnFilterDisabled.Text = $"禁用 ({DisabledCount})"
        BtnFilterDisabled.Visibility = If(Filter = FilterType.Disabled OrElse DisabledCount > 0, Visibility.Visible, Visibility.Collapsed)

        '-----------------
        ' 底部栏
        '-----------------

        '计数
        Dim NewCount As Integer = SelectedMods.Count
        Dim Selected = NewCount > 0
        If Selected Then LabSelect.Text = $"已选择 {NewCount} 个文件" '取消所有选择时不更新数字
        '按钮可用性
        If Selected Then
            Dim HasUpdate As Boolean = False
            Dim HasEnabled As Boolean = False
            Dim HasDisabled As Boolean = False
            For Each ModEntity In LocalResourceLoader.Output
                If Not SelectedMods.Contains(ModEntity.EnabledName) Then Continue For
                If ModEntity.HasUpdate Then HasUpdate = True
                If ModEntity.IsEnabled Then HasEnabled = True
                If Not ModEntity.IsEnabled Then HasDisabled = True
            Next
            BtnSelectDisable.IsEnabled = HasEnabled
            BtnSelectEnable.IsEnabled = HasDisabled
            BtnSelectUpdate.IsEnabled = HasUpdate
        End If
        '更新显示状态
        If AniControlEnabled = 0 Then
            PanListBack.Margin = New Thickness(0, 0, 0, If(Selected, 95, 15))
            If Selected Then
                '仅在数量增加时播放出现/跳跃动画
                If BottomBarShownCount >= NewCount Then
                    BottomBarShownCount = NewCount
                    Return
                Else
                    BottomBarShownCount = NewCount
                End If
                '出现/跳跃动画
                CardSelect.Visibility = Visibility.Visible
                AniStart({
                    AaOpacity(CardSelect, 1 - CardSelect.Opacity, 60),
                    AaTranslateY(CardSelect, -27 - TransSelect.Y, 120, Ease:=New AniEaseOutFluent(AniEasePower.Weak)),
                    AaTranslateY(CardSelect, 3, 150, 120, Ease:=New AniEaseInoutFluent(AniEasePower.Weak)),
                    AaTranslateY(CardSelect, -1, 90, 270, Ease:=New AniEaseInoutFluent(AniEasePower.Weak))
                }, "Mod Sidebar")
            Else
                '不重复播放隐藏动画
                If BottomBarShownCount = 0 Then Return
                BottomBarShownCount = 0
                '隐藏动画
                AniStart({
                    AaOpacity(CardSelect, -CardSelect.Opacity, 90),
                    AaTranslateY(CardSelect, -10 - TransSelect.Y, 90, Ease:=New AniEaseInFluent(AniEasePower.Weak)),
                    AaCode(Sub() CardSelect.Visibility = Visibility.Collapsed, After:=True)
                }, "Mod Sidebar")
            End If
        Else
            AniStop("Mod Sidebar")
            BottomBarShownCount = NewCount
            If Selected Then
                CardSelect.Visibility = Visibility.Visible
                CardSelect.Opacity = 1
                TransSelect.Y = -25
            Else
                CardSelect.Visibility = Visibility.Collapsed
                CardSelect.Opacity = 0
                TransSelect.Y = -10
            End If
        End If
    End Sub
    Private BottomBarShownCount As Integer = 0

#End Region

#Region "管理"

    ''' <summary>
    ''' 打开 Mods 文件夹。
    ''' </summary>
    Private Sub BtnManageOpen_Click(sender As Object, e As EventArgs) Handles BtnManageOpen.Click, BtnHintOpen.Click
        Try
            DirectoryUtils.Create(PageInstanceLeft.Instance.PathIndie & "mods\")
            OpenExplorer(PageInstanceLeft.Instance.PathIndie & "mods\")
        Catch ex As Exception
            Logger.Error(ex, "打开 Mods 文件夹失败", LogBehavior.Alert)
        End Try
    End Sub

    ''' <summary>
    ''' 全选。
    ''' </summary>
    Private Sub BtnManageSelectAll_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnManageSelectAll.Click
        ChangeAllSelected(SelectedMods.Count < PanList.Children.Count)
    End Sub

    ''' <summary>
    ''' 安装 Mod。
    ''' </summary>
    Private Sub BtnManageInstall_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnManageInstall.Click, BtnHintInstall.Click
        Dim FileList = Dialogs.SelectFile("选择要安装的 Mod", True, filter:={({"jar", "litemod", "disabled", "old"}, "Mod 文件")})
        If Not FileList.Any Then Return
        InstallMods(FileList)
    End Sub
    ''' <summary>
    ''' 尝试安装 Mod。
    ''' 返回输入的文件是否为一个 Mod 文件，仅用于判断拖拽行为。
    ''' </summary>
    Public Shared Function InstallMods(FilePathList As IEnumerable(Of String)) As Boolean
        Dim Extension As String = PathUtils.GetExtension(FilePathList.First)
        '检查文件扩展名
        If Not {"jar", "litemod", "disabled", "old"}.Any(Function(t) t = Extension) Then Return False
        Logger.Info("文件为 jar/litemod 格式，尝试作为 Mod 安装")
        '检查回收站：回收站中的文件有错误的文件名
        If FilePathList.First.Contains(":\$RECYCLE.BIN\") Then
            Hint("请先将文件从回收站还原，再尝试安装！", HintType.Red)
            Return True
        End If
        '获取并检查目标版本
        Dim Instance As McInstance = McInstanceSelected
        If FrmMain.PageCurrent = FormMain.PageType.InstanceSetup Then Instance = PageInstanceLeft.Instance
        If FrmMain.PageCurrent = FormMain.PageType.InstanceSelect OrElse Instance Is Nothing OrElse Not Instance.Modable Then
            '正在选择版本，或当前版本不能安装 Mod
            Hint("若要安装 Mod，请先选择一个可以安装 Mod 的版本！")
        ElseIf Not (FrmMain.PageCurrent = FormMain.PageType.InstanceSetup AndAlso FrmMain.PageCurrentSub = FormMain.PageSubType.InstanceMod) Then
            '未处于 Mod 管理页面
            If MyMsgBox($"是否要将这{If(FilePathList.IsSingle, "个", "些")}文件作为 Mod 安装到 {Instance.Name}？", "Mod 安装确认", "确定", "取消") = 1 Then GoTo Install
        Else
            '处于 Mod 管理页面
Install:
            Try
                For Each ModFile In FilePathList
                    Dim NewFileName = (New LocalResourceFile(ModFile)).EnabledName
                    If Not NewFileName.Contains(".") Then NewFileName += ".jar" '#4227
                    NewFileName = Instance.PathIndie & "mods\" & NewFileName
                    If PathUtils.IsSame(ModFile, NewFileName) Then Continue For '防止安装相同文件导致文件被删除
                    FileUtils.Delete(NewFileName, True)
                    FileUtils.Copy(ModFile, NewFileName)
                Next
                If FilePathList.IsSingle Then
                    Hint($"已安装 {(New LocalResourceFile(FilePathList.First)).EnabledName}！", HintType.Green)
                Else
                    Hint($"已安装 {FilePathList.Count} 个 Mod！", HintType.Green)
                End If
                '刷新列表
                If FrmMain.PageCurrent = FormMain.PageType.InstanceSetup AndAlso FrmMain.PageCurrentSub = FormMain.PageSubType.InstanceMod Then
                    LoaderFolderRun(LocalResourceLoader, Instance.PathIndie & "mods\", LoaderFolderRunType.ForceRun)
                End If
            Catch ex As Exception
                Logger.Error(ex, "复制 Mod 文件失败", LogBehavior.Alert)
            End Try
        End If
        Return True
    End Function

    ''' <summary>
    ''' 下载 Mod。
    ''' </summary>
    Private Sub BtnManageDownload_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnManageDownload.Click, BtnHintDownload.Click
        '预设置当前版本和搜索框内容
        PageResource.TargetInstance = PageInstanceLeft.Instance
        PageResource.TargetName = SearchBox.Text
        FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadMod)
    End Sub

#End Region

#Region "选择"

    '选择的 Mod 的路径（不含 .disabled 和 .old）
    Public SelectedMods As New List(Of String)

    '单项切换选择状态
    Public Sub CheckChanged(sender As MyLocalModItem, e As RouteEventArgs)
        If AniControlEnabled <> 0 Then Return
        '更新选择了的内容
        Dim SelectedKey As String = sender.Entry.EnabledName
        If sender.Checked Then
            If Not SelectedMods.Contains(SelectedKey) Then SelectedMods.Add(SelectedKey)
        Else
            SelectedMods.Remove(SelectedKey)
        End If
        RefreshBars()
    End Sub

    '切换所有项的选择状态
    Private Sub ChangeAllSelected(Value As Boolean)
        AniControlEnabled += 1
        SelectedMods.Clear()
        For Each Item As MyLocalModItem In ModItems.Values
            '#4992，Mod 从过滤器看可能不应在列表中，但因为刚切换状态所以依然保留在列表中，所以应该从列表 UI 判断，而非从过滤器判断
            Dim ShouldSelected As Boolean = Value AndAlso PanList.Children.Contains(Item)
            Item.Checked = ShouldSelected
            If ShouldSelected Then SelectedMods.Add(Item.Entry.EnabledName)
        Next
        AniControlEnabled -= 1
        RefreshBars()
    End Sub
    Private Sub UnselectedAllWithAnimation() Handles Load.StateChanged, Me.PageExit
        Dim CacheAniControlEnabled = AniControlEnabled
        AniControlEnabled = 0
        ChangeAllSelected(False)
        AniControlEnabled += CacheAniControlEnabled
    End Sub
    Private Sub FrmMain_KeyDown(sender As Object, e As KeyEventArgs) '监听自己的事件的话进入页面后不点击右侧控件就没办法监听到事件 (#4311)
        If FrmMain.PageRight IsNot Me Then Return
        If My.Computer.Keyboard.CtrlKeyDown AndAlso e.Key = Key.A Then ChangeAllSelected(True)
    End Sub
    Private Sub SearchBox_PreviewKeyDown(sender As Object, e As KeyEventArgs) Handles SearchBox.PreviewKeyDown
        'Ctrl + A 会被搜索框捕获，导致无法全选，所以在按下 Ctrl + A 时转移焦点以便捕获
        If SearchBox.Text.Any Then Return
        If My.Computer.Keyboard.CtrlKeyDown AndAlso e.Key = Key.A Then PanBack.Focus()
    End Sub

#End Region

#Region "筛选"

    Private _Filter As FilterType = FilterType.All
    Public Property Filter As FilterType
        Get
            Return _Filter
        End Get
        Set(value As FilterType)
            If _Filter = value Then Return
            _Filter = value
            Select Case value
                Case FilterType.All
                    BtnFilterAll.Checked = True
                Case FilterType.Enabled
                    BtnFilterEnabled.Checked = True
                Case FilterType.Disabled
                    BtnFilterDisabled.Checked = True
                Case Else
                    BtnFilterCanUpdate.Checked = True
            End Select
            RefreshUI()
        End Set
    End Property
    Public Enum FilterType As Integer
        All = 0
        Enabled = 1
        Disabled = 2
        CanUpdate = 3
    End Enum

    ''' <summary>
    ''' 检查该 Mod 项是否符合当前筛选的类别。
    ''' </summary>
    Private Function CanPassFilter(CheckingMod As LocalResourceFile) As Boolean
        Select Case Filter
            Case FilterType.All
                Return True
            Case FilterType.Enabled
                Return CheckingMod.IsEnabled
            Case FilterType.Disabled
                Return Not CheckingMod.IsEnabled
            Case FilterType.CanUpdate
                Return CheckingMod.HasUpdate
            Case Else
                Return False
        End Select
    End Function

    '点击筛选项触发的改变
    Private Sub ChangeFilter(sender As MyRadioButton, raiseByMouse As Boolean) Handles BtnFilterAll.Check, BtnFilterCanUpdate.Check, BtnFilterDisabled.Check, BtnFilterEnabled.Check
        Filter = sender.Tag
        RefreshUI()
    End Sub

#End Region

#Region "下边栏"

    '启用 / 禁用
    Private Sub BtnSelectED_Click(sender As MyIconTextButton, e As RouteEventArgs) Handles BtnSelectEnable.Click, BtnSelectDisable.Click
        EDMods(LocalResourceLoader.Output.Where(Function(m) SelectedMods.Contains(m.EnabledName)),
               Not sender.Equals(BtnSelectDisable))
        ChangeAllSelected(False)
    End Sub
    Private Sub EDMods(ModList As IEnumerable(Of LocalResourceFile), IsEnable As Boolean)
        Dim IsSuccessful As Boolean = True
        For Each ModE In ModList.ToList
            Dim ModEntity = ModE '仅用于去除迭代变量无法修改的限制
            Dim NewPath As String = Nothing
            If ModEntity.IsEnabled AndAlso Not IsEnable Then
                '禁用
                NewPath = PathUtils.RemoveExtendedPrefix(ModEntity.File.FullName) & If(FileUtils.Exists(ModEntity.File.FullName & ".old"), ".old", ".disabled")
            ElseIf Not ModEntity.IsEnabled AndAlso IsEnable Then
                '启用
                NewPath = ModEntity.EnabledFullName
            Else
                Continue For
            End If
            '重命名
            Try
                If FileUtils.Exists(NewPath) Then
                    If FileUtils.Exists(ModEntity.File.FullName) Then
                        '同时存在两个名称的 Mod
                        If CryptographyUtils.ComputeFileHash(ModEntity.File.FullName) <> CryptographyUtils.ComputeFileHash(NewPath) Then
                            MyMsgBox($"目前同时存在启用和禁用的两个 Mod 文件：{vbCrLf} - {PathUtils.GetLastPart(NewPath)}{vbCrLf} - {ModEntity.File.Name}{vbCrLf}{vbCrLf}注意，这两个文件的内容并不相同。{vbCrLf}在手动删除或重命名其中一个文件后，才能继续操作。", "存在文件冲突")
                            Continue For
                        End If
                    Else
                        '已经重命名过了
                        Logger.Warn("Mod 的状态已被切换")
                        Continue For
                    End If
                End If
                FileUtils.Move(ModEntity.File.FullName, NewPath)
            Catch ex As FileNotFoundException
                Logger.Error(ex, $"未找到需要重命名的 Mod（{If(ModEntity.File.FullName, "null")}）")
                ReloadModList(True)
                Return
            Catch ex As Exception
                Logger.Warn(ex, $"重命名 Mod 失败（{If(ModEntity.File.FullName, "null")}）")
                IsSuccessful = False
            End Try
            '更改 Loader 中的列表
            Dim NewModEntity As New LocalResourceFile(NewPath)
            NewModEntity.FromJson(ModEntity.ToJson)
            If LocalResourceLoader.Output.Contains(ModEntity) Then
                Dim IndexOfLoader As Integer = LocalResourceLoader.Output.IndexOf(ModEntity)
                LocalResourceLoader.Output.RemoveAt(IndexOfLoader)
                LocalResourceLoader.Output.Insert(IndexOfLoader, NewModEntity)
            End If
            If SearchResult IsNot Nothing AndAlso SearchResult.Contains(ModEntity) Then '#4862
                Dim IndexOfResult As Integer = SearchResult.IndexOf(ModEntity)
                SearchResult.Remove(ModEntity)
                SearchResult.Insert(IndexOfResult, NewModEntity)
            End If
            '更改 UI 中的列表
            Dim NewItem As MyLocalModItem = McModListItem(NewModEntity)
            ModItems(ModEntity.EnabledName) = NewItem
            Dim IndexOfUi As Integer = PanList.Children.IndexOf(PanList.Children.OfType(Of MyLocalModItem).FirstOrDefault(Function(i) i.Entry Is ModEntity))
            If IndexOfUi = -1 Then Continue For '因为未知原因 Mod 的状态已经切换完了
            PanList.Children.RemoveAt(IndexOfUi)
            PanList.Children.Insert(IndexOfUi, NewItem)
            NewItem.UpdateLayout() '#7861
        Next
        If IsSuccessful Then
            RefreshBars()
        Else
            Hint("由于文件被占用，Mod 的状态切换失败，请尝试关闭正在运行的游戏后再试！", HintType.Red)
            ReloadModList(True)
        End If
        LoaderRun(LoaderFolderRunType.UpdateOnly)
    End Sub

    '更新
    Private Sub BtnSelectUpdate_Click() Handles BtnSelectUpdate.Click
        Dim UpdateList As List(Of LocalResourceFile) = LocalResourceLoader.Output.Where(Function(m) SelectedMods.Contains(m.EnabledName) AndAlso m.HasUpdate).ToList()
        If Not UpdateList.Any() Then Return
        UpdateMods(UpdateList)
        ChangeAllSelected(False)
    End Sub

    Public Shared Function BuildModUpdateFiles(ModList As IEnumerable(Of LocalResourceFile), TargetInstance As McInstance, ByRef OutCopyList As Dictionary(Of String, String)) As List(Of NetFile)
        Dim FileList As New List(Of NetFile)
        OutCopyList = New Dictionary(Of String, String)
        For Each Entry As LocalResourceFile In ModList
            Dim File As ResourceVersion = Entry.UpdateFile
            If File Is Nothing OrElse Not File.DownloadAvailable OrElse Entry.ProjectVersion Is Nothing Then Continue For
            Dim CurrentReplaceName = PathUtils.GetFileNameWithoutExtension(Entry.ProjectVersion.FileName)
            Dim NewestReplaceName = PathUtils.GetFileNameWithoutExtension(Entry.UpdateFile.FileName)
            Dim CurrentSegs = CurrentReplaceName.Split("-"c).ToList()
            Dim NewestSegs = NewestReplaceName.Split("-"c).ToList()
            Dim Shortened As Boolean = False
            Do While True
                If Not CurrentSegs.Any() OrElse Not NewestSegs.Any() Then Exit Do
                If CurrentSegs.First <> NewestSegs.First Then Exit Do
                CurrentSegs.RemoveAt(0)
                NewestSegs.RemoveAt(0)
                Shortened = True
            Loop
            Do While True
                If Not CurrentSegs.Any() OrElse Not NewestSegs.Any() Then Exit Do
                If CurrentSegs.Last <> NewestSegs.Last Then Exit Do
                CurrentSegs.RemoveAt(CurrentSegs.Count - 1)
                NewestSegs.RemoveAt(NewestSegs.Count - 1)
                Shortened = True
            Loop
            If Shortened AndAlso CurrentSegs.Any() AndAlso NewestSegs.Any() Then
                CurrentReplaceName = CurrentSegs.Join("-")
                NewestReplaceName = NewestSegs.Join("-")
            End If
            Dim TempAddress As String = PathTemp & "mods\" & Entry.File.Name.Replace(CurrentReplaceName, NewestReplaceName)
            Dim RealAddress As String = IO.Path.Combine(PathUtils.RemoveLastPart(Entry.File.FullName), Entry.File.Name.Replace(CurrentReplaceName, NewestReplaceName))
            FileList.Add(File.ToNetFile(TempAddress, ResourceVersion.DownloadReason.Update, TargetInstance.Version.VanillaName, TargetInstance.Version.ModLoaders))
            OutCopyList(TempAddress) = RealAddress
        Next
        Return FileList
    End Function

    Public Shared Sub ApplyDownloadedModUpdates(ModList As IEnumerable(Of LocalResourceFile), FileCopyList As Dictionary(Of String, String), Optional FinishedFileNames As List(Of String) = Nothing)
        Dim ModsList = ModList.ToList()
        BackupModsBeforeUpdate(ModsList, FileCopyList)
        For Each Entry As LocalResourceFile In ModsList
            If FileUtils.Exists(Entry.File.FullName) Then
                FileUtils.Delete(Entry.File.FullName, True)
            Else
                Logger.Warn($"未找到更新前的 Mod 文件，跳过对它的删除：{Entry.File.FullName}")
            End If
        Next
        For Each Entry As KeyValuePair(Of String, String) In FileCopyList
            If DirectoryUtils.Exists(PathUtils.RemoveLastPart(Entry.Value)) Then
                FileUtils.Move(Entry.Key, Entry.Value)
                FinishedFileNames?.Add(PathUtils.GetLastPart(Entry.Value))
            Else
                Logger.Warn($"更新后的目标文件夹已被删除：{Entry.Value}")
            End If
        Next
    End Sub

    Private Shared Sub BackupModsBeforeUpdate(ModList As List(Of LocalResourceFile), FileCopyList As Dictionary(Of String, String))
        Try
            Dim FirstMod = ModList.FirstOrDefault(Function(m) m.File IsNot Nothing AndAlso IO.File.Exists(m.File.FullName))
            If FirstMod Is Nothing Then Return
            Dim ModsDir = IO.Path.GetDirectoryName(FirstMod.File.FullName)
            If String.IsNullOrEmpty(ModsDir) Then Return
            Dim RollbackDir = IO.Path.Combine(ModsDir, ".pcl_rollback")
            IO.Directory.CreateDirectory(RollbackDir)
            Dim ManifestPath = IO.Path.Combine(RollbackDir, "rollback_index.json")
            Dim Records As JArray = If(IO.File.Exists(ManifestPath), CType(JArray.Parse(IO.File.ReadAllText(ManifestPath, Encoding.UTF8)), JArray), New JArray())

            Dim Stamp = DateTime.Now.ToString("yyyyMMddHHmmss")
            For Each Entry In ModList
                If Entry.File Is Nothing OrElse Not IO.File.Exists(Entry.File.FullName) Then Continue For
                Dim OldFileName = Entry.File.Name
                Dim SafeName = OldFileName.Replace(" ", "_")
                Dim BakFileName = $"{SafeName}.{Stamp}.bak"
                Dim BakPath = IO.Path.Combine(RollbackDir, BakFileName)
                IO.File.Copy(Entry.File.FullName, BakPath, True)
                Dim MatchedNewPath = FileCopyList.Values.FirstOrDefault(Function(p) IO.Path.GetFileName(p).StartsWith(IO.Path.GetFileNameWithoutExtension(OldFileName).Split("-"c)(0), StringComparison.OrdinalIgnoreCase))
                If String.IsNullOrEmpty(MatchedNewPath) AndAlso Entry.UpdateFile IsNot Nothing Then
                    MatchedNewPath = Entry.UpdateFile.FileName
                End If
                Records.Insert(0, New JObject From {
                    {"oldFileName", OldFileName},
                    {"newFileName", If(String.IsNullOrEmpty(MatchedNewPath), "", IO.Path.GetFileName(MatchedNewPath))},
                    {"backupFileName", BakFileName},
                    {"displayName", If(Entry.Display, OldFileName)},
                    {"updatedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")}
                })
            Next

            While Records.Count > 30
                Dim Tail = CType(Records(Records.Count - 1), JObject)
                Dim TailBak = Tail("backupFileName")?.ToString()
                If Not String.IsNullOrEmpty(TailBak) Then
                    Dim P = IO.Path.Combine(RollbackDir, TailBak)
                    If IO.File.Exists(P) Then
                        Try
                            IO.File.Delete(P)
                        Catch
                        End Try
                    End If
                End If
                Records.RemoveAt(Records.Count - 1)
            End While
            IO.File.WriteAllText(ManifestPath, Records.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
        Catch ex As Exception
            Logger.Warn(ex, "备份 Mod 更新前文件失败")
        End Try
    End Sub

    Private Shared Function FetchModUpdateChangelogSummary(ModList As List(Of LocalResourceFile)) As String
        Dim Sb As New StringBuilder()
        For Each Entry In ModList.Take(3)
            If Entry.Project Is Nothing OrElse Entry.UpdateFile Is Nothing Then Continue For
            Try
                Dim LogText As String = ""
                If Entry.Project.Platform = ResourcePlatforms.Modrinth Then
                    Dim VerJson = CType(DlModRequest($"https://api.modrinth.com/v2/version/{Entry.UpdateFile.Id}"), JObject)
                    LogText = If(VerJson("changelog")?.ToString(), "")
                ElseIf Entry.Project.Platform = ResourcePlatforms.CurseForge Then
                    Dim CfJson = CType(DlModRequest($"https://api.curseforge.com/v1/mods/{Entry.Project.Id}/files/{Entry.UpdateFile.Id}/changelog"), JObject)
                    LogText = If(CfJson("data")?.ToString(), "")
                    If Not String.IsNullOrEmpty(LogText) Then
                        LogText = System.Text.RegularExpressions.Regex.Replace(LogText, "<[^>]+>", " ")
                        LogText = Net.WebUtility.HtmlDecode(LogText)
                    End If
                End If
                LogText = If(LogText, "").Replace(vbCr, " ").Replace(vbLf, " ").Trim()
                If LogText.Length > 220 Then LogText = LogText.Substring(0, 217) & "..."
                If Not String.IsNullOrEmpty(LogText) Then
                    Sb.AppendLine($"• {Entry.Project.TranslatedName} → {Entry.UpdateFile.Display}:")
                    Sb.AppendLine($"  {LogText}")
                End If
            Catch
            End Try
        Next
        Return Sb.ToString().TrimEnd()
    End Function

    ''' <summary>
    ''' 记录正在进行 Mod 更新的 mods 文件夹路径。
    ''' </summary>
    Private Shared IsFetchingModChangelog As Boolean = False
    Public Shared UpdatingInstanceModFolders As New List(Of String)
    Public Sub UpdateMods(ModList As IEnumerable(Of LocalResourceFile))
        ModList = ModList.ToList() '防止刷新影响迭代器
        If Not ModList.Any() Then Return
        Dim NeedWarning = (Not Settings.Get(Of Boolean)("HintUpdateMod")) OrElse ModList.Count >= 15
        Dim ShouldFetchChangelog = NeedWarning OrElse ModList.Count = 1
        If Not ShouldFetchChangelog Then
            StartUpdateModsInternal(ModList)
            Return
        End If
        If IsFetchingModChangelog Then
            Hint("正在获取更新日志预览，请稍候…", HintType.Blue)
            Return
        End If
        IsFetchingModChangelog = True
        BtnManageUpdateAll.IsEnabled = False
        Hint("正在获取新版 Mod 更新日志预览……", HintType.Blue)
        RunInNewThread(
        Sub()
            Dim ChangelogPreview As String = ""
            Try
                ChangelogPreview = FetchModUpdateChangelogSummary(ModList.ToList())
            Finally
                RunInUi(
                Sub()
                    IsFetchingModChangelog = False
                    BtnManageUpdateAll.IsEnabled = True
                    If NeedWarning OrElse Not String.IsNullOrEmpty(ChangelogPreview) Then
                        Dim MsgSb As New StringBuilder()
                        If Not String.IsNullOrEmpty(ChangelogPreview) Then
                            MsgSb.AppendLine("【更新日志预览】")
                            MsgSb.AppendLine(ChangelogPreview)
                            MsgSb.AppendLine()
                        End If
                        MsgSb.AppendLine("新版本 Mod 可能不兼容旧存档或其他 Mod；更新前系统将自动备份旧版到 mods\.pcl_rollback\，随时可一键回滚。")
                        Dim ConfirmText = If(Not Settings.Get(Of Boolean)("HintUpdateMod"), "我已了解风险，继续更新", "确认更新")
                        If MyMsgBox(MsgSb.ToString().TrimEnd(), $"Mod 更新确认 ({ModList.Count} 个)", ConfirmText, "取消", IsWarn:=Not Settings.Get(Of Boolean)("HintUpdateMod")) = 1 Then
                            Settings.Set("HintUpdateMod", True)
                        Else
                            Return
                        End If
                    End If
                    StartUpdateModsInternal(ModList)
                End Sub)
            End Try
        End Sub, "Mod Changelog Fetch")
    End Sub

    Private Sub StartUpdateModsInternal(ModList As IEnumerable(Of LocalResourceFile))
        Try
            '构造下载信息
            ModList = ModList.ToList() '防止刷新影响迭代器
            Dim FileCopyList As Dictionary(Of String, String) = Nothing
            Dim FileList As List(Of NetFile) = BuildModUpdateFiles(ModList, PageInstanceLeft.Instance, FileCopyList)
            '构造加载器
            Dim InstallLoaders As New List(Of LoaderBase)
            Dim FinishedFileNames As New List(Of String)
            InstallLoaders.Add(New LoaderDownload("下载新版 Mod 文件", FileList) With {.ProgressWeight = ModList.Count * 1.5}) '每个 Mod 需要 1.5s
            InstallLoaders.Add(New LoaderTask(Of Integer, Integer)("替换旧版 Mod 文件",
            Sub()
                Try
                    ApplyDownloadedModUpdates(ModList, FileCopyList, FinishedFileNames)
                Catch ex As OperationCanceledException
                    Logger.Warn(ex, "替换旧版 Mod 文件时被主动取消")
                End Try
            End Sub))
            '结束处理
            Dim Loader As New LoaderCombo(Of IEnumerable(Of LocalResourceFile))("Mod 更新：" & PageInstanceLeft.Instance.Name, InstallLoaders)
            Dim PathMods As String = PageInstanceLeft.Instance.PathIndie & "mods\"
            Loader.OnStateChanged =
            Sub()
                '结果提示
                Select Case Loader.State
                    Case LoadState.Finished
                        Select Case FinishedFileNames.Count
                            Case 0 '一般是由于 Mod 文件被占用，然后玩家主动取消
                                Logger.Info($"没有 Mod 被成功更新")
                            Case 1
                                Hint($"已成功更新 {FinishedFileNames.Single}！", HintType.Green)
                            Case Else
                                Hint($"已成功更新 {FinishedFileNames.Count} 个 Mod！", HintType.Green)
                        End Select
                    Case LoadState.Failed
                        Hint("Mod 更新失败：" & Loader.Error.GetDisplay(False), HintType.Red)
                    Case LoadState.Canceled
                        Hint("Mod 更新已中止！", HintType.Blue)
                    Case Else
                        Return
                End Select
                Logger.Info($"已从正在进行 Mod 更新的文件夹列表移除：{PathMods}")
                UpdatingInstanceModFolders.Remove(PathMods)
                '清理缓存
                RunInNewThread(
                Sub()
                    Try
                        For Each TempFile In FileCopyList.Keys
                            FileUtils.Delete(TempFile)
                        Next
                    Catch ex As Exception
                        Logger.Warn(ex, "清理 Mod 更新缓存失败")
                    End Try
                End Sub, "Clean Mod Update Cache", ThreadPriority.BelowNormal)
            End Sub
            '启动加载器
            Logger.Info($"开始更新 {ModList.Count} 个 Mod：{ModList.Select(Function(m) m.File.Name).Join("，")}")
            UpdatingInstanceModFolders.Add(PathMods)
            Loader.Start()
            LoaderTaskbarAdd(Loader)
            FrmMain.BtnExtraDownload.ShowRefresh()
            FrmMain.BtnExtraDownload.Ribble()
            ReloadModList(True)
        Catch ex As Exception
            Logger.Warn(ex, "初始化 Mod 更新失败")
        End Try
    End Sub

    '删除
    Private Sub BtnSelectDelete_Click() Handles BtnSelectDelete.Click
        DeleteMods(LocalResourceLoader.Output.Where(Function(m) SelectedMods.Contains(m.EnabledName)))
        ChangeAllSelected(False)
    End Sub
    Private Sub DeleteMods(ModsToDelete As IEnumerable(Of LocalResourceFile))
        Try
            Dim IsSuccessful As Boolean = True
            Dim IsShiftPressed As Boolean = My.Computer.Keyboard.ShiftKeyDown
            '确认需要删除的文件
            Dim ModList = ModsToDelete.SelectMany(
            Function(Target As LocalResourceFile)
                If Target.IsEnabled Then
                    Return {Target.File.FullName, Target.File.FullName & If(FileUtils.Exists(Target.File.FullName & ".old"), ".old", ".disabled")}
                Else
                    Return {Target.File.FullName, Target.EnabledFullName}
                End If
            End Function).Distinct.Where(Function(m) FileUtils.Exists(m)).Select(Function(m) New LocalResourceFile(m)).ToList()
            '实际删除文件
            For Each ModEntity In ModList
                '删除
                Try
                    FileUtils.Delete(ModEntity.File.FullName, Not IsShiftPressed)
                Catch ex As OperationCanceledException
                    Logger.Warn(ex, "删除 Mod 被主动取消")
                    ReloadModList(True)
                    Return
                Catch ex As Exception
                    Logger.Error(ex, $"删除 Mod 失败（{ModEntity.File.FullName}）", LogBehavior.Alert)
                    IsSuccessful = False
                End Try
                '取消选中
                SelectedMods.Remove(ModEntity.EnabledName)
                '更改 Loader 和 UI 中的列表
                LocalResourceLoader.Output.Remove(ModEntity)
                SearchResult?.Remove(ModEntity)
                ModItems.Remove(ModEntity.EnabledName)
                Dim IndexOfUi As Integer = PanList.Children.IndexOf(PanList.Children.OfType(Of MyLocalModItem).FirstOrDefault(Function(i) i.Entry.Equals(ModEntity)))
                If IndexOfUi >= 0 Then PanList.Children.RemoveAt(IndexOfUi)
            Next
            If Not IsSuccessful Then
                Hint("由于文件被占用，Mod 删除失败，请尝试关闭正在运行的游戏后再试！", HintType.Red)
                ReloadModList(True)
            ElseIf PanList.Children.Count = 0 Then
                ReloadModList(True) '删除了全部文件
            Else
                RefreshBars()
            End If
            '显示结果提示
            If Not IsSuccessful Then Return
            If ModList.IsSingle Then
                Hint($"已删除 {ModList.Single.File.Name}！", HintType.Green)
            Else
                Hint($"已删除 {ModList.Count} 个文件！", HintType.Green)
            End If
        Catch ex As OperationCanceledException
            Logger.Warn(ex, "删除 Mod 被主动取消")
            ReloadModList(True)
        Catch ex As Exception
            Logger.Error(ex, "删除 Mod 出现未知错误")
            ReloadModList(True)
        End Try
        LoaderRun(LoaderFolderRunType.UpdateOnly)
    End Sub

    '取消选择
    Private Sub BtnSelectCancel_Click() Handles BtnSelectCancel.Click
        ChangeAllSelected(False)
    End Sub

#End Region

#Region "单个 Mod 项"

    '详情
    Public Sub Info_Click(sender As Object, e As EventArgs)
        Try

            Dim ModEntry As LocalResourceFile = CType(If(TypeOf sender Is MyIconButton, sender.Tag, sender), MyLocalModItem).Entry
            '加载失败信息
            If ModEntry.Project IsNot Nothing Then
                '跳转到 Mod 下载页面
                FrmMain.PageChange(New FormMain.PageStackData With {.Page = FormMain.PageType.ResourceDetail,
                    .Additional = {ModEntry.Project, New List(Of String), PageInstanceLeft.Instance.Version.VanillaName, PageInstanceLeft.Instance.Version.ModLoaders, ResourceTypes.Mod}})
            Else
                '获取信息
                Dim ContentLines As New List(Of String)
                If ModEntry.Description IsNot Nothing Then ContentLines.Add(ModEntry.Description & vbCrLf)
                ContentLines.Add("文件：" & ModEntry.File.Name & "（" & StringUtils.FormatByteSize(ModEntry.File.Length) & "）")
                If ModEntry.Version IsNot Nothing Then ContentLines.Add("版本：" & ModEntry.Version)
                '获取用于搜索的 Mod 名称
                Dim ModOriginalName As String = ModEntry.Display.Replace(" ", "+")
                Dim ModSearchName As String = ModOriginalName.Substring(0, 1)
                For i = 1 To ModOriginalName.Count - 1
                    Dim IsLastLower As Boolean = ModOriginalName(i - 1).ToString.Lower.Equals(ModOriginalName(i - 1).ToString)
                    Dim IsCurrentLower As Boolean = ModOriginalName(i).ToString.Lower.Equals(ModOriginalName(i).ToString)
                    If IsLastLower AndAlso Not IsCurrentLower Then
                        '上一个字母为小写，这一个字母为大写
                        ModSearchName += "+"
                    End If
                    ModSearchName += ModOriginalName(i)
                Next
                ModSearchName = ModSearchName.Replace("++", "+").Replace("pti+Fine", "ptiFine")
                '百科搜索链接
                If MyMsgBox(ContentLines.Join(vbCrLf), ModEntry.Display, "百科搜索", "返回") = 1 Then
                    OpenWebsite("https://www.mcmod.cn/s?key=" & ModSearchName & "&site=all&filter=0")
                End If
            End If
        Catch ex As Exception
            Logger.Error(ex, "获取 Mod 详情失败")
        End Try
    End Sub
    '打开文件所在的位置
    Public Sub Open_Click(sender As MyIconButton, e As EventArgs)
        Try
            Dim ListItem As MyLocalModItem = sender.Tag
            OpenExplorer(ListItem.Entry.File.FullName)
        Catch ex As Exception
            Logger.Error(ex, "打开 Mod 文件位置失败")
        End Try
    End Sub
    '删除
    Public Sub Delete_Click(sender As MyIconButton, e As EventArgs)
        Dim ListItem As MyLocalModItem = sender.Tag
        DeleteMods({ListItem.Entry})
    End Sub
    '启用 / 禁用
    Public Sub ED_Click(sender As MyIconButton, e As EventArgs)
        Dim ListItem As MyLocalModItem = sender.Tag
        EDMods({ListItem.Entry}, Not ListItem.Entry.IsEnabled)
    End Sub

#End Region

#Region "搜索"

    Public ReadOnly Property IsSearching As Boolean
        Get
            Return Not String.IsNullOrWhiteSpace(SearchBox.Text)
        End Get
    End Property
    Private SearchResult As List(Of LocalResourceFile)
    Public Sub SearchRun() Handles SearchBox.TextChanged
        If IsSearching Then
            '构造请求
            Dim QueryList As New List(Of SearchEntry(Of LocalResourceFile))
            For Each Entry As LocalResourceFile In LocalResourceLoader.Output
                Dim SearchSources As New List(Of SearchSource)
                SearchSources.Add(New SearchSource(Entry.Display, 1))
                SearchSources.Add(New SearchSource(Entry.File.Name, 1))
                If Entry.Version IsNot Nothing Then
                    SearchSources.Add(New SearchSource(Entry.Version, 0.2))
                End If
                If Entry.Description IsNot Nothing AndAlso Entry.Description <> "" Then
                    SearchSources.Add(New SearchSource(Entry.Description, 0.4))
                End If
                If Entry.Project IsNot Nothing Then
                    If Entry.Project.RawName <> Entry.Display Then SearchSources.Add(New SearchSource(Entry.Project.RawName, 1))
                    If Entry.Project.TranslatedName <> Entry.Project.RawName Then SearchSources.Add(New SearchSource(Entry.Project.TranslatedName, 1))
                    If Entry.Project.Description <> Entry.Description Then SearchSources.Add(New SearchSource(Entry.Project.Description, 0.4))
                    SearchSources.Add(New SearchSource(String.Join("", Entry.Project.Tags), 0.2))
                End If
                QueryList.Add(New SearchEntry(Of LocalResourceFile) With {.Item = Entry, .SearchSource = SearchSources})
            Next
            '进行搜索
            SearchResult = Search(QueryList, SearchBox.Text, MaxBlurCount:=6, MinBlurSimilarity:=0.35).Select(Function(r) r.Item).ToList
        End If
        RefreshUI()
    End Sub

#End Region

#Region "批量更新、自动更新设置、提取常用清单与跨版本预检"

    Private Sub ChkAutoUpdateMods_Change() Handles ChkAutoUpdateMods.Change
        If AniControlEnabled <> 0 OrElse PageInstanceLeft.Instance Is Nothing Then Return
        Settings.Set("VersionAdvanceAutoModUpdate", ChkAutoUpdateMods.Checked, Instance:=PageInstanceLeft.Instance)
        Hint(If(ChkAutoUpdateMods.Checked, "已开启：启动该实例前将自动检查并更新 Mod", "已关闭启动前自动更新 Mod"), HintType.Blue)
    End Sub

    Private Sub ChkPrelaunchModCheck_Change() Handles ChkPrelaunchModCheck.Change
        If AniControlEnabled <> 0 OrElse PageInstanceLeft.Instance Is Nothing Then Return
        Settings.Set("VersionAdvancePrelaunchModCheck", ChkPrelaunchModCheck.Checked, Instance:=PageInstanceLeft.Instance)
        Hint(If(ChkPrelaunchModCheck.Checked, "已开启：启动该实例前将自动静态体检 Mod 冲突与依赖", "已关闭启动前静态体检"), HintType.Blue)
    End Sub

    Private Sub BtnManagePrecheckSettings_Click() Handles BtnManagePrecheckSettings.Click
        FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)
        FrmMain.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
        Sub()
            If FrmSetupLaunch?.CardModPrecheck IsNot Nothing Then
                FrmSetupLaunch.CardModPrecheck.IsSwapped = False
                FrmSetupLaunch.CardModPrecheck.BringIntoView()
            End If
        End Sub)
    End Sub

    Private Sub BtnManageStaticPrecheck_Click() Handles BtnManageStaticPrecheck.Click
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing Then Return
        BtnManageStaticPrecheck.IsEnabled = False
        Hint($"正在对实例「{Instance.Name}」的已启用 Mod 执行依赖与冲突检测……", HintType.Blue)
        RunInNewThread(
        Sub()
            Try
                Dim Report = ModPrecheck.RunInstanceModPrecheck(Instance)
                Dim Summary = Report.FormatReport(Instance)
                RunInUi(
                Sub()
                    BtnManageStaticPrecheck.IsEnabled = True
                    If Not Report.HasBlockingIssues Then
                        If Not Report.HasIssues Then
                            MyMsgBox(Summary, "Mod 依赖与冲突检测通过", "太棒了")
                        Else
                            Dim Choice = MyMsgBox(Summary, "Mod 体检完成（无启动阻塞项）", "复制体检报告", "关闭", IsWarn:=False)
                            If Choice = 1 Then
                                ClipboardSet(Summary, False)
                                Hint("已复制体检报告到剪贴板！", HintType.Green)
                            End If
                        End If
                    ElseIf Report.AutoDisableCandidates.Any() Then
                        Dim Choice = MyMsgBox(Summary & vbCrLf & vbCrLf &
                                              $"检测到 {Report.AutoDisableCandidates.Count} 个可自动处理的问题文件（重复/加载器错放），是否直接禁用它们？",
                                              "Mod 依赖与冲突检测报告",
                                              "一键禁用冲突/错放 Mod", "复制体检报告", "关闭", IsWarn:=True)
                        If Choice = 1 Then
                            Dim DisabledCnt As Integer = 0
                            For Each TargetPath In Report.AutoDisableCandidates
                                Try
                                    Dim NewPath = PathUtils.RemoveExtendedPrefix(TargetPath) & ".disabled"
                                    If Not IO.File.Exists(NewPath) AndAlso IO.File.Exists(TargetPath) Then
                                        FileUtils.Move(TargetPath, NewPath)
                                        DisabledCnt += 1
                                    End If
                                Catch ex As Exception
                                    Logger.Warn(ex, $"禁用问题 Mod 失败：{TargetPath}")
                                End Try
                            Next
                            ReloadModList(True)
                            Hint($"已禁用 {DisabledCnt} 个冲突/错放 Mod！", HintType.Green)
                        ElseIf Choice = 2 Then
                            ClipboardSet(Summary, False)
                            Hint("已复制体检报告到剪贴板！", HintType.Green)
                        End If
                    Else
                        Dim Choice = MyMsgBox(Summary, "Mod 依赖与冲突检测报告", "复制体检报告", "关闭", IsWarn:=True)
                        If Choice = 1 Then
                            ClipboardSet(Summary, False)
                            Hint("已复制体检报告到剪贴板！", HintType.Green)
                        End If
                    End If
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "Mod 静态体检失败")
                RunInUi(
                Sub()
                    BtnManageStaticPrecheck.IsEnabled = True
                    Hint($"静态体检失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "Mod Static Precheck")
    End Sub

    Private Sub BtnManageUpdateAll_Click() Handles BtnManageUpdateAll.Click
        If LocalResourceLoader.Output Is Nothing OrElse Not LocalResourceLoader.Output.Any() Then
            Hint("当前实例没有可检查的 Mod！", HintType.Blue)
            Return
        End If
        If Not LocalResourceLoader.Output.Any(Function(m) m.OnlineDataLoaded) Then
            Hint("正在获取 Mod 在线更新信息，请稍后再试或点击左上角刷新！", HintType.Blue)
            Return
        End If
        Dim CanUpdate = LocalResourceLoader.Output.Where(Function(m) m.HasUpdate).ToList()
        If Not CanUpdate.Any() Then
            Hint("当前所有已识别 Mod 均已是最新版本！", HintType.Green)
            Return
        End If
        UpdateMods(CanUpdate)
    End Sub

    Private Shared Function SaveModListAsPresetPack(SourceMods As IEnumerable(Of LocalResourceFile), DefaultName As String) As Boolean
        Dim Items As New List(Of PresetResourceItem)
        Dim SeenIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each M In SourceMods
            If M.Project Is Nothing OrElse String.IsNullOrWhiteSpace(M.Project.Id) Then Continue For
            If Not SeenIds.Add(M.Project.Id) Then Continue For
            Items.Add(New PresetResourceItem With {
                .ProjectId = M.Project.Id,
                .Platform = CInt(M.Project.Platform),
                .Slug = If(M.Project.Slug, ""),
                .Title = If(M.Project.TranslatedName, M.Display),
                .ResourceType = CInt(ResourceTypes.Mod),
                .SupportedLoaders = CInt(M.Project.ModLoaders),
                .LogoUrl = If(M.Project.LogoUrl, ""),
                .Website = If(M.Project.Website, "")
            })
        Next
        If Not Items.Any() Then
            Hint("当前没有联网识别到来源（Modrinth/CurseForge）的 Mod，无法生成清单！", HintType.Red)
            Return False
        End If
        Dim PresetName = MyMsgBoxInput("提取为常用配置清单", "请输入新的常用配置清单名称：", DefaultInput:=DefaultName, HintText:="清单名称")
        If String.IsNullOrWhiteSpace(PresetName) Then Return False
        Dim AllPacks = ModPreset.LoadPresetPacks()
        AllPacks.Add(New ModPresetPack With {
            .Id = Guid.NewGuid().ToString("N"),
            .Name = PresetName.Trim(),
            .Description = $"提取自实例「{PageInstanceLeft.Instance?.Name}」（{DateTime.Now:yyyy-MM-dd}）",
            .Items = Items
        })
        ModPreset.SavePresetPacks(AllPacks)
        FrmDownloadPresets?.LoadAllPresets()
        If MyMsgBox($"已将 {Items.Count} 个 Mod 提取并保存为常用配置清单「{PresetName.Trim()}」。{vbCrLf}是否立即跳转到「下载 -> 常用配置清单」查看或部署？", "提取清单成功", "前往查看", "留在此页") = 1 Then
            FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadPresets)
        End If
        Return True
    End Function

    Private Sub BtnManageExtractPreset_Click() Handles BtnManageExtractPreset.Click
        If LocalResourceLoader.Output Is Nothing OrElse Not LocalResourceLoader.Output.Any() Then
            Hint("当前实例还没有安装 Mod！", HintType.Red)
            Return
        End If
        Dim Candidates = If(SelectedMods.Any(),
            LocalResourceLoader.Output.Where(Function(m) SelectedMods.Contains(m.EnabledName)).ToList(),
            LocalResourceLoader.Output.Where(Function(m) m.IsEnabled).ToList())
        If Not Candidates.Any() Then Candidates = LocalResourceLoader.Output.ToList()
        SaveModListAsPresetPack(Candidates, $"{PageInstanceLeft.Instance?.Name} 模组方案")
    End Sub

    Private Sub BtnManageCompatPrecheck_Click() Handles BtnManageCompatPrecheck.Click
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing OrElse LocalResourceLoader.Output Is Nothing OrElse Not LocalResourceLoader.Output.Any() Then
            Hint("当前实例没有可检测的 Mod！", HintType.Red)
            Return
        End If
        Dim EnabledMods = LocalResourceLoader.Output.Where(Function(m) m.IsEnabled).ToList()
        If Not EnabledMods.Any() Then EnabledMods = LocalResourceLoader.Output.ToList()

        Dim TargetMcVer = MyMsgBoxInput("跨版本 Mod 兼容性预检", "请输入计划升级的目标 Minecraft 版本（如 1.21.4 / 1.21.8）：", DefaultInput:="1.21.4", HintText:="目标 MC 版本")
        If String.IsNullOrWhiteSpace(TargetMcVer) Then Return
        TargetMcVer = TargetMcVer.Trim()

        Dim TargetLoader = Instance.Version.ModLoaders
        If TargetLoader = ModLoaders.None Then TargetLoader = ModLoaders.Fabric
        Dim LoaderChoice = MyMsgBox($"目标游戏版本：{TargetMcVer}{vbCrLf}请选择预检目标 Mod 加载器：", "选择目标加载器", $"保持当前 ({TargetLoader})", "切换其他加载器", "取消")
        If LoaderChoice = 3 Then Return
        If LoaderChoice = 2 Then
            Dim Pick = MyMsgBox("请选择要预检的目标加载器：", "目标 Mod 加载器", "Fabric", "NeoForge", "Forge")
            Select Case Pick
                Case 1 : TargetLoader = ModLoaders.Fabric
                Case 2 : TargetLoader = ModLoaders.NeoForge
                Case 3 : TargetLoader = ModLoaders.Forge
                Case Else : Return
            End Select
        End If

        BtnManageCompatPrecheck.IsEnabled = False
        Hint($"正在并发查询 {EnabledMods.Count} 个 Mod 对 {TargetMcVer} ({TargetLoader}) 的适配情况……", HintType.Blue)

        RunInNewThread(
        Sub()
            Try
                Dim CompatMods As New ConcurrentBag(Of LocalResourceFile)
                Dim OtherLoaderInfos As New ConcurrentBag(Of String)
                Dim UncompatInfos As New ConcurrentBag(Of String)
                Dim UnknownInfos As New ConcurrentBag(Of String)
                Dim Threads As New List(Of Thread)
                Using Gate As New SemaphoreSlim(6, 6)
                    For Each Entry In EnabledMods
                        Dim LocalEntry = Entry
                        If LocalEntry.Project Is Nothing Then
                            UnknownInfos.Add($"• {LocalEntry.File.Name}（未关联 Modrinth / CurseForge 项目）")
                            Continue For
                        End If
                        Dim T = RunInNewThread(
                        Sub()
                            Gate.Wait()
                            Try
                                Dim Versions = ResourceVersion.FromProjectId(LocalEntry.Project.Id, LocalEntry.Project.Platform, LoadDependencies:=False)
                                Dim ExactMatch = Versions.Any(Function(v) v.DownloadAvailable AndAlso v.ResourceType.HasFlagF(ResourceTypes.Mod) AndAlso v.ModLoaders.HasFlagF(TargetLoader) AndAlso v.GameVersions IsNot Nothing AndAlso v.GameVersions.Any(Function(gv) gv.Equals(TargetMcVer, StringComparison.OrdinalIgnoreCase)))
                                If ExactMatch Then
                                    CompatMods.Add(LocalEntry)
                                Else
                                    Dim OtherMatch = Versions.Where(Function(v) v.DownloadAvailable AndAlso v.ResourceType.HasFlagF(ResourceTypes.Mod) AndAlso v.GameVersions IsNot Nothing AndAlso v.GameVersions.Any(Function(gv) gv.Equals(TargetMcVer, StringComparison.OrdinalIgnoreCase))).ToList()
                                    If OtherMatch.Any() Then
                                        Dim AltLoaders = OtherMatch.Select(Function(v) v.ModLoaders).Aggregate(ModLoaders.None, Function(acc, cur) acc Or cur)
                                        OtherLoaderInfos.Add($"• {LocalEntry.Project.TranslatedName}（有 {TargetMcVer} 版，但仅支持 {AltLoaders}）")
                                    Else
                                        UncompatInfos.Add($"• {LocalEntry.Project.TranslatedName}")
                                    End If
                                End If
                            Catch ex As Exception
                                UnknownInfos.Add($"• {LocalEntry.Project.TranslatedName}（查询失败：{ex.Message}）")
                            Finally
                                Gate.Release()
                            End Try
                        End Sub, $"Compat Check {LocalEntry.File.Name}")
                        Threads.Add(T)
                    Next

                    For Each T In Threads
                        T.Join()
                    Next
                End Using

                Dim CompatList = CompatMods.OrderBy(Function(m) m.Display).ToList()
                Dim OtherList = OtherLoaderInfos.OrderBy(Function(s) s).ToList()
                Dim UncompatList = UncompatInfos.OrderBy(Function(s) s).ToList()
                Dim UnknownList = UnknownInfos.OrderBy(Function(s) s).ToList()

                Dim Sb As New Text.StringBuilder()
                Sb.AppendLine($"目标版本：{TargetMcVer} · 加载器：{TargetLoader}")
                Sb.AppendLine($"已适配：{CompatList.Count} 个  |  仅其他加载器：{OtherList.Count} 个  |  暂未适配：{UncompatList.Count} 个  |  未知来源：{UnknownList.Count} 个")
                Sb.AppendLine()
                If UncompatList.Any() Then
                    Sb.AppendLine("【暂未适配目标版本】")
                    For Each S In UncompatList.Take(10) : Sb.AppendLine(S) : Next
                    If UncompatList.Count > 10 Then Sb.AppendLine($"……其余 {UncompatList.Count - 10} 个略")
                    Sb.AppendLine()
                End If
                If OtherList.Any() Then
                    Sb.AppendLine("【需要更换加载器】")
                    For Each S In OtherList.Take(8) : Sb.AppendLine(S) : Next
                    If OtherList.Count > 8 Then Sb.AppendLine($"……其余 {OtherList.Count - 8} 个略")
                    Sb.AppendLine()
                End If
                If UnknownList.Any() Then
                    Sb.AppendLine("【本地文件无法线上匹配】")
                    For Each S In UnknownList.Take(6) : Sb.AppendLine(S) : Next
                    If UnknownList.Count > 6 Then Sb.AppendLine($"……其余 {UnknownList.Count - 6} 个略")
                End If
                Dim Report = Sb.ToString().TrimEnd()

                RunInUi(
                Sub()
                    BtnManageCompatPrecheck.IsEnabled = True
                    Dim ResChoice = MyMsgBox(Report, $"跨版本预检结果 ({TargetMcVer} / {TargetLoader})", "将已适配 Mod 提取为常用清单", "复制完整报告", "关闭")
                    If ResChoice = 1 Then
                        SaveModListAsPresetPack(CompatList, $"{Instance.Name} → {TargetMcVer} 兼容清单")
                    ElseIf ResChoice = 2 Then
                        ClipboardSet(Report)
                        Hint("已复制跨版本预检报告到剪贴板", HintType.Green)
                    End If
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "跨版本兼容性预检失败")
                RunInUi(
                Sub()
                    BtnManageCompatPrecheck.IsEnabled = True
                    Hint($"兼容性预检失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, "Mod Compat Precheck")
    End Sub

    Private Sub BtnManageConfigEditor_Click() Handles BtnManageConfigEditor.Click
        FrmMain.PageChange(FormMain.PageType.InstanceSetup, FormMain.PageSubType.InstanceAssets)
        RunInUi(Sub() FrmInstanceAssets?.OpenConfigEditorSection())
    End Sub

    Private Sub BtnManageRollback_Click() Handles BtnManageRollback.Click
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing Then Return
        Dim ModsDir = IO.Path.Combine(Instance.PathIndie, "mods")
        Dim RollbackDir = IO.Path.Combine(ModsDir, ".pcl_rollback")
        Dim ManifestPath = IO.Path.Combine(RollbackDir, "rollback_index.json")
        If Not IO.File.Exists(ManifestPath) Then
            Hint("当前实例还没有 Mod 更新回滚备份记录（每次更新 Mod 时会自动创建）。", HintType.Blue)
            Return
        End If
        Dim Records As JArray
        Try
            Records = JArray.Parse(IO.File.ReadAllText(ManifestPath, Encoding.UTF8))
        Catch
            Hint("读取回滚索引失败。", HintType.Red)
            Return
        End Try
        Dim ValidItems As New List(Of (Idx As Integer, Obj As JObject, OldName As String, NewName As String, BakPath As String, Display As String, TimeText As String))
        For i = 0 To Records.Count - 1
            Dim Obj = TryCast(Records(i), JObject)
            If Obj Is Nothing Then Continue For
            Dim BakName = Obj("backupFileName")?.ToString()
            Dim BakPath = IO.Path.Combine(RollbackDir, If(BakName, ""))
            If String.IsNullOrEmpty(BakName) OrElse Not IO.File.Exists(BakPath) Then Continue For
            ValidItems.Add((i, Obj, If(Obj("oldFileName")?.ToString(), ""), If(Obj("newFileName")?.ToString(), ""), BakPath, If(Obj("displayName")?.ToString(), ""), If(Obj("updatedAt")?.ToString(), "")))
        Next
        If Not ValidItems.Any() Then
            Hint("没有可用的 Mod 回滚备份文件。", HintType.Blue)
            Return
        End If

        Dim Radios As New List(Of IMyRadio)
        Dim Candidates = ValidItems.Take(12).ToList()
        For Each V In Candidates
            Radios.Add(New MyRadioBox With {.Text = $"{V.OldName}  （更新于 {V.TimeText}）"})
        Next
        Dim Picked = MyMsgBoxSelect(Radios.ToArray(), "选择要回滚的更新前 Mod 备份：", "立即回滚", "取消")
        If Picked Is Nothing OrElse Picked.Value < 0 OrElse Picked.Value >= Candidates.Count Then Return
        Dim Chosen = Candidates(Picked.Value)
        Try
            If Not String.IsNullOrWhiteSpace(Chosen.NewName) Then
                Dim NewPath = IO.Path.Combine(ModsDir, Chosen.NewName)
                If IO.File.Exists(NewPath) Then IO.File.Delete(NewPath)
                If IO.File.Exists(NewPath & ".disabled") Then IO.File.Delete(NewPath & ".disabled")
            End If
            Dim RestorePath = IO.Path.Combine(ModsDir, Chosen.OldName)
            IO.File.Copy(Chosen.BakPath, RestorePath, True)
            IO.File.Delete(Chosen.BakPath)
            Records.RemoveAt(Chosen.Idx)
            IO.File.WriteAllText(ManifestPath, Records.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
            Hint($"已成功回滚 Mod：{Chosen.OldName}", HintType.Green)
            ReloadModList(True)
        Catch ex As Exception
            Logger.Warn(ex, "回滚 Mod 失败")
            Hint($"回滚失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

#End Region

End Class
