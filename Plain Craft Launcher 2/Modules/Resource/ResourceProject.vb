''' <summary>
''' 社区资源的项目信息。
''' </summary>
Public Class ResourceProject

    '源信息

    ''' <summary>
    ''' 该项目信息的所属平台。
    ''' </summary>
    Public ReadOnly Platform As ResourcePlatforms
    ''' <summary>
    ''' 工程中包含的文件种类。
    ''' 若为 Modrinth 工程，可能为 Mod 或 数据包。
    ''' </summary>
    Public ReadOnly Types As ResourceTypes
    ''' <summary>
    ''' 工程的短名。例如 technical-enchant。
    ''' </summary>
    Public ReadOnly Slug As String
    ''' <summary>
    ''' CurseForge 工程的数字 ID。Modrinth 工程的乱码 ID。
    ''' </summary>
    Public ReadOnly Id As String
    ''' <summary>
    ''' CurseForge 文件列表的数字 ID。Modrinth 工程的此项无效。
    ''' </summary>
    Public ReadOnly CurseForgeFileIds As List(Of Integer)

    '描述性信息

    ''' <summary>
    ''' 原始的英文名称。
    ''' </summary>
    Public ReadOnly RawName As String
    ''' <summary>
    ''' 英文描述。
    ''' </summary>
    Public ReadOnly Description As String
    ''' <summary>
    ''' 来源网站的工程页面网址。确保格式一定标准。
    ''' CurseForge：https://www.curseforge.com/minecraft/mc-mods/jei
    ''' Modrinth：https://modrinth.com/mod/technical-enchant
    ''' </summary>
    Public ReadOnly Website As String
    ''' <summary>
    ''' 最后一次更新的时间。
    ''' </summary>
    Public ReadOnly LastUpdate As Date
    ''' <summary>
    ''' 下载量计数。注意，该计数仅为一个来源，无法反应两边加起来的下载量！
    ''' </summary>
    Public ReadOnly DownloadCount As Integer
    ''' <summary>
    ''' 所有支持的 Mod 加载器。可能为 <see cref="ModLoaders.None"/>。
    ''' </summary>
    Public ReadOnly ModLoaders As ModLoaders = ModLoaders.None
    ''' <summary>
    ''' 描述性标签的内容。已转换为中文。
    ''' </summary>
    Public ReadOnly Tags As List(Of String)
    ''' <summary>
    ''' Logo 图片的下载地址。
    ''' 若为 Nothing 则没有，保证不为空字符串。
    ''' </summary>
    Public LogoUrl As String = Nothing
    ''' <summary>
    ''' 支持的 Drop 编号，从高到低排序，不为 Nothing。
    ''' 例如：261（26.1.x）、180（1.18.x）。
    ''' </summary>
    Public ReadOnly Drops As List(Of Integer)
    ''' <summary>
    ''' Modrinth API 返回的原始版本列表。
    ''' 仅用于 Modrinth 工程的二次筛选，不会被缓存，不会被预处理。
    ''' 若非从 Modrinth 获取则为 Nothing。
    ''' </summary>
    Public ReadOnly UnsafeGameVersions As List(Of String)

    '数据库信息

    Private LoadedDatabase As Boolean = False
    Private _WikiEntry As WikiEntry = Nothing
    ''' <summary>
    ''' 关联的数据库条目。若为 Nothing 则没有。
    ''' </summary>
    Private Property WikiEntry As WikiEntry
        Get
            If Not LoadedDatabase Then
                LoadedDatabase = True
                If Types.HasFlagF(ResourceTypes.Mod) OrElse Types.HasFlagF(ResourceTypes.DataPack) Then
                    _WikiEntry = WikiEntry.All.Value.FirstOrDefault(Function(c) c.Slugs.GetOrDefault(Platform) = Slug)
                End If
            End If
            Return _WikiEntry
        End Get
        Set(value As WikiEntry)
            LoadedDatabase = True
            _WikiEntry = value
        End Set
    End Property
    ''' <summary>
    ''' MC 百科的页面 ID。若为 0 则没有。
    ''' </summary>
    Public ReadOnly Property WikiId As Integer
        Get
            Return If(WikiEntry Is Nothing, 0, WikiEntry.Id)
        End Get
    End Property
    ''' <summary>
    ''' 数据库中的中文译名。若数据库没有则等同于 RawName。
    ''' </summary>
    Public ReadOnly Property ChineseName As String
        Get
            Return If(WikiEntry?.ChineseName, RawName)
        End Get
    End Property
    ''' <summary>
    ''' 当前语言下展示的资源名称（英文模式下返回 RawName，中文模式下返回数据库译名）。
    ''' </summary>
    Public ReadOnly Property TranslatedName As String
        Get
            If LocalizationCore.IsEnglishActive() Then Return RawName
            Return If(WikiEntry?.ChineseName, RawName)
        End Get
    End Property

    '实例化

    ''' <summary>
    ''' 从工程 Json 中初始化实例。若出错会抛出异常。
    ''' </summary>
    Public Sub New(Data As JObject, Optional ExplicitPlatform As ResourcePlatforms = 0)
        If Data.ContainsKey("Tags") Then
#Region "缓存 JSON"
            Platform = Data("Platform").ToObject(Of Integer)
            Types = Data("Types").ToObject(Of Integer)
            Slug = Data("Slug")
            Id = Data("Id")
            If Data.ContainsKey("CurseForgeFileIds") Then CurseForgeFileIds = CType(Data("CurseForgeFileIds"), JArray).Select(Function(t) t.ToObject(Of Integer)).ToList
            RawName = Data("RawName")
            Description = Data("Description")
            Website = Data("Website")
            LastUpdate = Data("LastUpdate")
            DownloadCount = Data("DownloadCount")
            If Data.ContainsKey("ModLoaders") Then ModLoaders = Data("ModLoaders").ToObject(Of Integer)
            Tags = CType(Data("Tags"), JArray).Select(Function(t) t.ToString).ToList
            If Data.ContainsKey("LogoUrl") Then LogoUrl = Data("LogoUrl")
            If Data.ContainsKey("Drops") Then
                Drops = CType(Data("Drops"), JArray).Select(Function(t) t.ToObject(Of Integer)).ToList
            Else
                Drops = New List(Of Integer)
            End If
#End Region
        Else
            If ExplicitPlatform <> 0 Then
                Platform = ExplicitPlatform
            Else
                Platform = If(Data.ContainsKey("summary"), ResourcePlatforms.CurseForge, ResourcePlatforms.Modrinth)
            End If
            If Platform = ResourcePlatforms.CurseForge OrElse Platform = ResourcePlatforms.BukkitDev Then
#Region "CurseForge"
                '简单信息
                Id = Data("id")
                Slug = Data("slug")
                RawName = Data("name")
                Description = If(Data("summary")?.ToString(), "")
                Website = If(Data("links")?("websiteUrl")?.ToString(), "").TrimEnd("/"c)
                LastUpdate = If(Data("dateReleased") IsNot Nothing, Data("dateReleased").ToObject(Of Date), Date.Now) '#1194
                DownloadCount = If(Data("downloadCount")?.ToObject(Of Integer)(), 0)
                If Data("logo") IsNot Nothing AndAlso Data("logo").HasValues Then
                    If Data("logo")("thumbnailUrl") Is Nothing OrElse Data("logo")("thumbnailUrl") = "" Then
                        LogoUrl = Data("logo")("url")
                    Else
                        LogoUrl = Data("logo")("thumbnailUrl")
                    End If
                End If
                If LogoUrl = "" Then LogoUrl = Nothing
                'Type
                If Website.Contains("/mc-mods/") OrElse Website.Contains("/mod/") Then
                    Types = ResourceTypes.Mod
                ElseIf Website.Contains("/modpacks/") Then
                    Types = ResourceTypes.ModPack
                ElseIf Website.Contains("/resourcepacks/") Then
                    Types = ResourceTypes.ResourcePack
                ElseIf Website.Contains("/texture-packs/") Then
                    Types = ResourceTypes.ResourcePack
                ElseIf Website.Contains("/shaders/") Then
                    Types = ResourceTypes.Shader
                ElseIf Website.Contains("/bukkit-plugins/") OrElse Website.Contains("/plugins/") Then
                    Types = ResourceTypes.Plugin
                ElseIf Website.Contains("/worlds/") OrElse Data("classId")?.ToObject(Of Integer)() = 17 Then
                    Types = ResourceTypes.Map
                ElseIf Platform = ResourcePlatforms.BukkitDev Then
                    Types = ResourceTypes.Plugin
                Else
                    Types = ResourceTypes.DataPack
                End If
                'FileIndexes / VanillaMajorVersions / ModLoaders
                ModLoaders = ModLoaders.None
                Dim Files As New List(Of KeyValuePair(Of Integer, List(Of String))) 'FileId, GameVersions
                For Each File In If(Data("latestFiles"), New JArray)
                    Dim NewFile = ResourceVersion.FromPlatformJson(File, Types)
                    If Not NewFile.DownloadAvailable Then Continue For
                    ModLoaders = ModLoaders Or NewFile.ModLoaders
                    Dim GameVersions = If(File("gameVersions")?.ToObject(Of List(Of String)), New List(Of String))
                    If Not GameVersions.Any(Function(v) McVersion.IsStandardFormat(v)) Then Continue For
                    Files.Add(New KeyValuePair(Of Integer, List(Of String))(File("id"), GameVersions))
                Next
                For Each File In If(Data("latestFilesIndexes"), New JArray) '这俩玩意儿包含的文件不一样，见 #3599
                    Dim FileGv = File("gameVersion")?.ToString()
                    If String.IsNullOrEmpty(FileGv) OrElse Not McVersion.IsStandardFormat(FileGv) Then Continue For
                    Files.Add(New KeyValuePair(Of Integer, List(Of String))(File("fileId"), {FileGv}.ToList))
                Next
                CurseForgeFileIds = Files.Select(Function(f) f.Key).Distinct.ToList
                Drops = Files.SelectMany(Function(f) f.Value).
                    Select(Function(v) McVersion.VersionToDrop(v)).Where(Function(v) v <> 209).Distinct.OrderByDescending(Function(v) v).ToList
                'Tags
                Tags = New List(Of String)
                For Each Category In If(Data("categories"), New JArray). '镜像源 API 可能丢失此字段 (4267#issuecomment-2254590831)
                    Select(Of Integer)(Function(t) t("id")).Distinct.OrderByDescending(Function(c) c)
                    Select Case Category
                            'Mod
                        Case 406 : Tags.Add("世界元素")
                        Case 407 : Tags.Add("生物群系")
                        Case 410 : Tags.Add("维度")
                        Case 408 : Tags.Add("矿物/资源")
                        Case 409 : Tags.Add("天然结构")
                        Case 412 : Tags.Add("科技")
                        Case 415 : Tags.Add("管道/物流")
                        Case 4843 : Tags.Add("自动化")
                        Case 417 : Tags.Add("能源")
                        Case 4558 : Tags.Add("红石")
                        Case 436 : Tags.Add("食物/烹饪")
                        Case 416 : Tags.Add("农业")
                        Case 414 : Tags.Add("运输")
                        Case 420 : Tags.Add("仓储")
                        Case 419 : Tags.Add("魔法")
                        Case 422 : Tags.Add("冒险")
                        Case 424 : Tags.Add("装饰")
                        Case 411 : Tags.Add("生物")
                        Case 434 : Tags.Add("装备")
                        Case 6814 : Tags.Add("性能优化")
                        Case 9026 : Tags.Add("创造模式")
                        Case 423 : Tags.Add("信息显示")
                        Case 435 : Tags.Add("服务器")
                        Case 5191 : Tags.Add("改良")
                        Case 421 : Tags.Add("支持库")
                            '整合包
                        Case 4484 : Tags.Add("多人")
                        Case 4479 : Tags.Add("硬核")
                        Case 4483 : Tags.Add("战斗")
                        Case 4478 : Tags.Add("任务")
                        Case 4472 : Tags.Add("科技")
                        Case 4473 : Tags.Add("魔法")
                        Case 4475 : Tags.Add("冒险")
                        Case 4476 : Tags.Add("探索")
                        Case 4477 : Tags.Add("小游戏")
                        Case 4474 : Tags.Add("科幻")
                        Case 4736 : Tags.Add("空岛")
                        Case 5128 : Tags.Add("原版改良")
                        Case 4487 : Tags.Add("FTB")
                        Case 4480 : Tags.Add("基于地图")
                        Case 4481 : Tags.Add("轻量")
                        Case 4482 : Tags.Add("大型")
                            '资源包
                        Case 403 : Tags.Add("原版风")
                        Case 400 : Tags.Add("写实风")
                        Case 401 : Tags.Add("现代风")
                        Case 402 : Tags.Add("中世纪")
                        Case 399 : Tags.Add("蒸汽朋克")
                        Case 5244 : Tags.Add("含字体")
                        Case 404 : Tags.Add("动态效果")
                        Case 4465 : Tags.Add("兼容 Mod")
                        Case 393 : Tags.Add("16x")
                        Case 394 : Tags.Add("32x")
                        Case 395 : Tags.Add("64x")
                        Case 396 : Tags.Add("128x")
                        Case 397 : Tags.Add("256x")
                        Case 398 : Tags.Add("超高清")
                        Case 5193 : Tags.Add("数据包") '有这个 Tag 的项会从资源包请求中被移除
                            '光影包
                        Case 6553 : Tags.Add("写实风")
                        Case 6554 : Tags.Add("幻想风")
                        Case 6555 : Tags.Add("原版风")
                            '数据包
                        Case 6948 : Tags.Add("冒险")
                        Case 6949 : Tags.Add("幻想")
                        Case 6950 : Tags.Add("支持库")
                        Case 6952 : Tags.Add("魔法")
                        Case 6946 : Tags.Add("Mod 相关")
                        Case 6951 : Tags.Add("科技")
                        Case 6953 : Tags.Add("实用")
                            '服务端插件
                        Case 115 : Tags.Add("管理")
                        Case 116 : Tags.Add("防破坏")
                        Case 117 : Tags.Add("聊天")
                        Case 122 : Tags.Add("开发工具")
                        Case 123 : Tags.Add("经济")
                        Case 124 : Tags.Add("世界管理")
                        Case 125 : Tags.Add("性能优化")
                        Case 126 : Tags.Add("小游戏")
                        Case 127 : Tags.Add("实用")
                        Case 128 : Tags.Add("信息")
                        Case 129 : Tags.Add("游戏机制")
                        Case 130 : Tags.Add("网页管理")
                        Case 131 : Tags.Add("世界生成")
                        Case 132 : Tags.Add("冒险")
                        Case 134 : Tags.Add("传送")
                            '地图
                        Case 248 : Tags.Add("冒险")
                        Case 249 : Tags.Add("建筑创作")
                        Case 250 : Tags.Add("小游戏地图")
                        Case 251 : Tags.Add("跑酷")
                        Case 252 : Tags.Add("解谜")
                        Case 253 : Tags.Add("生存")
                        Case 4464 : Tags.Add("模组世界")
                    End Select
                Next
#End Region
            ElseIf Platform = ResourcePlatforms.Smithed Then
#Region "Smithed"
                Dim DocId = If(Data("docId")?.ToString(), If(Data("id")?.ToString(), "")).Trim()
                Dim PackObj = If(TryCast(Data("pack"), JObject), Data)
                Dim MetaObj = TryCast(Data("meta"), JObject)
                Dim DisplayObj = If(TryCast(PackObj("display"), JObject), New JObject())
                Dim RawId = If(PackObj("id")?.ToString(), DocId).Trim()
                If DocId = "" Then DocId = RawId
                Id = If(DocId.StartsWith("smithed:", StringComparison.OrdinalIgnoreCase), DocId, "smithed:" & DocId)
                Slug = If(RawId <> "", RawId, Id.Substring(8))
                RawName = If(DisplayObj("name")?.ToString(), If(Data("displayName")?.ToString(), Slug)).Trim()
                Description = If(DisplayObj("description")?.ToString(), "Smithed 原版数据包").ReplaceLineEndings(" ").Trim()
                Dim UrlsObj = TryCast(DisplayObj("urls"), JObject)
                Website = If(UrlsObj?("homepage")?.ToString(), If(UrlsObj?("source")?.ToString(), $"https://smithed.dev/packs/{Slug}")).Trim()
                If String.IsNullOrWhiteSpace(Website) Then Website = $"https://smithed.dev/packs/{Slug}"
                LogoUrl = If(DisplayObj("icon")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.DataPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(MetaObj?("stats")?("downloads")?("total")?.ToObject(Of Integer)(), 0)
                Dim UpdatedMs As Long = If(MetaObj?("stats")?("updated") IsNot Nothing, MetaObj("stats")("updated").ToObject(Of Long), 0)
                LastUpdate = If(UpdatedMs > 0, DateTimeOffset.FromUnixTimeMilliseconds(UpdatedMs).LocalDateTime, Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim VersArr = TryCast(PackObj("versions"), JArray)
                If VersArr IsNot Nothing Then
                    For Each VObj In VersArr
                        Dim SupportsArr = TryCast(VObj("supports"), JArray)
                        If SupportsArr Is Nothing Then Continue For
                        For Each Sv In SupportsArr
                            Dim VerStr = Sv.ToString().Trim()
                            If McVersion.IsStandardFormat(VerStr) Then
                                Dim Dp = McVersion.VersionToDrop(VerStr)
                                If Dp <> 209 Then DropSet.Add(Dp)
                            End If
                        Next
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Smithed"}
                Dim CatsArr = TryCast(PackObj("categories"), JArray)
                If CatsArr IsNot Nothing Then
                    For Each Cat In CatsArr
                        Select Case Cat.ToString().Trim().ToLowerInvariant()
                            Case "qol", "utility" : Tags.Add("实用")
                            Case "vanilla+", "vanilla" : Tags.Add("原版风")
                            Case "exploration", "adventure" : Tags.Add("冒险")
                            Case "technology", "tech" : Tags.Add("科技")
                            Case "magic" : Tags.Add("魔法")
                            Case "library", "api" : Tags.Add("支持库")
                            Case "worldgen" : Tags.Add("世界元素")
                            Case "extensive" : Tags.Add("大型")
                        End Select
                    Next
                End If
#End Region
            ElseIf Platform = ResourcePlatforms.Polymart Then
#Region "Polymart"
                Dim NumId = If(Data("id")?.ToString(), "").Trim()
                Id = If(NumId.StartsWith("polymart:", StringComparison.OrdinalIgnoreCase), NumId, "polymart:" & NumId)
                Slug = NumId
                RawName = If(Data("title")?.ToString(), "Polymart Plugin " & NumId).Trim()
                Description = If(Data("subtitle")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Dim RawSite = If(Data("url")?.ToString(), $"https://polymart.org/resource/{NumId}").Trim()
                Website = If(RawSite.Contains("?"), RawSite.BeforeFirst("?"), RawSite)
                LogoUrl = If(Data("thumbnailURL")?.ToString(), Data("headerURL")?.ToString())
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.Plugin
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                Dim UpdateSec As Long = 0
                If Data("lastUpdateTime") IsNot Nothing AndAlso Data("lastUpdateTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("lastUpdateTime").ToObject(Of Long)
                ElseIf Data("updates")?("latest")?("time") IsNot Nothing Then
                    UpdateSec = Data("updates")("latest")("time").ToObject(Of Long)
                ElseIf Data("creationTime") IsNot Nothing AndAlso Data("creationTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("creationTime").ToObject(Of Long)
                End If
                LastUpdate = If(UpdateSec > 0, DateTimeOffset.FromUnixTimeSeconds(UpdateSec).LocalDateTime, Date.Now)
                Dim VerTexts As New List(Of String)
                Dim McVerTok = Data("supportedMinecraftVersions")
                If McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.Array Then
                    For Each Item In CType(McVerTok, JArray)
                        VerTexts.Add(Item.ToString().Trim())
                    Next
                ElseIf McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.String Then
                    For Each Part In McVerTok.ToString().Split(","c)
                        If Not String.IsNullOrWhiteSpace(Part) Then VerTexts.Add(Part.Trim())
                    Next
                End If
                Drops = VerTexts.Where(Function(v) McVersion.IsStandardFormat(v)).
                    Select(Function(v) McVersion.VersionToDrop(v)).
                    Where(Function(d) d <> 209).Distinct().OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Polymart"}
                Dim PriceVal As Double = 0
                Double.TryParse(If(Data("price")?.ToString(), "0"), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, PriceVal)
                If PriceVal <= 0 OrElse If(Data("canDownload")?.ToObject(Of Boolean)(), False) Then
                    Tags.Add("免费")
                Else
                    Tags.Add("付费插件")
                End If
                Dim SwText = If(Data("supportedServerSoftware")?.ToString(), "")
                For Each Sw In {"Paper", "Spigot", "Purpur", "Bukkit", "Folia", "Velocity", "BungeeCord"}
                    If SwText.IndexOf(Sw, StringComparison.OrdinalIgnoreCase) >= 0 Then Tags.Add(Sw)
                Next
#End Region
            ElseIf Platform = ResourcePlatforms.FTB OrElse Platform = ResourcePlatforms.ATLauncher OrElse Platform = ResourcePlatforms.Technic Then
#Region "ThirdPartyModPacks"
                Dim RawId = If(Data("id")?.ToString(), "").Trim()
                Dim Prefix = If(Platform = ResourcePlatforms.FTB, "ftb:", If(Platform = ResourcePlatforms.ATLauncher, "atl:", "technic:"))
                Id = If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId, Prefix & RawId)
                Slug = If(Data("slug")?.ToString(), If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId.Substring(Prefix.Length), RawId))
                RawName = If(Data("name")?.ToString(), Slug).Trim()
                Description = If(Data("summary")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Website = If(Data("url")?.ToString(), "").Trim()
                LogoUrl = If(Data("iconUrl")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.ModPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                LastUpdate = If(Data("lastUpdate") IsNot Nothing AndAlso Data("lastUpdate").Type <> JTokenType.Null, Data("lastUpdate").ToObject(Of Date), Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim McVerStr = If(Data("mcVersion")?.ToString(), "").Trim()
                If McVersion.IsStandardFormat(McVerStr) Then
                    Dim Dp = McVersion.VersionToDrop(McVerStr)
                    If Dp <> 209 Then DropSet.Add(Dp)
                End If
                Dim McVersArr = TryCast(Data("mcVersions"), JArray)
                If McVersArr IsNot Nothing Then
                    For Each Item In McVersArr
                        Dim V = Item.ToString().Trim()
                        If McVersion.IsStandardFormat(V) Then
                            Dim Dp = McVersion.VersionToDrop(V)
                            If Dp <> 209 Then DropSet.Add(Dp)
                        End If
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {If(Platform = ResourcePlatforms.FTB, "FTB", If(Platform = ResourcePlatforms.ATLauncher, "ATLauncher", "Technic"))}
                Dim LatestTag = If(Data("latestVersionName")?.ToString(), "").Trim()
                If Not String.IsNullOrWhiteSpace(LatestTag) AndAlso LatestTag.Length <= 24 Then Tags.Add(LatestTag)
                '附带第三方安装元信息 JSON 字符串，写入 Tags/扩展查找或 Cache 中供详情页识别
                If Data("thirdPartyMeta") IsNot Nothing Then ThirdPartyMetaCache(Id) = Data("thirdPartyMeta").ToString()
#End Region
            ElseIf Platform = ResourcePlatforms.Hangar Then
#Region "Hangar"
                Dim Owner = If(Data("namespace")?("owner")?.ToString(), "")
                Dim ProjSlug = If(Data("namespace")?("slug")?.ToString(), "")
                Id = $"{Owner}/{ProjSlug}"
                Slug = ProjSlug
                RawName = If(Data("name")?.ToString(), ProjSlug)
                Description = If(Data("description")?.ToString(), "")
                Website = $"https://hangar.papermc.io/{Owner}/{ProjSlug}"
                Types = ResourceTypes.Plugin
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("stats")?("downloads")?.ToObject(Of Integer)(), 0)
                LastUpdate = If(Data("lastUpdated") IsNot Nothing, Data("lastUpdated").ToObject(Of Date), Date.Now)
                Dim Avatar = Data("avatarUrl")?.ToString()
                LogoUrl = If(String.IsNullOrWhiteSpace(Avatar), Nothing, Avatar)
                Tags = New List(Of String)
                Dim VersionSet As New List(Of String)
                Dim SupportedPlatforms = TryCast(Data("supportedPlatforms"), JObject)
                If SupportedPlatforms IsNot Nothing Then
                    For Each Prop In SupportedPlatforms.Properties()
                        Select Case Prop.Name.ToUpperInvariant()
                            Case "PAPER" : Tags.Add("Paper")
                            Case "VELOCITY" : Tags.Add("Velocity")
                            Case "WATERFALL" : Tags.Add("Waterfall")
                        End Select
                        Dim Arr = TryCast(Prop.Value, JArray)
                        If Arr IsNot Nothing Then
                            For Each VerTok In Arr
                                VersionSet.Add(VerTok.ToString().Trim())
                            Next
                        End If
                    Next
                End If
                Drops = VersionSet.Where(Function(v) McVersion.IsStandardFormat(v)).
                    Select(Function(v) McVersion.VersionToDrop(v)).
                    Where(Function(d) d <> 209).Distinct().OrderByDescending(Function(d) d).ToList()
                Select Case If(Data("category")?.ToString(), "").ToLowerInvariant()
                    Case "admin_tools" : Tags.Add("管理")
                    Case "chat" : Tags.Add("聊天")
                    Case "dev_tools" : Tags.Add("开发与接口")
                    Case "economy" : Tags.Add("经济")
                    Case "gameplay" : Tags.Add("游戏机制")
                    Case "games" : Tags.Add("小游戏")
                    Case "protection" : Tags.Add("防破坏")
                    Case "role_playing" : Tags.Add("冒险")
                    Case "world_management" : Tags.Add("世界管理")
                    Case "misc" : Tags.Add("实用工具")
                End Select
#End Region
                ElseIf Platform = ResourcePlatforms.PlanetMinecraft Then
#Region "PlanetMinecraft"
                Id = If(Data("id")?.ToString(), "")
                Slug = Id
                RawName = If(Data("title")?.ToString(), Id)
                Description = If(Data("description")?.ToString(), "")
                Website = If(Data("link")?.ToString(), "https://www.planetminecraft.com/")
                Types = If(Data("resType") IsNot Nothing, CType(Data("resType").ToObject(Of Integer)(), ResourceTypes), ResourceTypes.ResourcePack)
                ModLoaders = ModLoaders.None
                DownloadCount = 0
                Dim Dt As DateTime
                If DateTime.TryParse(Data("pubDate")?.ToString(), Dt) Then
                    LastUpdate = Dt
                Else
                    LastUpdate = Date.Now
                End If
                Dim Thumb = Data("thumb")?.ToString()
                LogoUrl = If(String.IsNullOrWhiteSpace(Thumb), Nothing, Thumb)
                Drops = New List(Of Integer)
                Tags = New List(Of String) From {"PMC"}
#End Region
            ElseIf Platform = ResourcePlatforms.Smithed Then
#Region "Smithed"
                Dim DocId = If(Data("docId")?.ToString(), If(Data("id")?.ToString(), "")).Trim()
                Dim PackObj = If(TryCast(Data("pack"), JObject), Data)
                Dim MetaObj = TryCast(Data("meta"), JObject)
                Dim DisplayObj = If(TryCast(PackObj("display"), JObject), New JObject())
                Dim RawId = If(PackObj("id")?.ToString(), DocId).Trim()
                If DocId = "" Then DocId = RawId
                Id = If(DocId.StartsWith("smithed:", StringComparison.OrdinalIgnoreCase), DocId, "smithed:" & DocId)
                Slug = If(RawId <> "", RawId, Id.Substring(8))
                RawName = If(DisplayObj("name")?.ToString(), If(Data("displayName")?.ToString(), Slug)).Trim()
                Description = If(DisplayObj("description")?.ToString(), "Smithed 原版数据包").ReplaceLineEndings(" ").Trim()
                Dim UrlsObj = TryCast(DisplayObj("urls"), JObject)
                Website = If(UrlsObj?("homepage")?.ToString(), If(UrlsObj?("source")?.ToString(), $"https://smithed.dev/packs/{Slug}")).Trim()
                If String.IsNullOrWhiteSpace(Website) Then Website = $"https://smithed.dev/packs/{Slug}"
                LogoUrl = If(DisplayObj("icon")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.DataPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(MetaObj?("stats")?("downloads")?("total")?.ToObject(Of Integer)(), 0)
                Dim UpdatedMs As Long = If(MetaObj?("stats")?("updated") IsNot Nothing, MetaObj("stats")("updated").ToObject(Of Long), 0)
                LastUpdate = If(UpdatedMs > 0, DateTimeOffset.FromUnixTimeMilliseconds(UpdatedMs).LocalDateTime, Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim VersArr = TryCast(PackObj("versions"), JArray)
                If VersArr IsNot Nothing Then
                    For Each VObj In VersArr
                        Dim SupportsArr = TryCast(VObj("supports"), JArray)
                        If SupportsArr Is Nothing Then Continue For
                        For Each Sv In SupportsArr
                            Dim VerStr = Sv.ToString().Trim()
                            If McVersion.IsStandardFormat(VerStr) Then
                                Dim Dp = McVersion.VersionToDrop(VerStr)
                                If Dp <> 209 Then DropSet.Add(Dp)
                            End If
                        Next
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Smithed"}
                Dim CatsArr = TryCast(PackObj("categories"), JArray)
                If CatsArr IsNot Nothing Then
                    For Each Cat In CatsArr
                        Select Case Cat.ToString().Trim().ToLowerInvariant()
                            Case "qol", "utility" : Tags.Add("实用")
                            Case "vanilla+", "vanilla" : Tags.Add("原版风")
                            Case "exploration", "adventure" : Tags.Add("冒险")
                            Case "technology", "tech" : Tags.Add("科技")
                            Case "magic" : Tags.Add("魔法")
                            Case "library", "api" : Tags.Add("支持库")
                            Case "worldgen" : Tags.Add("世界元素")
                            Case "extensive" : Tags.Add("大型")
                        End Select
                    Next
                End If
#End Region
            ElseIf Platform = ResourcePlatforms.Polymart Then
#Region "Polymart"
                Dim NumId = If(Data("id")?.ToString(), "").Trim()
                Id = If(NumId.StartsWith("polymart:", StringComparison.OrdinalIgnoreCase), NumId, "polymart:" & NumId)
                Slug = NumId
                RawName = If(Data("title")?.ToString(), "Polymart Plugin " & NumId).Trim()
                Description = If(Data("subtitle")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Dim RawSite = If(Data("url")?.ToString(), $"https://polymart.org/resource/{NumId}").Trim()
                Website = If(RawSite.Contains("?"), RawSite.BeforeFirst("?"), RawSite)
                LogoUrl = If(Data("thumbnailURL")?.ToString(), Data("headerURL")?.ToString())
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.Plugin
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                Dim UpdateSec As Long = 0
                If Data("lastUpdateTime") IsNot Nothing AndAlso Data("lastUpdateTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("lastUpdateTime").ToObject(Of Long)
                ElseIf Data("updates")?("latest")?("time") IsNot Nothing Then
                    UpdateSec = Data("updates")("latest")("time").ToObject(Of Long)
                ElseIf Data("creationTime") IsNot Nothing AndAlso Data("creationTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("creationTime").ToObject(Of Long)
                End If
                LastUpdate = If(UpdateSec > 0, DateTimeOffset.FromUnixTimeSeconds(UpdateSec).LocalDateTime, Date.Now)
                Dim VerTexts As New List(Of String)
                Dim McVerTok = Data("supportedMinecraftVersions")
                If McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.Array Then
                    For Each Item In CType(McVerTok, JArray)
                        VerTexts.Add(Item.ToString().Trim())
                    Next
                ElseIf McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.String Then
                    For Each Part In McVerTok.ToString().Split(","c)
                        If Not String.IsNullOrWhiteSpace(Part) Then VerTexts.Add(Part.Trim())
                    Next
                End If
                Drops = VerTexts.Where(Function(v) McVersion.IsStandardFormat(v)).
                    Select(Function(v) McVersion.VersionToDrop(v)).
                    Where(Function(d) d <> 209).Distinct().OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Polymart"}
                Dim PriceVal As Double = 0
                Double.TryParse(If(Data("price")?.ToString(), "0"), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, PriceVal)
                If PriceVal <= 0 OrElse If(Data("canDownload")?.ToObject(Of Boolean)(), False) Then
                    Tags.Add("免费")
                Else
                    Tags.Add("付费插件")
                End If
                Dim SwText = If(Data("supportedServerSoftware")?.ToString(), "")
                For Each Sw In {"Paper", "Spigot", "Purpur", "Bukkit", "Folia", "Velocity", "BungeeCord"}
                    If SwText.IndexOf(Sw, StringComparison.OrdinalIgnoreCase) >= 0 Then Tags.Add(Sw)
                Next
#End Region
            ElseIf Platform = ResourcePlatforms.FTB OrElse Platform = ResourcePlatforms.ATLauncher OrElse Platform = ResourcePlatforms.Technic Then
#Region "ThirdPartyModPacks"
                Dim RawId = If(Data("id")?.ToString(), "").Trim()
                Dim Prefix = If(Platform = ResourcePlatforms.FTB, "ftb:", If(Platform = ResourcePlatforms.ATLauncher, "atl:", "technic:"))
                Id = If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId, Prefix & RawId)
                Slug = If(Data("slug")?.ToString(), If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId.Substring(Prefix.Length), RawId))
                RawName = If(Data("name")?.ToString(), Slug).Trim()
                Description = If(Data("summary")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Website = If(Data("url")?.ToString(), "").Trim()
                LogoUrl = If(Data("iconUrl")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.ModPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                LastUpdate = If(Data("lastUpdate") IsNot Nothing AndAlso Data("lastUpdate").Type <> JTokenType.Null, Data("lastUpdate").ToObject(Of Date), Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim McVerStr = If(Data("mcVersion")?.ToString(), "").Trim()
                If McVersion.IsStandardFormat(McVerStr) Then
                    Dim Dp = McVersion.VersionToDrop(McVerStr)
                    If Dp <> 209 Then DropSet.Add(Dp)
                End If
                Dim McVersArr = TryCast(Data("mcVersions"), JArray)
                If McVersArr IsNot Nothing Then
                    For Each Item In McVersArr
                        Dim V = Item.ToString().Trim()
                        If McVersion.IsStandardFormat(V) Then
                            Dim Dp = McVersion.VersionToDrop(V)
                            If Dp <> 209 Then DropSet.Add(Dp)
                        End If
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {If(Platform = ResourcePlatforms.FTB, "FTB", If(Platform = ResourcePlatforms.ATLauncher, "ATLauncher", "Technic"))}
                Dim LatestTag = If(Data("latestVersionName")?.ToString(), "").Trim()
                If Not String.IsNullOrWhiteSpace(LatestTag) AndAlso LatestTag.Length <= 24 Then Tags.Add(LatestTag)
                '附带第三方安装元信息 JSON 字符串，写入 Tags/扩展查找或 Cache 中供详情页识别
                If Data("thirdPartyMeta") IsNot Nothing Then ThirdPartyMetaCache(Id) = Data("thirdPartyMeta").ToString()
#End Region
            ElseIf Platform = ResourcePlatforms.GitHub Then
#Region "GitHub"
                Dim FullName = If(Data("full_name")?.ToString(), If(Data("name")?.ToString(), ""))
                Id = "gh:" & FullName
                Slug = FullName
                RawName = If(Data("name")?.ToString(), FullName)
                Description = If(Data("description")?.ToString(), "")
                Website = If(Data("html_url")?.ToString(), $"https://github.com/{FullName}")
                Types = If(Data("_resType") IsNot Nothing, CType(Data("_resType").ToObject(Of Integer)(), ResourceTypes), ResourceTypes.Mod)
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("stargazers_count")?.ToObject(Of Integer)(), 0)
                Dim PushedRaw = If(Data("pushed_at")?.ToString(), Data("updated_at")?.ToString())
                Dim Dt As DateTime
                If DateTime.TryParse(PushedRaw, Dt) Then
                    LastUpdate = Dt.ToLocalTime()
                Else
                    LastUpdate = Date.Now
                End If
                Dim Avatar = Data("owner")?("avatar_url")?.ToString()
                LogoUrl = If(String.IsNullOrWhiteSpace(Avatar), Nothing, Avatar)
                Drops = New List(Of Integer)
                Tags = New List(Of String) From {"GitHub"}
                Dim Lang = Data("language")?.ToString()
                If Not String.IsNullOrWhiteSpace(Lang) Then Tags.Add(Lang)
#End Region
            ElseIf Platform = ResourcePlatforms.Smithed Then
#Region "Smithed"
                Dim DocId = If(Data("docId")?.ToString(), If(Data("id")?.ToString(), "")).Trim()
                Dim PackObj = If(TryCast(Data("pack"), JObject), Data)
                Dim MetaObj = TryCast(Data("meta"), JObject)
                Dim DisplayObj = If(TryCast(PackObj("display"), JObject), New JObject())
                Dim RawId = If(PackObj("id")?.ToString(), DocId).Trim()
                If DocId = "" Then DocId = RawId
                Id = If(DocId.StartsWith("smithed:", StringComparison.OrdinalIgnoreCase), DocId, "smithed:" & DocId)
                Slug = If(RawId <> "", RawId, Id.Substring(8))
                RawName = If(DisplayObj("name")?.ToString(), If(Data("displayName")?.ToString(), Slug)).Trim()
                Description = If(DisplayObj("description")?.ToString(), "Smithed 原版数据包").ReplaceLineEndings(" ").Trim()
                Dim UrlsObj = TryCast(DisplayObj("urls"), JObject)
                Website = If(UrlsObj?("homepage")?.ToString(), If(UrlsObj?("source")?.ToString(), $"https://smithed.dev/packs/{Slug}")).Trim()
                If String.IsNullOrWhiteSpace(Website) Then Website = $"https://smithed.dev/packs/{Slug}"
                LogoUrl = If(DisplayObj("icon")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.DataPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(MetaObj?("stats")?("downloads")?("total")?.ToObject(Of Integer)(), 0)
                Dim UpdatedMs As Long = If(MetaObj?("stats")?("updated") IsNot Nothing, MetaObj("stats")("updated").ToObject(Of Long), 0)
                LastUpdate = If(UpdatedMs > 0, DateTimeOffset.FromUnixTimeMilliseconds(UpdatedMs).LocalDateTime, Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim VersArr = TryCast(PackObj("versions"), JArray)
                If VersArr IsNot Nothing Then
                    For Each VObj In VersArr
                        Dim SupportsArr = TryCast(VObj("supports"), JArray)
                        If SupportsArr Is Nothing Then Continue For
                        For Each Sv In SupportsArr
                            Dim VerStr = Sv.ToString().Trim()
                            If McVersion.IsStandardFormat(VerStr) Then
                                Dim Dp = McVersion.VersionToDrop(VerStr)
                                If Dp <> 209 Then DropSet.Add(Dp)
                            End If
                        Next
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Smithed"}
                Dim CatsArr = TryCast(PackObj("categories"), JArray)
                If CatsArr IsNot Nothing Then
                    For Each Cat In CatsArr
                        Select Case Cat.ToString().Trim().ToLowerInvariant()
                            Case "qol", "utility" : Tags.Add("实用")
                            Case "vanilla+", "vanilla" : Tags.Add("原版风")
                            Case "exploration", "adventure" : Tags.Add("冒险")
                            Case "technology", "tech" : Tags.Add("科技")
                            Case "magic" : Tags.Add("魔法")
                            Case "library", "api" : Tags.Add("支持库")
                            Case "worldgen" : Tags.Add("世界元素")
                            Case "extensive" : Tags.Add("大型")
                        End Select
                    Next
                End If
#End Region
            ElseIf Platform = ResourcePlatforms.Polymart Then
#Region "Polymart"
                Dim NumId = If(Data("id")?.ToString(), "").Trim()
                Id = If(NumId.StartsWith("polymart:", StringComparison.OrdinalIgnoreCase), NumId, "polymart:" & NumId)
                Slug = NumId
                RawName = If(Data("title")?.ToString(), "Polymart Plugin " & NumId).Trim()
                Description = If(Data("subtitle")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Dim RawSite = If(Data("url")?.ToString(), $"https://polymart.org/resource/{NumId}").Trim()
                Website = If(RawSite.Contains("?"), RawSite.BeforeFirst("?"), RawSite)
                LogoUrl = If(Data("thumbnailURL")?.ToString(), Data("headerURL")?.ToString())
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.Plugin
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                Dim UpdateSec As Long = 0
                If Data("lastUpdateTime") IsNot Nothing AndAlso Data("lastUpdateTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("lastUpdateTime").ToObject(Of Long)
                ElseIf Data("updates")?("latest")?("time") IsNot Nothing Then
                    UpdateSec = Data("updates")("latest")("time").ToObject(Of Long)
                ElseIf Data("creationTime") IsNot Nothing AndAlso Data("creationTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("creationTime").ToObject(Of Long)
                End If
                LastUpdate = If(UpdateSec > 0, DateTimeOffset.FromUnixTimeSeconds(UpdateSec).LocalDateTime, Date.Now)
                Dim VerTexts As New List(Of String)
                Dim McVerTok = Data("supportedMinecraftVersions")
                If McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.Array Then
                    For Each Item In CType(McVerTok, JArray)
                        VerTexts.Add(Item.ToString().Trim())
                    Next
                ElseIf McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.String Then
                    For Each Part In McVerTok.ToString().Split(","c)
                        If Not String.IsNullOrWhiteSpace(Part) Then VerTexts.Add(Part.Trim())
                    Next
                End If
                Drops = VerTexts.Where(Function(v) McVersion.IsStandardFormat(v)).
                    Select(Function(v) McVersion.VersionToDrop(v)).
                    Where(Function(d) d <> 209).Distinct().OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Polymart"}
                Dim PriceVal As Double = 0
                Double.TryParse(If(Data("price")?.ToString(), "0"), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, PriceVal)
                If PriceVal <= 0 OrElse If(Data("canDownload")?.ToObject(Of Boolean)(), False) Then
                    Tags.Add("免费")
                Else
                    Tags.Add("付费插件")
                End If
                Dim SwText = If(Data("supportedServerSoftware")?.ToString(), "")
                For Each Sw In {"Paper", "Spigot", "Purpur", "Bukkit", "Folia", "Velocity", "BungeeCord"}
                    If SwText.IndexOf(Sw, StringComparison.OrdinalIgnoreCase) >= 0 Then Tags.Add(Sw)
                Next
#End Region
            ElseIf Platform = ResourcePlatforms.FTB OrElse Platform = ResourcePlatforms.ATLauncher OrElse Platform = ResourcePlatforms.Technic Then
#Region "ThirdPartyModPacks"
                Dim RawId = If(Data("id")?.ToString(), "").Trim()
                Dim Prefix = If(Platform = ResourcePlatforms.FTB, "ftb:", If(Platform = ResourcePlatforms.ATLauncher, "atl:", "technic:"))
                Id = If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId, Prefix & RawId)
                Slug = If(Data("slug")?.ToString(), If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId.Substring(Prefix.Length), RawId))
                RawName = If(Data("name")?.ToString(), Slug).Trim()
                Description = If(Data("summary")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Website = If(Data("url")?.ToString(), "").Trim()
                LogoUrl = If(Data("iconUrl")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.ModPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                LastUpdate = If(Data("lastUpdate") IsNot Nothing AndAlso Data("lastUpdate").Type <> JTokenType.Null, Data("lastUpdate").ToObject(Of Date), Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim McVerStr = If(Data("mcVersion")?.ToString(), "").Trim()
                If McVersion.IsStandardFormat(McVerStr) Then
                    Dim Dp = McVersion.VersionToDrop(McVerStr)
                    If Dp <> 209 Then DropSet.Add(Dp)
                End If
                Dim McVersArr = TryCast(Data("mcVersions"), JArray)
                If McVersArr IsNot Nothing Then
                    For Each Item In McVersArr
                        Dim V = Item.ToString().Trim()
                        If McVersion.IsStandardFormat(V) Then
                            Dim Dp = McVersion.VersionToDrop(V)
                            If Dp <> 209 Then DropSet.Add(Dp)
                        End If
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {If(Platform = ResourcePlatforms.FTB, "FTB", If(Platform = ResourcePlatforms.ATLauncher, "ATLauncher", "Technic"))}
                Dim LatestTag = If(Data("latestVersionName")?.ToString(), "").Trim()
                If Not String.IsNullOrWhiteSpace(LatestTag) AndAlso LatestTag.Length <= 24 Then Tags.Add(LatestTag)
                '附带第三方安装元信息 JSON 字符串，写入 Tags/扩展查找或 Cache 中供详情页识别
                If Data("thirdPartyMeta") IsNot Nothing Then ThirdPartyMetaCache(Id) = Data("thirdPartyMeta").ToString()
#End Region
            ElseIf Platform = ResourcePlatforms.SpigotMC Then
#Region "SpigotMC"
                Dim NumId = If(Data("id")?.ToString(), "")
                Id = "spigot:" & NumId
                Slug = NumId
                RawName = If(Data("name")?.ToString(), NumId)
                Description = If(Data("tag")?.ToString(), "")
                Website = $"https://www.spigotmc.org/resources/{NumId}/"
                Types = ResourceTypes.Plugin
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                Dim UpdateSec As Long = If(Data("updateDate") IsNot Nothing, Data("updateDate").ToObject(Of Long), 0)
                LastUpdate = If(UpdateSec > 0, DateTimeOffset.FromUnixTimeSeconds(UpdateSec).LocalDateTime, Date.Now)
                LogoUrl = Nothing
                Dim IconObj = TryCast(Data("icon"), JObject)
                Dim IconBase64 = IconObj?("data")?.ToString()
                If Not String.IsNullOrWhiteSpace(IconBase64) AndAlso NumId <> "" Then
                    Try
                        Dim RawB64 = If(IconBase64.Contains(","), IconBase64.AfterFirst(","), IconBase64)
                        Dim Bytes = Convert.FromBase64String(RawB64)
                        If Bytes IsNot Nothing AndAlso Bytes.Length >= 8 Then
                            Dim IconDir = PathTemp & "Cache\SpigetIcon\"
                            DirectoryUtils.Create(IconDir)
                            Dim IconPath = IconDir & NumId & ".png"
                            If Not File.Exists(IconPath) OrElse New FileInfo(IconPath).Length = 0 Then
                                File.WriteAllBytes(IconPath, Bytes)
                            End If
                            LogoUrl = IconPath
                        End If
                    Catch
                        LogoUrl = Nothing
                    End Try
                End If
                If LogoUrl Is Nothing Then
                    Dim IconUrlRaw = IconObj?("url")?.ToString()
                    If Not String.IsNullOrWhiteSpace(IconUrlRaw) AndAlso IconUrlRaw.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then
                        LogoUrl = IconUrlRaw
                    End If
                End If
                Dim TestedArr = TryCast(Data("testedVersions"), JArray)
                Drops = If(TestedArr IsNot Nothing,
                    TestedArr.Select(Function(t) t.ToString().Trim()).
                        Where(Function(v) McVersion.IsStandardFormat(v)).
                        Select(Function(v) McVersion.VersionToDrop(v)).
                        Where(Function(d) d <> 209).Distinct().OrderByDescending(Function(d) d).ToList(),
                    New List(Of Integer))
                Tags = New List(Of String) From {"Spigot"}
                If If(Data("premium")?.ToObject(Of Boolean)(), False) Then Tags.Add("付费插件")
                If If(Data("external")?.ToObject(Of Boolean)(), False) Then Tags.Add("外链")
                Dim CatId As Integer = If(Data("category")?("id") IsNot Nothing, Data("category")("id").ToObject(Of Integer), 0)
                Select Case CatId
                    Case 5, 10 : Tags.Add("传送")
                    Case 6, 11, 14 : Tags.Add("聊天")
                    Case 7, 12, 15 : Tags.Add("实用工具")
                    Case 9, 26 : Tags.Add("支持库")
                    Case 17 : Tags.Add("娱乐")
                    Case 18 : Tags.Add("世界管理")
                    Case 22 : Tags.Add("游戏机制")
                    Case 23 : Tags.Add("经济")
                    Case 24 : Tags.Add("小游戏")
                    Case 25 : Tags.Add("Skript")
                    Case 27 : Tags.Add("网页管理")
                End Select
#End Region
            ElseIf Platform = ResourcePlatforms.Smithed Then
#Region "Smithed"
                Dim DocId = If(Data("docId")?.ToString(), If(Data("id")?.ToString(), "")).Trim()
                Dim PackObj = If(TryCast(Data("pack"), JObject), Data)
                Dim MetaObj = TryCast(Data("meta"), JObject)
                Dim DisplayObj = If(TryCast(PackObj("display"), JObject), New JObject())
                Dim RawId = If(PackObj("id")?.ToString(), DocId).Trim()
                If DocId = "" Then DocId = RawId
                Id = If(DocId.StartsWith("smithed:", StringComparison.OrdinalIgnoreCase), DocId, "smithed:" & DocId)
                Slug = If(RawId <> "", RawId, Id.Substring(8))
                RawName = If(DisplayObj("name")?.ToString(), If(Data("displayName")?.ToString(), Slug)).Trim()
                Description = If(DisplayObj("description")?.ToString(), "Smithed 原版数据包").ReplaceLineEndings(" ").Trim()
                Dim UrlsObj = TryCast(DisplayObj("urls"), JObject)
                Website = If(UrlsObj?("homepage")?.ToString(), If(UrlsObj?("source")?.ToString(), $"https://smithed.dev/packs/{Slug}")).Trim()
                If String.IsNullOrWhiteSpace(Website) Then Website = $"https://smithed.dev/packs/{Slug}"
                LogoUrl = If(DisplayObj("icon")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.DataPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(MetaObj?("stats")?("downloads")?("total")?.ToObject(Of Integer)(), 0)
                Dim UpdatedMs As Long = If(MetaObj?("stats")?("updated") IsNot Nothing, MetaObj("stats")("updated").ToObject(Of Long), 0)
                LastUpdate = If(UpdatedMs > 0, DateTimeOffset.FromUnixTimeMilliseconds(UpdatedMs).LocalDateTime, Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim VersArr = TryCast(PackObj("versions"), JArray)
                If VersArr IsNot Nothing Then
                    For Each VObj In VersArr
                        Dim SupportsArr = TryCast(VObj("supports"), JArray)
                        If SupportsArr Is Nothing Then Continue For
                        For Each Sv In SupportsArr
                            Dim VerStr = Sv.ToString().Trim()
                            If McVersion.IsStandardFormat(VerStr) Then
                                Dim Dp = McVersion.VersionToDrop(VerStr)
                                If Dp <> 209 Then DropSet.Add(Dp)
                            End If
                        Next
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Smithed"}
                Dim CatsArr = TryCast(PackObj("categories"), JArray)
                If CatsArr IsNot Nothing Then
                    For Each Cat In CatsArr
                        Select Case Cat.ToString().Trim().ToLowerInvariant()
                            Case "qol", "utility" : Tags.Add("实用")
                            Case "vanilla+", "vanilla" : Tags.Add("原版风")
                            Case "exploration", "adventure" : Tags.Add("冒险")
                            Case "technology", "tech" : Tags.Add("科技")
                            Case "magic" : Tags.Add("魔法")
                            Case "library", "api" : Tags.Add("支持库")
                            Case "worldgen" : Tags.Add("世界元素")
                            Case "extensive" : Tags.Add("大型")
                        End Select
                    Next
                End If
#End Region
            ElseIf Platform = ResourcePlatforms.Polymart Then
#Region "Polymart"
                Dim NumId = If(Data("id")?.ToString(), "").Trim()
                Id = If(NumId.StartsWith("polymart:", StringComparison.OrdinalIgnoreCase), NumId, "polymart:" & NumId)
                Slug = NumId
                RawName = If(Data("title")?.ToString(), "Polymart Plugin " & NumId).Trim()
                Description = If(Data("subtitle")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Dim RawSite = If(Data("url")?.ToString(), $"https://polymart.org/resource/{NumId}").Trim()
                Website = If(RawSite.Contains("?"), RawSite.BeforeFirst("?"), RawSite)
                LogoUrl = If(Data("thumbnailURL")?.ToString(), Data("headerURL")?.ToString())
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.Plugin
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                Dim UpdateSec As Long = 0
                If Data("lastUpdateTime") IsNot Nothing AndAlso Data("lastUpdateTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("lastUpdateTime").ToObject(Of Long)
                ElseIf Data("updates")?("latest")?("time") IsNot Nothing Then
                    UpdateSec = Data("updates")("latest")("time").ToObject(Of Long)
                ElseIf Data("creationTime") IsNot Nothing AndAlso Data("creationTime").Type <> JTokenType.Null Then
                    UpdateSec = Data("creationTime").ToObject(Of Long)
                End If
                LastUpdate = If(UpdateSec > 0, DateTimeOffset.FromUnixTimeSeconds(UpdateSec).LocalDateTime, Date.Now)
                Dim VerTexts As New List(Of String)
                Dim McVerTok = Data("supportedMinecraftVersions")
                If McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.Array Then
                    For Each Item In CType(McVerTok, JArray)
                        VerTexts.Add(Item.ToString().Trim())
                    Next
                ElseIf McVerTok IsNot Nothing AndAlso McVerTok.Type = JTokenType.String Then
                    For Each Part In McVerTok.ToString().Split(","c)
                        If Not String.IsNullOrWhiteSpace(Part) Then VerTexts.Add(Part.Trim())
                    Next
                End If
                Drops = VerTexts.Where(Function(v) McVersion.IsStandardFormat(v)).
                    Select(Function(v) McVersion.VersionToDrop(v)).
                    Where(Function(d) d <> 209).Distinct().OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {"Polymart"}
                Dim PriceVal As Double = 0
                Double.TryParse(If(Data("price")?.ToString(), "0"), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, PriceVal)
                If PriceVal <= 0 OrElse If(Data("canDownload")?.ToObject(Of Boolean)(), False) Then
                    Tags.Add("免费")
                Else
                    Tags.Add("付费插件")
                End If
                Dim SwText = If(Data("supportedServerSoftware")?.ToString(), "")
                For Each Sw In {"Paper", "Spigot", "Purpur", "Bukkit", "Folia", "Velocity", "BungeeCord"}
                    If SwText.IndexOf(Sw, StringComparison.OrdinalIgnoreCase) >= 0 Then Tags.Add(Sw)
                Next
#End Region
            ElseIf Platform = ResourcePlatforms.FTB OrElse Platform = ResourcePlatforms.ATLauncher OrElse Platform = ResourcePlatforms.Technic Then
#Region "ThirdPartyModPacks"
                Dim RawId = If(Data("id")?.ToString(), "").Trim()
                Dim Prefix = If(Platform = ResourcePlatforms.FTB, "ftb:", If(Platform = ResourcePlatforms.ATLauncher, "atl:", "technic:"))
                Id = If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId, Prefix & RawId)
                Slug = If(Data("slug")?.ToString(), If(RawId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), RawId.Substring(Prefix.Length), RawId))
                RawName = If(Data("name")?.ToString(), Slug).Trim()
                Description = If(Data("summary")?.ToString(), "").ReplaceLineEndings(" ").Trim()
                Website = If(Data("url")?.ToString(), "").Trim()
                LogoUrl = If(Data("iconUrl")?.ToString(), Nothing)
                If String.IsNullOrWhiteSpace(LogoUrl) OrElse Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then LogoUrl = Nothing
                Types = ResourceTypes.ModPack
                ModLoaders = ModLoaders.None
                DownloadCount = If(Data("downloads")?.ToObject(Of Integer)(), 0)
                LastUpdate = If(Data("lastUpdate") IsNot Nothing AndAlso Data("lastUpdate").Type <> JTokenType.Null, Data("lastUpdate").ToObject(Of Date), Date.Now)
                Dim DropSet As New HashSet(Of Integer)
                Dim McVerStr = If(Data("mcVersion")?.ToString(), "").Trim()
                If McVersion.IsStandardFormat(McVerStr) Then
                    Dim Dp = McVersion.VersionToDrop(McVerStr)
                    If Dp <> 209 Then DropSet.Add(Dp)
                End If
                Dim McVersArr = TryCast(Data("mcVersions"), JArray)
                If McVersArr IsNot Nothing Then
                    For Each Item In McVersArr
                        Dim V = Item.ToString().Trim()
                        If McVersion.IsStandardFormat(V) Then
                            Dim Dp = McVersion.VersionToDrop(V)
                            If Dp <> 209 Then DropSet.Add(Dp)
                        End If
                    Next
                End If
                Drops = DropSet.OrderByDescending(Function(d) d).ToList()
                Tags = New List(Of String) From {If(Platform = ResourcePlatforms.FTB, "FTB", If(Platform = ResourcePlatforms.ATLauncher, "ATLauncher", "Technic"))}
                Dim LatestTag = If(Data("latestVersionName")?.ToString(), "").Trim()
                If Not String.IsNullOrWhiteSpace(LatestTag) AndAlso LatestTag.Length <= 24 Then Tags.Add(LatestTag)
                '附带第三方安装元信息 JSON 字符串，写入 Tags/扩展查找或 Cache 中供详情页识别
                If Data("thirdPartyMeta") IsNot Nothing Then ThirdPartyMetaCache(Id) = Data("thirdPartyMeta").ToString()
#End Region
            Else
#Region "Modrinth"
                '简单信息
                Id = If(Data("project_id"), Data("id")) '两个 API 会返回的 key 不一样
                Slug = Data("slug")
                RawName = Data("title")
                Description = Data("description")
                LastUpdate = If(Data("date_modified"), Data("updated"))
                DownloadCount = Data("downloads")
                LogoUrl = Data("icon_url")
                If LogoUrl = "" Then LogoUrl = Nothing
                Website = $"https://modrinth.com/{Data("project_type")}/{Slug}"
                'GameVersions
                '搜索结果的键为 versions，获取特定工程的键为 game_versions
                UnsafeGameVersions = If(CType(If(Data("game_versions"), Data("versions")), JArray), New JArray).Select(Function(v) v.ToString).Distinct.ToList
                Drops = UnsafeGameVersions.Select(Function(v) McVersion.VersionToDrop(v)).Where(Function(v) v <> 209).Distinct.OrderByDescending(Function(v) v).ToList
                'Type
                Select Case Data("project_type").ToString
                    Case "modpack" : Types = ResourceTypes.ModPack
                    Case "resourcepack" : Types = ResourceTypes.ResourcePack
                    Case "shader" : Types = ResourceTypes.Shader
                    Case "plugin" : Types = ResourceTypes.Plugin
                    Case Else : Types = ResourceTypes.Mod 'Modrinth 将数据包标为 Mod，但 categories 字段里有 datapack
                End Select
                'Tags & ModLoaders
                Tags = New List(Of String)
                ModLoaders = ModLoaders.None
                For Each Category In If(Data("loaders")?.Select(Function(t) t.ToString), {}).Concat(If(Data("categories")?.Select(Function(t) t.ToString), {}))
                    For Each Loader In EnumUtils.GetAllFlags(Of ModLoaders)()
                        If Category = Loader.ToString.Lower Then
                            ModLoaders = ModLoaders Or Loader
                            Exit For
                        End If
                    Next
                Next
                For Each Category In If(Data("categories")?.Select(Function(t) t.ToString), {})
                    Select Case Category
                        Case "datapack" : Types = ResourceTypes.DataPack
                            '共用
                        Case "technology" : Tags.Add("科技")
                        Case "magic" : Tags.Add("魔法")
                        Case "adventure" : Tags.Add("冒险")
                        Case "utility" : Tags.Add("实用")
                        Case "optimization" : Tags.Add("性能优化")
                        Case "vanilla-like" : Tags.Add("原版风")
                        Case "realistic" : Tags.Add("写实风")
                            'Mod/数据包
                        Case "worldgen" : Tags.Add("世界元素")
                        Case "food" : Tags.Add("食物/烹饪")
                        Case "game-mechanics" : Tags.Add("游戏机制")
                        Case "transportation" : Tags.Add("运输")
                        Case "storage" : Tags.Add("仓储")
                        Case "decoration" : If Types <> ResourceTypes.ResourcePack Then Tags.Add("装饰")
                        Case "mobs" : If Types <> ResourceTypes.ResourcePack Then Tags.Add("生物")
                        Case "equipment" : If Types <> ResourceTypes.ResourcePack Then Tags.Add("装备")
                        Case "social" : Tags.Add("服务器")
                        Case "library" : Tags.Add("支持库")
                            '整合包
                        Case "multiplayer" : Tags.Add("多人")
                        Case "challenging" : Tags.Add("硬核")
                        Case "combat" : Tags.Add("战斗")
                        Case "quests" : Tags.Add("任务")
                        Case "kitchen-sink" : Tags.Add("水槽包")
                        Case "lightweight" : Tags.Add("轻量")
                            '资源包
                        Case "simplistic" : Tags.Add("简洁")
                        Case "combat" : Tags.Add("战斗")
                        Case "tweaks" : Tags.Add("改良")

                        Case "8x-" : Tags.Add("极简")
                        Case "16x" : Tags.Add("16x")
                        Case "32x" : Tags.Add("32x")
                        Case "48x" : Tags.Add("48x")
                        Case "64x" : Tags.Add("64x")
                        Case "128x" : Tags.Add("128x")
                        Case "256x" : Tags.Add("256x")
                        Case "512x+" : Tags.Add("超高清")

                        Case "audio" : Tags.Add("含声音")
                        Case "fonts" : Tags.Add("含字体")
                        Case "models" : Tags.Add("含模型")
                        Case "gui" : Tags.Add("含 UI")
                        Case "locale" : Tags.Add("含语言")
                        Case "core-shaders" : Tags.Add("核心着色器")
                        Case "modded" : Tags.Add("兼容 Mod")
                            '光影包
                        Case "fantasy" : Tags.Add("幻想风")
                        Case "semi-realistic" : Tags.Add("半写实风")
                        Case "cartoon" : Tags.Add("卡通风")
                            '暂时不添加性能负荷 Tag
                            'Case "potato" : Tags.Add("极低")
                            'Case "low" : Tags.Add("低")
                            'Case "medium" : Tags.Add("中")
                            'Case "high" : Tags.Add("高")
                        Case "colored-lighting" : Tags.Add("彩色光照")
                        Case "path-tracing" : Tags.Add("路径追踪")
                        Case "pbr" : Tags.Add("PBR")
                        Case "reflections" : Tags.Add("反射")

                        Case "iris" : Tags.Add("Iris")
                        Case "optifine" : Tags.Add("OptiFine")
                        Case "vanilla" : Tags.Add("原版可用")
                            '服务端插件
                        Case "paper" : Tags.Add("Paper")
                        Case "purpur" : Tags.Add("Purpur")
                        Case "spigot" : Tags.Add("Spigot")
                        Case "bukkit" : Tags.Add("Bukkit")
                        Case "folia" : Tags.Add("Folia")
                        Case "management" : Tags.Add("管理")
                        Case "economy" : Tags.Add("经济")
                        Case "world-management" : Tags.Add("世界管理")
                        Case "chat" : Tags.Add("聊天")
                        Case "minigame" : Tags.Add("小游戏")
                        Case "cursed" : Tags.Add("整活")
                    End Select
                Next
                If Types = ResourceTypes.DataPack AndAlso ModLoaders <> ModLoaders.None Then Types = ResourceTypes.DataPack Or ResourceTypes.Mod
                Dim RawCatsLower = If(Data("loaders")?.Select(Function(t) t.ToString.Lower), {}).Concat(If(Data("categories")?.Select(Function(t) t.ToString.Lower), {}))
                If RawCatsLower.Intersect({"paper", "purpur"}).Any() Then
                    If Types = ResourceTypes.Mod Then Types = Types Or ResourceTypes.Plugin
                End If
#End Region
            End If
            If Not Tags.Any() Then Tags.Add("其他")
            Tags = Tags.Distinct().ToList()
            Tags.Sort()
        End If
        '保存缓存
        Cache(Id) = Me
    End Sub
    ''' <summary>
    ''' 从工程 ID 联网获取对应工程的信息。
    ''' </summary>
    Public Shared Function FromProjectId(ProjectId As String, Platform As ResourcePlatforms) As ResourceProject
        If Not Platform.Flags.IsSingle Then Throw New ArgumentException($"必须指定单一平台，当前值为 {Platform}")
        If Cache.ContainsKey(ProjectId) Then '存在缓存
            Return Cache(ProjectId)
        ElseIf Platform = ResourcePlatforms.CurseForge OrElse Platform = ResourcePlatforms.BukkitDev Then 'CurseForge / BukkitDev
            Return New ResourceProject(DlModRequest("https://api.curseforge.com/v1/mods/" & ProjectId)("data"), Platform)
        ElseIf Platform = ResourcePlatforms.Hangar Then 'Hangar
            Return New ResourceProject(DlModRequest("https://hangar.papermc.io/api/v1/projects/" & ProjectId), ResourcePlatforms.Hangar)
        ElseIf Platform = ResourcePlatforms.SpigotMC Then 'SpigotMC
            Dim RawId = If(ProjectId.StartsWith("spigot:", StringComparison.OrdinalIgnoreCase), ProjectId.Substring(7), ProjectId)
            Return New ResourceProject(DlModRequest("https://api.spiget.org/v2/resources/" & RawId), ResourcePlatforms.SpigotMC)
        ElseIf Platform = ResourcePlatforms.GitHub Then 'GitHub
            Dim FullName = If(ProjectId.StartsWith("gh:", StringComparison.OrdinalIgnoreCase), ProjectId.Substring(3), ProjectId)
            Return New ResourceProject(CType(WikiAndCommunityCore.FetchGitHubJson("https://api.github.com/repos/" & FullName), JObject), ResourcePlatforms.GitHub)
        ElseIf Platform = ResourcePlatforms.Smithed Then 'Smithed
            Dim DocId = If(ProjectId.StartsWith("smithed:", StringComparison.OrdinalIgnoreCase), ProjectId.Substring(8), ProjectId)
            Dim PackObj = CType(NetRequestByClientRetry("https://api.smithed.dev/v2/packs/" & Uri.EscapeDataString(DocId), SimulateBrowserHeaders:=True).DeserializeJson(), JObject)
            Dim MetaObj As JObject = Nothing
            Try
                MetaObj = CType(NetRequestByClientRetry("https://api.smithed.dev/v2/packs/" & Uri.EscapeDataString(DocId) & "/meta", SimulateBrowserHeaders:=True).DeserializeJson(), JObject)
            Catch
            End Try
            Dim Combined As New JObject From {{"docId", DocId}, {"pack", PackObj}}
            If MetaObj IsNot Nothing Then Combined("meta") = MetaObj
            Return New ResourceProject(Combined, ResourcePlatforms.Smithed)
        ElseIf Platform = ResourcePlatforms.Polymart Then 'Polymart
            Dim NumId = If(ProjectId.StartsWith("polymart:", StringComparison.OrdinalIgnoreCase), ProjectId.Substring(9), ProjectId)
            Dim RootObj = CType(NetRequestByClientRetry("https://api.polymart.org/v1/getResourceInfo?resource_id=" & Uri.EscapeDataString(NumId), SimulateBrowserHeaders:=True).DeserializeJson(), JObject)
            Dim ResObj = If(TryCast(RootObj("response")?("resource"), JObject), New JObject From {{"id", NumId}})
            Return New ResourceProject(ResObj, ResourcePlatforms.Polymart)
        ElseIf Platform = ResourcePlatforms.FTB Then 'FTB
            Dim PackId = If(ProjectId.StartsWith("ftb:", StringComparison.OrdinalIgnoreCase), ProjectId.Substring(4), ProjectId)
            Dim PackData = CType(NetRequestByClientRetry("https://api.modpacks.ch/public/modpack/" & Uri.EscapeDataString(PackId), SimulateBrowserHeaders:=True).DeserializeJson(), JObject)
            Dim ArtUrl As String = Nothing
            Dim ArtArr = TryCast(PackData("art"), JArray)
            If ArtArr IsNot Nothing AndAlso ArtArr.Any() Then ArtUrl = ArtArr(0)("url")?.ToString()
            Dim VersArr = TryCast(PackData("versions"), JArray)
            Dim LatestVer = If(VersArr IsNot Nothing AndAlso VersArr.Any(), VersArr.Last(), Nothing)
            Dim LatestVerId = If(LatestVer?("id")?.ToString(), "")
            Dim LatestVerName = If(LatestVer?("name")?.ToString(), "")
            Dim McVer As String = ""
            Dim Targets = TryCast(LatestVer?("targets"), JArray)
            If Targets IsNot Nothing Then
                For Each T In Targets
                    If String.Equals(T("type")?.ToString(), "game", StringComparison.OrdinalIgnoreCase) AndAlso String.Equals(T("name")?.ToString(), "minecraft", StringComparison.OrdinalIgnoreCase) Then
                        McVer = If(T("version")?.ToString(), "")
                        Exit For
                    End If
                Next
            End If
            Dim MetaJson = New JObject From {
                {"platform", "FTB"},
                {"id", PackId},
                {"name", If(PackData("name")?.ToString(), PackId)},
                {"mcVersion", McVer},
                {"latestVersionId", LatestVerId},
                {"latestVersionName", LatestVerName},
                {"url", $"https://www.feed-the-beast.com/modpacks/{PackId}"}
            }
            Dim Obj As New JObject From {
                {"id", "ftb:" & PackId},
                {"slug", PackId},
                {"name", If(PackData("name")?.ToString(), PackId)},
                {"summary", If(PackData("synopsis")?.ToString(), PackData("description")?.ToString())},
                {"url", $"https://www.feed-the-beast.com/modpacks/{PackId}"},
                {"iconUrl", ArtUrl},
                {"downloads", If(PackData("installs")?.ToObject(Of Integer)(), 0)},
                {"mcVersion", McVer},
                {"latestVersionName", LatestVerName},
                {"thirdPartyMeta", MetaJson.ToString(Formatting.None)}
            }
            Return New ResourceProject(Obj, ResourcePlatforms.FTB)
        ElseIf Platform = ResourcePlatforms.ATLauncher OrElse Platform = ResourcePlatforms.Technic Then
            Dim Prefix = If(Platform = ResourcePlatforms.ATLauncher, "atl:", "technic:")
            Dim SlugId = If(ProjectId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase), ProjectId.Substring(Prefix.Length), ProjectId)
            Dim FallbackObj As New JObject From {
                {"id", Prefix & SlugId},
                {"slug", SlugId},
                {"name", SlugId},
                {"summary", "请在搜索列表中查看整合包详情并安装。"}
            }
            Return New ResourceProject(FallbackObj, Platform)
        ElseIf Platform = ResourcePlatforms.PlanetMinecraft Then 'PlanetMinecraft
            Dim FallbackObj As New JObject From {
                {"id", ProjectId},
                {"title", "Planet Minecraft 资源"},
                {"description", "请在浏览器中打开 Planet Minecraft 查看详情与下载。"},
                {"link", "https://www.planetminecraft.com/"}
            }
            Return New ResourceProject(FallbackObj, ResourcePlatforms.PlanetMinecraft)
        Else 'Modrinth
            Return New ResourceProject(DlModRequest("https://api.modrinth.com/v2/project/" & ProjectId), ResourcePlatforms.Modrinth)
        End If
    End Function
    ''' <summary>
    ''' 从工程 ID 列表联网获取工程信息，结果不按原顺序排列。
    ''' </summary>
    Public Shared Iterator Function FromProjectIds(ProjectIds As IEnumerable(Of String), Platform As ResourcePlatforms) As IEnumerable(Of ResourceProject)
        If Not Platform.Flags.IsSingle Then Throw New ArgumentException($"必须指定单一平台，当前值为 {Platform}")
        '获取缓存
        Dim MissingProjectIds As New List(Of String)
        For Each ProjectId In ProjectIds
            If Cache.ContainsKey(ProjectId) Then
                Yield Cache(ProjectId)
            Else
                MissingProjectIds.Add(ProjectId)
            End If
        Next
        If Not MissingProjectIds.Any() Then Return
        '联网获取剩余的工程对象
        If Platform = ResourcePlatforms.Hangar OrElse Platform = ResourcePlatforms.SpigotMC OrElse
           Platform = ResourcePlatforms.GitHub OrElse Platform = ResourcePlatforms.PlanetMinecraft OrElse
           Platform = ResourcePlatforms.Smithed OrElse Platform = ResourcePlatforms.Polymart OrElse
           Platform = ResourcePlatforms.FTB OrElse Platform = ResourcePlatforms.ATLauncher OrElse
           Platform = ResourcePlatforms.Technic Then
            For Each MissingId In MissingProjectIds
                Yield FromProjectId(MissingId, Platform)
            Next
            Return
        End If
        Dim Projects As JArray
        If Platform.HasFlagF(ResourcePlatforms.CurseForge) OrElse Platform = ResourcePlatforms.BukkitDev Then
            Projects = DlModRequest("https://api.curseforge.com/v1/mods",
                HttpMethod.Post, "{""modIds"": [" & MissingProjectIds.Join(","c) & "]}", "application/json")("data")
        Else
            Projects = DlModRequest($"https://api.modrinth.com/v2/projects?ids=[""{MissingProjectIds.Join(""",""")}""]")
        End If
        For Each Project In Projects
            Yield New ResourceProject(Project, Platform)
        Next
    End Function

    ''' <summary>
    ''' 将当前实例转为可用于保存缓存的 Json。
    ''' </summary>
    Public Function ToJson() As JObject
        Dim Json As New JObject
        Json("Platform") = CInt(Platform)
        Json("Types") = CInt(Types)
        Json("Slug") = Slug
        Json("Id") = Id
        If CurseForgeFileIds IsNot Nothing Then Json("CurseForgeFileIds") = New JArray(CurseForgeFileIds)
        Json("RawName") = RawName
        Json("Description") = Description
        Json("Website") = Website
        Json("LastUpdate") = LastUpdate
        Json("DownloadCount") = DownloadCount
        If ModLoaders <> ModLoaders.None Then Json("ModLoaders") = CInt(ModLoaders)
        Json("Tags") = New JArray(Tags)
        If LogoUrl IsNot Nothing Then Json("LogoUrl") = LogoUrl
        If Drops.Any Then Json("Drops") = New JArray(Drops)
        Json("CacheTime") = Date.Now '用于检查缓存时间
        Return Json
    End Function

    ''' <summary>
    ''' 将当前工程信息实例化为控件。
    ''' </summary>
    Public Function ToResourceItem(ShowMcVersionDesc As Boolean, ShowLoaderDesc As Boolean, Optional SetupAction As Action(Of MyResourceItem) = Nothing) As MyVirtualizingElement(Of MyResourceItem)
        '获取版本描述
        Dim GameVersionDescription As String
        If Drops Is Nothing OrElse Not Drops.Any() Then
            GameVersionDescription = LocalizationCore.TranslateText(
                If(Platform = ResourcePlatforms.GitHub OrElse Platform = ResourcePlatforms.PlanetMinecraft OrElse
                   Platform = ResourcePlatforms.FTB OrElse Platform = ResourcePlatforms.ATLauncher OrElse
                   Platform = ResourcePlatforms.Technic, "见发布详情", "仅快照版本")) '#5412
        Else
            Dim Segments As New List(Of String)
            Dim IsOld As Boolean = False
            For i = 0 To Drops.Count - 1 '版本号一定为降序
                '获取当前连续的版本号段
                Dim StartDrop As Integer = Drops(i), EndDrop As Integer = Drops(i)
                If StartDrop < 120 Then '如果支持新版本，则不显示 1.11-
                    If Segments.Any() AndAlso Not IsOld Then
                        Exit For
                    Else
                        IsOld = True
                    End If
                End If
                For ii = i + 1 To Drops.Count - 1
                    If AllDrops Is Nothing OrElse AllDrops.IndexOf(Drops(ii)) <> AllDrops.IndexOf(EndDrop) + 1 Then Exit For
                    EndDrop = Drops(ii)
                    i = ii
                Next
                '将版本号段转为描述文本
                Dim StartName = McVersion.DropToVersion(StartDrop)
                Dim EndName = McVersion.DropToVersion(EndDrop)
                If StartDrop = EndDrop Then
                    Segments.Add(StartName)
                ElseIf AllDrops IsNot Nothing AndAlso StartDrop >= AllDrops.First Then
                    If EndDrop < 120 Then
                        Segments.Clear()
                        Segments.Add(LocalizationCore.TranslateText("全版本"))
                        Exit For
                    Else
                        Segments.Add(EndName & "+")
                    End If
                ElseIf EndDrop < 120 Then
                    Segments.Add(StartName & "-")
                    Exit For
                ElseIf AllDrops Is Nothing OrElse AllDrops.IndexOf(EndDrop) - AllDrops.IndexOf(StartDrop) = 1 Then
                    Segments.Add(StartName & ", " & EndName)
                Else
                    Segments.Add(StartName & "~" & EndName)
                End If
            Next
            GameVersionDescription = Segments.Join(", ")
        End If
        '获取 Mod 加载器描述
        Dim ModLoaderDescriptionFull As String, ModLoaderDescriptionPart As String
        Dim ModLoadersForDesc = ModLoaders.Flags().ToList()
        Select Case ModLoadersForDesc.Count
            Case 0
                ModLoaderDescriptionFull = LocalizationCore.TranslateText("未知")
                ModLoaderDescriptionPart = ""
            Case 1
                ModLoaderDescriptionFull = LocalizationCore.TranslateText("仅 " & ModLoadersForDesc.Single.ToString)
                ModLoaderDescriptionPart = ModLoadersForDesc.Single.ToString
            Case Else
                Dim NewestDrop As Integer = If(Drops.Any, Drops.First, 9999)
                If ModLoadersForDesc.Contains(ModLoaders.Forge) AndAlso
                   (NewestDrop < 140 OrElse ModLoadersForDesc.Contains(ModLoaders.Fabric)) AndAlso
                   (NewestDrop < 200 OrElse ModLoadersForDesc.Contains(ModLoaders.NeoForge)) Then
                    ModLoaderDescriptionFull = LocalizationCore.TranslateText("任意")
                    ModLoaderDescriptionPart = ""
                Else
                    ModLoaderDescriptionFull = ModLoadersForDesc.Join(" / ")
                    ModLoaderDescriptionPart = ModLoadersForDesc.Join(" / ")
                End If
        End Select
        '实例化 UI
        Return New MyVirtualizingElement(Of MyResourceItem)(
        Function()
            Dim NewItem As New MyResourceItem With {.Tag = Me}
            ApplyLogoToMyImage(NewItem.PathLogo)
            Dim Titles = GetControlTitle(True)
            NewItem.Title = Titles.Title
            If Titles.SubTitle = "" Then
                CType(NewItem.LabTitleRaw.Parent, StackPanel).Children.Remove(NewItem.LabTitleRaw)
            Else
                NewItem.SubTitle = Titles.SubTitle
            End If
            NewItem.Tags = Tags.Select(Function(t) LocalizationCore.TranslateText(t)).ToList()
            NewItem.Description = Description.ReplaceLineEndings("")
            '下边栏
            If Not ShowMcVersionDesc AndAlso Not ShowLoaderDesc Then
                '全部隐藏
                CType(NewItem.PathVersion.Parent, Grid).Children.Remove(NewItem.PathVersion)
                CType(NewItem.LabVersion.Parent, Grid).Children.Remove(NewItem.LabVersion)
                NewItem.ColumnVersion1.Width = New GridLength(0)
                NewItem.ColumnVersion2.MaxWidth = 0
                NewItem.ColumnVersion3.Width = New GridLength(0)
            ElseIf ShowMcVersionDesc AndAlso ShowLoaderDesc Then
                '全部显示
                NewItem.LabVersion.Text = If(ModLoaderDescriptionPart = "", "", ModLoaderDescriptionPart & " ") & GameVersionDescription
            ElseIf ShowMcVersionDesc Then
                '仅显示版本
                NewItem.LabVersion.Text = GameVersionDescription
            Else
                '仅显示 Mod 加载器
                NewItem.LabVersion.Text = ModLoaderDescriptionFull
            End If
            Select Case Platform
                Case ResourcePlatforms.SpigotMC : NewItem.LabSource.Text = "SpigotMC"
                Case ResourcePlatforms.PlanetMinecraft : NewItem.LabSource.Text = "PMC"
                Case ResourcePlatforms.BukkitDev : NewItem.LabSource.Text = "BukkitDev"
                Case ResourcePlatforms.Polymart : NewItem.LabSource.Text = "Polymart"
                Case ResourcePlatforms.Smithed : NewItem.LabSource.Text = "Smithed"
                Case ResourcePlatforms.FTB : NewItem.LabSource.Text = "FTB"
                Case ResourcePlatforms.ATLauncher : NewItem.LabSource.Text = "ATLauncher"
                Case ResourcePlatforms.Technic : NewItem.LabSource.Text = "Technic"
                Case Else : NewItem.LabSource.Text = Platform.ToString()
            End Select
            NewItem.LabTime.Text = LocalizationCore.TranslateText(StringUtils.FormatTimeSpan(LastUpdate - Date.Now, True))
            NewItem.LabDownload.Text = FormatCompactDownloadCount(DownloadCount)
            SetupAction?.Invoke(NewItem)
            Return NewItem
        End Function) With {.Height = 64}
    End Function
    Public Shared Function FormatCompactDownloadCount(Count As Integer) As String
        If LocalizationCore.IsEnglishActive() Then
            If Count >= 1000000000 Then Return Math.Round(Count / 1000000000.0, 2) & "B"
            If Count >= 1000000 Then Return Math.Round(Count / 1000000.0, 1) & "M"
            If Count >= 1000 Then Return Math.Round(Count / 1000.0, 1) & "K"
            Return Count.ToString()
        End If
        If Count > 100000000 Then Return Math.Round(Count / 100000000, 2) & " 亿"
        If Count > 100000 Then Return Math.Floor(Count / 10000) & " 万"
        Return Count.ToString()
    End Function
    Public Sub ApplyLogoToMyImage(Img As MyImage)
        If String.IsNullOrEmpty(LogoUrl) Then
            Img.Source = PathImage & "Icons/NoIcon.png"
        ElseIf Platform = ResourcePlatforms.Hangar OrElse Platform = ResourcePlatforms.SpigotMC OrElse
               Platform = ResourcePlatforms.GitHub OrElse Platform = ResourcePlatforms.PlanetMinecraft OrElse
               Not LogoUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then
            Img.Source = LogoUrl
            Img.FallbackSource = PathImage & "Icons/NoIcon.png"
        Else
            Img.Source = LogoUrl
            Img.FallbackSource = DlSourceModGet(LogoUrl)
        End If
    End Sub
    Public Function GetControlTitle(HasModLoaderDescription As Boolean) As (Title As String, SubTitle As String)
        '检查下列代码时可以参考 #1567 的测试例
        Dim Title As String = RawName
        Dim SubtitleList As List(Of String)
        If TranslatedName = RawName Then
            '没有中文翻译
            '将所有名称分段
            Dim NameLists = TranslatedName.Split({" | ", " - ", "(", ")", "[", "]", "{", "}"}, True).
                Select(Function(s) s.Trim(" /\".ToCharArray)).Where(Function(w) Not String.IsNullOrEmpty(w))
            If NameLists.IsSingle Then GoTo NoSubtitle
            '查找其中的缩写、Forge/Fabric 等版本标记
            SubtitleList = New List(Of String)
            Dim NormalNameList = New List(Of String)
            For Each Name In NameLists
                Dim LowerName As String = Name.Lower
                If Name = Name.Upper AndAlso Name <> "FPS" AndAlso Name <> "HUD" Then
                    '缩写
                    SubtitleList.Add(Name)
                ElseIf {"neoforge", "forge", "fabric", "quilt"}.Any(Function(l) LowerName.Contains(l)) AndAlso
                    Not LowerName.Replace("neoforge", "").Replace("forge", "").Replace("fabric", "").Replace("quilt", "").RegexCheck("[a-z]+") Then '去掉关键词后没有其他字母
                    'Forge/Fabric 等版本标记
                    SubtitleList.Add(Name)
                Else
                    '其他部分
                    NormalNameList.Add(Name)
                End If
            Next
            '根据分类后的结果处理
            If Not NormalNameList.Any() OrElse Not SubtitleList.Any() Then GoTo NoSubtitle
            '同时包含 NormalName 和 Subtitle
            Title = NormalNameList.Join(" - ")
        Else
            '有中文翻译
            '尝试将文本分为三段：Title (EnglishName) - Suffix
            '检查时注意 Carpet（它没有中文译名，但有 Suffix）和 “汤姆存储 - 星的奇妙优化 (Tom's balabala)”
            Title = If(TranslatedName.Contains(" ("), TranslatedName.BeforeFirst(" ("), TranslatedName.BeforeLast(" - "))
            Dim Suffix As String = ""
            If TranslatedName.AfterLast(")").Contains(" - ") Then Suffix = TranslatedName.AfterLast(")").AfterLast(" - ")
            Dim EnglishName As String = TranslatedName
            If Suffix <> "" Then EnglishName = EnglishName.Replace(" - " & Suffix, "")
            EnglishName = EnglishName.Replace(Title, "").Trim("("c, ")"c, " "c)
            '中段的额外信息截取
            SubtitleList = EnglishName.Split({" | ", " - ", "(", ")", "[", "]", "{", "}"}, True).
                    Select(Function(s) s.Trim(" /".ToCharArray)).Where(Function(w) Not String.IsNullOrEmpty(w)).ToList
            If SubtitleList.Count > 1 AndAlso
               Not SubtitleList.Any(Function(s) s.Lower.Contains("forge") OrElse s.Lower.Contains("fabric") OrElse s.Lower.Contains("quilt")) AndAlso '不是标注 XX 版
               Not (SubtitleList.Count = 2 AndAlso SubtitleList.Last.Upper = SubtitleList.Last) Then '不是缩写
                SubtitleList = New List(Of String) From {EnglishName} '使用原名
            End If
            '添加后缀
            If Suffix <> "" Then SubtitleList.Add(Suffix)
        End If
        SubtitleList = SubtitleList.Distinct.ToList()
        '设置标题与描述
        Dim Subtitle As String = ""
        If SubtitleList.Any Then
            For Each Ex In SubtitleList
                Dim IsModLoaderDescription As Boolean =
                    Ex.Lower.Contains("neoforge") OrElse Ex.Lower.Contains("forge") OrElse Ex.Lower.Contains("fabric") OrElse Ex.Lower.Contains("quilt")
                '是否显示 ModLoader 信息
                If Not HasModLoaderDescription AndAlso IsModLoaderDescription Then Continue For
                '去除 “Forge/Fabric” 这一无意义提示
                If Ex.Length < 16 AndAlso Ex.Lower.Contains("fabric") AndAlso Ex.Lower.Contains("forge") Then Continue For
                '将 “Forge” 等提示改为 “Forge 版”（英文模式直接保留加载器名称）
                If IsModLoaderDescription AndAlso Not Ex.Contains("版") AndAlso
                    Ex.Lower.Replace("neoforge", "").Replace("forge", "").Replace("fabric", "").Replace("quilt", "").Length <= 3 Then
                    Dim CleanEx = Ex.Replace("Edition", "").Replace("edition", "").Trim.Capitalize
                    Ex = If(LocalizationCore.IsEnglishActive(), CleanEx, CleanEx & " 版")
                End If
                '将 “forge” 等词语的首字母大写
                Ex = Ex.Replace("neoforge", "NeoForge").Replace("forge", "Forge").Replace("neo", "Neo").Replace("fabric", "Fabric").Replace("quilt", "Quilt")
                Subtitle &= "  |  " & Ex.Trim
            Next
        Else
NoSubtitle:
            Subtitle = ""
        End If
        Return (Title, Subtitle)
    End Function

    ''' <summary>
    ''' 工程 ID 对应的工程实例的缓存。不会保存到文件。
    ''' </summary>
    Protected Friend Shared Cache As New ConcurrentDictionary(Of String, ResourceProject)
    ''' <summary>
    ''' 第三方整合包（FTB / ATLauncher / Technic）附加安装元数据缓存（Key 为 ResourceProject.Id）。
    ''' </summary>
    Public Shared ThirdPartyMetaCache As New ConcurrentDictionary(Of String, String)

    ''' <summary>
    ''' 检查是否与某个 Project 是相同的工程，只是在不同的网站。
    ''' </summary>
    Public Function IsLike(Project As ResourceProject) As Boolean
        If Id = Project.Id Then Return True '相同实例
        '提取字符串中的字母和数字
        Dim GetRaw =
        Function(Data As String) As String
            Dim Result As New StringBuilder()
            For Each r As Char In Data.Where(Function(c) Char.IsLetterOrDigit(c))
                Result.Append(r)
            Next
            Return Result.ToString.Lower
        End Function
        '来自不同的网站
        If Platform = Project.Platform Then Return False
        'Mod 加载器一致
        If ModLoaders <> Project.ModLoaders Then Return False
        '若不为光影，则要求 MC 版本一致
        If Types <> ResourceTypes.Shader AndAlso Not Drops.Ordered.SequenceEqual(Project.Drops.Ordered) Then Return False
        '最近更新时间差距在一周以内
        If Math.Abs((LastUpdate - Project.LastUpdate).TotalDays) > 7 Then Return False
        'MCMOD 翻译名 / 原名 / 描述文本 / Slug 的英文部分相同
        If TranslatedName = Project.TranslatedName OrElse
           RawName = Project.RawName OrElse Description = Project.Description OrElse
           GetRaw(Slug) = GetRaw(Project.Slug) Then
            Logger.Info($"将 {RawName} ({Slug}) 与 {Project.RawName} ({Project.Slug}) 认定为相似工程")
            '如果只有一个有 DatabaseEntry，设置给另外一个
            If WikiEntry Is Nothing AndAlso Project.WikiEntry IsNot Nothing Then WikiEntry = Project.WikiEntry
            If WikiEntry IsNot Nothing AndAlso Project.WikiEntry Is Nothing Then Project.WikiEntry = WikiEntry
            Return True
        End If
        Return False
    End Function

    '辅助函数
    Public Overrides Function ToString() As String
        Return $"{Id} ({Slug}): {RawName}"
    End Function
    Public Overrides Function Equals(obj As Object) As Boolean
        Dim project = TryCast(obj, ResourceProject)
        Return project IsNot Nothing AndAlso Id = project.Id
    End Function
    Public Shared Operator =(left As ResourceProject, right As ResourceProject) As Boolean
        Return EqualityComparer(Of ResourceProject).Default.Equals(left, right)
    End Operator
    Public Shared Operator <>(left As ResourceProject, right As ResourceProject) As Boolean
        Return Not left = right
    End Operator

End Class
