Imports System.IO
Imports System.Net.Http
Imports System.Text
Imports Newtonsoft.Json.Linq

''' <summary>
''' 服务端核心一键下载模块（Paper / Folia / Purpur / Leaf / Fabric / NeoForge / Arclight / Mohist / Banner / Velocity / Waterfall / BungeeCord）。
''' </summary>
Public Module ServerCoreDownloader

    Public Enum ServerCoreType
        Paper = 0
        Purpur = 1
        Leaf = 2
        FabricServer = 3
        NeoForgeServer = 4
        Folia = 5
        Arclight = 6
        Mohist = 7
        Banner = 8
        Velocity = 9
        Waterfall = 10
        BungeeCord = 11
    End Enum

    Public Class ServerBuildInfo
        Public Property CoreType As ServerCoreType
        Public Property McVersion As String = ""
        Public Property BuildDisplay As String = ""
        Public Property FileName As String = "server.jar"
        Public Property DownloadUrl As String = ""
        Public Property Sha256 As String = ""
        Public Property IsInstallerOnly As Boolean = False
    End Class

    Private Function RequestJsonText(Url As String) As String
        Return NetRequestByClient(Url, HttpMethod.Get, Timeout:=15000, Accept:="application/json", MakeLog:=True)
    End Function

    Private Function GetFillV3ProjectName(CoreType As ServerCoreType) As String
        Select Case CoreType
            Case ServerCoreType.Paper : Return "paper"
            Case ServerCoreType.Folia : Return "folia"
            Case ServerCoreType.Velocity : Return "velocity"
            Case ServerCoreType.Waterfall : Return "waterfall"
            Case Else : Return ""
        End Select
    End Function

    Public Function GetAvailableVersions(CoreType As ServerCoreType) As List(Of String)
        Dim FillProj = GetFillV3ProjectName(CoreType)
        If FillProj <> "" Then
            Dim Obj = JObject.Parse(RequestJsonText($"https://fill.papermc.io/v3/projects/{FillProj}/versions"))
            Return CType(Obj("versions"), JArray).
                Select(Function(t) If(t("version")?("id")?.ToString(), "")).
                Where(Function(v) Not String.IsNullOrWhiteSpace(v)).ToList()
        End If
        Select Case CoreType
            Case ServerCoreType.Purpur
                Dim Obj = JObject.Parse(RequestJsonText("https://api.purpurmc.org/v2/purpur"))
                Return Obj("versions").Select(Function(t) t.ToString()).Reverse().ToList()
            Case ServerCoreType.Leaf
                Dim Obj = JObject.Parse(RequestJsonText("https://api.leafmc.one/v2/projects/leaf"))
                Return Obj("versions").Select(Function(t) t.ToString()).Reverse().ToList()
            Case ServerCoreType.FabricServer
                Dim Arr = JArray.Parse(RequestJsonText("https://meta.fabricmc.net/v2/versions/game"))
                Return Arr.Where(Function(t) If(t("stable")?.ToObject(Of Boolean)(), False)).Select(Function(t) t("version").ToString()).ToList()
            Case ServerCoreType.NeoForgeServer
                If DlClientListLoader.State <> LoadState.Finished Then DlClientListLoader.WaitForExit()
                Dim AllRel = CType(DlClientListLoader.Output.Value("versions"), JArray).
                    Where(Function(v) v("type")?.ToString() = "release").
                    Select(Function(v) v("id").ToString()).
                    Where(Function(id) id.StartsWith("1.20.") OrElse id.StartsWith("1.21.") OrElse id.StartsWith("26.")).
                    Take(30).ToList()
                Return AllRel
            Case ServerCoreType.Arclight
                Dim Obj = JObject.Parse(RequestJsonText("https://files.hypoglycemia.icu/v1/files/arclight/minecraft"))
                Return CType(Obj("files"), JArray).
                    Select(Function(f) If(f("name")?.ToString(), "")).
                    Where(Function(v) Not String.IsNullOrWhiteSpace(v)).ToList()
            Case ServerCoreType.Mohist, ServerCoreType.Banner
                Dim TargetName = If(CoreType = ServerCoreType.Mohist, "mohist", "banner")
                Dim Arr = JArray.Parse(RequestJsonText("https://api.mohistmc.com/project/list"))
                Dim Proj = Arr.OfType(Of JObject)().FirstOrDefault(Function(p) String.Equals(p("name")?.ToString(), TargetName, StringComparison.OrdinalIgnoreCase))
                If Proj IsNot Nothing AndAlso TypeOf Proj("versions") Is JArray Then
                    Return CType(Proj("versions"), JArray).
                        Select(Function(v) If(v("name")?.ToString(), "")).
                        Where(Function(v) Not String.IsNullOrWhiteSpace(v)).
                        OrderByDescending(Function(v) v, StringComparer.OrdinalIgnoreCase).ToList()
                End If
            Case ServerCoreType.BungeeCord
                Return New List(Of String) From {"latest (lastSuccessfulBuild)"}
        End Select
        Return New List(Of String)
    End Function

    Public Function GetLatestBuildDownload(CoreType As ServerCoreType, McVersion As String) As ServerBuildInfo
        If String.IsNullOrWhiteSpace(McVersion) Then Throw New ArgumentException("请选择游戏版本！")
        Dim FillProj = GetFillV3ProjectName(CoreType)
        If FillProj <> "" Then
            Dim VerRoot = JObject.Parse(RequestJsonText($"https://fill.papermc.io/v3/projects/{FillProj}/versions"))
            Dim VerEntry = CType(VerRoot("versions"), JArray).OfType(Of JObject)().
                FirstOrDefault(Function(v) String.Equals(v("version")?("id")?.ToString(), McVersion, StringComparison.OrdinalIgnoreCase))
            Dim Builds = TryCast(VerEntry?("builds"), JArray)
            If Builds Is Nothing OrElse Not Builds.Any() Then Throw New Exception($"{CoreType} 暂无 {McVersion} 构建！")
            Dim LatestBuild = Builds.Last().ToString()
            Dim BuildObj = JObject.Parse(RequestJsonText($"https://fill.papermc.io/v3/projects/{FillProj}/versions/{Uri.EscapeDataString(McVersion)}/builds/{LatestBuild}"))
            Dim DlObj = TryCast(BuildObj("downloads"), JObject)
            Dim App = If(DlObj?("server:default"), DlObj?.Properties().FirstOrDefault()?.Value)
            If App Is Nothing Then Throw New Exception($"{CoreType} #{LatestBuild} 未返回下载条目！")
            Dim Name = If(App("name")?.ToString(), $"{FillProj}-{McVersion}-{LatestBuild}.jar")
            Dim DlUrl = If(App("url")?.ToString(), "")
            Dim Sha = If(App("checksums")?("sha256")?.ToString(), "")
            Return New ServerBuildInfo With {
                .CoreType = CoreType, .McVersion = McVersion, .BuildDisplay = $"{CoreType} #{LatestBuild}",
                .FileName = Name, .Sha256 = Sha, .DownloadUrl = DlUrl
            }
        End If
        Select Case CoreType
            Case ServerCoreType.Purpur
                Dim VerObj = JObject.Parse(RequestJsonText($"https://api.purpurmc.org/v2/purpur/{Uri.EscapeDataString(McVersion)}"))
                Dim LatestBuild = VerObj("builds")?("latest")?.ToString()
                If String.IsNullOrWhiteSpace(LatestBuild) Then Throw New Exception($"Purpur 暂无 {McVersion} 构建！")
                Return New ServerBuildInfo With {
                    .CoreType = CoreType, .McVersion = McVersion, .BuildDisplay = $"Purpur #{LatestBuild}",
                    .FileName = $"purpur-{McVersion}-{LatestBuild}.jar",
                    .DownloadUrl = $"https://api.purpurmc.org/v2/purpur/{Uri.EscapeDataString(McVersion)}/{LatestBuild}/download"
                }

            Case ServerCoreType.Leaf
                Dim VerObj = JObject.Parse(RequestJsonText($"https://api.leafmc.one/v2/projects/leaf/versions/{Uri.EscapeDataString(McVersion)}"))
                Dim Builds = CType(VerObj("builds"), JArray)
                If Builds Is Nothing OrElse Not Builds.Any() Then Throw New Exception($"Leaf 暂无 {McVersion} 构建！")
                Dim LatestBuild = Builds.Last().ToString()
                Dim BuildObj = JObject.Parse(RequestJsonText($"https://api.leafmc.one/v2/projects/leaf/versions/{Uri.EscapeDataString(McVersion)}/builds/{LatestBuild}"))
                Dim DlKey = If(BuildObj("downloads")("primary") IsNot Nothing, "primary", "application")
                Dim App = BuildObj("downloads")(DlKey)
                Dim Name = App("name").ToString()
                Return New ServerBuildInfo With {
                    .CoreType = CoreType, .McVersion = McVersion, .BuildDisplay = $"Leaf #{LatestBuild}",
                    .FileName = Name, .Sha256 = If(App("sha256")?.ToString(), ""),
                    .DownloadUrl = $"https://api.leafmc.one/v2/projects/leaf/versions/{Uri.EscapeDataString(McVersion)}/builds/{LatestBuild}/downloads/{Name}"
                }

            Case ServerCoreType.FabricServer
                Dim LoaderArr = JArray.Parse(RequestJsonText("https://meta.fabricmc.net/v2/versions/loader"))
                Dim InstArr = JArray.Parse(RequestJsonText("https://meta.fabricmc.net/v2/versions/installer"))
                Dim LoaderVer = LoaderArr.FirstOrDefault(Function(x) If(x("stable")?.ToObject(Of Boolean)(), False))?("version")?.ToString()
                If String.IsNullOrEmpty(LoaderVer) Then LoaderVer = LoaderArr(0)("version").ToString()
                Dim InstVer = InstArr.FirstOrDefault(Function(x) If(x("stable")?.ToObject(Of Boolean)(), False))?("version")?.ToString()
                If String.IsNullOrEmpty(InstVer) Then InstVer = InstArr(0)("version").ToString()
                Return New ServerBuildInfo With {
                    .CoreType = CoreType, .McVersion = McVersion,
                    .BuildDisplay = $"Fabric {LoaderVer} (Installer {InstVer})",
                    .FileName = $"fabric-server-mc.{McVersion}-loader.{LoaderVer}-launcher.{InstVer}.jar",
                    .DownloadUrl = $"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(McVersion)}/{LoaderVer}/{InstVer}/server/jar"
                }

            Case ServerCoreType.NeoForgeServer
                If DlNeoForgeListLoader.State <> LoadState.Finished Then DlNeoForgeListLoader.WaitForExit()
                Dim NeoEntry = DlNeoForgeListLoader.Output.Value?.
                    Where(Function(n) n.Inherit = McVersion).
                    OrderBy(Function(n) n.IsBeta).
                    ThenByDescending(Function(n) n).FirstOrDefault()
                If NeoEntry Is Nothing Then Throw New Exception($"NeoForge 暂无适配 {McVersion} 的安装器版本！")
                Dim VerName = NeoEntry.VersionName
                Dim OfficialUrl = $"https://maven.neoforged.net/releases/net/neoforged/neoforge/{VerName}/neoforge-{VerName}-installer.jar"
                Return New ServerBuildInfo With {
                    .CoreType = CoreType, .McVersion = McVersion,
                    .BuildDisplay = $"NeoForge {VerName} (Installer)",
                    .FileName = $"neoforge-{VerName}-installer.jar",
                    .DownloadUrl = OfficialUrl,
                    .IsInstallerOnly = True
                }

            Case ServerCoreType.Arclight
                Dim LoadersObj = JObject.Parse(RequestJsonText($"https://files.hypoglycemia.icu/v1/files/arclight/minecraft/{Uri.EscapeDataString(McVersion)}/loaders"))
                Dim LoaderNames = CType(LoadersObj("files"), JArray).Select(Function(f) If(f("name")?.ToString(), "")).Where(Function(s) s <> "").ToList()
                If Not LoaderNames.Any() Then Throw New Exception($"Arclight 暂无 {McVersion} 加载器构建！")
                Dim PickedLoader = If(LoaderNames.FirstOrDefault(Function(l) l.Equals("neoforge", StringComparison.OrdinalIgnoreCase)),
                    If(LoaderNames.FirstOrDefault(Function(l) l.Equals("forge", StringComparison.OrdinalIgnoreCase)), LoaderNames(0)))
                Dim LoaderDir = JObject.Parse(RequestJsonText($"https://files.hypoglycemia.icu/v1/files/arclight/minecraft/{Uri.EscapeDataString(McVersion)}/loaders/{Uri.EscapeDataString(PickedLoader)}"))
                Dim Channels = CType(LoaderDir("files"), JArray).Select(Function(f) If(f("name")?.ToString(), "")).ToList()
                Dim TargetChannel = If(Channels.Contains("latest-stable"), "latest-stable", "latest-snapshot")
                Return New ServerBuildInfo With {
                    .CoreType = CoreType, .McVersion = McVersion,
                    .BuildDisplay = $"Arclight {McVersion} ({PickedLoader} / {TargetChannel})",
                    .FileName = $"arclight-{PickedLoader}-{McVersion}.jar",
                    .DownloadUrl = $"https://files.hypoglycemia.icu/v1/files/arclight/minecraft/{Uri.EscapeDataString(McVersion)}/loaders/{Uri.EscapeDataString(PickedLoader)}/{TargetChannel}"
                }

            Case ServerCoreType.Mohist, ServerCoreType.Banner
                Dim ProjName = If(CoreType = ServerCoreType.Mohist, "mohist", "banner")
                Dim BuildsArr = JArray.Parse(RequestJsonText($"https://api.mohistmc.com/project/{ProjName}/{Uri.EscapeDataString(McVersion)}/builds"))
                If BuildsArr Is Nothing OrElse Not BuildsArr.Any() Then Throw New Exception($"{CoreType} 暂无 {McVersion} 构建！")
                Dim LatestObj = BuildsArr.OfType(Of JObject)().OrderByDescending(Function(b) If(b("id")?.ToObject(Of Integer)(), 0)).First()
                Dim BuildId = LatestObj("id").ToObject(Of Integer)()
                Dim Sha = If(LatestObj("file_sha256")?.ToString(), "")
                Return New ServerBuildInfo With {
                    .CoreType = CoreType, .McVersion = McVersion,
                    .BuildDisplay = $"{CoreType} #{BuildId}",
                    .FileName = $"{ProjName}-{McVersion}-{BuildId}.jar",
                    .Sha256 = Sha,
                    .DownloadUrl = $"https://api.mohistmc.com/project/{ProjName}/{Uri.EscapeDataString(McVersion)}/builds/{BuildId}/download"
                }

            Case ServerCoreType.BungeeCord
                Return New ServerBuildInfo With {
                    .CoreType = CoreType, .McVersion = "latest",
                    .BuildDisplay = "BungeeCord latest",
                    .FileName = "BungeeCord.jar",
                    .DownloadUrl = "https://ci.md-5.net/job/BungeeCord/lastSuccessfulBuild/artifact/bootstrap/target/BungeeCord.jar"
                }
        End Select
        Throw New Exception("未知服务端类型")
    End Function

    Public Sub DownloadServerCore(CoreType As ServerCoreType, McVersion As String, TargetDir As String,
                                  GenerateScripts As Boolean, SetAsDefaultServerDir As Boolean,
                                  Optional OnDone As Action(Of Boolean, String) = Nothing)
        If String.IsNullOrWhiteSpace(TargetDir) Then
            OnDone?.Invoke(False, "请选择服务端存放目录！")
            Return
        End If
        RunInNewThread(
        Sub()
            Try
                Dim Info = GetLatestBuildDownload(CoreType, McVersion)
                Directory.CreateDirectory(TargetDir)
                Dim SafeFileName = Path.GetFileName(Info.FileName)
                If String.IsNullOrWhiteSpace(SafeFileName) Then SafeFileName = "server.jar"
                Dim JarPath = Path.Combine(TargetDir, SafeFileName)
                Dim Urls As New List(Of String) From {Info.DownloadUrl}
                If CoreType = ServerCoreType.NeoForgeServer Then
                    Urls.Insert(0, Info.DownloadUrl.Replace("https://maven.neoforged.net/releases", "https://bmclapi2.bangbang93.com/maven"))
                End If

                Dim Checker As New FileChecker With {.MinSize = 1024}
                If Not String.IsNullOrWhiteSpace(Info.Sha256) Then Checker.Hash = Info.Sha256.ToLowerInvariant()
                Dim NetF As New NetFile(Urls, JarPath, Checker, SimulateBrowserHeaders:=True)

                Dim Loaders As New List(Of LoaderBase) From {
                    New LoaderDownload($"下载 {Info.BuildDisplay}", {NetF}) With {.ProgressWeight = 8, .Block = True},
                    New LoaderTask(Of Integer, Integer)("生成服务端辅助脚本",
                    Sub()
                        If GenerateScripts Then
                            Dim EulaPath = Path.Combine(TargetDir, "eula.txt")
                            If Not File.Exists(EulaPath) Then
                                File.WriteAllText(EulaPath, "# Generated by PCL Linking Server Core Downloader" & vbCrLf & "eula=true" & vbCrLf, Encoding.ASCII)
                            End If
                            Dim BatPath = Path.Combine(TargetDir, "start.bat")
                            Dim BatText As String
                            If Info.IsInstallerOnly Then
                                BatText = $"@echo off{vbCrLf}chcp 65001 >nul{vbCrLf}echo 正在初始化 NeoForge 服务端（仅首次运行需要联网安装）...{vbCrLf}java -jar ""{Info.FileName}"" --installServer{vbCrLf}pause{vbCrLf}"
                            Else
                                BatText = $"@echo off{vbCrLf}chcp 65001 >nul{vbCrLf}java -Xms2G -Xmx4G -XX:+UseG1GC -jar ""{Info.FileName}"" nogui{vbCrLf}pause{vbCrLf}"
                            End If
                            File.WriteAllText(BatPath, BatText, New UTF8Encoding(False))
                        End If
                        If SetAsDefaultServerDir Then
                            PageToolsServer.SaveServerDir(TargetDir)
                        End If
                    End Sub) With {.ProgressWeight = 0.5}
                }

                RunInUi(
                Sub()
                    Dim MainLoader As New LoaderCombo(Of Integer)($"服务端核心下载：{Info.BuildDisplay}", Loaders)
                    DownloadHistoryCore.HookLoaderForHistory(MainLoader, Info.BuildDisplay, Info.FileName, "",
                        ResourcePlatforms.Hangar, ResourceTypes.Plugin, Info.BuildDisplay, McVersion, Urls, JarPath)
                    MainLoader.OnStateChanged =
                    Sub(L As LoaderBase)
                        LoaderStateChangedHintOnly(L)
                        If L.State = LoadState.Finished Then
                            OnDone?.Invoke(True, $"服务端核心「{Info.FileName}」下载完成！")
                        ElseIf L.State = LoadState.Failed Then
                            OnDone?.Invoke(False, $"服务端核心下载失败：{L.Error?.Message}")
                        End If
                    End Sub
                    MainLoader.Start(1)
                    LoaderTaskbarAdd(MainLoader)
                    FrmMain.BtnExtraDownload.ShowRefresh()
                    FrmMain.BtnExtraDownload.Ribble()
                    OnDone?.Invoke(True, $"已开始下载 {Info.BuildDisplay} 到目标目录…")
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "获取或下载服务端核心失败")
                RunInUi(Sub() OnDone?.Invoke(False, $"下载服务端核心失败：{ex.Message}"))
            End Try
        End Sub, "Download Server Core")
    End Sub

End Module
