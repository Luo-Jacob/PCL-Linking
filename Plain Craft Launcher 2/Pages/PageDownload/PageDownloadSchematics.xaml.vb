Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input

Public Class PageDownloadSchematics

    Private _IsFirstLoaded As Boolean = False

    Private Sub PageDownloadSchematics_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If LabTargetSchematicsInstance IsNot Nothing Then
            LabTargetSchematicsInstance.Text = LocalizationCore.TranslateText(If(McInstanceSelected IsNot Nothing,
                $"目标保存实例：{McInstanceSelected.Name}（{GetSchematicsDir()}）",
                $"目标保存目录：{GetSchematicsDir()}"))
        End If
        RefreshLocalSchematics()
        If Not _IsFirstLoaded Then
            _IsFirstLoaded = True
            StartSearchSchematics("")
        End If
    End Sub

    Public Sub Refresh()
        RefreshLocalSchematics()
        StartSearchSchematics(If(TextSchematicQuery?.Text, ""))
    End Sub

    Private Function GetSchematicsDir() As String
        If McInstanceSelected IsNot Nothing Then
            Return Path.Combine(McInstanceSelected.PathIndie, "schematics")
        End If
        Return Path.Combine(McFolderSelected, "schematics")
    End Function

    Public Sub RefreshLocalSchematics()
        Try
            Dim IndieRoot = If(McInstanceSelected IsNot Nothing, McInstanceSelected.PathIndie, McFolderSelected)
            Dim SchemDir = GetSchematicsDir()
            Dim Items = WikiAndCommunityCore.ScanSchematics(IndieRoot)
            PanLocalSchematics.Children.Clear()
            If Not Items.Any() Then
                LabLocalSchematicsSummary.Text = LocalizationCore.TranslateText($"目录 {SchemDir} 暂无本地投影文件（支持 .litematic / .schem / .schematic / .nbt）。")
                Return
            End If
            LabLocalSchematicsSummary.Text = LocalizationCore.TranslateText($"目录：{SchemDir} · 共 {Items.Count} 个投影文件")
            For Each It In Items
                Dim LocalIt = It
                Dim DimPart = If(String.IsNullOrEmpty(LocalIt.DimensionsText), "", $" · 尺寸 {LocalIt.DimensionsText}")
                Dim AuthorPart = If(String.IsNullOrEmpty(LocalIt.Author), "", $" · 作者 {LocalIt.Author}")
                Dim SizeKb = Math.Max(1, CInt(Math.Ceiling(LocalIt.SizeBytes / 1024.0)))
                Dim Row As New MyListItem With {
                    .Title = If(String.IsNullOrEmpty(LocalIt.DisplayName), LocalIt.FileName, $"{LocalIt.DisplayName} ({LocalIt.FileName})"),
                    .Info = $"{LocalIt.Format.ToUpperInvariant()} · {SizeKb} KB{DimPart}{AuthorPart}",
                    .Height = 42,
                    .Type = MyListItem.CheckType.Clickable,
                    .Logo = "pack://application:,,,/images/Blocks/CommandBlock.png"
                }
                AddHandler Row.Click, Sub() OpenExplorer("/select,""" & LocalIt.FullPath & """")
                PanLocalSchematics.Children.Add(Row)
            Next
        Catch ex As Exception
            Logger.Warn(ex, "扫描本地 schematics 目录失败")
        End Try
    End Sub

    Private Sub TextSchematicQuery_KeyDown(sender As Object, e As KeyEventArgs) Handles TextSchematicQuery.KeyDown
        If e.Key = Key.Enter Then BtnSearchSchematics_Click()
    End Sub

    Private Sub BtnSearchSchematics_Click() Handles BtnSearchSchematics.Click
        StartSearchSchematics(If(TextSchematicQuery?.Text, ""))
    End Sub

    Private Sub StartSearchSchematics(Keyword As String)
        Dim CleanKw = If(Keyword, "").Trim()
        BtnSearchSchematics.IsEnabled = False
        LabSearchStatus.Visibility = Visibility.Visible
        LabSearchStatus.Text = LocalizationCore.TranslateText("正在搜索投影蓝图仓库与社区站点……")
        RunInNewThread(
        Sub()
            Try
                Dim Results = WikiAndCommunityCore.SearchOnlineSchematics(CleanKw)
                RunInUi(
                Sub()
                    PanOnlineSchematics.Children.Clear()
                    CardOnlineSchematics.Visibility = Visibility.Visible
                    LabSearchStatus.Text = LocalizationCore.TranslateText($"已加载 {Results.Count} 条投影蓝图资源。")
                    For Each Item In Results
                        Dim LocalItem = Item
                        Dim Prefix = If(LocalItem.Stars > 0, $"[{LocalItem.SourceLabel} ★{LocalItem.Stars}] ", $"[{LocalItem.SourceLabel}] ")
                        Dim Row As New MyListItem With {
                            .Title = Prefix & LocalItem.Name,
                            .Info = If(String.IsNullOrWhiteSpace(LocalItem.Description), LocalItem.Url, LocalItem.Description.ReplaceLineEndings(" ").Trim()),
                            .Height = 44,
                            .Type = MyListItem.CheckType.Clickable,
                            .Logo = "pack://application:,,,/images/Blocks/Grass.png"
                        }
                        If String.Equals(LocalItem.SourceLabel, "GitHub", StringComparison.OrdinalIgnoreCase) Then
                            Dim BtnFetch As New MyIconButton With {
                                .ToolTip = LocalizationCore.TranslateText("检测并下载该仓库中的 .litematic/.schem 文件到当前实例"),
                                .Logo = "M469 469V128a43 43 0 0 1 86 0v341h341a43 43 0 0 1 0 86H555v341a43 43 0 0 1-86 0V555H128a43 43 0 0 1 0-86h341z"
                            }
                            AddHandler BtnFetch.Click, Sub() DownloadFromGitHubRepo(LocalItem)
                            Row.Buttons = {BtnFetch}
                        End If
                        AddHandler Row.Click, Sub() OpenWebsite(LocalItem.Url)
                        PanOnlineSchematics.Children.Add(Row)
                    Next
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    LabSearchStatus.Text = LocalizationCore.TranslateText($"搜索失败：{ex.Message}")
                    Hint($"搜索投影蓝图失败：{ex.Message}", HintType.Red)
                End Sub)
            Finally
                RunInUi(Sub() BtnSearchSchematics.IsEnabled = True)
            End Try
        End Sub, "Search Online Schematics")
    End Sub

    Private Sub DownloadFromGitHubRepo(RepoItem As WikiAndCommunityCore.OnlineSchematicItem)
        Hint($"正在扫描 GitHub 仓库「{RepoItem.Name}」中的蓝图文件……", Log:=False)
        RunInNewThread(
        Sub()
            Try
                Dim Files = WikiAndCommunityCore.FetchGitHubSchematicFiles(RepoItem.Name)
                If Not Files.Any() Then
                    RunInUi(
                    Sub()
                        If MyMsgBox($"仓库「{RepoItem.Name}」的 Releases 与根目录未直接包含 .litematic/.schem 文件（可能在子目录中）。{vbCrLf}是否在浏览器中打开该仓库浏览与下载？",
                                    "未检测到直链蓝图文件", "打开仓库主页", "取消") = 1 Then
                            OpenWebsite(RepoItem.Url)
                        End If
                    End Sub)
                    Return
                End If
                RunInUi(
                Sub()
                    Dim Radios As New List(Of IMyRadio)
                    For Each F In Files.Take(15)
                        Dim SizeKb = If(F.SizeBytes > 0, $" ({Math.Max(1, CInt(Math.Ceiling(F.SizeBytes / 1024.0)))} KB)", "")
                        Radios.Add(New MyRadioBox With {.Text = F.Name & SizeKb})
                    Next
                    If Radios.Any() Then CType(Radios(0), MyRadioBox).Checked = True
                    Dim SchemDir = GetSchematicsDir()
                    Dim Picked = MyMsgBoxSelect(Radios.ToArray(), $"选择要下载到 {SchemDir} 的投影文件：", "下载蓝图", "取消")
                    If Not Picked.HasValue Then Return
                    Dim Chosen = Files(Picked.Value)
                    Directory.CreateDirectory(SchemDir)
                    Dim DestPath = Path.Combine(SchemDir, Path.GetFileName(Chosen.Name))
                    Dim Dl As New LoaderDownload($"下载投影：{Chosen.Name}", New List(Of NetFile) From {New NetFile({Chosen.DownloadUrl}, DestPath)}) With {.ProgressWeight = 10, .Block = True}
                    Dim TaskCombo As New LoaderCombo(Of Integer)($"下载投影：{Chosen.Name}", New List(Of LoaderBase) From {Dl})
                    TaskCombo.OnStateChanged =
                    Sub(MyLoader)
                        If MyLoader.State = LoadState.Finished Then
                            RunInUi(
                            Sub()
                                RefreshLocalSchematics()
                                Hint($"投影蓝图「{Chosen.Name}」已保存到 schematics 目录！", HintType.Green)
                            End Sub)
                        ElseIf MyLoader.State = LoadState.Failed Then
                            RunInUi(Sub() Hint($"下载投影失败：{MyLoader.Error.GetDisplay(False)}", HintType.Red))
                        End If
                    End Sub
                    TaskCombo.Start(1)
                    LoaderTaskbarAdd(TaskCombo)
                    FrmMain.BtnExtraDownload.ShowRefresh()
                    FrmMain.BtnExtraDownload.Ribble()
                    Hint($"已开始下载投影：{Chosen.Name}", HintType.Blue)
                End Sub)
            Catch ex As Exception
                RunInUi(Sub() Hint($"获取仓库蓝图失败：{ex.Message}", HintType.Red))
            End Try
        End Sub, "Fetch GitHub Schematic Files")
    End Sub

    Private Sub BtnOpenAbFielder_Click() Handles BtnOpenAbFielder.Click
        Dim Kw = If(TextSchematicQuery?.Text, "").Trim()
        OpenWebsite(If(String.IsNullOrEmpty(Kw), "https://abfielder.com/", "https://abfielder.com/Products?search=" & StringUtils.UrlEscape(Kw)))
    End Sub

    Private Sub BtnOpenPmcSchematics_Click() Handles BtnOpenPmcSchematics.Click
        Dim Kw = If(TextSchematicQuery?.Text, "").Trim()
        OpenWebsite(If(String.IsNullOrEmpty(Kw), "https://www.planetminecraft.com/projects/tag/schematic/", "https://www.planetminecraft.com/projects/tag/schematic/?keywords=" & StringUtils.UrlEscape(Kw)))
    End Sub

    Private Sub BtnOpenSchematicsDir_Click() Handles BtnOpenSchematicsDir.Click
        Dim Dir = GetSchematicsDir()
        Directory.CreateDirectory(Dir)
        OpenExplorer("""" & Dir & """")
    End Sub

    Private Sub BtnRefreshLocalSchematics_Click() Handles BtnRefreshLocalSchematics.Click
        RefreshLocalSchematics()
        Hint("已刷新本地投影蓝图列表", HintType.Green)
    End Sub

End Class
