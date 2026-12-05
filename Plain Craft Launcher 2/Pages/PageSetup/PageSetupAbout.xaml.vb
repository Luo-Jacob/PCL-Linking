Imports System.Diagnostics
Imports System.IO

Public Class PageSetupAbout

    Private IsSyncingAutoUpdate As Boolean = False
    Private Shared IsUpdatingSelf As Boolean = False

    Private Sub PageSetupAbout_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        LabVersion.Text = VersionBaseName
        LabFooterVersion.Text = $"{VersionDisplay} · 基于 PCL 2.14.0.0 开源版二次开发"
        IsSyncingAutoUpdate = True
        Try
            ChkAutoUpdate.Checked = Settings.Get(Of Boolean)("SystemAutoUpdate")
        Finally
            IsSyncingAutoUpdate = False
        End Try
    End Sub

    Private Sub ChkAutoUpdate_Change() Handles ChkAutoUpdate.Change
        If IsSyncingAutoUpdate Then Return
        If Not ChkAutoUpdate.Checked Then
            If MyMsgBox("关闭自动更新后，PCL Linking 将不会自动从 GitHub 下载新版本并覆盖重启，可能会错过联机修复与安全更新。" & vbCrLf &
                        "确定要关闭自动更新吗？",
                        "关闭自动更新确认", "确认关闭", "保持开启", IsWarn:=True) <> 1 Then
                IsSyncingAutoUpdate = True
                Try
                    ChkAutoUpdate.Checked = True
                Finally
                    IsSyncingAutoUpdate = False
                End Try
                Return
            End If
            Settings.Set("SystemAutoUpdate", False)
            Hint("已关闭自动更新（仍可随时在此重新开启或手动检查更新）。", HintType.Blue)
        Else
            Settings.Set("SystemAutoUpdate", True)
            Hint("已开启自动更新：启动或检测到 GitHub 新版本时将自动校验并覆盖重启。", HintType.Green)
        End If
    End Sub

    Private Sub BtnCopyDevQQ_Click() Handles BtnCopyDevQQ.Click
        ClipboardSet("3992309256", False)
        Hint("已复制开发者 QQ：3992309256", HintType.Green)
    End Sub

    Private Sub BtnCopyQQ_Click() Handles BtnCopyQQ.Click
        ClipboardSet("870143562", False)
        Hint("已复制社区 QQ 群号：870143562", HintType.Green)
    End Sub

    Private Sub BtnSponsorLTCat_Click() Handles BtnSponsorLTCat.Click
        OpenWebsite("https://meloong.com/afd/a/LTCat")
    End Sub

    Private Sub BtnOpenPclRepo_Click() Handles BtnOpenPclRepo.Click
        OpenWebsite("https://github.com/Meloong-Git/PCL")
    End Sub

    Private Sub BtnOpenLmlRepo_Click() Handles BtnOpenLmlRepo.Click
        OpenWebsite("https://github.com/Luo-Jacob/PCL-Linking")
    End Sub

    Private Sub BtnOpenPrivacyDoc_Click() Handles BtnOpenPrivacyDoc.Click
        OpenWebsite("https://github.com/Luo-Jacob/PCL-Linking/blob/main/PRIVACY.md")
    End Sub

    Private Sub BtnOpenThirdPartyDoc_Click() Handles BtnOpenThirdPartyDoc.Click
        OpenWebsite("https://github.com/Luo-Jacob/PCL-Linking/blob/main/THIRD-PARTY-LICENSES.md")
    End Sub

    Private Sub BtnCheckUpdate_Click() Handles BtnCheckUpdate.Click
        CheckGitHubUpdateAsync(SilentIfLatest:=False, StatusControl:=LabUpdateStatus, ButtonControl:=BtnCheckUpdate)
    End Sub

    Public Shared Sub CheckGitHubUpdateAsync(Optional SilentIfLatest As Boolean = False,
                                             Optional StatusControl As TextBlock = Nothing,
                                             Optional ButtonControl As MyButton = Nothing,
                                             Optional AutoDownloadAndApply As Boolean = False)
        If ButtonControl IsNot Nothing Then ButtonControl.IsEnabled = False
        If StatusControl IsNot Nothing Then StatusControl.Text = LocalizationCore.TranslateText("正在从 GitHub Releases 检查最新版本…")
        If Not SilentIfLatest Then Hint("正在检查 GitHub 最新版本…", HintType.Blue)

        RunInNewThread(
        Sub()
            Try
                Dim Headers As String(,) = {{"User-Agent", $"PCL-Linking/{VersionBaseName.Replace(" ", "")}"}}
                Dim Json = ModNet.NetRequestByClient(
                    GitHubReleaseCheckCore.LatestReleaseApiUrl,
                    Accept:="application/vnd.github+json",
                    Timeout:=12000,
                    Headers:=Headers,
                    RequireJson:=True,
                    MakeLog:=Not SilentIfLatest)
                Dim Res = GitHubReleaseCheckCore.ParseLatestReleaseJson(Json, VersionBaseName)

                RunInUi(
                Sub()
                    If ButtonControl IsNot Nothing Then ButtonControl.IsEnabled = True
                    If Not Res.HasUpdate Then
                        If StatusControl IsNot Nothing Then
                            StatusControl.Text = LocalizationCore.TranslateText($"当前 {VersionBaseName} 已是最新正式版（GitHub 最新：{Res.LatestTag}）。")
                        End If
                        If Not SilentIfLatest Then
                            Hint($"当前 {VersionBaseName} 已是最新版本！", HintType.Green)
                        End If
                        Return
                    End If

                    If StatusControl IsNot Nothing Then
                        StatusControl.Text = LocalizationCore.TranslateText($"发现新版本：{Res.LatestTag}（当前 {VersionBaseName}），点击检查可打开下载页。")
                    End If

                    Dim NotesSnippet = If(Res.ReleaseNotes, "").Trim()
                    If NotesSnippet.Length > 700 Then NotesSnippet = NotesSnippet.Substring(0, 700).TrimEnd() & vbCrLf & "……"
                    Dim AssetInfo As New System.Text.StringBuilder()
                    AssetInfo.AppendLine($"发现新版本：{Res.ReleaseName}（当前：{VersionBaseName}）")
                    If Not String.IsNullOrEmpty(Res.PublishedAt) Then AssetInfo.AppendLine($"发布时间：{Res.PublishedAt}")
                    If Not String.IsNullOrEmpty(Res.AssetName) AndAlso Res.AssetSizeBytes > 0 Then
                        Dim SizeMb = Res.AssetSizeBytes / (1024.0 * 1024.0)
                        AssetInfo.AppendLine($"发布包：{Res.AssetName}（{SizeMb:0.00} MB）")
                    End If
                    If Not String.IsNullOrEmpty(Res.AssetSha256) Then AssetInfo.AppendLine($"SHA-256：{Res.AssetSha256}")
                    If Not String.IsNullOrEmpty(NotesSnippet) Then
                        AssetInfo.AppendLine()
                        AssetInfo.AppendLine("更新说明：")
                        AssetInfo.AppendLine(NotesSnippet)
                    End If

                    If AutoDownloadAndApply AndAlso Not String.IsNullOrEmpty(Res.AssetDownloadUrl) AndAlso BuildType <> BuildTypes.Debug Then
                        If StatusControl IsNot Nothing Then
                            StatusControl.Text = LocalizationCore.TranslateText($"发现新版本：{Res.LatestTag}（当前 {VersionBaseName}），正在自动下载并覆盖更新…")
                        End If
                        Hint($"发现新版本 {Res.LatestTag}，正在后台自动下载更新并准备重启…", HintType.Green)
                        StartSelfUpdateFromRelease(Res, StatusControl)
                        Return
                    End If

                    If SilentIfLatest Then
                        Hint($"发现新版本 {Res.LatestTag}！可前往「设置 → 关于」查看更新日志并下载。", HintType.Green)
                    Else
                        Dim HasDlUrl = Not String.IsNullOrEmpty(Res.AssetDownloadUrl)
                        Dim Choice = If(HasDlUrl,
                            MyMsgBox(AssetInfo.ToString().TrimEnd(), "发现 GitHub 新版本", "立即下载并覆盖重启", "打开 Release 页面", "稍后"),
                            MyMsgBox(AssetInfo.ToString().TrimEnd(), "发现 GitHub 新版本", "打开 Release 页面", "稍后"))
                        If HasDlUrl AndAlso Choice = 1 Then
                            StartSelfUpdateFromRelease(Res, StatusControl)
                        ElseIf (HasDlUrl AndAlso Choice = 2) OrElse (Not HasDlUrl AndAlso Choice = 1) Then
                            OpenWebsite(Res.HtmlUrl)
                        End If
                    End If
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "检查 GitHub Releases 更新失败")
                RunInUi(
                Sub()
                    If ButtonControl IsNot Nothing Then ButtonControl.IsEnabled = True
                    If StatusControl IsNot Nothing Then
                        StatusControl.Text = $"检查更新失败：{ex.Message}（可手动访问 github.com/Luo-Jacob/PCL-Linking/releases）"
                    End If
                    If Not SilentIfLatest Then
                        Hint($"检查新版本失败：{ex.Message}", HintType.Red)
                    End If
                End Sub)
            End Try
        End Sub, "GitHub Release Check")
    End Sub

    ''' <summary>
    ''' 从已验证的 GitHub Releases 下载新版 PCLLK.exe，校验 SHA-256 与 PE 文件头后原地覆盖并重启。
    ''' 全程使用原生 File.Move + Process.Start(--wait)，不依赖批处理/命令行脚本。
    ''' </summary>
    Public Shared Sub StartSelfUpdateFromRelease(Res As GitHubReleaseCheckCore.ReleaseCheckResult,
                                                 Optional StatusControl As TextBlock = Nothing)
        If Res Is Nothing OrElse String.IsNullOrWhiteSpace(Res.AssetDownloadUrl) Then Return
        If Not GitHubReleaseCheckCore.IsAllowedGitHubReleaseUrl(Res.AssetDownloadUrl) Then
            Hint("更新包地址不在允许的 GitHub 安全域名范围内，已终止更新！", HintType.Red)
            Return
        End If
        If IsUpdatingSelf Then
            Hint("正在下载并准备自动更新，请稍候…", HintType.Blue)
            Return
        End If

        Dim CurrentExe = If(File.Exists(PathExe), PathExe, Process.GetCurrentProcess().MainModule?.FileName)
        If String.IsNullOrWhiteSpace(CurrentExe) OrElse Not File.Exists(CurrentExe) Then
            Hint("未能定位当前主程序路径，请前往 Release 页面手动更新。", HintType.Red)
            Return
        End If

        IsUpdatingSelf = True
        Dim StagedExe = Path.Combine(PathTemp, "Cache", $"PCLLK_Update_{GetUuid()}.exe")
        DirectoryUtils.Create(Path.GetDirectoryName(StagedExe))

        Dim Checker As New FileChecker With {.MinSize = 1024 * 1024}
        If Not String.IsNullOrWhiteSpace(Res.AssetSha256) Then
            Checker.Hash = Res.AssetSha256.ToLowerInvariant()
        End If

        Dim Loaders As New List(Of LoaderBase) From {
            New LoaderDownload($"下载新版本 {Res.LatestTag}", {
                New NetFile({Res.AssetDownloadUrl}, StagedExe, Checker, SimulateBrowserHeaders:=True)
            }) With {.ProgressWeight = 9, .Block = True},
            New LoaderTask(Of Integer, Integer)("校验并覆盖更新程序",
            Sub()
                If Not File.Exists(StagedExe) OrElse New FileInfo(StagedExe).Length < 1024L * 1024L Then
                    Throw New Exception("下载的更新包不完整或体积异常！")
                End If
                '校验 Windows PE 文件头 (MZ)
                Dim Magic(1) As Byte
                Using Fs = File.OpenRead(StagedExe)
                    If Fs.Read(Magic, 0, 2) < 2 OrElse Magic(0) <> &H4D OrElse Magic(1) <> &H5A Then
                        Throw New Exception("更新包文件格式异常（非有效可执行文件）！")
                    End If
                End Using

                Dim BackupExe = CurrentExe & ".old"
                If File.Exists(BackupExe) Then
                    Try
                        File.Delete(BackupExe)
                    Catch exDel As Exception
                        Logger.Warn(exDel, "清理旧版备份失败，尝试继续覆盖")
                    End Try
                End If

                'Windows 允许重命名正在运行的 EXE 自身
                File.Move(CurrentExe, BackupExe)
                Try
                    File.Copy(StagedExe, CurrentExe, True)
                Catch
                    If Not File.Exists(CurrentExe) AndAlso File.Exists(BackupExe) Then
                        File.Move(BackupExe, CurrentExe)
                    End If
                    Throw
                End Try
                Try
                    If File.Exists(StagedExe) Then File.Delete(StagedExe)
                Catch
                End Try
            End Sub) With {.ProgressWeight = 1}
        }

        Dim MainLoader As New LoaderCombo(Of Integer)($"自动更新 PCL Linking ({Res.LatestTag})", Loaders)
        MainLoader.OnStateChanged =
        Sub(L As LoaderBase)
            LoaderStateChangedHintOnly(L)
            If L.State = LoadState.Finished Then
                If StatusControl IsNot Nothing Then
                    StatusControl.Text = LocalizationCore.TranslateText($"已下载并覆盖更新至 {Res.LatestTag}，正在重启…")
                End If
                Hint($"已更新至 {Res.LatestTag}，正在重启 PCL Linking…", HintType.Green)
                Try
                    Process.Start(New ProcessStartInfo(CurrentExe, "--wait") With {
                        .UseShellExecute = False,
                        .WorkingDirectory = Path.GetDirectoryName(CurrentExe)
                    })
                    FrmMain.EndProgram(False)
                Catch exRestart As Exception
                    IsUpdatingSelf = False
                    Logger.Warn(exRestart, "更新完成后自动重启失败")
                    Hint($"文件已更新至 {Res.LatestTag}，但自动重启失败，请手动重新打开：{exRestart.Message}", HintType.Red)
                End Try
            ElseIf L.State = LoadState.Failed OrElse L.State = LoadState.Canceled Then
                IsUpdatingSelf = False
                Try
                    If File.Exists(StagedExe) Then File.Delete(StagedExe)
                Catch
                End Try
                Dim ErrMsg = If(L.Error?.Message, "更新任务已取消")
                If StatusControl IsNot Nothing Then
                    StatusControl.Text = $"自动更新失败：{ErrMsg}（可前往 GitHub Releases 手动下载）。"
                End If
                If L.State = LoadState.Failed Then
                    Hint($"自动更新失败：{ErrMsg}", HintType.Red)
                End If
            End If
        End Sub
        MainLoader.Start(1)
        LoaderTaskbarAdd(MainLoader)
        FrmMain.BtnExtraDownload.ShowRefresh()
        FrmMain.BtnExtraDownload.Ribble()
    End Sub

End Class
