Imports System.IO
Imports System.Text

''' <summary>
''' 批量下载购物车（待装队列）核心模块：支持在列表与详情页收集资源，统一选择目标实例并去重自动补全前置。
''' </summary>
Public Module DownloadCartCore

    Public Class DownloadCartItem
        Public Property Project As ResourceProject
        Public Property PreferredVersion As ResourceVersion = Nothing
        Public Property ResourceType As ResourceTypes = ResourceTypes.Mod
        Public Property AddedAt As DateTime = DateTime.Now

        Public ReadOnly Property Key As String
            Get
                Return $"{CInt(Project.Platform)}|{Project.Id}"
            End Get
        End Property
    End Class

    Private ReadOnly CartLock As New Object()
    Private ReadOnly ItemsList As New List(Of DownloadCartItem)
    Public Event CartChanged()

    Public Sub NotifyCartChanged()
        RaiseEvent CartChanged()
    End Sub

    Public Function GetItems() As List(Of DownloadCartItem)
        SyncLock CartLock
            Return ItemsList.ToList()
        End SyncLock
    End Function

    Public Function Count() As Integer
        SyncLock CartLock
            Return ItemsList.Count
        End SyncLock
    End Function

    Public Function Contains(Project As ResourceProject) As Boolean
        If Project Is Nothing Then Return False
        Dim Key = $"{CInt(Project.Platform)}|{Project.Id}"
        SyncLock CartLock
            Return ItemsList.Any(Function(i) i.Key = Key)
        End SyncLock
    End Function

    Public Sub AddItem(Project As ResourceProject, Optional ResType As ResourceTypes? = Nothing, Optional PreferredVer As ResourceVersion = Nothing)
        If Project Is Nothing Then Return
        Dim EffectiveType = If(ResType.HasValue, ResType.Value, Project.Types)
        If EffectiveType = ResourceTypes.ModOrDataPack Then EffectiveType = ResourceTypes.Mod
        Dim Key = $"{CInt(Project.Platform)}|{Project.Id}"
        Dim Added As Boolean = False
        SyncLock CartLock
            Dim Existing = ItemsList.FirstOrDefault(Function(i) i.Key = Key)
            If Existing Is Nothing Then
                ItemsList.Add(New DownloadCartItem With {
                    .Project = Project,
                    .PreferredVersion = PreferredVer,
                    .ResourceType = EffectiveType
                })
                Added = True
            ElseIf PreferredVer IsNot Nothing Then
                Existing.PreferredVersion = PreferredVer
                Added = True
            End If
        End SyncLock
        If Added Then RaiseEvent CartChanged()
    End Sub

    Public Sub RemoveItem(ProjectId As String, Platform As ResourcePlatforms)
        Dim Key = $"{CInt(Platform)}|{ProjectId}"
        Dim Removed As Integer = 0
        SyncLock CartLock
            Removed = ItemsList.RemoveAll(Function(i) i.Key = Key)
        End SyncLock
        If Removed > 0 Then RaiseEvent CartChanged()
    End Sub

    Public Function ToggleItem(Project As ResourceProject, Optional ResType As ResourceTypes? = Nothing) As Boolean
        If Project Is Nothing Then Return False
        If Contains(Project) Then
            RemoveItem(Project.Id, Project.Platform)
            Return False
        Else
            AddItem(Project, ResType)
            Return True
        End If
    End Function

    Public Sub Clear()
        Dim HadItems As Boolean = False
        SyncLock CartLock
            If ItemsList.Any() Then
                ItemsList.Clear()
                HadItems = True
            End If
        End SyncLock
        If HadItems Then RaiseEvent CartChanged()
    End Sub

    Private Function MatchVersionForInstance(Versions As List(Of ResourceVersion), ResType As ResourceTypes, TargetVer As String, TargetLoader As ModLoaders) As ResourceVersion
        If Versions Is Nothing OrElse Not Versions.Any() Then Return Nothing
        Return Versions.Where(
        Function(v)
            If Not v.DownloadAvailable Then Return False
            If ResType.HasFlagF(ResourceTypes.Mod) Then
                If Not v.ResourceType.HasFlagF(ResourceTypes.Mod) Then Return False
                If TargetLoader <> ModLoaders.None AndAlso v.ModLoaders <> ModLoaders.None AndAlso Not v.ModLoaders.HasFlagF(TargetLoader) Then Return False
                Return v.GameVersions IsNot Nothing AndAlso v.GameVersions.Any(Function(gv) gv.Equals(TargetVer, StringComparison.OrdinalIgnoreCase))
            ElseIf ResType.HasFlagF(ResourceTypes.DataPack) Then
                If Not v.ResourceType.HasFlagF(ResourceTypes.DataPack) AndAlso v.ResourceType <> ResourceTypes.Any Then Return False
                Return v.GameVersions IsNot Nothing AndAlso v.GameVersions.Any(Function(gv) gv.Equals(TargetVer, StringComparison.OrdinalIgnoreCase))
            Else
                Return True
            End If
        End Function).
        OrderByDescending(Function(v) v.GameVersions IsNot Nothing AndAlso v.GameVersions.Any(Function(gv) gv.Equals(TargetVer, StringComparison.OrdinalIgnoreCase))).
        ThenBy(Function(v) CInt(v.ReleaseType)).
        ThenByDescending(Function(v) v.ReleaseDate).
        FirstOrDefault()
    End Function

    ''' <summary>
    ''' 将队列内所有资源批量匹配目标实例版本与加载器，去重合并必需前置后生成统一下载任务。
    ''' 应在后台线程调用；可通过回调获取状态。
    ''' </summary>
    Public Sub DeployCartToInstance(TargetInstance As McInstance, IncludeRequiredDeps As Boolean, Optional OnCompleted As Action(Of Boolean, String) = Nothing)
        If TargetInstance Is Nothing Then
            OnCompleted?.Invoke(False, "请先选择目标 Minecraft 实例！")
            Return
        End If
        Dim Snapshot = GetItems()
        If Not Snapshot.Any() Then
            OnCompleted?.Invoke(False, "待装清单为空！")
            Return
        End If

        RunInNewThread(
        Sub()
            Try
                DownloadHistoryCore.EnsureFastestSourceBeforeDownload()
                If Not TargetInstance.IsLoaded Then TargetInstance.Load()
                Dim TargetMcVer = TargetInstance.Version.VanillaName
                Dim TargetLoader = ModLoaders.None
                If TargetInstance.Version.ModLoaders.HasFlagF(ModLoaders.NeoForge) Then
                    TargetLoader = ModLoaders.NeoForge
                ElseIf TargetInstance.Version.ModLoaders.HasFlagF(ModLoaders.Fabric) Then
                    TargetLoader = ModLoaders.Fabric
                ElseIf TargetInstance.Version.ModLoaders.HasFlagF(ModLoaders.Quilt) Then
                    TargetLoader = ModLoaders.Quilt
                ElseIf TargetInstance.Version.ModLoaders.HasFlagF(ModLoaders.Forge) Then
                    TargetLoader = ModLoaders.Forge
                ElseIf TargetInstance.Version.ModLoaders.HasFlagF(ModLoaders.LiteLoader) Then
                    TargetLoader = ModLoaders.LiteLoader
                End If

                Dim Resolved As New List(Of (Proj As ResourceProject, Ver As ResourceVersion, ResType As ResourceTypes))
                Dim FailedItems As New List(Of String)
                Dim ExternalItems As New List(Of String)
                Dim SeenProjectIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

                For Each Entry In Snapshot
                    Dim ResType = Entry.ResourceType
                    If ResType = ResourceTypes.ModPack OrElse ResType = ResourceTypes.Map OrElse ResType = ResourceTypes.Plugin Then
                        FailedItems.Add($"{Entry.Project.TranslatedName}（请在详情页单独安装该类型资源）")
                        Continue For
                    End If
                    If ResType = ResourceTypes.Mod AndAlso TargetLoader = ModLoaders.None Then
                        FailedItems.Add($"{Entry.Project.TranslatedName}（目标实例未安装 Mod 加载器）")
                        Continue For
                    End If
                    Dim BestVer = Entry.PreferredVersion
                    If BestVer Is Nothing Then
                        Try
                            Dim AllVers = ResourceVersion.FromProjectId(Entry.Project.Id, Entry.Project.Platform, LoadDependencies:=IncludeRequiredDeps)
                            BestVer = MatchVersionForInstance(AllVers, ResType, TargetMcVer, TargetLoader)
                        Catch exEntry As Exception
                            Logger.Warn(exEntry, $"队列获取资源版本失败：{Entry.Project.TranslatedName}")
                            FailedItems.Add($"{Entry.Project.TranslatedName}（获取版本失败：{exEntry.Message}）")
                            Continue For
                        End Try
                    End If
                    If BestVer Is Nothing Then
                        FailedItems.Add($"{Entry.Project.TranslatedName}（无适配 {TargetMcVer} 的版本）")
                        Continue For
                    End If
                    If Not String.IsNullOrEmpty(BestVer.ExternalOnlyUrl) AndAlso (BestVer.DownloadUrls Is Nothing OrElse Not BestVer.DownloadUrls.Any()) Then
                        ExternalItems.Add($"{Entry.Project.TranslatedName} ({BestVer.ExternalOnlyUrl})")
                        Continue For
                    End If
                    If SeenProjectIds.Add(Entry.Project.Id) Then
                        Resolved.Add((Entry.Project, BestVer, ResType))
                    End If
                Next

                '递归去重收集必需前置（仅针对 Mod）
                If IncludeRequiredDeps AndAlso TargetLoader <> ModLoaders.None Then
                    Dim DepQueue As New Queue(Of (DepId As String, Plat As ResourcePlatforms))
                    For Each Item In Resolved
                        If Not Item.ResType.HasFlagF(ResourceTypes.Mod) Then Continue For
                        Dim DepList = If(Item.Ver.Dependencies.Any(), Item.Ver.Dependencies, Item.Ver.RawDependencies)
                        For Each DId In DepList
                            If Not String.IsNullOrWhiteSpace(DId) AndAlso Not SeenProjectIds.Contains(DId) Then
                                DepQueue.Enqueue((DId, Item.Proj.Platform))
                            End If
                        Next
                    Next
                    While DepQueue.Count > 0 AndAlso Resolved.Count < 120
                        Dim Cur = DepQueue.Dequeue()
                        If Not SeenProjectIds.Add(Cur.DepId) Then Continue While
                        Try
                            Dim DepProj = ResourceProject.FromProjectId(Cur.DepId, Cur.Plat)
                            Dim DepVers = ResourceVersion.FromProjectId(Cur.DepId, Cur.Plat, LoadDependencies:=True)
                            Dim MatchedDep = MatchVersionForInstance(DepVers, ResourceTypes.Mod, TargetMcVer, TargetLoader)
                            If MatchedDep IsNot Nothing AndAlso MatchedDep.DownloadUrls IsNot Nothing AndAlso MatchedDep.DownloadUrls.Any() Then
                                Resolved.Add((DepProj, MatchedDep, ResourceTypes.Mod))
                                Dim NextDeps = If(MatchedDep.Dependencies.Any(), MatchedDep.Dependencies, MatchedDep.RawDependencies)
                                For Each NextId In NextDeps
                                    If Not String.IsNullOrWhiteSpace(NextId) AndAlso Not SeenProjectIds.Contains(NextId) Then
                                        DepQueue.Enqueue((NextId, DepProj.Platform))
                                    End If
                                Next
                            End If
                        Catch ex As Exception
                            Logger.Warn(ex, $"队列解析前置依赖失败：{Cur.DepId}")
                        End Try
                    End While
                End If

                If Not Resolved.Any() Then
                    Dim Msg = If(FailedItems.Any(), "没有可安装的匹配文件：" & vbCrLf & String.Join(vbCrLf, FailedItems.Take(6)), "没有可下载的资源！")
                    RunInUi(Sub() OnCompleted?.Invoke(False, Msg))
                    Return
                End If

                '检查若包含数据包，决定存放目录
                Dim DataPackDir As String = Nothing
                If Resolved.Any(Function(r) r.ResType.HasFlagF(ResourceTypes.DataPack)) Then
                    Dim SavesRoot = Path.Combine(TargetInstance.PathIndie, "saves")
                    Dim ChosenDir As String = Nothing
                    RunInUiWait(
                    Sub()
                        Dim Worlds As New List(Of DirectoryInfo)
                        If Directory.Exists(SavesRoot) Then
                            Worlds = New DirectoryInfo(SavesRoot).GetDirectories().OrderByDescending(Function(d) d.LastWriteTime).ToList()
                        End If
                        If Worlds.Any() Then
                            Dim Radios = Worlds.Select(Function(w) CType(New MyRadioBox With {.Text = $"{w.Name}（{w.LastWriteTime:MM-dd HH:mm}）"}, IMyRadio)).ToArray()
                            Dim Sel = MyMsgBoxSelect(Radios, "队列中包含数据包，请选择要装入的世界存档：", "确定", "跳过数据包")
                            If Sel.HasValue Then
                                ChosenDir = Path.Combine(Worlds(Sel.Value).FullName, "datapacks")
                            End If
                        End If
                    End Sub)
                    DataPackDir = ChosenDir
                End If

                '生成 NetFile 列表并过滤目标文件夹已有同名文件及重复目标路径
                Dim NetFiles As New List(Of NetFile)
                Dim SeenDestPaths As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
                Dim RecordTargets As New List(Of (Proj As ResourceProject, Ver As ResourceVersion, ResType As ResourceTypes, TargetPath As String))
                For Each Entry In Resolved
                    Dim SubFolder As String
                    Select Case Entry.ResType
                        Case ResourceTypes.ResourcePack : SubFolder = "resourcepacks\"
                        Case ResourceTypes.Shader : SubFolder = "shaderpacks\"
                        Case ResourceTypes.DataPack
                            If String.IsNullOrEmpty(DataPackDir) Then Continue For
                            SubFolder = Nothing
                        Case Else : SubFolder = "mods\"
                    End Select
                    Dim TargetDir = If(SubFolder Is Nothing, DataPackDir & "\", Path.Combine(TargetInstance.PathIndie, SubFolder))
                    DirectoryUtils.Create(TargetDir)
                    Dim RawName = Path.GetFileName(If(Entry.Ver.FileName, ""))
                    If String.IsNullOrWhiteSpace(RawName) Then
                        RawName = If(String.IsNullOrWhiteSpace(Entry.Proj.Slug), Entry.Proj.Id, Entry.Proj.Slug) & If(Entry.ResType = ResourceTypes.Mod, ".jar", ".zip")
                    End If
                    Dim DestPath = Path.Combine(TargetDir, RawName)
                    If Not SeenDestPaths.Add(DestPath) OrElse File.Exists(DestPath) Then Continue For
                    Dim Nf = Entry.Ver.ToNetFile(DestPath, ResourceVersion.DownloadReason.Standalone, TargetMcVer, TargetLoader)
                    NetFiles.Add(Nf)
                    RecordTargets.Add((Entry.Proj, Entry.Ver, Entry.ResType, DestPath))
                Next

                If Not NetFiles.Any() Then
                    RunInUi(
                    Sub()
                        If Not FailedItems.Any() AndAlso Not ExternalItems.Any() Then Clear()
                        OnCompleted?.Invoke(True, "目标实例中已包含所选全部文件，无需重复下载！")
                    End Sub)
                    Return
                End If

                If FailedItems.Any() OrElse ExternalItems.Any() Then
                    Dim WarnText As New StringBuilder()
                    WarnText.AppendLine($"即将为实例「{TargetInstance.Name}」（{TargetMcVer}）批量下载 {NetFiles.Count} 个文件（含自动补全前置）。")
                    If FailedItems.Any() Then
                        WarnText.AppendLine().AppendLine("以下项目暂不兼容并已跳过：")
                        For Each F In FailedItems.Take(8)
                            WarnText.AppendLine("• " & F)
                        Next
                    End If
                    If ExternalItems.Any() Then
                        WarnText.AppendLine().AppendLine("以下项目仅支持外链手动下载：")
                        For Each E In ExternalItems.Take(5)
                            WarnText.AppendLine("• " & E)
                        Next
                    End If
                    Dim Ok As Boolean = False
                    RunInUiWait(Sub() Ok = MyMsgBox(WarnText.ToString(), "批量下载确认", "开始下载", "取消") = 1)
                    If Not Ok Then
                        RunInUi(Sub() OnCompleted?.Invoke(False, "已取消批量下载。"))
                        Return
                    End If
                End If

                RunInUi(
                Sub()
                    Dim BatchLoader As New LoaderCombo(Of Integer)($"批量安装到 {TargetInstance.Name}（{NetFiles.Count} 个文件）", {
                        New LoaderDownload("批量下载队列文件", NetFiles) With {.ProgressWeight = Math.Max(1, NetFiles.Count * 2), .Block = True}
                    })
                    BatchLoader.OnStateChanged =
                    Sub(L As LoaderBase)
                        LoaderStateChangedHintOnly(L)
                        If L.State = LoadState.Finished OrElse L.State = LoadState.Failed Then
                            Dim Ok = (L.State = LoadState.Finished)
                            Dim Err = If(Not Ok AndAlso L.Error IsNot Nothing, L.Error.Message, "")
                            For Each R In RecordTargets
                                DownloadHistoryCore.RecordDownload(R.Proj.TranslatedName, R.Ver.FileName, R.Proj.Id,
                                    R.Proj.Platform, R.ResType, R.Ver.Id, R.Ver.Display, R.Ver.DownloadUrls, R.TargetPath, Ok, Err)
                            Next
                        End If
                    End Sub
                    BatchLoader.Start(1)
                    LoaderTaskbarAdd(BatchLoader)
                    FrmMain.BtnExtraDownload.ShowRefresh()
                    FrmMain.BtnExtraDownload.Ribble()
                    Clear()
                    OnCompleted?.Invoke(True, $"已启动 {NetFiles.Count} 个文件的批量安装任务！")
                End Sub)
            Catch ex As Exception
                Logger.Error(ex, "批量队列安装失败")
                RunInUi(Sub() OnCompleted?.Invoke(False, $"批量安装出错：{ex.Message}"))
            End Try
        End Sub, "Cart Batch Deploy")
    End Sub

End Module
