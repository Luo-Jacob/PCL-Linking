Imports System.IO
Imports System.Text.RegularExpressions
Imports Newtonsoft.Json.Linq

''' <summary>
''' 外部社区链接直达与解析模块：支持 Modrinth / CurseForge 项目 URL 与 .mrpack/.zip 整合包直链。
''' </summary>
Public Module ResourceLinkResolver

    Private ReadOnly ModrinthPattern As New Regex("^https?://(?:www\.)?modrinth\.com/(mod|modpack|resourcepack|shader|datapack|plugin)/([^/?#]+)", RegexOptions.IgnoreCase)
    Private ReadOnly CurseForgePattern As New Regex("^https?://(?:www\.)?curseforge\.com/minecraft/(mc-mods|modpacks|texture-packs|shaders|worlds|bukkit-plugins|data-packs)/([^/?#]+)", RegexOptions.IgnoreCase)

    Public Sub ResolveAndOpenUrl(RawUrl As String, Optional OnDone As Action(Of Boolean, String) = Nothing)
        Dim Trimmed = If(RawUrl, "").Trim()
        If String.IsNullOrWhiteSpace(Trimmed) Then
            OnDone?.Invoke(False, "请输入 Modrinth / CurseForge 链接或整合包直链！")
            Return
        End If
        Dim ParsedUri As Uri = Nothing
        If Not Uri.TryCreate(Trimmed, UriKind.Absolute, ParsedUri) OrElse
           (Not ParsedUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) AndAlso
            Not ParsedUri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)) Then
            OnDone?.Invoke(False, "仅支持有效的 http:// 或 https:// 链接！")
            Return
        End If

        '安全拦截私有/本地/内网地址
        If Not String.IsNullOrEmpty(ParsedUri.UserInfo) Then
            OnDone?.Invoke(False, "链接包含不安全的用户凭据前缀，已拒绝解析！")
            Return
        End If
        Dim SafeCheckUri As New UriBuilder(ParsedUri) With {.Scheme = "https", .Port = -1}
        If Not SecurityGuard.IsPublicSafeHttpsUri(SafeCheckUri.Uri, ResolveDns:=False) Then
            OnDone?.Invoke(False, "不允许解析本机或局域网地址！")
            Return
        End If

        '1. Modrinth 项目页
        Dim MModrinth = ModrinthPattern.Match(Trimmed)
        If MModrinth.Success Then
            Dim KindSlug = MModrinth.Groups(1).Value.ToLowerInvariant()
            Dim Slug = Uri.UnescapeDataString(MModrinth.Groups(2).Value)
            Dim ResType = ResourceTypes.Mod
            Select Case KindSlug
                Case "modpack" : ResType = ResourceTypes.ModPack
                Case "resourcepack" : ResType = ResourceTypes.ResourcePack
                Case "shader" : ResType = ResourceTypes.Shader
                Case "datapack" : ResType = ResourceTypes.DataPack
                Case "plugin" : ResType = ResourceTypes.Plugin
            End Select
            Hint($"正在从 Modrinth 解析：{Slug}…", HintType.Blue)
            RunInNewThread(
            Sub()
                Try
                    Dim Proj = ResourceProject.FromProjectId(Slug, ResourcePlatforms.Modrinth)
                    RunInUi(
                    Sub()
                        FrmMain.PageChange(New FormMain.PageStackData With {
                            .Page = FormMain.PageType.ResourceDetail,
                            .Additional = {Proj, New List(Of String), Nothing, ModLoaders.None, ResType}
                        })
                        OnDone?.Invoke(True, $"已打开 {Proj.TranslatedName}")
                    End Sub)
                Catch ex As Exception
                    RunInUi(Sub() OnDone?.Invoke(False, $"Modrinth 解析失败：{ex.Message}"))
                End Try
            End Sub, "Resolve Modrinth URL")
            Return
        End If

        '2. CurseForge 项目页
        Dim MCurse = CurseForgePattern.Match(Trimmed)
        If MCurse.Success Then
            Dim Section = MCurse.Groups(1).Value.ToLowerInvariant()
            Dim Slug = Uri.UnescapeDataString(MCurse.Groups(2).Value)
            Dim ResType = ResourceTypes.Mod
            Dim ClassId As Integer = 6
            Select Case Section
                Case "modpacks" : ResType = ResourceTypes.ModPack : ClassId = 4471
                Case "texture-packs" : ResType = ResourceTypes.ResourcePack : ClassId = 12
                Case "shaders" : ResType = ResourceTypes.Shader : ClassId = 6552
                Case "worlds" : ResType = ResourceTypes.Map : ClassId = 17
                Case "bukkit-plugins" : ResType = ResourceTypes.Plugin : ClassId = 5
                Case "data-packs" : ResType = ResourceTypes.DataPack : ClassId = 6945
            End Select
            Hint($"正在从 CurseForge 解析：{Slug}…", HintType.Blue)
            RunInNewThread(
            Sub()
                Try
                    Dim Resp = TryCast(DlModRequest($"https://api.curseforge.com/v1/mods/search?gameId=432&classId={ClassId}&slug={Uri.EscapeDataString(Slug)}"), JObject)
                    Dim DataArr = TryCast(Resp?("data"), JArray)
                    If DataArr Is Nothing OrElse Not DataArr.Any() Then
                        '回退不限 classId 搜索 slug
                        Resp = TryCast(DlModRequest($"https://api.curseforge.com/v1/mods/search?gameId=432&slug={Uri.EscapeDataString(Slug)}"), JObject)
                        DataArr = TryCast(Resp?("data"), JArray)
                    End If
                    If DataArr Is Nothing OrElse Not DataArr.Any() Then
                        Throw New Exception($"未在 CurseForge 找到 Slug 为「{Slug}」的项目")
                    End If
                    Dim FirstObj = CType(DataArr(0), JObject)
                    Dim Proj = ResourceProject.Cache.GetOrAdd(FirstObj("id").ToString(), Function() New ResourceProject(FirstObj, ResourcePlatforms.CurseForge))
                    RunInUi(
                    Sub()
                        FrmMain.PageChange(New FormMain.PageStackData With {
                            .Page = FormMain.PageType.ResourceDetail,
                            .Additional = {Proj, New List(Of String), Nothing, ModLoaders.None, ResType}
                        })
                        OnDone?.Invoke(True, $"已打开 {Proj.TranslatedName}")
                    End Sub)
                Catch ex As Exception
                    RunInUi(Sub() OnDone?.Invoke(False, $"CurseForge 解析失败：{ex.Message}"))
                End Try
            End Sub, "Resolve CurseForge URL")
            Return
        End If

        '3. 整合包直链 (.mrpack / .zip)
        Dim PathLower = ParsedUri.AbsolutePath.ToLowerInvariant()
        If PathLower.EndsWith(".mrpack") OrElse PathLower.EndsWith(".zip") Then
            If Not ParsedUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) Then
                OnDone?.Invoke(False, "直链下载整合包仅支持 https:// 安全链接！")
                Return
            End If
            Dim Ext = Path.GetExtension(PathLower)
            Dim CacheDir = Path.Combine(PathTemp, "Cache")
            DirectoryUtils.Create(CacheDir)
            Dim TempPack = Path.Combine(CacheDir, $"UrlPack_{GetUuid()}{Ext}")
            Dim Loader As New LoaderCombo(Of Integer)($"从链接下载整合包：{Path.GetFileName(ParsedUri.LocalPath)}", {
                New LoaderDownload("下载整合包文件", {
                    New NetFile({Trimmed}, TempPack, New FileChecker With {.MinSize = 512}, SimulateBrowserHeaders:=True)
                }) With {.ProgressWeight = 8, .Block = True},
                New LoaderTask(Of Integer, Integer)("准备安装整合包",
                Sub()
                    ModpackInstall(TempPack)
                End Sub) With {.ProgressWeight = 1}
            })
            DownloadHistoryCore.HookLoaderForHistory(Loader, Path.GetFileName(ParsedUri.LocalPath), Path.GetFileName(TempPack),
                                                     "", ResourcePlatforms.Modrinth, ResourceTypes.ModPack, "", "", {Trimmed}, TempPack)
            RunInUi(
            Sub()
                Loader.Start(1)
                LoaderTaskbarAdd(Loader)
                FrmMain.BtnExtraDownload.ShowRefresh()
                FrmMain.BtnExtraDownload.Ribble()
                OnDone?.Invoke(True, "已开始从直链下载并解析整合包！")
            End Sub)
            Return
        End If

        OnDone?.Invoke(False, "暂不支持该链接格式。请粘贴 Modrinth / CurseForge 项目页面链接，或 .mrpack/.zip 整合包直链。")
    End Sub

    Public Sub PromptAndOpenUrlDialog()
        Dim Url = MyMsgBoxInput(
            "粘贴外部资源或整合包链接",
            "支持格式：" & vbCrLf &
            "• Modrinth 项目页（如 https://modrinth.com/mod/sodium）" & vbCrLf &
            "• CurseForge 项目页（如 https://www.curseforge.com/minecraft/mc-mods/jei）" & vbCrLf &
            "• .mrpack / .zip 整合包直链",
            HintText:="https://...",
            ValidateRules:=New ObjectModel.Collection(Of Validate) From {New ValidateNullOrWhiteSpace})
        If String.IsNullOrWhiteSpace(Url) Then Return
        ResolveAndOpenUrl(Url, Sub(Ok, Msg) Hint(Msg, If(Ok, HintType.Green, HintType.Red)))
    End Sub

End Module
