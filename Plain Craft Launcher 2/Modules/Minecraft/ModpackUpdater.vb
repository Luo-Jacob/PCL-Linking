Imports System.IO
Imports System.IO.Compression
Imports System.Text
Imports Newtonsoft.Json.Linq

''' <summary>
''' 已安装整合包的元数据记录、新版检测与增量对比更新模块（自动保留玩家存档、光影与自装 Mod）。
''' </summary>
Public Module ModpackUpdater

    Public Class ModpackMeta
        Public Property Platform As Integer = CInt(ResourcePlatforms.Modrinth)
        Public Property ProjectId As String = ""
        Public Property ProjectName As String = ""
        Public Property VersionId As String = ""
        Public Property VersionDisplay As String = ""
        Public Property GameVersion As String = ""
        Public Property ManagedFiles As New List(Of String) '相对于 PathIndie 的路径（如 mods/foo.jar）
        Public Property UpdatedUtc As Long = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
    End Class

    Public Class ModpackDiffResult
        Public Property Added As New List(Of (RelPath As String, Urls As List(Of String), Sha1 As String))
        Public Property Updated As New List(Of (RelPath As String, Urls As List(Of String), Sha1 As String))
        Public Property Removed As New List(Of String)
        Public Property PreservedLocalMods As New List(Of String)
        Public Property UnchangedCount As Integer = 0
        Public Property TargetMcVersion As String = ""
    End Class

    Public Function GetMetaPath(Instance As McInstance) As String
        Return Path.Combine(Instance.PathVersion, "PCL Linking", "modpack_meta.json")
    End Function

    Public Sub SaveModpackMeta(VersionFolder As String, Platform As ResourcePlatforms, ProjectId As String,
                               ProjectName As String, VersionId As String, VersionDisplay As String,
                               GameVersion As String, ArchiveFilePath As String)
        Try
            If String.IsNullOrWhiteSpace(VersionFolder) OrElse String.IsNullOrWhiteSpace(ProjectId) Then Return
            Dim Managed = ExtractManagedFilesFromArchive(ArchiveFilePath)
            Dim MetaObj As New JObject From {
                {"Platform", CInt(Platform)},
                {"ProjectId", ProjectId},
                {"ProjectName", If(ProjectName, "")},
                {"VersionId", If(VersionId, "")},
                {"VersionDisplay", If(VersionDisplay, "")},
                {"GameVersion", If(GameVersion, "")},
                {"ManagedFiles", New JArray(Managed)},
                {"UpdatedUtc", DateTimeOffset.UtcNow.ToUnixTimeSeconds()}
            }
            Dim PclDir = Path.Combine(VersionFolder, "PCL Linking")
            Directory.CreateDirectory(PclDir)
            File.WriteAllText(Path.Combine(PclDir, "modpack_meta.json"), MetaObj.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
        Catch ex As Exception
            Logger.Warn(ex, "保存整合包升级元数据失败")
        End Try
    End Sub

    Public Sub AppendManagedFiles(VersionFolder As String, ExtraFiles As IEnumerable(Of String))
        Try
            If String.IsNullOrWhiteSpace(VersionFolder) OrElse ExtraFiles Is Nothing Then Return
            Dim P = Path.Combine(VersionFolder, "PCL Linking", "modpack_meta.json")
            If Not File.Exists(P) Then Return
            Dim Obj = JObject.Parse(File.ReadAllText(P, Encoding.UTF8))
            Dim List As New List(Of String)
            Dim Arr = TryCast(Obj("ManagedFiles"), JArray)
            If Arr IsNot Nothing Then
                For Each T In Arr
                    Dim S = If(T?.ToString(), "").Replace("\"c, "/"c).TrimStart("/"c)
                    If Not String.IsNullOrWhiteSpace(S) Then List.Add(S)
                Next
            End If
            For Each F In ExtraFiles
                Dim S = If(F, "").Replace("\"c, "/"c).TrimStart("/"c)
                If Not String.IsNullOrWhiteSpace(S) Then List.Add(S)
            Next
            Obj("ManagedFiles") = New JArray(List.Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            File.WriteAllText(P, Obj.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
        Catch ex As Exception
            Logger.Warn(ex, "补充整合包受管文件清单失败")
        End Try
    End Sub

    Public Function LoadModpackMeta(Instance As McInstance) As ModpackMeta
        If Instance Is Nothing Then Return Nothing
        Try
            Dim P = GetMetaPath(Instance)
            If Not File.Exists(P) Then Return Nothing
            Dim Obj = JObject.Parse(File.ReadAllText(P, Encoding.UTF8))
            Dim Meta As New ModpackMeta With {
                .Platform = If(Obj("Platform") IsNot Nothing, Obj("Platform").ToObject(Of Integer)(), CInt(ResourcePlatforms.Modrinth)),
                .ProjectId = If(Obj("ProjectId")?.ToString(), ""),
                .ProjectName = If(Obj("ProjectName")?.ToString(), ""),
                .VersionId = If(Obj("VersionId")?.ToString(), ""),
                .VersionDisplay = If(Obj("VersionDisplay")?.ToString(), ""),
                .GameVersion = If(Obj("GameVersion")?.ToString(), ""),
                .UpdatedUtc = If(Obj("UpdatedUtc") IsNot Nothing, Obj("UpdatedUtc").ToObject(Of Long)(), 0L)
            }
            Dim Arr = TryCast(Obj("ManagedFiles"), JArray)
            If Arr IsNot Nothing Then
                For Each Tok In Arr
                    Dim S = Tok.ToString().Replace("\"c, "/"c).TrimStart("/"c)
                    If Not String.IsNullOrWhiteSpace(S) Then Meta.ManagedFiles.Add(S)
                Next
            End If
            If String.IsNullOrWhiteSpace(Meta.ProjectId) Then Return Nothing
            Return Meta
        Catch ex As Exception
            Logger.Warn(ex, $"读取整合包元数据失败：{Instance?.Name}")
            Return Nothing
        End Try
    End Function

    Public Function ListUpdatableModpackInstances() As List(Of (Instance As McInstance, Meta As ModpackMeta))
        Dim Res As New List(Of (McInstance, ModpackMeta))
        Try
            For Each GroupList In McInstanceList.Values
                For Each Inst In GroupList
                    Dim M = LoadModpackMeta(Inst)
                    If M IsNot Nothing Then Res.Add((Inst, M))
                Next
            Next
        Catch ex As Exception
            Logger.Warn(ex, "扫描可更新整合包实例失败")
        End Try
        Return Res
    End Function

    Private Function ExtractManagedFilesFromArchive(ArchivePath As String) As List(Of String)
        Dim Files As New List(Of String)
        If String.IsNullOrWhiteSpace(ArchivePath) OrElse Not File.Exists(ArchivePath) Then Return Files
        Try
            Using Zip = ZipFile.OpenRead(ArchivePath)
                Dim MrEntry = Zip.Entries.FirstOrDefault(Function(e) e.FullName.EndsWith("modrinth.index.json", StringComparison.OrdinalIgnoreCase))
                If MrEntry IsNot Nothing Then
                    Dim Json = JObject.Parse(MrEntry.Open().ReadString(Encoding.UTF8))
                    For Each FObj In If(TryCast(Json("files"), JArray), New JArray())
                        Dim Rel = If(FObj("path")?.ToString(), "").Replace("\"c, "/"c).TrimStart("/"c)
                        If Not String.IsNullOrWhiteSpace(Rel) Then Files.Add(Rel)
                    Next
                End If
                For Each Entry In Zip.Entries
                    If String.IsNullOrEmpty(Entry.Name) Then Continue For
                    Dim Fn = Entry.FullName.Replace("\"c, "/"c).TrimStart("/"c)
                    If Fn.StartsWith("overrides/", StringComparison.OrdinalIgnoreCase) Then
                        Files.Add(Fn.Substring("overrides/".Length))
                    ElseIf Fn.StartsWith("client-overrides/", StringComparison.OrdinalIgnoreCase) Then
                        Files.Add(Fn.Substring("client-overrides/".Length))
                    End If
                Next
            End Using
        Catch ex As Exception
            Logger.Warn(ex, "解析整合包文件清单失败")
        End Try
        Return Files.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Private Function ComputeFileSha1(FilePath As String) As String
        Using Sha1 = Security.Cryptography.SHA1.Create(), Fs = New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Return BitConverter.ToString(Sha1.ComputeHash(Fs)).Replace("-", "").ToLowerInvariant()
        End Using
    End Function

    Public Function CheckModpackUpdate(Meta As ModpackMeta) As ResourceVersion
        If Meta Is Nothing Then Return Nothing
        Dim Plat = CType(Meta.Platform, ResourcePlatforms)
        ResourceVersion.ProjectFilesCache.TryRemove(Meta.ProjectId, Nothing)
        Dim AllVers = ResourceVersion.FromProjectId(Meta.ProjectId, Plat, LoadDependencies:=False)
        Dim Latest = AllVers.Where(Function(v) v.DownloadAvailable AndAlso v.ReleaseType = ResourceVersion.ReleaseTypes.Release).
            OrderByDescending(Function(v) v.ReleaseDate).FirstOrDefault()
        If Latest Is Nothing Then
            Latest = AllVers.Where(Function(v) v.DownloadAvailable).OrderByDescending(Function(v) v.ReleaseDate).FirstOrDefault()
        End If
        If Latest IsNot Nothing AndAlso Not String.Equals(Latest.Id, Meta.VersionId, StringComparison.OrdinalIgnoreCase) Then
            Return Latest
        End If
        Return Nothing
    End Function

    ''' <summary>
    ''' 下载新版整合包清单并计算与当前实例的增量差异，确认后应用更新并保留本地存档与自装 Mod。
    ''' </summary>
    Public Sub ComputeAndApplyIncrementalUpdate(Instance As McInstance, Meta As ModpackMeta, TargetVersion As ResourceVersion,
                                                Optional OnStatus As Action(Of String) = Nothing,
                                                Optional OnFinished As Action(Of Boolean, String) = Nothing)
        If Instance Is Nothing OrElse Meta Is Nothing OrElse TargetVersion Is Nothing Then Return
        RunInNewThread(
        Sub()
            Dim TempArchive = Path.Combine(PathTemp, "Cache", $"PackUpd_{GetUuid()}{If(Not String.IsNullOrWhiteSpace(TargetVersion.FileName), Path.GetExtension(TargetVersion.FileName), ".mrpack")}")
            Dim ExtractStage = Path.Combine(PathTemp, "Cache", $"PackStage_{GetUuid()}")
            Dim KeepExtractStageForAsync As Boolean = False
            Try
                Directory.CreateDirectory(Path.GetDirectoryName(TempArchive))
                OnStatus?.Invoke($"正在下载新版整合包文件（{TargetVersion.Display}）…")
                Dim DlOnly As New LoaderDownload("下载新版整合包", {
                    TargetVersion.ToNetFile(TempArchive, ResourceVersion.DownloadReason.Update)
                })
                DlOnly.WaitForExit()
                If DlOnly.State <> LoadState.Finished OrElse Not File.Exists(TempArchive) Then
                    Throw New Exception(If(DlOnly.Error?.Message, "下载新版整合包失败"))
                End If

                OnStatus?.Invoke("正在解析新版文件差异（保留本地自装 Mod 与存档）…")
                Dim Diff As New ModpackDiffResult()
                Dim NewRemoteFiles As New Dictionary(Of String, (Urls As List(Of String), Sha1 As String))(StringComparer.OrdinalIgnoreCase)
                Dim OverrideRelFiles As New List(Of String)

                Using Zip = ZipFile.OpenRead(TempArchive)
                    Dim MrEntry = Zip.Entries.FirstOrDefault(Function(e) e.FullName.EndsWith("modrinth.index.json", StringComparison.OrdinalIgnoreCase))
                    If MrEntry IsNot Nothing Then
                        Dim Json = JObject.Parse(MrEntry.Open().ReadString(Encoding.UTF8))
                        Diff.TargetMcVersion = If(Json("dependencies")?("minecraft")?.ToString(), Meta.GameVersion)
                        For Each FObj In If(TryCast(Json("files"), JArray), New JArray())
                            Dim EnvClient = FObj("env")?("client")?.ToString()
                            If EnvClient = "unsupported" Then Continue For
                            Dim Rel = If(FObj("path")?.ToString(), "").Replace("\"c, "/"c).TrimStart("/"c)
                            If Not SecurityGuard.IsSafeRelativePath(Rel) Then Continue For
                            Dim OfficialUrls = FObj("downloads").SelectMany(Function(t) ResourceVersion.ParseCurseForgeDownloadUrls(t.ToString())).ToList()
                            Dim MirrorUrls = OfficialUrls.Select(Function(u) DlSourceModGet(u)).ToList()
                            Dim Urls = DlOrderModFileUrls(OfficialUrls, MirrorUrls)
                            Dim Sha1 = If(FObj("hashes")?("sha1")?.ToString(), "").ToLowerInvariant()
                            NewRemoteFiles(Rel) = (Urls, Sha1)
                        Next
                    Else
                        Dim CfEntry = Zip.Entries.FirstOrDefault(Function(e) e.FullName.EndsWith("manifest.json", StringComparison.OrdinalIgnoreCase))
                        If CfEntry Is Nothing Then Throw New Exception("暂仅支持 Modrinth (.mrpack) 与标准 CurseForge 整合包的增量更新！")
                        Dim Manifest = JObject.Parse(CfEntry.Open().ReadString(Encoding.UTF8))
                        Diff.TargetMcVersion = If(Manifest("minecraft")?("version")?.ToString(), Meta.GameVersion)
                        Dim FilePairs As New List(Of (ProjectId As Integer, FileId As Integer))
                        For Each FObj In If(TryCast(Manifest("files"), JArray), New JArray())
                            If FObj("required") IsNot Nothing AndAlso Not FObj("required").ToObject(Of Boolean)() Then Continue For
                            FilePairs.Add((FObj("projectID").ToObject(Of Integer)(), FObj("fileID").ToObject(Of Integer)()))
                        Next
                        If FilePairs.Any() Then
                            Dim FileIds = FilePairs.Select(Function(p) p.FileId).Distinct().ToList()
                            For Offset As Integer = 0 To FileIds.Count - 1 Step 80
                                Dim Batch = FileIds.Skip(Offset).Take(80).ToList()
                                Dim Resp = TryCast(DlModRequest("https://api.curseforge.com/v1/mods/files", Net.Http.HttpMethod.Post,
                                    $"{{""fileIds"": [{String.Join(",", Batch)}]}}", "application/json")?("data"), JArray)
                                If Resp Is Nothing Then Continue For
                                For Each FJson As JObject In Resp
                                    Dim Rv = ResourceVersion.FromPlatformJson(FJson, ResourceTypes.Mod)
                                    If Not Rv.DownloadAvailable Then Continue For
                                    Dim Rel = $"mods/{Path.GetFileName(Rv.FileName)}"
                                    NewRemoteFiles(Rel) = (Rv.DownloadUrls, If(Rv.Hash, ""))
                                Next
                            Next
                        End If
                    End If

                    '安全解压 overrides 到暂存目录，记录将被更新的相对路径
                    ZipSafetyCore.ExtractZipFileSafely(TempArchive, ExtractStage, 30000, 1024L * 1024 * 1024,
                        {"overrides", "client-overrides"})
                    For Each SubName In {"overrides", "client-overrides"}
                        Dim SubPath = Path.Combine(ExtractStage, SubName)
                        If Directory.Exists(SubPath) Then
                            For Each FullF In Directory.GetFiles(SubPath, "*", SearchOption.AllDirectories)
                                Dim Rel = FullF.Substring(SubPath.Length).TrimStart("\"c, "/"c).Replace("\"c, "/"c)
                                If SecurityGuard.IsSafeRelativePath(Rel) Then OverrideRelFiles.Add(Rel)
                            Next
                        End If
                    Next
                End Using

                Dim OldSet As New HashSet(Of String)(Meta.ManagedFiles, StringComparer.OrdinalIgnoreCase)
                Dim NewKeys As New HashSet(Of String)(NewRemoteFiles.Keys, StringComparer.OrdinalIgnoreCase)
                Dim IndieDir = Instance.PathIndie

                For Each Kv In NewRemoteFiles
                    Dim FullTarget = Path.Combine(IndieDir, Kv.Key.Replace("/"c, "\"c))
                    If OldSet.Contains(Kv.Key) AndAlso File.Exists(FullTarget) Then
                        Dim LocalSha1 = If(Not String.IsNullOrEmpty(Kv.Value.Sha1), ComputeFileSha1(FullTarget), "")
                        If Not String.IsNullOrEmpty(Kv.Value.Sha1) AndAlso LocalSha1 = Kv.Value.Sha1 Then
                            Diff.UnchangedCount += 1
                        Else
                            Diff.Updated.Add((Kv.Key, Kv.Value.Urls, Kv.Value.Sha1))
                        End If
                    ElseIf File.Exists(FullTarget) Then
                        Dim LocalSha1 = If(Not String.IsNullOrEmpty(Kv.Value.Sha1), ComputeFileSha1(FullTarget), "")
                        If Not String.IsNullOrEmpty(Kv.Value.Sha1) AndAlso LocalSha1 = Kv.Value.Sha1 Then
                            Diff.UnchangedCount += 1
                        Else
                            Diff.Added.Add((Kv.Key, Kv.Value.Urls, Kv.Value.Sha1))
                        End If
                    Else
                        Diff.Added.Add((Kv.Key, Kv.Value.Urls, Kv.Value.Sha1))
                    End If
                Next

                For Each OldRel In Meta.ManagedFiles
                    If Not OldRel.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) Then Continue For
                    If Not NewKeys.Contains(OldRel) AndAlso Not OverrideRelFiles.Contains(OldRel, StringComparer.OrdinalIgnoreCase) Then
                        Dim OldFull = Path.Combine(IndieDir, OldRel.Replace("/"c, "\"c))
                        If File.Exists(OldFull) Then Diff.Removed.Add(OldRel)
                    End If
                Next

                '统计玩家自装 Mod（存在于本地 mods\ 但不在 OldSet 里的文件）
                Dim LocalModsDir = Path.Combine(IndieDir, "mods")
                If Directory.Exists(LocalModsDir) Then
                    For Each F In Directory.GetFiles(LocalModsDir)
                        Dim Rel = "mods/" & Path.GetFileName(F)
                        If Not OldSet.Contains(Rel) AndAlso Not NewKeys.Contains(Rel) Then
                            Diff.PreservedLocalMods.Add(Path.GetFileName(F))
                        End If
                    Next
                End If

                '向用户展示对比差异
                Dim Summary As New StringBuilder()
                Summary.AppendLine($"整合包「{Meta.ProjectName}」增量更新对比：{Meta.VersionDisplay} → {TargetVersion.Display}")
                Summary.AppendLine()
                Summary.AppendLine($"• 新增文件：{Diff.Added.Count} 项")
                Summary.AppendLine($"• 变更/升级：{Diff.Updated.Count} 项")
                Summary.AppendLine($"• 将移除旧版：{Diff.Removed.Count} 项")
                Summary.AppendLine($"• 无需变动：{Diff.UnchangedCount} 项")
                Summary.AppendLine($"• 自动保留玩家自装 Mod：{Diff.PreservedLocalMods.Count} 个（及所有 saves 存档/光影/资源包）")
                If Not String.IsNullOrWhiteSpace(Meta.GameVersion) AndAlso Not String.IsNullOrWhiteSpace(Diff.TargetMcVersion) AndAlso
                   Not Meta.GameVersion.Equals(Diff.TargetMcVersion, StringComparison.OrdinalIgnoreCase) Then
                    Summary.AppendLine().AppendLine($"注意：新版 MC 版本为 {Diff.TargetMcVersion}（当前 {Meta.GameVersion}），若加载器核心大版本升级，更新后建议检查加载器版本。")
                End If

                Dim Confirm As Boolean = False
                RunInUiWait(Sub() Confirm = MyMsgBox(Summary.ToString(), "确认执行增量更新", "应用增量更新", "取消") = 1)
                If Not Confirm Then
                    RunInUi(Sub() OnFinished?.Invoke(False, "已取消增量更新。"))
                    Return
                End If

                '1. 先将新增与升级文件下载到同卷暂存目录，避免下载失败或取消时损坏已装旧 Mod
                Dim StageDlDir = Path.Combine(IndieDir, $".pcllk_mpdl_{Guid.NewGuid().ToString("N").Substring(0, 8)}")
                Dim ToDownload = Diff.Added.Concat(Diff.Updated).ToList()
                Dim NetFiles As New List(Of NetFile)
                Dim StagedPairs As New List(Of Tuple(Of String, String))()
                Dim RootFull = Path.GetFullPath(IndieDir)
                For Each DItem In ToDownload
                    Dim RelWin = DItem.RelPath.Replace("/"c, "\"c)
                    Dim DestFull = Path.GetFullPath(Path.Combine(IndieDir, RelWin))
                    If Not DestFull.StartsWith(RootFull, StringComparison.OrdinalIgnoreCase) Then Continue For
                    Dim StageFile = Path.GetFullPath(Path.Combine(StageDlDir, RelWin))
                    Directory.CreateDirectory(Path.GetDirectoryName(StageFile))
                    Dim Checker As New FileChecker With {.Hash = If(String.IsNullOrEmpty(DItem.Sha1), Nothing, DItem.Sha1)}
                    If Checker.Hash Is Nothing Then Checker.MinSize = 256
                    NetFiles.Add(New NetFile(DItem.Urls, StageFile, Checker, SimulateBrowserHeaders:=True))
                    StagedPairs.Add(Tuple.Create(StageFile, DestFull))
                Next

                Dim ApplyAllChangesAndSaveMeta =
                Sub()
                    '事务式应用：先备份将要删除或覆盖的旧文件，若任一步失败则自动回滚
                    Dim RollbackDir = Path.Combine(IndieDir, $".pcllk_mpbak_{Guid.NewGuid().ToString("N").Substring(0, 8)}")
                    Dim BackedUp As New List(Of Tuple(Of String, String))()
                    Dim Created As New List(Of String)()
                    Dim RollbackFailed As Integer = 0
                    Dim BackupExisting =
                    Sub(TargetPath As String, RelKey As String)
                        If File.Exists(TargetPath) Then
                            Dim BakPath = Path.Combine(RollbackDir, RelKey.Replace("/"c, "\"c))
                            Directory.CreateDirectory(Path.GetDirectoryName(BakPath))
                            If Not File.Exists(BakPath) Then File.Copy(TargetPath, BakPath, True)
                            BackedUp.Add(Tuple.Create(TargetPath, BakPath))
                        Else
                            Created.Add(TargetPath)
                        End If
                    End Sub

                    Try
                        '1. 清理已移除或将被覆盖的旧 Mod
                        For Each RemRel In Diff.Removed.Concat(Diff.Updated.Select(Function(u) u.RelPath))
                            Dim TargetP = Path.Combine(IndieDir, RemRel.Replace("/"c, "\"c))
                            If File.Exists(TargetP) Then
                                BackupExisting(TargetP, RemRel)
                                File.Delete(TargetP)
                            End If
                        Next
                        '2. 移入已下载的新文件
                        For Each Pair In StagedPairs
                            If File.Exists(Pair.Item1) Then
                                Directory.CreateDirectory(Path.GetDirectoryName(Pair.Item2))
                                Dim RelKey = Path.GetFullPath(Pair.Item2).Substring(Path.GetFullPath(IndieDir).TrimEnd("\"c).Length).TrimStart("\"c)
                                BackupExisting(Pair.Item2, RelKey)
                                If File.Exists(Pair.Item2) Then File.Delete(Pair.Item2)
                                File.Move(Pair.Item1, Pair.Item2)
                            End If
                        Next
                        '3. 覆盖 overrides / client-overrides（严格跳过受保护目录）
                        Dim ProtectedTop = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {"saves", "shaderpacks", "resourcepacks", "screenshots"}
                        For Each SubName In {"overrides", "client-overrides"}
                            Dim SubPath = Path.Combine(ExtractStage, SubName)
                            If Not Directory.Exists(SubPath) Then Continue For
                            For Each SrcFile In Directory.GetFiles(SubPath, "*", SearchOption.AllDirectories)
                                Dim Rel = SrcFile.Substring(SubPath.Length).TrimStart("\"c, "/"c).Replace("/"c, "\"c)
                                If String.IsNullOrWhiteSpace(Rel) Then Continue For
                                Dim Top = Rel.BeforeFirst("\")
                                If ProtectedTop.Contains(Top) OrElse Rel.Equals("options.txt", StringComparison.OrdinalIgnoreCase) Then Continue For
                                Dim DestFull = Path.GetFullPath(Path.Combine(IndieDir, Rel))
                                If Not DestFull.StartsWith(RootFull, StringComparison.OrdinalIgnoreCase) Then Continue For
                                Directory.CreateDirectory(Path.GetDirectoryName(DestFull))
                                BackupExisting(DestFull, Rel)
                                File.Copy(SrcFile, DestFull, True)
                            Next
                        Next

                        Dim NewManaged = NewRemoteFiles.Keys.Concat(OverrideRelFiles).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                        Dim MetaObj As New JObject From {
                            {"Platform", Meta.Platform},
                            {"ProjectId", Meta.ProjectId},
                            {"ProjectName", Meta.ProjectName},
                            {"VersionId", TargetVersion.Id},
                            {"VersionDisplay", TargetVersion.Display},
                            {"GameVersion", If(Diff.TargetMcVersion, Meta.GameVersion)},
                            {"ManagedFiles", New JArray(NewManaged)},
                            {"UpdatedUtc", DateTimeOffset.UtcNow.ToUnixTimeSeconds()}
                        }
                        Dim MetaPath = GetMetaPath(Instance)
                        Directory.CreateDirectory(Path.GetDirectoryName(MetaPath))
                        File.WriteAllText(MetaPath, MetaObj.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
                        DownloadHistoryCore.RecordDownload(Meta.ProjectName, TargetVersion.FileName, Meta.ProjectId,
                            CType(Meta.Platform, ResourcePlatforms), ResourceTypes.ModPack, TargetVersion.Id, TargetVersion.Display,
                            TargetVersion.DownloadUrls, Instance.PathIndie, True)

                        Try
                            If Directory.Exists(RollbackDir) Then Directory.Delete(RollbackDir, True)
                        Catch
                        End Try
                    Catch exApply As Exception
                        For Each Cr In Created
                            Try
                                If File.Exists(Cr) Then File.Delete(Cr)
                            Catch
                                RollbackFailed += 1
                            End Try
                        Next
                        For Each Pair In BackedUp
                            Try
                                If File.Exists(Pair.Item2) Then
                                    Directory.CreateDirectory(Path.GetDirectoryName(Pair.Item1))
                                    File.Copy(Pair.Item2, Pair.Item1, True)
                                End If
                            Catch
                                RollbackFailed += 1
                            End Try
                        Next
                        If RollbackFailed = 0 Then
                            Try
                                If Directory.Exists(RollbackDir) Then Directory.Delete(RollbackDir, True)
                            Catch
                            End Try
                            Throw New IOException($"应用更新失败（已完整回滚原文件）：{exApply.Message}", exApply)
                        Else
                            Throw New IOException($"应用更新失败，且有 {RollbackFailed} 个文件回滚失败，备份已保留在 {RollbackDir}：{exApply.Message}", exApply)
                        End If
                    Finally
                        Try
                            If Directory.Exists(StageDlDir) Then Directory.Delete(StageDlDir, True)
                        Catch
                        End Try
                        Try
                            If Directory.Exists(ExtractStage) Then Directory.Delete(ExtractStage, True)
                        Catch
                        End Try
                        Try
                            If File.Exists(TempArchive) Then File.Delete(TempArchive)
                        Catch
                        End Try
                    End Try
                End Sub

                If NetFiles.Any() Then
                    KeepExtractStageForAsync = True
                    RunInUi(
                    Sub()
                        Dim UpdLoader As New LoaderCombo(Of Integer)($"增量更新整合包：{Instance.Name}", {
                            New LoaderDownload("下载新增与变更文件", NetFiles) With {.ProgressWeight = Math.Max(2, NetFiles.Count * 1.5), .Block = True},
                            New LoaderTask(Of Integer, Integer)("应用变更并更新版本标记", Sub() ApplyAllChangesAndSaveMeta()) With {.ProgressWeight = 0.5}
                        })
                        UpdLoader.OnStateChanged =
                        Sub(L As LoaderBase)
                            LoaderStateChangedHintOnly(L)
                            If L.State = LoadState.Finished Then
                                OnFinished?.Invoke(True, $"整合包「{Instance.Name}」已成功增量更新到 {TargetVersion.Display}！")
                            ElseIf L.State = LoadState.Failed OrElse L.State = LoadState.Canceled Then
                                Try
                                    If Directory.Exists(StageDlDir) Then Directory.Delete(StageDlDir, True)
                                Catch
                                End Try
                                Try
                                    If Directory.Exists(ExtractStage) Then Directory.Delete(ExtractStage, True)
                                Catch
                                End Try
                                Try
                                    If File.Exists(TempArchive) Then File.Delete(TempArchive)
                                Catch
                                End Try
                                OnFinished?.Invoke(False, If(L.State = LoadState.Canceled, "已取消增量更新，原 Mod 未受影响。", $"增量更新失败：{L.Error?.Message}"))
                            End If
                        End Sub
                        UpdLoader.Start(1)
                        LoaderTaskbarAdd(UpdLoader)
                        FrmMain.BtnExtraDownload.ShowRefresh()
                        FrmMain.BtnExtraDownload.Ribble()
                    End Sub)
                Else
                    ApplyAllChangesAndSaveMeta()
                    RunInUi(Sub() OnFinished?.Invoke(True, $"整合包「{Instance.Name}」已更新到 {TargetVersion.Display}！"))
                End If
            Catch ex As Exception
                Logger.Error(ex, "整合包增量更新失败")
                RunInUi(Sub() OnFinished?.Invoke(False, $"增量更新失败：{ex.Message}"))
            Finally
                If Not KeepExtractStageForAsync Then
                    Try
                        If File.Exists(TempArchive) Then File.Delete(TempArchive)
                        If Directory.Exists(ExtractStage) Then Directory.Delete(ExtractStage, True)
                    Catch
                    End Try
                End If
            End Try
        End Sub, "Modpack Incremental Update")
    End Sub

End Module
