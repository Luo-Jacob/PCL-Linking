' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Standalone helpers for Chinese Minecraft Wiki search, LittleSkin skinlib search,
' Schematics (.litematic/.schem) scanner & online search, and safe PMC RSS XML parsing.

Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Net
Imports System.Net.Http
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Xml
Imports System.Xml.Linq
Imports Newtonsoft.Json.Linq

Public Module WikiAndCommunityCore

    Public Class WikiSearchItem
        Public Property Title As String = ""
        Public Property Snippet As String = ""
        Public Property Url As String = ""
    End Class

    Public Class OnlineSkinItem
        Public Property Tid As Integer = 0
        Public Property Name As String = ""
        Public Property ModelType As String = "steve"
        Public Property Likes As Integer = 0
        Public Property TextureHash As String = ""
        Public Property TextureUrl As String = ""
        Public Property PageUrl As String = ""
        Public Property UploaderName As String = ""
        Public Property BaseUrl As String = "https://littleskin.cn"
    End Class

    Public Class SchematicFileInfo
        Public Property FileName As String = ""
        Public Property FullPath As String = ""
        Public Property Format As String = ""
        Public Property SizeBytes As Long = 0
        Public Property DisplayName As String = ""
        Public Property Author As String = ""
        Public Property DimensionsText As String = ""
    End Class

    Public Class OnlineSchematicItem
        Public Property Name As String = ""
        Public Property Description As String = ""
        Public Property SourceLabel As String = ""
        Public Property Url As String = ""
        Public Property Stars As Integer = 0
    End Class

    Public Class PmcRssItem
        Public Property ItemId As String = ""
        Public Property Title As String = ""
        Public Property Description As String = ""
        Public Property Link As String = ""
        Public Property ThumbnailUrl As String = ""
        Public Property PublishedAt As DateTime = DateTime.Now
    End Class

    Private ReadOnly SharedHttpClient As HttpClient = CreateHttpClient()
    Private ReadOnly HtmlTagRegex As New Regex("<[^>]+>", RegexOptions.Compiled)
    Private ReadOnly MultiSpaceRegex As New Regex("\s+", RegexOptions.Compiled)
    Private ReadOnly PmcIdRegex As New Regex("/([0-9]+)/?$", RegexOptions.Compiled)

    Private Function CreateHttpClient() As HttpClient
        Try
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 Or SecurityProtocolType.Tls13
        Catch
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12
        End Try
        Dim Handler As New HttpClientHandler With {
            .AllowAutoRedirect = False,
            .AutomaticDecompression = DecompressionMethods.Deflate Or DecompressionMethods.GZip
        }
        Dim Client As New HttpClient(Handler) With {.Timeout = TimeSpan.FromSeconds(15)}
        Client.DefaultRequestHeaders.UserAgent.ParseAdd("PCLLK/1.4.2 (https://github.com/Luo-Jacob/PCL-Linking)")
        Return Client
    End Function

    ''' <summary>
    ''' 搜索中文 Minecraft Wiki (https://zh.minecraft.wiki/api.php)。
    ''' </summary>
    Public Function SearchZhMcWiki(Query As String, Optional Limit As Integer = 12) As List(Of WikiSearchItem)
        Dim Results As New List(Of WikiSearchItem)
        If String.IsNullOrWhiteSpace(Query) Then Return Results
        Dim ClampedLimit = Math.Max(1, Math.Min(30, Limit))
        Dim ApiUrl = $"https://zh.minecraft.wiki/api.php?action=query&list=search&srsearch={Uri.EscapeDataString(Query.Trim())}&srlimit={ClampedLimit}&format=json&utf8=1"
        Dim JsonText = SharedHttpClient.GetStringAsync(ApiUrl).GetAwaiter().GetResult()
        Dim Root = JObject.Parse(JsonText)
        Dim Arr = TryCast(Root("query")?("search"), JArray)
        If Arr Is Nothing Then Return Results
        For Each Entry In Arr
            Dim Title = Entry("title")?.ToString()
            If String.IsNullOrWhiteSpace(Title) Then Continue For
            Dim RawSnippet = WebUtility.HtmlDecode(If(Entry("snippet")?.ToString(), ""))
            Dim CleanSnippet = MultiSpaceRegex.Replace(HtmlTagRegex.Replace(RawSnippet, ""), " ").Trim()
            Results.Add(New WikiSearchItem With {
                .Title = Title,
                .Snippet = CleanSnippet,
                .Url = "https://zh.minecraft.wiki/w/" & Uri.EscapeDataString(Title.Replace(" ", "_"))
            })
        Next
        Return Results
    End Function

    ''' <summary>
    ''' 搜索 Blessing Skin / Yggdrasil 兼容皮肤库（默认 LittleSkin）。
    ''' </summary>
    Public Function SearchBlessingSkinLibrary(BaseUrl As String, Keyword As String, Optional Page As Integer = 1) As List(Of OnlineSkinItem)
        Dim Results As New List(Of OnlineSkinItem)
        Dim CleanBase = If(BaseUrl, "https://littleskin.cn").Trim().TrimEnd("/"c)
        If String.IsNullOrWhiteSpace(CleanBase) Then CleanBase = "https://littleskin.cn"
        If Not CleanBase.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then CleanBase = "https://" & CleanBase
        Dim CleanKeyword = If(Keyword, "").Trim()
        Dim SafePage = Math.Max(1, Page)
        Dim ListUrl = $"{CleanBase}/skinlib/list?filter=skin&keyword={Uri.EscapeDataString(CleanKeyword)}&sort=likes&page={SafePage}"
        Using Req As New HttpRequestMessage(HttpMethod.Get, ListUrl)
            Req.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*")
            Req.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest")
            Using Resp = SharedHttpClient.SendAsync(Req).GetAwaiter().GetResult()
                Resp.EnsureSuccessStatusCode()
                Dim Body = Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                Dim Root = JObject.Parse(Body)
                Dim Items = TryCast(Root("data"), JArray)
                If Items Is Nothing Then Return Results
                For Each Entry In Items
                    Dim Tid = If(Entry("tid")?.ToObject(Of Integer)(), 0)
                    If Tid <= 0 Then Continue For
                    Dim SkinName = If(Entry("name")?.ToString(), $"Skin #{Tid}")
                    Dim RawType = If(Entry("type")?.ToString(), "steve").ToLowerInvariant()
                    Dim Model = If(RawType.Contains("alex") OrElse RawType.Contains("slim"), "alex", "steve")
                    Dim Likes = If(Entry("likes")?.ToObject(Of Integer)(), 0)
                    Dim Uploader = If(Entry("uploader_name")?.ToString(), If(Entry("nickname")?.ToString(), ""))
                    Results.Add(New OnlineSkinItem With {
                        .Tid = Tid,
                        .Name = SkinName,
                        .ModelType = Model,
                        .Likes = Likes,
                        .UploaderName = Uploader,
                        .BaseUrl = CleanBase,
                        .PageUrl = $"{CleanBase}/skinlib/show/{Tid}"
                    })
                Next
            End Using
        End Using
        Return Results
    End Function

    ''' <summary>
    ''' 搜索 LittleSkin 公开皮肤库（https://littleskin.cn/skinlib/list）。
    ''' </summary>
    Public Function SearchLittleSkinLibrary(Keyword As String, Optional Page As Integer = 1) As List(Of OnlineSkinItem)
        Return SearchBlessingSkinLibrary("https://littleskin.cn", Keyword, Page)
    End Function

    ''' <summary>
    ''' 获取 Blessing Skin 皮肤库指定 TID 的贴图 Hash 与直链。
    ''' </summary>
    Public Function ResolveLittleSkinTextureUrl(Item As OnlineSkinItem) As String
        If Item Is Nothing OrElse Item.Tid <= 0 Then Return ""
        If Not String.IsNullOrWhiteSpace(Item.TextureUrl) Then Return Item.TextureUrl
        Dim CleanBase = If(String.IsNullOrWhiteSpace(Item.BaseUrl), "https://littleskin.cn", Item.BaseUrl.Trim().TrimEnd("/"c))
        Dim Endpoints = {
            $"{CleanBase}/skinlib/info/{Item.Tid}",
            $"{CleanBase}/texture/{Item.Tid}"
        }
        For Each InfoUrl In Endpoints
            Try
                Using Req As New HttpRequestMessage(HttpMethod.Get, InfoUrl)
                    Req.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*")
                    Using Resp = SharedHttpClient.SendAsync(Req).GetAwaiter().GetResult()
                        If Not Resp.IsSuccessStatusCode Then Continue For
                        Dim Body = Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                        If String.IsNullOrWhiteSpace(Body) OrElse Not Body.TrimStart().StartsWith("{") Then Continue For
                        Dim Root = JObject.Parse(Body)
                        Dim Hash = If(Root("hash")?.ToString(), Root("data")?("hash")?.ToString())
                        If Not String.IsNullOrWhiteSpace(Hash) Then
                            Item.TextureHash = Hash.Trim()
                            Item.TextureUrl = $"{CleanBase}/textures/{Item.TextureHash}"
                            Return Item.TextureUrl
                        End If
                    End Using
                End Using
            Catch
                ' 尝试下一个端点或回退直链
            End Try
        Next
        Item.TextureUrl = $"{CleanBase}/raw/{Item.Tid}"
        Return Item.TextureUrl
    End Function

    ''' <summary>
    ''' 从 GitHub 开源仓库的 Releases 与根目录扫描可下载的 .litematic/.schem/.schematic/.nbt 文件。
    ''' </summary>
    Public Function FetchGitHubSchematicFiles(RepoFullName As String) As List(Of (Name As String, DownloadUrl As String, SizeBytes As Long))
        Dim Files As New List(Of (Name As String, DownloadUrl As String, SizeBytes As Long))
        If String.IsNullOrWhiteSpace(RepoFullName) Then Return Files
        Dim Exts = {".litematic", ".schem", ".schematic", ".nbt"}
        Try
            Dim RelArr = TryCast(FetchGitHubJson($"https://api.github.com/repos/{RepoFullName}/releases?per_page=5"), JArray)
            If RelArr IsNot Nothing Then
                For Each Rel As JObject In RelArr
                    Dim Assets = TryCast(Rel("assets"), JArray)
                    If Assets Is Nothing Then Continue For
                    For Each Ast As JObject In Assets
                        Dim AName = If(Ast("name")?.ToString(), "")
                        Dim AUrl = If(Ast("browser_download_url")?.ToString(), "")
                        If Not String.IsNullOrWhiteSpace(AUrl) AndAlso Exts.Any(Function(ex) AName.EndsWith(ex, StringComparison.OrdinalIgnoreCase)) Then
                            Files.Add((AName, AUrl, If(Ast("size")?.ToObject(Of Long)(), 0L)))
                        End If
                    Next
                Next
            End If
        Catch
        End Try
        If Not Files.Any() Then
            Try
                Dim Contents = TryCast(FetchGitHubJson($"https://api.github.com/repos/{RepoFullName}/contents"), JArray)
                If Contents IsNot Nothing Then
                    For Each Entry As JObject In Contents
                        Dim CName = If(Entry("name")?.ToString(), "")
                        Dim CUrl = If(Entry("download_url")?.ToString(), "")
                        If Not String.IsNullOrWhiteSpace(CUrl) AndAlso Exts.Any(Function(ex) CName.EndsWith(ex, StringComparison.OrdinalIgnoreCase)) Then
                            Files.Add((CName, CUrl, If(Entry("size")?.ToObject(Of Long)(), 0L)))
                        End If
                    Next
                End If
            Catch
            End Try
        End If
        Return Files.DistinctBy(Function(f) f.DownloadUrl).ToList()
    End Function

    ''' <summary>
    ''' 下载在线皮肤贴图字节数组（带大小限制与 PNG 文件头校验，防止异常文件或 HTML 错误页）。
    ''' </summary>
    Public Function DownloadSkinPngBytes(TextureUrl As String) As Byte()
        If String.IsNullOrWhiteSpace(TextureUrl) Then Throw New ArgumentException("贴图 URL 为空")
        Using Resp = SharedHttpClient.GetAsync(TextureUrl).GetAwaiter().GetResult()
            Resp.EnsureSuccessStatusCode()
            Dim Bytes = Resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
            If Bytes Is Nothing OrElse Bytes.Length = 0 OrElse Bytes.Length > 2 * 1024 * 1024 Then
                Throw New InvalidDataException("皮肤贴图大小异常。")
            End If
            If Bytes.Length < 8 OrElse Bytes(0) <> &H89 OrElse Bytes(1) <> &H50 OrElse Bytes(2) <> &H4E OrElse Bytes(3) <> &H47 Then
                Throw New InvalidDataException("返回的皮肤数据不是有效的 PNG 图片。")
            End If
            Return Bytes
        End Using
    End Function

    ''' <summary>
    ''' 扫描实例 schematics/ 目录下的 .litematic / .schem / .schematic 投影蓝图文件并解析 NBT 元数据。
    ''' </summary>
    Public Function ScanSchematics(InstanceIndieDir As String) As List(Of SchematicFileInfo)
        Dim Results As New List(Of SchematicFileInfo)
        If String.IsNullOrWhiteSpace(InstanceIndieDir) Then Return Results
        Dim SchemDir = Path.Combine(InstanceIndieDir, "schematics")
        If Not Directory.Exists(SchemDir) Then Return Results

        Dim Exts As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {".litematic", ".schem", ".schematic"}
        For Each FilePath In Directory.EnumerateFiles(SchemDir, "*.*", SearchOption.AllDirectories)
            Dim Ext = Path.GetExtension(FilePath)
            If Not Exts.Contains(Ext) Then Continue For
            Dim Fi As New FileInfo(FilePath)
            Dim Info As New SchematicFileInfo With {
                .FileName = Path.GetFileName(FilePath),
                .FullPath = FilePath,
                .Format = Ext.TrimStart("."c).ToLowerInvariant(),
                .SizeBytes = Fi.Length,
                .DisplayName = Path.GetFileNameWithoutExtension(FilePath)
            }
            TryReadSchematicMetadata(Info)
            Results.Add(Info)
        Next
        Return Results.OrderBy(Function(s) s.FileName, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Private Sub TryReadSchematicMetadata(Info As SchematicFileInfo)
        If Info.SizeBytes > 32L * 1024 * 1024 Then Return
        Try
            Dim Root = ModNbt.ReadNbtFile(Info.FullPath)
            If Root Is Nothing Then Return
            Dim Meta = Root.GetCompound("Metadata")
            If Meta IsNot Nothing Then
                Dim Title = Meta.GetString("Name")
                If Not String.IsNullOrWhiteSpace(Title) Then Info.DisplayName = Title.Trim()
                Dim Author = Meta.GetString("Author")
                If Not String.IsNullOrWhiteSpace(Author) Then Info.Author = Author.Trim()
                Dim SizeTag = Meta.GetCompound("EnclosingSize")
                If SizeTag IsNot Nothing Then
                    Dim X = SizeTag.GetInt("x")
                    Dim Y = SizeTag.GetInt("y")
                    Dim Z = SizeTag.GetInt("z")
                    If X.HasValue AndAlso Y.HasValue AndAlso Z.HasValue Then
                        Info.DimensionsText = $"{Math.Abs(X.Value)}×{Math.Abs(Y.Value)}×{Math.Abs(Z.Value)}"
                    End If
                End If
            Else
                Dim W = Root.GetInt("Width")
                Dim H = Root.GetInt("Height")
                Dim L = Root.GetInt("Length")
                If W.HasValue AndAlso H.HasValue AndAlso L.HasValue Then
                    Info.DimensionsText = $"{W.Value}×{H.Value}×{L.Value}"
                End If
            End If
        Catch
            ' 忽略损坏或非标准 NBT 投影文件，保留基础文件名与大小展示
        End Try
    End Sub

    ''' <summary>
    ''' 在线搜索开源投影蓝图仓库与知名蓝图站索引。
    ''' </summary>
    Public Function SearchOnlineSchematics(Keyword As String) As List(Of OnlineSchematicItem)
        Dim Results As New List(Of OnlineSchematicItem)
        Dim CleanKw = If(Keyword, "").Trim()
        Dim Query = If(String.IsNullOrEmpty(CleanKw), "litematic+minecraft", Uri.EscapeDataString(CleanKw) & "+litematic+minecraft")
        Try
            Dim GhUrl = $"https://api.github.com/search/repositories?q={Query}&sort=stars&per_page=10"
            Dim Body = SharedHttpClient.GetStringAsync(GhUrl).GetAwaiter().GetResult()
            Dim Root = JObject.Parse(Body)
            Dim Items = TryCast(Root("items"), JArray)
            If Items IsNot Nothing Then
                For Each Repo In Items
                    Dim FullName = Repo("full_name")?.ToString()
                    Dim HtmlUrl = Repo("html_url")?.ToString()
                    If String.IsNullOrWhiteSpace(FullName) OrElse String.IsNullOrWhiteSpace(HtmlUrl) Then Continue For
                    Results.Add(New OnlineSchematicItem With {
                        .Name = FullName,
                        .Description = If(Repo("description")?.ToString(), "GitHub 开源投影/建筑蓝图仓库"),
                        .SourceLabel = "GitHub",
                        .Url = HtmlUrl,
                        .Stars = If(Repo("stargazers_count")?.ToObject(Of Integer)(), 0)
                    })
                Next
            End If
        Catch
            ' GitHub 未授权限流时不阻断站点直达入口展示
        End Try

        Dim Escaped = Uri.EscapeDataString(CleanKw)
        Results.Add(New OnlineSchematicItem With {
            .Name = $"在 Planet Minecraft 搜索蓝图：{If(String.IsNullOrEmpty(CleanKw), "Schematics", CleanKw)}",
            .Description = "全球最大 Minecraft 建筑与投影蓝图社区（浏览器打开下载 .litematic / .schem）",
            .SourceLabel = "PMC 网页直达",
            .Url = $"https://www.planetminecraft.com/projects/?keywords={Escaped}"
        })
        Results.Add(New OnlineSchematicItem With {
            .Name = $"在 Litematics 蓝图库搜索：{If(String.IsNullOrEmpty(CleanKw), "全部红石/建筑", CleanKw)}",
            .Description = "专注 .litematic 投影共享的社区站（支持分类与方块材料清单预览）",
            .SourceLabel = "Litematics",
            .Url = $"https://abfielder.com/Products?search={Escaped}"
        })
        Return Results
    End Function

    ''' <summary>
    ''' 安全解析 Planet Minecraft RSS XML 文本（严格禁用 DTD 防止 XXE 注入）。
    ''' </summary>
    Public Function ParsePmcRssXml(XmlText As String) As List(Of PmcRssItem)
        Dim Results As New List(Of PmcRssItem)
        If String.IsNullOrWhiteSpace(XmlText) Then Return Results
        Dim Settings As New XmlReaderSettings With {
            .DtdProcessing = DtdProcessing.Prohibit,
            .XmlResolver = Nothing
        }
        Using Sr As New StringReader(XmlText), Reader = XmlReader.Create(Sr, Settings)
            Dim Doc = XDocument.Load(Reader)
            Dim MediaNs As XNamespace = "http://search.yahoo.com/mrss/"
            For Each ItemEl In Doc.Descendants("item")
                Dim Title = ItemEl.Element("title")?.Value?.Trim()
                Dim Link = ItemEl.Element("link")?.Value?.Trim()
                If String.IsNullOrWhiteSpace(Title) OrElse String.IsNullOrWhiteSpace(Link) Then Continue For

                Dim RawDesc = WebUtility.HtmlDecode(If(ItemEl.Element("description")?.Value, ""))
                Dim CleanDesc = MultiSpaceRegex.Replace(HtmlTagRegex.Replace(RawDesc, ""), " ").Trim()
                Dim Thumb = ItemEl.Element(MediaNs + "thumbnail")?.Attribute("url")?.Value
                If String.IsNullOrWhiteSpace(Thumb) Then
                    Thumb = ItemEl.Element("enclosure")?.Attribute("url")?.Value
                End If

                Dim PubDt = DateTime.Now
                Dim RawDate = ItemEl.Element("pubDate")?.Value
                If Not String.IsNullOrWhiteSpace(RawDate) Then
                    DateTime.TryParse(RawDate, PubDt)
                End If

                Dim MatchId = PmcIdRegex.Match(Link)
                Dim IdPart = If(MatchId.Success, MatchId.Groups(1).Value, Math.Abs(Link.GetHashCode()).ToString())

                Results.Add(New PmcRssItem With {
                    .ItemId = "pmc:" & IdPart,
                    .Title = Title,
                    .Description = If(CleanDesc.Length > 260, CleanDesc.Substring(0, 257) & "...", CleanDesc),
                    .Link = Link,
                    .ThumbnailUrl = If(Thumb, ""),
                    .PublishedAt = PubDt
                })
            Next
        End Using
        Return Results
    End Function

    ''' <summary>
    ''' 请求 GitHub REST API 并解析 JSON（带标准 User-Agent）。
    ''' </summary>
    Public Function FetchGitHubJson(Url As String) As JToken
        Using Req As New HttpRequestMessage(HttpMethod.Get, Url)
            Req.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json")
            Using Resp = SharedHttpClient.SendAsync(Req).GetAwaiter().GetResult()
                Resp.EnsureSuccessStatusCode()
                Dim Body = Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                Return JToken.Parse(Body)
            End Using
        End Using
    End Function

    ''' <summary>
    ''' 请求 Planet Minecraft 官方 RSS 订阅源（若受 Cloudflare 防护返回 403/503，将立即抛出可识别状态码供 UI 优雅降级）。
    ''' </summary>
    Public Function FetchPmcRssFeed(RssUrl As String) As String
        Using Req As New HttpRequestMessage(HttpMethod.Get, RssUrl)
            Req.Headers.TryAddWithoutValidation("Accept", "application/rss+xml, application/xml, text/xml")
            Using Resp = SharedHttpClient.SendAsync(Req).GetAwaiter().GetResult()
                Resp.EnsureSuccessStatusCode()
                Return Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            End Using
        End Using
    End Function

End Module
