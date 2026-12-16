Imports System.IO

Public Class PageToolsExtensions
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False
    Private IsSyncingDllToggle As Boolean = False

    Private Sub PageToolsExtensions_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        RemoveHandler ExtensionManager.ExtensionsChanged, AddressOf OnExtensionsChanged
        AddHandler ExtensionManager.ExtensionsChanged, AddressOf OnExtensionsChanged

        IsSyncingDllToggle = True
        Try
            CheckAllowDllExt.Checked = ExtensionManager.IsDllExtensionsAllowed()
        Finally
            IsSyncingDllToggle = False
        End Try

        If Not IsFirstLoaded Then
            IsFirstLoaded = True
            If ExtensionManager.GetAllExtensions() IsNot Nothing Then RefreshAllExtViews()
        Else
            RefreshUiCards()
        End If
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        ExtensionManager.LoadAllExtensions()
        Hint("已重新扫描并加载全部扩展！", HintType.Green)
    End Sub

    Private Sub OnExtensionsChanged()
        RunInUi(Sub() RefreshAllExtViews())
    End Sub

    Private Sub RefreshAllExtViews()
        RefreshInstalledList()
        RefreshDownloadResources()
        RefreshUiCards()
    End Sub

    Private Sub CheckAllowDllExt_Change() Handles CheckAllowDllExt.Change
        If IsSyncingDllToggle Then Return
        If CheckAllowDllExt.Checked Then
            If MyMsgBox("开启后，扩展目录内附带的 .NET DLL 将被直接作为本地代码加载执行，存在较高安全风险！" & vbCrLf &
                        "请仅在确认扩展来源可靠后启用。确定要允许加载 DLL 扩展吗？",
                        "高风险操作确认", "确认开启", "取消", IsWarn:=True) <> 1 Then
                IsSyncingDllToggle = True
                CheckAllowDllExt.Checked = False
                IsSyncingDllToggle = False
                Return
            End If
        End If
        Settings.Set("ToolExtensionsAllowDll", CheckAllowDllExt.Checked)
        ExtensionManager.LoadAllExtensions()
    End Sub

    Private Sub BtnImportExt_Click() Handles BtnImportExt.Click
        Dim Picked = Dialogs.SelectFile("选择扩展压缩包", False, filter:={({"pcllkext", "zip"}, "PCLLK 扩展包")}).FirstOrDefault()
        If String.IsNullOrEmpty(Picked) Then Return
        Dim Res = ExtensionManager.ImportExtensionZip(Picked)
        Hint(Res.Message, If(Res.Ok, HintType.Green, HintType.Red))
    End Sub

    Private Sub BtnCreateBlankExt_Click() Handles BtnCreateBlankExt.Click
        Dim TemplateDir = Path.Combine(ExtensionManager.ExtensionsRootDir, "my-custom-extension")
        Dim ManifestPath = Path.Combine(TemplateDir, "extension.json")
        If File.Exists(ManifestPath) Then
            OpenExplorer(TemplateDir & "\")
            Hint("模板扩展已存在，已打开其文件夹供你编辑（修改后点「重新加载全部」即可生效）。", HintType.Blue)
            Return
        End If
        Directory.CreateDirectory(TemplateDir)
        Dim TemplateJson = "{" & vbCrLf &
            "  ""id"": ""my-custom-extension""," & vbCrLf &
            "  ""name"": ""我的第一个自定义扩展""," & vbCrLf &
            "  ""version"": ""1.0.0""," & vbCrLf &
            "  ""author"": ""玩家自定义""," & vbCrLf &
            "  ""kind"": ""常用工具""," & vbCrLf &
            "  ""description"": ""你可以自由修改此 extension.json 来添加常用资源链接、快捷按钮或界面卡片。""," & vbCrLf &
            "  ""downloadItems"": [" & vbCrLf &
            "    {" & vbCrLf &
            "      ""title"": ""Sodium 钠（Modrinth 示例条目）""," & vbCrLf &
            "      ""description"": ""修改 projectUrl 或改为 https://... 直链 url 即可添加你的常用资源""," & vbCrLf &
            "      ""category"": ""性能优化""," & vbCrLf &
            "      ""version"": ""1.21.x""," & vbCrLf &
            "      ""projectUrl"": ""https://modrinth.com/mod/sodium""" & vbCrLf &
            "    }" & vbCrLf &
            "  ]," & vbCrLf &
            "  ""pages"": [" & vbCrLf &
            "    {" & vbCrLf &
            "      ""title"": ""自定义快捷面板""," & vbCrLf &
            "      ""description"": ""在下方自定义按钮动作（改完记得点扩展中心「重新加载全部」）：""," & vbCrLf &
            "      ""buttons"": [" & vbCrLf &
            "        { ""text"": ""打开当前实例目录"", ""actionType"": ""open_folder"", ""actionTarget"": ""instance"" }," & vbCrLf &
            "        { ""text"": ""复制服务器常用指令"", ""actionType"": ""copy_text"", ""actionTarget"": ""/gamerule keepInventory true"" }" & vbCrLf &
            "      ]" & vbCrLf &
            "    }" & vbCrLf &
            "  ]" & vbCrLf &
            "}"
        File.WriteAllText(ManifestPath, TemplateJson, New System.Text.UTF8Encoding(False))
        ExtensionManager.LoadAllExtensions()
        OpenExplorer(TemplateDir & "\")
        Hint("已新建空白扩展模板 my-custom-extension 并加载！可直接编辑 extension.json。", HintType.Green)
    End Sub

    Private Sub BtnReloadExts_Click() Handles BtnReloadExts.Click
        ExtensionManager.LoadAllExtensions()
        Hint("已重新加载全部扩展！", HintType.Green)
    End Sub

    Private Sub BtnOpenExtDir_Click() Handles BtnOpenExtDir.Click
        Directory.CreateDirectory(ExtensionManager.ExtensionsRootDir)
        OpenExplorer(ExtensionManager.ExtensionsRootDir & "\")
    End Sub

    Private Sub RefreshInstalledList()
        PanExtensionList.Children.Clear()
        Dim Exts = ExtensionManager.GetAllExtensions()
        HintExtEmpty.Visibility = If(Exts.Any(), Visibility.Collapsed, Visibility.Visible)

        For Each Ext In Exts
            Dim LocalExt = Ext
            Dim KindBadge As String
            Select Case If(LocalExt.Kind, "").Trim().ToLowerInvariant()
                Case "download"
                    KindBadge = "下载扩展"
                Case "ui"
                    KindBadge = "UI 扩展"
                Case "tool", "tools"
                    KindBadge = "工具扩展"
                Case "theme"
                    KindBadge = "主题扩展"
                Case "workflow"
                    KindBadge = "工作流扩展"
                Case "preset"
                    KindBadge = "配置清单扩展"
                Case "server"
                    KindBadge = "联机/开服扩展"
                Case "hybrid", ""
                    KindBadge = "综合扩展"
                Case Else
                    KindBadge = LocalExt.Kind.Trim()
            End Select
            If Not String.IsNullOrEmpty(LocalExt.EntryDll) Then
                KindBadge &= If(LocalExt.IsDllLoaded, " · DLL已加载", " · DLL未加载")
            End If
            Dim StateTag = If(LocalExt.Enabled, "已启用", "已禁用")
            Dim ErrPart = If(String.IsNullOrWhiteSpace(LocalExt.LoadError), "", $" | 提示：{LocalExt.LoadError}")

            Dim Row As New MyListItem With {
                .Title = $"{LocalExt.Name}  v{LocalExt.Version}  [{KindBadge} · {StateTag}]",
                .Info = $"作者：{LocalExt.Author} · {LocalExt.Description}{ErrPart}",
                .Height = 46,
                .Type = MyListItem.CheckType.None,
                .Logo = "pack://application:,,,/images/Blocks/CommandBlock.png"
            }

            If Not String.IsNullOrWhiteSpace(LocalExt.MirrorHost) AndAlso LocalExt.Enabled Then
                Dim BtnUseMirror As New MyIconButton With {.ToolTip = $"切换镜像域名为 {LocalExt.MirrorHost}", .Logo = Logo.IconButtonRefresh}
                AddHandler BtnUseMirror.Click,
                Sub()
                    Settings.Set("ToolModMirrorHost", LocalExt.MirrorHost)
                    Hint($"已应用扩展镜像域名：{LocalExt.MirrorHost}", HintType.Green)
                End Sub
                Dim BtnToggle As New MyIconButton With {.ToolTip = If(LocalExt.Enabled, "禁用扩展", "启用扩展"), .Logo = If(LocalExt.Enabled, Logo.IconButtonCross, Logo.IconButtonOpen)}
                AddHandler BtnToggle.Click, Sub() ExtensionManager.ToggleExtension(LocalExt.Id, Not LocalExt.Enabled)
                Dim BtnDel As New MyIconButton With {.ToolTip = "卸载并删除扩展文件夹", .Logo = Logo.IconButtonDelete}
                AddHandler BtnDel.Click,
                Sub()
                    If MyMsgBox($"确定要卸载扩展「{LocalExt.Name}」吗？", "卸载扩展", "卸载", "取消", IsWarn:=True) = 1 Then
                        If ExtensionManager.UninstallExtension(LocalExt.Id) Then
                            Hint($"已卸载扩展「{LocalExt.Name}」", HintType.Green)
                        Else
                            Hint($"卸载扩展「{LocalExt.Name}」失败，请检查文件是否被占用或手动删除目录。", HintType.Red)
                        End If
                    End If
                End Sub
                Row.Buttons = {BtnUseMirror, BtnToggle, BtnDel}
            Else
                Dim BtnToggle As New MyIconButton With {.ToolTip = If(LocalExt.Enabled, "禁用扩展", "启用扩展"), .Logo = If(LocalExt.Enabled, Logo.IconButtonCross, Logo.IconButtonOpen)}
                AddHandler BtnToggle.Click, Sub() ExtensionManager.ToggleExtension(LocalExt.Id, Not LocalExt.Enabled)
                Dim BtnDel As New MyIconButton With {.ToolTip = "卸载并删除扩展文件夹", .Logo = Logo.IconButtonDelete}
                AddHandler BtnDel.Click,
                Sub()
                    If MyMsgBox($"确定要卸载扩展「{LocalExt.Name}」吗？", "卸载扩展", "卸载", "取消", IsWarn:=True) = 1 Then
                        If ExtensionManager.UninstallExtension(LocalExt.Id) Then
                            Hint($"已卸载扩展「{LocalExt.Name}」", HintType.Green)
                        Else
                            Hint($"卸载扩展「{LocalExt.Name}」失败，请检查文件是否被占用或手动删除目录。", HintType.Red)
                        End If
                    End If
                End Sub
                Row.Buttons = {BtnToggle, BtnDel}
            End If

            PanExtensionList.Children.Add(Row)
        Next
    End Sub

    Private Sub TextExtSearch_KeyDown(sender As Object, e As KeyEventArgs) Handles TextExtSearch.KeyDown
        If e.Key = Key.Enter Then RefreshDownloadResources()
    End Sub
    Private Sub BtnExtSearch_Click() Handles BtnExtSearch.Click
        RefreshDownloadResources()
    End Sub

    Private Sub RefreshDownloadResources()
        PanExtDownloadItems.Children.Clear()
        Dim Items = ExtensionManager.GetEnabledDownloadResources(TextExtSearch.Text)
        HintExtDownloadEmpty.Visibility = If(Items.Any(), Visibility.Collapsed, Visibility.Visible)

        For Each ResItem In Items
            Dim LocalItem = ResItem
            Dim Row As New MyListItem With {
                .Title = LocalItem.Title & If(String.IsNullOrWhiteSpace(LocalItem.VersionText), "", $" ({LocalItem.VersionText})"),
                .Info = $"[{LocalItem.Category} · 来源：{LocalItem.SourceName}] {LocalItem.Description}",
                .Height = 46,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = "pack://application:,,,/images/Blocks/Grass.png"
            }
            AddHandler Row.Click, Sub() TriggerExtensionDownloadItem(LocalItem)
            PanExtDownloadItems.Children.Add(Row)
        Next
    End Sub

    Public Shared Sub TriggerExtensionDownloadItem(Item As ExtensionResourceItem)
        If Item Is Nothing Then Return
        If Not String.IsNullOrWhiteSpace(Item.DownloadUrl) Then
            Dim DlUri As Uri = Nothing
            If Not Uri.TryCreate(Item.DownloadUrl, UriKind.Absolute, DlUri) OrElse Not SecurityGuard.IsPublicSafeHttpsUri(DlUri) Then
                Hint("扩展下载链接无效或非安全公网 HTTPS 地址！", HintType.Red)
                Return
            End If
            Dim FileName = If(Not String.IsNullOrWhiteSpace(Item.VersionText) AndAlso Item.VersionText.Contains("."),
                              Item.VersionText.Trim(),
                              Uri.UnescapeDataString(Path.GetFileName(DlUri.LocalPath)))
            For Each Ch In Path.GetInvalidFileNameChars()
                FileName = FileName.Replace(Ch, "_"c)
            Next
            If String.IsNullOrWhiteSpace(FileName) Then FileName = "extension_download.bin"
            Dim SavePath = Dialogs.SaveFile($"下载扩展资源：{Item.Title}", FileName)
            If String.IsNullOrEmpty(SavePath) Then Return
            Dim DlLoader As New LoaderCombo(Of Integer)($"扩展下载：{Item.Title}", {
                New LoaderDownload("下载扩展文件", {
                    New NetFile({DlUri.AbsoluteUri}, SavePath, New FileChecker With {.MinSize = 1}, SimulateBrowserHeaders:=True)
                }) With {.ProgressWeight = 8, .Block = True}
            })
            DlLoader.OnStateChanged = Sub(L) LoaderStateChangedHintOnly(L)
            DlLoader.Start(1)
            LoaderTaskbarAdd(DlLoader)
            FrmMain.BtnExtraDownload.ShowRefresh()
            FrmMain.BtnExtraDownload.Ribble()
            Hint($"已启动扩展资源下载：{FileName}", HintType.Blue)
        ElseIf Not String.IsNullOrWhiteSpace(Item.ProjectUrl) Then
            Dim ProjUri As Uri = Nothing
            If Not Uri.TryCreate(Item.ProjectUrl, UriKind.Absolute, ProjUri) OrElse
               Not (ProjUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) OrElse ProjUri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)) Then
                Hint("扩展网页链接无效或协议不受支持！", HintType.Red)
                Return
            End If
            If ProjUri.AbsoluteUri.Contains("modrinth.com/") OrElse ProjUri.AbsoluteUri.Contains("curseforge.com/minecraft/") Then
                ResourceLinkResolver.ResolveAndOpenUrl(ProjUri.AbsoluteUri, Sub(Ok, Msg) Hint(Msg, If(Ok, HintType.Green, HintType.Red)))
            Else
                OpenWebsite(ProjUri.AbsoluteUri)
            End If
        Else
            Hint("该扩展条目未配置下载链接或网页链接。", HintType.Blue)
        End If
    End Sub

    Private Sub RefreshUiCards()
        PanExtUiCards.Children.Clear()
        Dim Cards = ExtensionManager.GetEnabledUiCards()
        Dim CustomPages = ExtensionManager.GetEnabledCustomPages()
        HintExtUiEmpty.Visibility = If(Cards.Any() OrElse CustomPages.Any(), Visibility.Collapsed, Visibility.Visible)
        For Each Entry In Cards
            PanExtUiCards.Children.Add(BuildUiCardBorder(Entry.Card))
        Next
        For Each PageEntry In CustomPages
            PanExtUiCards.Children.Add(BuildUiCardBorder(PageEntry.Page))
        Next
    End Sub

    Public Shared Function BuildUiCardBorder(CardDef As ExtensionManager.ExtensionUiCardDef) As Border
        Dim Box As New Border With {
            .Padding = New Thickness(14, 10, 14, 10),
            .Margin = New Thickness(0, 0, 0, 10),
            .CornerRadius = New CornerRadius(6),
            .BorderThickness = New Thickness(1)
        }
        Box.SetResourceReference(Border.BackgroundProperty, "ColorBrushSurface")
        Box.SetResourceReference(Border.BorderBrushProperty, "ColorBrush5")
        Box.SetResourceReference(TextElement.ForegroundProperty, "ColorBrush1")

        Dim Inner As New StackPanel()
        Dim TitleTb As New TextBlock With {.Text = CardDef.Title, .FontWeight = FontWeights.SemiBold, .FontSize = 13.5, .Margin = New Thickness(0, 0, 0, 4)}
        TitleTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
        Inner.Children.Add(TitleTb)

        If Not String.IsNullOrWhiteSpace(CardDef.Description) Then
            Dim DescTb As New TextBlock With {.Text = CardDef.Description, .FontSize = 12, .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 0, 0, 8)}
            DescTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            Inner.Children.Add(DescTb)
        End If

        If CardDef.IsDllCustomPanel AndAlso CardDef.SourceExtension?.Instance IsNot Nothing Then
            Try
                Dim Panel = CardDef.SourceExtension.Instance.CreateCustomPanel()
                If Panel IsNot Nothing Then
                    Inner.Children.Add(New ContentPresenter With {.Content = Panel, .Margin = New Thickness(0, 0, 0, 8)})
                End If
            Catch ex As Exception
                Inner.Children.Add(New MyHint With {.Theme = MyHint.Themes.Red, .Text = $"DLL 扩展面板渲染失败：{ex.Message}", .Margin = New Thickness(0, 0, 0, 8)})
            End Try
        ElseIf CardDef.CustomElement IsNot Nothing Then
            Dim OldHost = TryCast(LogicalTreeHelper.GetParent(CardDef.CustomElement), ContentPresenter)
            If OldHost IsNot Nothing Then OldHost.Content = Nothing
            Dim WrapHolder As New ContentPresenter With {.Content = CardDef.CustomElement, .Margin = New Thickness(0, 0, 0, 8)}
            Inner.Children.Add(WrapHolder)
        ElseIf Not String.IsNullOrWhiteSpace(CardDef.XamlContent) Then
            Dim ErrMsg As String = Nothing
            Dim Parsed = ExtensionManager.TryParseDeclarativeXaml(CardDef.XamlContent, ErrMsg)
            If Parsed IsNot Nothing Then
                Inner.Children.Add(New ContentPresenter With {.Content = Parsed, .Margin = New Thickness(0, 0, 0, 8)})
            Else
                Inner.Children.Add(New MyHint With {.Theme = MyHint.Themes.Red, .Text = ErrMsg, .Margin = New Thickness(0, 0, 0, 8)})
            End If
        End If

        If CardDef.Buttons IsNot Nothing AndAlso CardDef.Buttons.Any() Then
            Dim BtnWrap As New WrapPanel()
            For Each B In CardDef.Buttons
                Dim LocalBtn = B
                Dim BtnCtrl As New MyButton With {
                    .Text = LocalBtn.Text,
                    .Height = 26,
                    .Padding = New Thickness(10, 0, 10, 0),
                    .Margin = New Thickness(0, 2, 8, 2),
                    .ColorType = MyButton.ColorState.Highlight
                }
                AddHandler BtnCtrl.Click, Sub() ExtensionManager.ExecuteUiButtonAction(LocalBtn)
                BtnWrap.Children.Add(BtnCtrl)
            Next
            Inner.Children.Add(BtnWrap)
        End If

        Box.Child = Inner
        Return Box
    End Function

End Class
