Imports System.IO
Imports System.Reflection
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Windows
Imports System.Windows.Markup
Imports Newtonsoft.Json.Linq

''' <summary>
''' PCLLK 双轨社区扩展加载器：
''' 1. 声明式扩展（extension.json + 安全 XAML 卡片 / 自定义下载资源 / 镜像源 / 主题配色），零代码默认启用。
''' 2. 可选 .NET DLL 扩展（仅当用户在设置中明确开启 ToolExtensionsAllowDll 后加载实现 IPcllkExtension 的程序集）。
''' </summary>
Public Module ExtensionManager

    Public Class ExtensionUiActionButton
        Public Property Text As String = "执行"
        ''' <summary>hint | open_url | download_url | parse_resource_url | apply_theme | set_mirror | nav_page | nav | open_folder | copy_text | import_preset</summary>
        Public Property ActionType As String = "hint"
        Public Property ActionTarget As String = ""
    End Class

    Public Class ExtensionUiCardDef
        Public Property ExtensionId As String = ""
        Public Property Title As String = ""
        Public Property Description As String = ""
        Public Property XamlContent As String = ""
        Public Property Buttons As New List(Of ExtensionUiActionButton)
        Public Property CustomElement As UIElement = Nothing
    End Class

    Public Class ExtensionRecord
        Public Property Id As String = ""
        Public Property Name As String = ""
        Public Property Version As String = "1.0.0"
        Public Property Author As String = "社区作者"
        Public Property Description As String = ""
        ''' <summary>任意扩展分类（如 download / ui / tool / theme / workflow / preset / server / hybrid 或自定义标签）</summary>
        Public Property Kind As String = "hybrid"
        Public Property Enabled As Boolean = True
        Public Property FolderPath As String = ""
        Public Property EntryDll As String = ""
        Public Property MirrorHost As String = ""
        Public Property IsDllLoaded As Boolean = False
        Public Property LoadError As String = ""
        Public Property DownloadItems As New List(Of ExtensionResourceItem)
        Public Property UiCards As New List(Of ExtensionUiCardDef)
        Public Property CustomPages As New List(Of ExtensionUiCardDef)
        Public Property Instance As IPcllkExtension = Nothing
    End Class

    Private Class HostBridge
        Implements IPcllkExtensionHost

        Public Sub ShowHint(Message As String, Optional IsError As Boolean = False) Implements IPcllkExtensionHost.ShowHint
            RunInUi(Sub() Hint(Message, If(IsError, HintType.Red, HintType.Green)))
        End Sub

        Public Sub RegisterDownloadItem(ExtensionId As String, Item As ExtensionResourceItem) Implements IPcllkExtensionHost.RegisterDownloadItem
            If Item Is Nothing Then Return
            SyncLock ExtLock
                Dim Rec = LoadedExtensions.FirstOrDefault(Function(e) e.Id.Equals(ExtensionId, StringComparison.OrdinalIgnoreCase))
                If Rec IsNot Nothing Then Rec.DownloadItems.Add(Item)
            End SyncLock
        End Sub

        Public Sub RegisterUiCard(ExtensionId As String, Title As String, Content As UIElement) Implements IPcllkExtensionHost.RegisterUiCard
            If Content Is Nothing Then Return
            SyncLock ExtLock
                Dim Rec = LoadedExtensions.FirstOrDefault(Function(e) e.Id.Equals(ExtensionId, StringComparison.OrdinalIgnoreCase))
                If Rec IsNot Nothing Then
                    Rec.UiCards.Add(New ExtensionUiCardDef With {.ExtensionId = ExtensionId, .Title = Title, .CustomElement = Content})
                End If
            End SyncLock
        End Sub

        Public Sub RegisterCustomPage(ExtensionId As String, PageTitle As String, Content As UIElement) Implements IPcllkExtensionHost.RegisterCustomPage
            If Content Is Nothing Then Return
            SyncLock ExtLock
                Dim Rec = LoadedExtensions.FirstOrDefault(Function(e) e.Id.Equals(ExtensionId, StringComparison.OrdinalIgnoreCase))
                If Rec IsNot Nothing Then
                    Rec.CustomPages.Add(New ExtensionUiCardDef With {.ExtensionId = ExtensionId, .Title = If(String.IsNullOrWhiteSpace(PageTitle), Rec.Name, PageTitle), .CustomElement = Content})
                End If
            End SyncLock
        End Sub

        Public Sub StartDownload(Title As String, Url As String, Optional SuggestedFileName As String = "") Implements IPcllkExtensionHost.StartDownload
            Dim Item As New ExtensionResourceItem With {
                .Title = If(String.IsNullOrWhiteSpace(Title), "扩展下载任务", Title),
                .DownloadUrl = If(Url, "").Trim(),
                .Category = "扩展触发",
                .VersionText = If(SuggestedFileName, "").Trim()
            }
            RunInUi(Sub() PageToolsExtensions.TriggerExtensionDownloadItem(Item))
        End Sub

        Public Sub NavigateToPage(PageKey As String) Implements IPcllkExtensionHost.NavigateToPage
            RunInUi(Sub() NavigateByKey(PageKey))
        End Sub

        Public Sub CopyToClipboard(Text As String) Implements IPcllkExtensionHost.CopyToClipboard
            RunInUi(Sub() ClipboardSet(If(Text, ""), True))
        End Sub

        Public Sub PublishEvent(Topic As String, Payload As String) Implements IPcllkExtensionHost.PublishEvent
            RaiseEvent ExtensionCustomEvent(If(Topic, ""), If(Payload, ""))
        End Sub

        Public Function GetSelectedInstancePath() As String Implements IPcllkExtensionHost.GetSelectedInstancePath
            Return If(McInstanceSelected?.PathIndie, McFolderSelected)
        End Function

        Public Sub OpenUrl(Url As String) Implements IPcllkExtensionHost.OpenUrl
            If Not String.IsNullOrWhiteSpace(Url) AndAlso (Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) OrElse Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) Then
                RunInUi(Sub() OpenWebsite(Url))
            End If
        End Sub

        Public Sub SetModMirrorHost(Host As String) Implements IPcllkExtensionHost.SetModMirrorHost
            Settings.Set("ToolModMirrorHost", If(Host, "").Trim())
        End Sub
    End Class

    Private ReadOnly ExtLock As New Object()
    Private ReadOnly LoadedExtensions As New List(Of ExtensionRecord)
    Private ReadOnly HostInstance As New HostBridge()
    Private IsInitialized As Boolean = False

    Public Event ExtensionsChanged()
    Public Event ExtensionCustomEvent(Topic As String, Payload As String)

    Public ReadOnly Property ExtensionsRootDir As String
        Get
            Return GetPortableDataPath("Extensions")
        End Get
    End Property

    Private ReadOnly Property DisabledConfigPath As String
        Get
            Return GetPortableDataPath("ExtensionsDisabled.json")
        End Get
    End Property

    Public Function IsDllExtensionsAllowed() As Boolean
        Try
            Return Settings.Get(Of Boolean)("ToolExtensionsAllowDll")
        Catch
            Return False
        End Try
    End Function

    Private Function LoadDisabledSet() As HashSet(Of String)
        Dim SetRes As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Try
            If File.Exists(DisabledConfigPath) Then
                Dim Arr = JArray.Parse(File.ReadAllText(DisabledConfigPath, Encoding.UTF8))
                For Each Tok In Arr
                    SetRes.Add(Tok.ToString())
                Next
            End If
        Catch
        End Try
        Return SetRes
    End Function

    Private Sub SaveDisabledSet(SetItems As IEnumerable(Of String))
        Try
            DirectoryUtils.Create(Paths.BaseThenName)
            File.WriteAllText(DisabledConfigPath, New JArray(SetItems).ToString(), New UTF8Encoding(False))
        Catch ex As Exception
            Logger.Warn(ex, "保存禁用扩展状态失败")
        End Try
    End Sub

    Private Function ValidateSafeDeclarativeXaml(RawXaml As String) As String
        If String.IsNullOrWhiteSpace(RawXaml) Then Return "XAML 内容为空"
        Dim ForbiddenPatterns As String() = {
            "<x:Code", "x:Class", "ObjectDataProvider", "MethodParameters",
            "System.Diagnostics", "Process", "System.Reflection", "Assembly",
            "System.Runtime", "Script", "FileStream", "WebClient", "HttpClient", "mc:Ignorable"
        }
        For Each Pat In ForbiddenPatterns
            If RawXaml.IndexOf(Pat, StringComparison.OrdinalIgnoreCase) >= 0 Then
                Return $"包含受限 XAML 元素或脚本标记：{Pat}"
            End If
        Next
        Return Nothing
    End Function

    Public Function TryParseDeclarativeXaml(RawXaml As String, ByRef OutError As String) As UIElement
        OutError = ValidateSafeDeclarativeXaml(RawXaml)
        If OutError IsNot Nothing Then Return Nothing
        Try
            Dim Parsed = XamlReader.Parse(RawXaml)
            Dim Elem = TryCast(Parsed, UIElement)
            If Elem Is Nothing Then
                OutError = "XAML 根节点必须继承 UIElement（如 StackPanel / TextBlock / Border）"
                Return Nothing
            End If
            Return Elem
        Catch ex As Exception
            OutError = $"解析扩展 XAML 失败：{ex.Message}"
            Return Nothing
        End Try
    End Function

    Public Sub EnsureLoaded()
        If Not IsInitialized Then LoadAllExtensions()
    End Sub

    Public Sub LoadAllExtensions()
        Dim OldInstances As List(Of IPcllkExtension)
        SyncLock ExtLock
            OldInstances = LoadedExtensions.Where(Function(e) e.Instance IsNot Nothing).Select(Function(e) e.Instance).ToList()
            LoadedExtensions.Clear()
        End SyncLock
        For Each OldInst In OldInstances
            Try
                OldInst.OnUnload()
            Catch
            End Try
        Next

        Directory.CreateDirectory(ExtensionsRootDir)
        Dim DisabledSet = LoadDisabledSet()
        Dim AllowDll = IsDllExtensionsAllowed()

        Dim NewList As New List(Of ExtensionRecord)
        For Each SubDir In Directory.GetDirectories(ExtensionsRootDir)
            Dim ManifestPath = Path.Combine(SubDir, "extension.json")
            If Not File.Exists(ManifestPath) Then Continue For
            Try
                Dim Json = JObject.Parse(File.ReadAllText(ManifestPath, Encoding.UTF8))
                If String.Equals(Json("id")?.ToString(), "sample-ui-theme", StringComparison.OrdinalIgnoreCase) AndAlso
                   String.Equals(Json("author")?.ToString(), "PCL Linking 示例", StringComparison.Ordinal) AndAlso
                   String.Equals(Json("version")?.ToString(), "1.0.0", StringComparison.Ordinal) Then
                    Json = BuildSampleUiThemeManifest()
                    File.WriteAllText(ManifestPath, Json.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
                End If
                Dim Id = If(Json("id")?.ToString(), Path.GetFileName(SubDir)).Trim()
                Dim Rec As New ExtensionRecord With {
                    .Id = Id,
                    .Name = If(Json("name")?.ToString(), Id),
                    .Version = If(Json("version")?.ToString(), "1.0.0"),
                    .Author = If(Json("author")?.ToString(), "社区作者"),
                    .Description = If(Json("description")?.ToString(), ""),
                    .Kind = If(String.IsNullOrWhiteSpace(Json("kind")?.ToString()), "通用", Json("kind").ToString().Trim()),
                    .Enabled = Not DisabledSet.Contains(Id),
                    .FolderPath = SubDir,
                    .EntryDll = If(Json("entryDll")?.ToString(), "").Trim(),
                    .MirrorHost = If(Json("mirrorHost")?.ToString(), "").Trim()
                }

                '解析声明式下载资源列表
                Dim DlArr = TryCast(Json("downloadItems"), JArray)
                If DlArr IsNot Nothing Then
                    For Each Tok As JObject In DlArr.OfType(Of JObject)()
                        Rec.DownloadItems.Add(New ExtensionResourceItem With {
                            .Title = If(Tok("title")?.ToString(), "未命名资源"),
                            .Description = If(Tok("description")?.ToString(), ""),
                            .DownloadUrl = If(Tok("url")?.ToString(), ""),
                            .ProjectUrl = If(Tok("projectUrl")?.ToString(), ""),
                            .Category = If(Tok("category")?.ToString(), "社区扩展"),
                            .VersionText = If(Tok("version")?.ToString(), ""),
                            .SourceName = Rec.Name
                        })
                    Next
                End If

                '解析声明式 UI 卡片列表
                Dim UiArr = TryCast(Json("uiCards"), JArray)
                If UiArr IsNot Nothing Then
                    For Each Tok As JObject In UiArr.OfType(Of JObject)()
                        Dim CardDef As New ExtensionUiCardDef With {
                            .ExtensionId = Rec.Id,
                            .Title = If(Tok("title")?.ToString(), Rec.Name),
                            .Description = If(Tok("description")?.ToString(), ""),
                            .XamlContent = If(Tok("xaml")?.ToString(), "")
                        }
                        Dim BtnArr = TryCast(Tok("buttons"), JArray)
                        If BtnArr IsNot Nothing Then
                            For Each BTok As JObject In BtnArr.OfType(Of JObject)()
                                CardDef.Buttons.Add(New ExtensionUiActionButton With {
                                    .Text = If(BTok("text")?.ToString(), "执行"),
                                    .ActionType = If(BTok("actionType")?.ToString(), "hint").ToLowerInvariant(),
                                    .ActionTarget = If(BTok("actionTarget")?.ToString(), "")
                                })
                            Next
                        End If
                        Rec.UiCards.Add(CardDef)
                    Next
                End If

                '解析声明式自定义扩展页面列表
                Dim PagesArr = TryCast(Json("pages"), JArray)
                If PagesArr IsNot Nothing Then
                    For Each Tok As JObject In PagesArr.OfType(Of JObject)()
                        Dim PageDef As New ExtensionUiCardDef With {
                            .ExtensionId = Rec.Id,
                            .Title = If(Tok("title")?.ToString(), Rec.Name & " · 自定义页"),
                            .Description = If(Tok("description")?.ToString(), ""),
                            .XamlContent = If(Tok("xaml")?.ToString(), "")
                        }
                        Dim BtnArr = TryCast(Tok("buttons"), JArray)
                        If BtnArr IsNot Nothing Then
                            For Each BTok As JObject In BtnArr.OfType(Of JObject)()
                                PageDef.Buttons.Add(New ExtensionUiActionButton With {
                                    .Text = If(BTok("text")?.ToString(), "执行"),
                                    .ActionType = If(BTok("actionType")?.ToString(), "hint").ToLowerInvariant(),
                                    .ActionTarget = If(BTok("actionTarget")?.ToString(), "")
                                })
                            Next
                        End If
                        Rec.CustomPages.Add(PageDef)
                    Next
                End If

                '可选：加载 .NET DLL 扩展
                If Rec.Enabled AndAlso Not String.IsNullOrWhiteSpace(Rec.EntryDll) Then
                    If Not AllowDll Then
                        Rec.LoadError = "未开启「允许加载第三方 .NET DLL 扩展」，代码部分已跳过（安全模式）"
                    ElseIf Not SecurityGuard.IsSafeRelativePath(Rec.EntryDll) Then
                        Rec.LoadError = "entryDll 包含非法路径，已拒绝加载"
                    Else
                        Dim DllFull = Path.GetFullPath(Path.Combine(SubDir, Rec.EntryDll))
                        Dim RootFull = Path.GetFullPath(SubDir).TrimEnd("\"c) & "\"
                        If Not DllFull.StartsWith(RootFull, StringComparison.OrdinalIgnoreCase) OrElse Not File.Exists(DllFull) Then
                            Rec.LoadError = $"找不到入口 DLL：{Rec.EntryDll}"
                        Else
                            Try
                                Dim Asm = Assembly.LoadFrom(DllFull)
                                Dim ExtType = Asm.GetTypes().FirstOrDefault(Function(t) Not t.IsAbstract AndAlso Not t.IsInterface AndAlso GetType(IPcllkExtension).IsAssignableFrom(t))
                                If ExtType Is Nothing Then
                                    Rec.LoadError = "DLL 中未找到实现 IPcllkExtension 的类型"
                                Else
                                    Dim Inst = DirectCast(Activator.CreateInstance(ExtType), IPcllkExtension)
                                    Rec.Instance = Inst
                                    Rec.IsDllLoaded = True
                                End If
                            Catch exDll As Exception
                                Rec.LoadError = $"加载 DLL 失败：{exDll.Message}"
                            End Try
                        End If
                    End If
                End If

                NewList.Add(Rec)
            Catch ex As Exception
                Logger.Warn(ex, $"解析扩展清单失败：{ManifestPath}")
            End Try
        Next

        SyncLock ExtLock
            LoadedExtensions.AddRange(NewList)
            IsInitialized = True
        End SyncLock

        '在记录加入 LoadedExtensions 后再调用 OnLoad，确保 RegisterDownloadItem / RegisterUiCard 能找到对应扩展记录
        For Each Rec In NewList
            If Rec.Instance IsNot Nothing Then
                Try
                    Rec.Instance.OnLoad(HostInstance)
                Catch exLoad As Exception
                    Rec.LoadError = $"扩展初始化异常：{exLoad.Message}"
                End Try
            End If
        Next

        RaiseEvent ExtensionsChanged()
    End Sub

    Public Function GetAllExtensions() As List(Of ExtensionRecord)
        EnsureLoaded()
        SyncLock ExtLock
            Return LoadedExtensions.ToList()
        End SyncLock
    End Function

    Public Function GetEnabledDownloadResources(Optional Filter As String = "") As List(Of ExtensionResourceItem)
        EnsureLoaded()
        Dim ListRes As New List(Of ExtensionResourceItem)
        Dim Trimmed = If(Filter, "").Trim()
        SyncLock ExtLock
            For Each Ext In LoadedExtensions
                If Not Ext.Enabled Then Continue For
                For Each Item In Ext.DownloadItems
                    If Trimmed.Length = 0 OrElse
                       Item.Title.IndexOf(Trimmed, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                       Item.Description.IndexOf(Trimmed, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                       Item.Category.IndexOf(Trimmed, StringComparison.OrdinalIgnoreCase) >= 0 Then
                        ListRes.Add(Item)
                    End If
                Next
                If Ext.Instance IsNot Nothing Then
                    Try
                        Dim Dyn = Ext.Instance.SearchDownloadResources(Trimmed)
                        If Dyn IsNot Nothing Then ListRes.AddRange(Dyn)
                    Catch ex As Exception
                        Logger.Warn(ex, $"扩展 {Ext.Id} SearchDownloadResources 异常")
                    End Try
                End If
            Next
        End SyncLock
        Return ListRes
    End Function

    Public Function GetEnabledUiCards() As List(Of (Extension As ExtensionRecord, Card As ExtensionUiCardDef))
        EnsureLoaded()
        Dim Res As New List(Of (ExtensionRecord, ExtensionUiCardDef))
        SyncLock ExtLock
            For Each Ext In LoadedExtensions
                If Not Ext.Enabled Then Continue For
                For Each C In Ext.UiCards
                    Res.Add((Ext, C))
                Next
                If Ext.Instance IsNot Nothing Then
                    Try
                        Dim Panel = Ext.Instance.CreateCustomPanel()
                        If Panel IsNot Nothing Then
                            Res.Add((Ext, New ExtensionUiCardDef With {
                                .ExtensionId = Ext.Id,
                                .Title = $"{Ext.Name}（DLL 扩展面板）",
                                .CustomElement = Panel
                            }))
                        End If
                    Catch ex As Exception
                        Logger.Warn(ex, $"扩展 {Ext.Id} CreateCustomPanel 异常")
                    End Try
                End If
            Next
        End SyncLock
        Return Res
    End Function

    Public Function GetEnabledCustomPages() As List(Of (Extension As ExtensionRecord, Page As ExtensionUiCardDef))
        EnsureLoaded()
        Dim Res As New List(Of (ExtensionRecord, ExtensionUiCardDef))
        SyncLock ExtLock
            For Each Ext In LoadedExtensions
                If Not Ext.Enabled Then Continue For
                For Each P In Ext.CustomPages
                    Res.Add((Ext, P))
                Next
            Next
        End SyncLock
        Return Res
    End Function

    Public Sub ToggleExtension(ExtId As String, Enabled As Boolean)
        Dim DisabledSet = LoadDisabledSet()
        If Enabled Then
            DisabledSet.Remove(ExtId)
        Else
            DisabledSet.Add(ExtId)
        End If
        SaveDisabledSet(DisabledSet)
        LoadAllExtensions()
    End Sub

    Public Function UninstallExtension(ExtId As String) As Boolean
        Dim TargetDir As String = Nothing
        SyncLock ExtLock
            TargetDir = LoadedExtensions.FirstOrDefault(Function(e) e.Id.Equals(ExtId, StringComparison.OrdinalIgnoreCase))?.FolderPath
        End SyncLock
        If String.IsNullOrWhiteSpace(TargetDir) OrElse Not Directory.Exists(TargetDir) Then Return False
        Try
            Dim RootFull = Path.GetFullPath(ExtensionsRootDir).TrimEnd("\"c) & "\"
            Dim TargetFull = Path.GetFullPath(TargetDir).TrimEnd("\"c) & "\"
            If Not TargetFull.StartsWith(RootFull, StringComparison.OrdinalIgnoreCase) Then Return False
            Directory.Delete(TargetFull, True)
            LoadAllExtensions()
            Return True
        Catch ex As Exception
            Logger.Warn(ex, $"卸载扩展失败：{ExtId}")
            Return False
        End Try
    End Function

    Public Function ImportExtensionZip(ZipPath As String) As (Ok As Boolean, Message As String)
        If String.IsNullOrWhiteSpace(ZipPath) OrElse Not File.Exists(ZipPath) Then
            Return (False, "找不到选择的扩展压缩包！")
        End If
        Dim TempDir = Path.Combine(PathTemp, "Cache", $"ExtImport_{GetUuid()}")
        Try
            ZipSafetyCore.ExtractZipFileSafely(ZipPath, TempDir, 5000, 128L * 1024 * 1024)
            Dim Manifest = Directory.GetFiles(TempDir, "extension.json", SearchOption.AllDirectories).FirstOrDefault()
            If String.IsNullOrEmpty(Manifest) Then
                Return (False, "压缩包中未找到 extension.json 扩展清单文件！")
            End If
            Dim SrcRoot = Path.GetDirectoryName(Manifest)
            Dim Json = JObject.Parse(File.ReadAllText(Manifest, Encoding.UTF8))
            Dim RawId = If(Json("id")?.ToString(), Path.GetFileNameWithoutExtension(ZipPath)).Trim()
            Dim CleanId = Regex.Replace(RawId, "[^a-zA-Z0-9_.\-]", "_")
            If String.IsNullOrWhiteSpace(CleanId) Then CleanId = "ext_" & GetUuid()

            Directory.CreateDirectory(ExtensionsRootDir)
            Dim DestDir = Path.Combine(ExtensionsRootDir, CleanId)
            If Directory.Exists(DestDir) Then Directory.Delete(DestDir, True)
            ZipSafetyCore.CopyDirectorySafe(SrcRoot, DestDir)
            LoadAllExtensions()
            Return (True, $"已成功导入扩展「{If(Json("name")?.ToString(), CleanId)}」！")
        Catch ex As Exception
            Return (False, $"导入扩展失败：{ex.Message}")
        Finally
            Try
                If Directory.Exists(TempDir) Then Directory.Delete(TempDir, True)
            Catch
            End Try
        End Try
    End Function

    Public Sub NavigateByKey(PageKey As String)
        Dim Key = If(PageKey, "").Trim().ToLowerInvariant()
        Select Case Key
            Case "launch", "home"
                FrmMain.PageChange(FormMain.PageType.Launch)
            Case "download"
                FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadInstall)
            Case "download_manage", "cart", "history"
                FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadManage)
            Case "presets", "preset"
                FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadPresets)
            Case "server_core"
                FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadServerCore)
            Case "friends", "friend"
                FrmMain.PageChange(FormMain.PageType.Friends)
            Case "tools", "toolbox"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsToolbox)
            Case "java"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsJava)
            Case "other"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsOther)
            Case "skin3d"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsOther)
                If FrmToolsOther Is Nothing Then FrmToolsLeft?.PageGet(FormMain.PageSubType.ToolsOther)
                FrmToolsOther?.ExpandSection("skin3d")
            Case "resourcemerge", "merge"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsOther)
                If FrmToolsOther Is Nothing Then FrmToolsLeft?.PageGet(FormMain.PageSubType.ToolsOther)
                FrmToolsOther?.ExpandSection("resourcemerge")
            Case "calc", "mccalc"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsOther)
                If FrmToolsOther Is Nothing Then FrmToolsLeft?.PageGet(FormMain.PageSubType.ToolsOther)
                FrmToolsOther?.ExpandSection("mccalc")
            Case "creative", "mapart"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsOther)
                If FrmToolsOther Is Nothing Then FrmToolsLeft?.PageGet(FormMain.PageSubType.ToolsOther)
                FrmToolsOther?.ExpandSection("creative")
            Case "extensions", "ext"
                FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsExtensions)
            Case "help"
                FrmMain.PageChange(FormMain.PageType.Help)
            Case "setup", "settings"
                FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)
            Case Else
                Hint($"未知扩展导航页面标识：{PageKey}", HintType.Blue)
        End Select
    End Sub

    Public Sub ExecuteUiButtonAction(Btn As ExtensionUiActionButton)
        If Btn Is Nothing Then Return
        Dim Target = If(Btn.ActionTarget, "").Trim()
        Select Case If(Btn.ActionType, "hint").Trim().ToLowerInvariant()
            Case "open_url"
                Dim ParsedUri As Uri = Nothing
                If Uri.TryCreate(Target, UriKind.Absolute, ParsedUri) AndAlso
                   (ParsedUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) OrElse ParsedUri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)) Then
                    OpenWebsite(ParsedUri.AbsoluteUri)
                Else
                    Hint("仅允许打开 http:// 或 https:// 安全网页！", HintType.Red)
                End If
            Case "download_url"
                Dim DlUri As Uri = Nothing
                If Uri.TryCreate(Target, UriKind.Absolute, DlUri) AndAlso SecurityGuard.IsPublicSafeHttpsUri(DlUri) Then
                    PageToolsExtensions.TriggerExtensionDownloadItem(New ExtensionResourceItem With {.Title = Btn.Text, .DownloadUrl = DlUri.AbsoluteUri})
                Else
                    Hint("扩展下载链接无效或非安全公网 HTTPS 地址！", HintType.Red)
                End If
            Case "parse_resource_url"
                If String.IsNullOrWhiteSpace(Target) Then
                    Hint("请先在扩展动作中配置要解析的 Modrinth / CurseForge 链接。", HintType.Blue)
                Else
                    ResourceLinkResolver.ResolveAndOpenUrl(Target, Sub(Ok, Msg) Hint(Msg, If(Ok, HintType.Green, HintType.Red)))
                End If
            Case "set_mirror"
                If Not String.IsNullOrWhiteSpace(Target) Then
                    Settings.Set("ToolModMirrorHost", Target)
                    Hint($"已将社区资源镜像切换为：{Target}", HintType.Green)
                End If
            Case "apply_theme"
                Select Case Target.ToLowerInvariant()
                    Case "light", "0"
                        Settings.Set("UiColorMode", 0)
                        ThemeRefresh()
                        Hint("已切换为浅色模式！", HintType.Green)
                    Case "dark", "1"
                        Settings.Set("UiColorMode", 1)
                        ThemeRefresh()
                        Hint("已切换为深色模式！", HintType.Green)
                    Case "system", "auto", "2"
                        Settings.Set("UiColorMode", 2)
                        ThemeRefresh()
                        Hint("已切换为跟随系统深浅色！", HintType.Green)
                    Case "toggle_dark", "toggle"
                        Dim NextMode = If(Settings.Get(Of Integer)("UiColorMode") = 1, 0, 1)
                        Settings.Set("UiColorMode", NextMode)
                        ThemeRefresh()
                        Hint(If(NextMode = 1, "已切换为深色模式！", "已切换为浅色模式！"), HintType.Green)
                    Case Else
                        If Target.Split(","c).Length >= 4 Then
                            Hint("Windows 端受 PCL 合规约束固定为官方蓝色系，主题按钮请使用 light / dark / system 切换深浅色模式。", HintType.Blue)
                        Else
                            Hint($"未知主题动作目标：{Target}", HintType.Blue)
                        End If
                End Select
            Case "nav_page", "nav"
                NavigateByKey(Target)
            Case "open_folder"
                If Target.Equals("instance", StringComparison.OrdinalIgnoreCase) Then
                    Dim InstDir = If(McInstanceSelected?.PathIndie, McFolderSelected)
                    If Not String.IsNullOrWhiteSpace(InstDir) AndAlso Directory.Exists(InstDir) Then
                        OpenExplorer(InstDir.TrimEnd("\"c) & "\")
                    Else
                        Hint("当前未选中有效游戏实例目录！", HintType.Blue)
                    End If
                ElseIf String.IsNullOrWhiteSpace(Target) OrElse Target.Equals("extensions", StringComparison.OrdinalIgnoreCase) Then
                    Directory.CreateDirectory(ExtensionsRootDir)
                    OpenExplorer(ExtensionsRootDir & "\")
                ElseIf SecurityGuard.IsSafeRelativePath(Target) Then
                    Dim SubPath = Path.GetFullPath(Path.Combine(ExtensionsRootDir, Target))
                    Dim RootFull = Path.GetFullPath(ExtensionsRootDir).TrimEnd("\"c) & "\"
                    If SubPath.StartsWith(RootFull, StringComparison.OrdinalIgnoreCase) AndAlso Directory.Exists(SubPath) Then
                        OpenExplorer(SubPath.TrimEnd("\"c) & "\")
                    Else
                        Hint("目标扩展子目录不存在或越界，已阻止打开。", HintType.Red)
                    End If
                Else
                    Hint("非法目录路径，已阻止打开。", HintType.Red)
                End If
            Case "copy_text"
                ClipboardSet(Target, True)
            Case "import_preset"
                Dim PresetUri As Uri = Nothing
                If Uri.TryCreate(Target, UriKind.Absolute, PresetUri) AndAlso SecurityGuard.IsPublicSafeHttpsUri(PresetUri) Then
                    ResourceLinkResolver.ResolveAndOpenUrl(PresetUri.AbsoluteUri, Sub(Ok, Msg) Hint(Msg, If(Ok, HintType.Green, HintType.Red)))
                Else
                    If Not String.IsNullOrWhiteSpace(Target) Then ClipboardSet(Target, False)
                    NavigateByKey("presets")
                    Hint("已跳转到「下载 → 常用配置清单」，可直接导入分享文本。", HintType.Blue)
                End If
            Case Else
                Hint(If(String.IsNullOrWhiteSpace(Target), $"扩展动作已触发：{Btn.Text}", Target), HintType.Blue)
        End Select
    End Sub

    Public Sub CreateSampleExtensions()
        Directory.CreateDirectory(ExtensionsRootDir)

        '1. 示例：社区下载与工作流扩展（镜像 + 自定义资源清单 + 快捷页面）
        Dim DlExtDir = Path.Combine(ExtensionsRootDir, "sample-download-pack")
        Directory.CreateDirectory(DlExtDir)
        Dim DlManifest As New JObject From {
            {"id", "sample-download-pack"},
            {"name", "示例：生电 / 服务器常用工作流扩展"},
            {"version", "1.1.0"},
            {"author", "PCL Linking 示例"},
            {"kind", "下载+工作流"},
            {"description", "演示任意扩展能力：自定义下载资源列表、一键切换镜像站、快捷跳转与实用按钮。"},
            {"mirrorHost", "mod.mcimirror.top"},
            {"downloadItems", New JArray From {
                New JObject From {
                    {"title", "Carpet Mod（Modrinth 项目页）"},
                    {"description", "原版生电核心辅助模组，支持假人与技术特性统计。"},
                    {"category", "生电扩展"},
                    {"version", "1.20.x ~ 1.21.x"},
                    {"projectUrl", "https://modrinth.com/mod/carpet"}
                },
                New JObject From {
                    {"title", "Litematica 投影（Modrinth 项目页）"},
                    {"description", "配合百宝箱「图片转 .litematic」功能直接在游戏中加载投影建造。"},
                    {"category", "建筑辅助"},
                    {"version", "Fabric / NeoForge"},
                    {"projectUrl", "https://modrinth.com/mod/litematica"}
                }
            }},
            {"pages", New JArray From {
                New JObject From {
                    {"title", "社区扩展自定义页 · 快捷导航与指令工作流"},
                    {"description", "扩展不仅限于下载和主题，还可注入自定义页面、指令剪贴板与页面直达动作："},
                    {"buttons", New JArray From {
                        New JObject From {{"text", "直达「地图画与唱片」"}, {"actionType", "nav_page"}, {"actionTarget", "creative"}},
                        New JObject From {{"text", "复制推荐 JVM 参数"}, {"actionType", "copy_text"}, {"actionTarget", "-XX:+UseG1GC -XX:+ParallelRefProcEnabled -XX:MaxGCPauseMillis=200"}},
                        New JObject From {{"text", "打开当前实例目录"}, {"actionType", "open_folder"}, {"actionTarget", "instance"}}
                    }}
                }
            }}
        }
        File.WriteAllText(Path.Combine(DlExtDir, "extension.json"), DlManifest.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))

        '2. 示例：UI 扩展（自定义 XAML 卡片 + 深浅色模式快捷切换）
        Dim UiExtDir = Path.Combine(ExtensionsRootDir, "sample-ui-theme")
        Directory.CreateDirectory(UiExtDir)
        Dim UiManifest = BuildSampleUiThemeManifest()
        File.WriteAllText(Path.Combine(UiExtDir, "extension.json"), UiManifest.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))

        LoadAllExtensions()
    End Sub

    Private Function BuildSampleUiThemeManifest() As JObject
        Return New JObject From {
            {"id", "sample-ui-theme"},
            {"name", "示例：深浅色快捷切换 UI 扩展"},
            {"version", "1.1.0"},
            {"author", "PCL Linking 示例"},
            {"kind", "ui"},
            {"description", "演示声明式 UI 扩展：向百宝箱与扩展中心注入安全 XAML 卡片及一键切换深浅色模式按钮。"},
            {"uiCards", New JArray From {
                New JObject From {
                    {"title", "社区 UI 扩展 · 快捷深浅色面板"},
                    {"description", "无需编写 C#/VB 代码即可通过安全 XAML 与动作按钮扩展界面："},
                    {"xaml", "<Border xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" Padding=""10"" CornerRadius=""6"" Background=""#152563EB""><TextBlock Text=""此面板由社区扩展 sample-ui-theme 声明式 XAML 动态渲染，可在 PCL Linking\Extensions\ 自由修改或卸载。"" TextWrapping=""Wrap"" FontSize=""12.5""/></Border>"},
                    {"buttons", New JArray From {
                        New JObject From {{"text", "切换「浅色模式」"}, {"actionType", "apply_theme"}, {"actionTarget", "light"}},
                        New JObject From {{"text", "切换「深色模式」"}, {"actionType", "apply_theme"}, {"actionTarget", "dark"}},
                        New JObject From {{"text", "跟随系统深浅色"}, {"actionType", "apply_theme"}, {"actionTarget", "system"}}
                    }}
                }
            }}
        }
    End Function

End Module
