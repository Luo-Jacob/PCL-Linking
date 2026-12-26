Imports System.Collections.Concurrent
Imports System.Diagnostics
Imports System.IO
Imports System.Net.Http
Imports System.Text
Imports Newtonsoft.Json.Linq

''' <summary>
''' 下载历史记录（支持一键关闭记录）、失败重试、跨实例重装与多源测速择优模块。
''' </summary>
Public Module DownloadHistoryCore

    Public Class DownloadHistoryEntry
        Public Property Id As String = Guid.NewGuid().ToString("N").Substring(0, 12)
        Public Property TimestampUtc As Long = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        Public Property Title As String = ""
        Public Property FileName As String = ""
        Public Property ProjectId As String = ""
        Public Property Platform As Integer = CInt(ResourcePlatforms.Modrinth)
        Public Property ResourceType As Integer = CInt(ResourceTypes.Mod)
        Public Property VersionId As String = ""
        Public Property VersionDisplay As String = ""
        Public Property DownloadUrls As New List(Of String)
        Public Property TargetPath As String = ""
        ''' <summary>success / failed</summary>
        Public Property Status As String = "success"
        Public Property ErrorMessage As String = ""

        Public ReadOnly Property TimeText As String
            Get
                Try
                    Return DateTimeOffset.FromUnixTimeSeconds(TimestampUtc).ToLocalTime().ToString("MM-dd HH:mm")
                Catch
                    Return ""
                End Try
            End Get
        End Property
    End Class

    Public Class SourceSpeedResult
        Public Property Key As String = ""
        Public Property Category As String = "" 'game / mod
        Public Property DisplayName As String = ""
        Public Property TestUrl As String = ""
        Public Property IsReachable As Boolean = False
        Public Property LatencyMs As Long = -1
        Public Property ThroughputKbps As Double = 0
        Public Property StatusText As String = ""
    End Class

    Private ReadOnly HistoryLock As New Object()
    Public Event HistoryChanged()

    Public ReadOnly Property HistoryFilePath As String
        Get
            Return GetPortableDataPath("DownloadHistory.json")
        End Get
    End Property

    Public Function IsHistoryEnabled() As Boolean
        Try
            Return Settings.Get(Of Boolean)("ToolDownloadRecordHistory")
        Catch
            Return True
        End Try
    End Function

    Public Function LoadHistory() As List(Of DownloadHistoryEntry)
        SyncLock HistoryLock
            Try
                If Not File.Exists(HistoryFilePath) Then Return New List(Of DownloadHistoryEntry)
                Dim Raw = File.ReadAllText(HistoryFilePath, Encoding.UTF8)
                If String.IsNullOrWhiteSpace(Raw) Then Return New List(Of DownloadHistoryEntry)
                Dim Arr = JArray.Parse(Raw)
                Dim ListRes As New List(Of DownloadHistoryEntry)
                For Each Tok As JObject In Arr.OfType(Of JObject)()
                    Dim Entry As New DownloadHistoryEntry With {
                        .Id = If(Tok("Id")?.ToString(), Guid.NewGuid().ToString("N").Substring(0, 12)),
                        .TimestampUtc = If(Tok("TimestampUtc") IsNot Nothing, Tok("TimestampUtc").ToObject(Of Long)(), 0L),
                        .Title = If(Tok("Title")?.ToString(), ""),
                        .FileName = If(Tok("FileName")?.ToString(), ""),
                        .ProjectId = If(Tok("ProjectId")?.ToString(), ""),
                        .Platform = If(Tok("Platform") IsNot Nothing, Tok("Platform").ToObject(Of Integer)(), CInt(ResourcePlatforms.Modrinth)),
                        .ResourceType = If(Tok("ResourceType") IsNot Nothing, Tok("ResourceType").ToObject(Of Integer)(), CInt(ResourceTypes.Mod)),
                        .VersionId = If(Tok("VersionId")?.ToString(), ""),
                        .VersionDisplay = If(Tok("VersionDisplay")?.ToString(), ""),
                        .TargetPath = If(Tok("TargetPath")?.ToString(), ""),
                        .Status = If(Tok("Status")?.ToString(), "success"),
                        .ErrorMessage = If(Tok("ErrorMessage")?.ToString(), "")
                    }
                    Dim UrlsArr = TryCast(Tok("DownloadUrls"), JArray)
                    If UrlsArr IsNot Nothing Then
                        For Each U In UrlsArr
                            Dim Us = U.ToString()
                            If Not String.IsNullOrWhiteSpace(Us) Then Entry.DownloadUrls.Add(Us)
                        Next
                    End If
                    ListRes.Add(Entry)
                Next
                Return ListRes.OrderByDescending(Function(e) e.TimestampUtc).ToList()
            Catch ex As Exception
                Logger.Warn(ex, "读取下载历史失败")
                Return New List(Of DownloadHistoryEntry)
            End Try
        End SyncLock
    End Function

    Private Sub SaveHistoryCore(ListItems As IEnumerable(Of DownloadHistoryEntry))
        SyncLock HistoryLock
            Try
                DirectoryUtils.Create(Paths.BaseThenName)
                Dim Arr As New JArray
                For Each Entry In ListItems.Take(200)
                    Arr.Add(New JObject From {
                        {"Id", Entry.Id},
                        {"TimestampUtc", Entry.TimestampUtc},
                        {"Title", If(Entry.Title, "")},
                        {"FileName", If(Entry.FileName, "")},
                        {"ProjectId", If(Entry.ProjectId, "")},
                        {"Platform", Entry.Platform},
                        {"ResourceType", Entry.ResourceType},
                        {"VersionId", If(Entry.VersionId, "")},
                        {"VersionDisplay", If(Entry.VersionDisplay, "")},
                        {"DownloadUrls", New JArray(If(Entry.DownloadUrls, New List(Of String)))},
                        {"TargetPath", If(Entry.TargetPath, "")},
                        {"Status", If(Entry.Status, "success")},
                        {"ErrorMessage", If(Entry.ErrorMessage, "")}
                    })
                Next
                File.WriteAllText(HistoryFilePath, Arr.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
            Catch ex As Exception
                Logger.Warn(ex, "保存下载历史失败")
            End Try
        End SyncLock
        RaiseEvent HistoryChanged()
    End Sub

    Public Sub RecordDownload(Title As String, FileName As String, ProjectId As String, Platform As ResourcePlatforms,
                              ResType As ResourceTypes, VersionId As String, VersionDisplay As String,
                              DownloadUrls As IEnumerable(Of String), TargetPath As String,
                              IsSuccess As Boolean, Optional ErrorMessage As String = "")
        If Not IsHistoryEnabled() Then Return
        Try
            Dim Entry As New DownloadHistoryEntry With {
                .Title = If(Title, FileName),
                .FileName = If(FileName, ""),
                .ProjectId = If(ProjectId, ""),
                .Platform = CInt(Platform),
                .ResourceType = CInt(ResType),
                .VersionId = If(VersionId, ""),
                .VersionDisplay = If(VersionDisplay, ""),
                .DownloadUrls = If(DownloadUrls, Array.Empty(Of String)()).Where(Function(u) Not String.IsNullOrWhiteSpace(u)).Distinct().Take(6).ToList(),
                .TargetPath = If(TargetPath, ""),
                .Status = If(IsSuccess, "success", "failed"),
                .ErrorMessage = If(ErrorMessage, "")
            }
            SyncLock HistoryLock
                Dim Existing = LoadHistory()
                Existing.Insert(0, Entry)
                SaveHistoryCore(Existing)
            End SyncLock
        Catch ex As Exception
            Logger.Warn(ex, "写入下载历史条目失败")
        End Try
    End Sub

    Public Sub RemoveEntry(EntryId As String)
        If String.IsNullOrWhiteSpace(EntryId) Then Return
        SyncLock HistoryLock
            Dim ListItems = LoadHistory()
            ListItems.RemoveAll(Function(e) e.Id = EntryId)
            SaveHistoryCore(ListItems)
        End SyncLock
    End Sub

    Public Sub ClearHistory()
        SaveHistoryCore(Array.Empty(Of DownloadHistoryEntry)())
    End Sub

    Public Sub HookLoaderForHistory(Loader As LoaderBase, Title As String, FileName As String, ProjectId As String,
                                    Platform As ResourcePlatforms, ResType As ResourceTypes, VersionId As String,
                                    VersionDisplay As String, DownloadUrls As IEnumerable(Of String), TargetPath As String)
        If Loader Is Nothing Then Return
        Dim Recorded As Integer = 0
        Loader.OnStateChanged =
        Sub(L As LoaderBase)
            If (L.State = LoadState.Finished OrElse L.State = LoadState.Failed) AndAlso Interlocked.Exchange(Recorded, 1) = 0 Then
                Dim ErrMsg = If(L.State = LoadState.Failed AndAlso L.Error IsNot Nothing, L.Error.Message, "")
                RecordDownload(Title, FileName, ProjectId, Platform, ResType, VersionId, VersionDisplay,
                               DownloadUrls, TargetPath, L.State = LoadState.Finished, ErrMsg)
            End If
        End Sub
    End Sub

    Public Sub RetryDownload(Entry As DownloadHistoryEntry, Optional OverrideTargetFolder As String = Nothing)
        If Entry Is Nothing Then Return
        Dim DestPath = Entry.TargetPath
        If Not String.IsNullOrWhiteSpace(OverrideTargetFolder) Then
            Dim CleanName = If(String.IsNullOrWhiteSpace(Entry.FileName), Path.GetFileName(Entry.TargetPath), Entry.FileName)
            If String.IsNullOrWhiteSpace(CleanName) Then CleanName = "download.bin"
            DestPath = Path.Combine(OverrideTargetFolder, CleanName)
        End If
        If String.IsNullOrWhiteSpace(DestPath) OrElse Entry.DownloadUrls Is Nothing OrElse Not Entry.DownloadUrls.Any() Then
            If Not String.IsNullOrWhiteSpace(Entry.ProjectId) Then
                Hint("该条记录缺少直链信息，正在打开项目详情页重新选择版本…", HintType.Blue)
                RunInNewThread(
                Sub()
                    Try
                        Dim Proj = ResourceProject.FromProjectId(Entry.ProjectId, CType(Entry.Platform, ResourcePlatforms))
                        RunInUi(Sub() FrmMain.PageChange(New FormMain.PageStackData With {
                            .Page = FormMain.PageType.ResourceDetail,
                            .Additional = {Proj, New List(Of String), Nothing, ModLoaders.None, CType(Entry.ResourceType, ResourceTypes)}
                        }))
                    Catch ex As Exception
                        RunInUi(Sub() Hint($"无法打开项目页：{ex.Message}", HintType.Red))
                    End Try
                End Sub, "History Open Detail")
            Else
                Hint("该历史记录无法直接重下（缺少下载链接与保存路径）。", HintType.Red)
            End If
            Return
        End If

        Try
            Dim ParentDir = Path.GetDirectoryName(DestPath)
            If Not String.IsNullOrWhiteSpace(ParentDir) Then Directory.CreateDirectory(ParentDir)
        Catch ex As Exception
            Hint($"创建目标目录失败：{ex.Message}", HintType.Red)
            Return
        End Try

        Dim NetF As New NetFile(Entry.DownloadUrls, DestPath, New FileChecker With {.MinSize = 512}, SimulateBrowserHeaders:=True)
        Dim DlLoader As New LoaderCombo(Of Integer)($"重新下载：{Entry.Title}", {
            New LoaderDownload("下载文件", {NetF}) With {.ProgressWeight = 6, .Block = True}
        })
        HookLoaderForHistory(DlLoader, Entry.Title, Path.GetFileName(DestPath), Entry.ProjectId,
                             CType(Entry.Platform, ResourcePlatforms), CType(Entry.ResourceType, ResourceTypes),
                             Entry.VersionId, Entry.VersionDisplay, Entry.DownloadUrls, DestPath)
        DlLoader.OnStateChanged =
        Sub(L As LoaderBase)
            LoaderStateChangedHintOnly(L)
        End Sub
        DlLoader.Start(1)
        LoaderTaskbarAdd(DlLoader)
        FrmMain.BtnExtraDownload.ShowRefresh()
        FrmMain.BtnExtraDownload.Ribble()
        Hint($"已开始下载：{Path.GetFileName(DestPath)}", HintType.Blue)
    End Sub

    Public Sub ReinstallToInstance(Entry As DownloadHistoryEntry, Instance As McInstance)
        If Entry Is Nothing OrElse Instance Is Nothing Then Return
        If Not Instance.IsLoaded Then Instance.Load()
        Dim SubDir As String = "mods\"
        Select Case CType(Entry.ResourceType, ResourceTypes)
            Case ResourceTypes.ResourcePack : SubDir = "resourcepacks\"
            Case ResourceTypes.Shader : SubDir = "shaderpacks\"
            Case ResourceTypes.Mod : SubDir = "mods\"
            Case Else
                Hint("该类型资源（整合包/地图/数据包/服务端）暂不支持直接一键装入实例子目录，请点详情重装。", HintType.Blue)
                Return
        End Select
        Dim DestDir = Path.Combine(Instance.PathIndie, SubDir)
        RetryDownload(Entry, DestDir)
    End Sub

    Private _LastAutoSpeedTestTime As Date = Date.MinValue
    Private ReadOnly _AutoSpeedTestLock As New Object()

    ''' <summary>
    ''' 在下载前自动对常用镜像与官方下载源进行快速测速，并切换至最快的可用线路（10 分钟内复用结果）。
    ''' </summary>
    Public Sub EnsureFastestSourceBeforeDownload(Optional ForceRefresh As Boolean = False)
        Try
            SyncLock _AutoSpeedTestLock
                If Not ForceRefresh AndAlso (Date.Now - _LastAutoSpeedTestTime).TotalMinutes < 10 Then Return
                Dim Results = TestAllDownloadSources(TimeoutSeconds:=3)
                Dim Msg = ApplyFastestDownloadSource(Results)
                _LastAutoSpeedTestTime = Date.Now
                Logger.Info($"[预下载自动测速] {Msg}")
            End SyncLock
        Catch ex As Exception
            Logger.Warn(ex, "预下载自动测速失败，继续使用当前线路")
        End Try
    End Sub

    Public Function TestAllDownloadSources(Optional TimeoutSeconds As Integer = 6) As List(Of SourceSpeedResult)
        Dim MirrorHost As String = GetModMirrorHost()
        Dim Probes As New List(Of SourceSpeedResult) From {
            New SourceSpeedResult With {.Key = "bmclapi", .Category = "game", .DisplayName = "BMCLAPI 国内镜像（游戏核心/库）", .TestUrl = "https://bmclapi2.bangbang93.com/mc/game/version_manifest_v2.json"},
            New SourceSpeedResult With {.Key = "mojang", .Category = "game", .DisplayName = "Mojang 官方源（游戏核心/库）", .TestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"},
            New SourceSpeedResult With {.Key = "mcim_modrinth", .Category = "mod", .DisplayName = $"MCIM 镜像 - Modrinth ({MirrorHost})", .TestUrl = $"https://{MirrorHost}/modrinth/v2/project/P7dR8mSH"},
            New SourceSpeedResult With {.Key = "modrinth", .Category = "mod", .DisplayName = "Modrinth 官方源", .TestUrl = "https://api.modrinth.com/v2/project/P7dR8mSH"},
            New SourceSpeedResult With {.Key = "mcim_cf", .Category = "mod", .DisplayName = $"MCIM 镜像 - CurseForge ({MirrorHost})", .TestUrl = $"https://{MirrorHost}/curseforge/v1/mods/238222"},
            New SourceSpeedResult With {.Key = "curseforge", .Category = "mod", .DisplayName = "CurseForge 官方源", .TestUrl = "https://api.curseforge.com/"}
        }

        Dim TurboOn As Boolean = ModNet.IsDownloadTurboEnabled
        Dim Handler = ModNet.BuildConfiguredHandler(UseCookies:=False)
        Using Client As New HttpClient(Handler) With {.Timeout = TimeSpan.FromSeconds(Math.Max(2, TimeoutSeconds))}
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Linking/" & VersionBaseName.Replace(" ", ""))
            Dim Threads As New List(Of Thread)
            For Each Probe In Probes
                Dim LocalProbe = Probe
                Dim T = RunInNewThread(
                Sub()
                    Dim Sw = Stopwatch.StartNew()
                    Try
                        Using Req As New HttpRequestMessage(HttpMethod.Get, LocalProbe.TestUrl)
                            If TurboOn Then Req.Headers.Range = New System.Net.Http.Headers.RangeHeaderValue(0, 262143)
                            Using Resp = Client.SendAsync(Req, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult()
                                Dim HeaderMs As Long = Sw.ElapsedMilliseconds
                                Dim Code = CInt(Resp.StatusCode)
                                If Code >= 200 AndAlso Code < 500 Then
                                    LocalProbe.IsReachable = True
                                    LocalProbe.LatencyMs = HeaderMs
                                    If TurboOn AndAlso Code < 400 Then
                                        Dim BytesRead As Long = 0
                                        Dim Buf(16383) As Byte
                                        Using Rs = Resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
                                            While BytesRead < 262144
                                                Dim N = Rs.Read(Buf, 0, Math.Min(Buf.Length, CInt(262144 - BytesRead)))
                                                If N <= 0 Then Exit While
                                                BytesRead += N
                                            End While
                                        End Using
                                        Sw.Stop()
                                        Dim TotalSec = Math.Max(Sw.Elapsed.TotalSeconds, 0.01)
                                        LocalProbe.ThroughputKbps = (BytesRead / 1024.0) / TotalSec
                                        Dim SpeedTxt = If(LocalProbe.ThroughputKbps >= 1024, $"{LocalProbe.ThroughputKbps / 1024.0:F1} MB/s", $"{LocalProbe.ThroughputKbps:F0} KB/s")
                                        LocalProbe.StatusText = $"{HeaderMs} ms · {SpeedTxt}"
                                    Else
                                        Sw.Stop()
                                        LocalProbe.StatusText = $"{HeaderMs} ms (HTTP {Code})"
                                    End If
                                Else
                                    Sw.Stop()
                                    LocalProbe.IsReachable = False
                                    LocalProbe.LatencyMs = 99999
                                    LocalProbe.StatusText = $"异常 HTTP {Code}"
                                End If
                            End Using
                        End Using
                    Catch ex As Exception
                        Sw.Stop()
                        LocalProbe.IsReachable = False
                        LocalProbe.LatencyMs = 99999
                        LocalProbe.StatusText = "超时或不可达"
                    End Try
                End Sub, $"SpeedTest {LocalProbe.Key}")
                Threads.Add(T)
            Next
            For Each T In Threads
                T.Join()
            Next
        End Using
        Return Probes
    End Function

    Public Function ApplyFastestDownloadSource(Results As IEnumerable(Of SourceSpeedResult)) As String
        If Results Is Nothing Then Return "无可用测速结果！"
        Dim ListRes = Results.ToList()
        Dim TurboOn As Boolean = ModNet.IsDownloadTurboEnabled
        Dim GameBest = If(TurboOn,
            ListRes.Where(Function(r) r.Category = "game" AndAlso r.IsReachable).OrderByDescending(Function(r) r.ThroughputKbps).ThenBy(Function(r) r.LatencyMs).FirstOrDefault(),
            ListRes.Where(Function(r) r.Category = "game" AndAlso r.IsReachable).OrderBy(Function(r) r.LatencyMs).FirstOrDefault())
        Dim ModBest = If(TurboOn,
            ListRes.Where(Function(r) r.Category = "mod" AndAlso r.IsReachable).OrderByDescending(Function(r) r.ThroughputKbps).ThenBy(Function(r) r.LatencyMs).FirstOrDefault(),
            ListRes.Where(Function(r) r.Category = "mod" AndAlso r.IsReachable).OrderBy(Function(r) r.LatencyMs).FirstOrDefault())

        Dim MsgParts As New List(Of String)
        If GameBest IsNot Nothing Then
            Dim GameVal = If(GameBest.Key = "bmclapi", 1, 2)
            Settings.Set("ToolDownloadSource", GameVal)
            Settings.Set("ToolDownloadVersion", GameVal)
            MsgParts.Add($"游戏/版本源 → {If(GameVal = 1, "BMCLAPI 国内镜像", "Mojang 官方源")}（{GameBest.LatencyMs} ms）")
        End If
        If ModBest IsNot Nothing Then
            Dim IsMirror = ModBest.Key.StartsWith("mcim_")
            Dim ModVal = If(IsMirror, 0, 1)
            Settings.Set("ToolDownloadMod", ModVal)
            MsgParts.Add($"社区资源线路 → {If(ModVal = 0, "MCIM 国内镜像优先", "官方源优先")}（{ModBest.LatencyMs} ms）")
        End If
        If Not MsgParts.Any() Then Return "所有节点均测速失败，未修改当前设置，请检查网络连接。"
        Return "已切换为最快线路：" & String.Join("；", MsgParts)
    End Function

End Module
