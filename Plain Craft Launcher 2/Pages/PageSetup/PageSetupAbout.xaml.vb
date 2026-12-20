Imports System.Diagnostics
Imports System.IO
Imports System.Security.Cryptography
Imports System.Windows.Media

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
        RefreshRollbackButton()
        RefreshStartupLockUi()
    End Sub

    Private Sub RefreshStartupLockUi()
        If LabStartupLockStatus Is Nothing Then Return
        Dim Enabled = Settings.Get(Of Boolean)("SystemStartupLockEnabled") AndAlso Not String.IsNullOrWhiteSpace(Settings.Get(Of String)("SystemStartupLockHash"))
        LabStartupLockStatus.Text = LocalizationCore.TranslateText(If(Enabled, "当前状态：已开启启动器密码锁", "当前状态：未开启启动器密码锁"))
        If BtnDisableStartupLock IsNot Nothing Then
            BtnDisableStartupLock.Visibility = If(Enabled, Visibility.Visible, Visibility.Collapsed)
        End If
    End Sub

    Private Sub BtnSetStartupLock_Click() Handles BtnSetStartupLock.Click
        Dim CurEnabled = Settings.Get(Of Boolean)("SystemStartupLockEnabled") AndAlso Not String.IsNullOrWhiteSpace(Settings.Get(Of String)("SystemStartupLockHash"))
        If CurEnabled Then
            Dim CheckOld = ShowStartupPasswordPrompt(
                LocalizationCore.TranslateText("验证当前启动密码"),
                LocalizationCore.TranslateText("请输入当前启动器密码以继续修改："),
                VerifyAgainstHash:=Settings.Get(Of String)("SystemStartupLockHash"),
                RequireConfirm:=False,
                OwnerWindow:=FrmMain)
            If Not CheckOld.Ok Then Return
        End If
        Dim NewRes = ShowStartupPasswordPrompt(
            LocalizationCore.TranslateText("设置启动器密码"),
            LocalizationCore.TranslateText("请设置打开 PCL Linking 时需要输入的密码（请妥善牢记；忘记密码需删除 PCL Linking 文件夹重置）："),
            VerifyAgainstHash:=Nothing,
            RequireConfirm:=True,
            OwnerWindow:=FrmMain)
        If Not NewRes.Ok Then Return
        Settings.Set("SystemStartupLockHash", ComputeStartupPasswordHash(NewRes.Password))
        Settings.Set("SystemStartupLockEnabled", True)
        RefreshStartupLockUi()
        Hint("已开启启动器密码锁，下次打开 PCL Linking 时需要输入密码。", HintType.Green)
    End Sub

    Private Sub BtnDisableStartupLock_Click() Handles BtnDisableStartupLock.Click
        Dim CurHash = If(Settings.Get(Of String)("SystemStartupLockHash"), "").Trim()
        If Not String.IsNullOrEmpty(CurHash) Then
            Dim CheckOld = ShowStartupPasswordPrompt(
                LocalizationCore.TranslateText("关闭启动器密码锁"),
                LocalizationCore.TranslateText("请输入当前启动器密码以确认关闭："),
                VerifyAgainstHash:=CurHash,
                RequireConfirm:=False,
                OwnerWindow:=FrmMain)
            If Not CheckOld.Ok Then Return
        End If
        Settings.Set("SystemStartupLockHash", "")
        Settings.Set("SystemStartupLockEnabled", False)
        RefreshStartupLockUi()
        Hint("已关闭启动器密码锁。", HintType.Green)
    End Sub

    Public Shared Function ComputeStartupPasswordHash(Password As String) As String
        Dim Salt(15) As Byte
        Using Rng = New RNGCryptoServiceProvider()
            Rng.GetBytes(Salt)
        End Using
        Const Iterations As Integer = 100000
        Dim Derived(31) As Byte
        Using Pbkdf2 = New Rfc2898DeriveBytes(If(Password, ""), Salt, Iterations)
            Derived = Pbkdf2.GetBytes(32)
        End Using
        Return $"v1:{Convert.ToBase64String(Salt)}:{Convert.ToBase64String(Derived)}"
    End Function

    Public Shared Function VerifyStartupPassword(Password As String, StoredHash As String) As Boolean
        If String.IsNullOrWhiteSpace(StoredHash) Then Return False
        Try
            Dim Parts = StoredHash.Trim().Split(":"c)
            If Parts.Length <> 3 OrElse Parts(0) <> "v1" Then Return False
            Dim Salt = Convert.FromBase64String(Parts(1))
            Dim Expected = Convert.FromBase64String(Parts(2))
            Const Iterations As Integer = 100000
            Dim Actual As Byte()
            Using Pbkdf2 = New Rfc2898DeriveBytes(If(Password, ""), Salt, Iterations)
                Actual = Pbkdf2.GetBytes(Expected.Length)
            End Using
            If Actual.Length <> Expected.Length Then Return False
            Dim Diff As Integer = 0
            For i As Integer = 0 To Actual.Length - 1
                Diff = Diff Or (CInt(Actual(i)) Xor CInt(Expected(i)))
            Next
            Return Diff = 0
        Catch
            Return False
        End Try
    End Function

    Public Shared Function ShowStartupPasswordPrompt(TitleText As String, PromptText As String,
                                                     VerifyAgainstHash As String,
                                                     Optional RequireConfirm As Boolean = False,
                                                     Optional OwnerWindow As Window = Nothing) As (Ok As Boolean, Password As String)
        Dim IsDark As Boolean = False
        Try
            IsDark = IsThemeDark()
        Catch
        End Try
        Dim BgBrush As New SolidColorBrush(If(IsDark, Color.FromRgb(28, 30, 36), Color.FromRgb(248, 250, 252)))
        Dim FgBrush As New SolidColorBrush(If(IsDark, Color.FromRgb(235, 238, 244), Color.FromRgb(30, 41, 59)))
        Dim SubBrush As New SolidColorBrush(If(IsDark, Color.FromRgb(176, 184, 196), Color.FromRgb(100, 116, 139)))
        Dim InputBg As New SolidColorBrush(If(IsDark, Color.FromRgb(42, 45, 54), Colors.White))
        Dim InputBorder As New SolidColorBrush(If(IsDark, Color.FromRgb(82, 90, 106), Color.FromRgb(203, 213, 225)))
        Dim AccentBrush As New SolidColorBrush(Color.FromRgb(37, 99, 235))
        Dim AccentHoverBrush As New SolidColorBrush(Color.FromRgb(29, 78, 216))
        Dim CancelHoverBrush As New SolidColorBrush(If(IsDark, Color.FromRgb(54, 58, 70), Color.FromRgb(241, 245, 249)))
        Dim ErrBrush As New SolidColorBrush(Color.FromRgb(220, 38, 38))

        Dim Dlg As New Window With {
            .Title = TitleText,
            .Width = 420,
            .SizeToContent = SizeToContent.Height,
            .ResizeMode = ResizeMode.NoResize,
            .Background = BgBrush,
            .WindowStartupLocation = If(OwnerWindow IsNot Nothing, WindowStartupLocation.CenterOwner, WindowStartupLocation.CenterScreen),
            .Topmost = (OwnerWindow Is Nothing)
        }
        If OwnerWindow IsNot Nothing Then Dlg.Owner = OwnerWindow

        Dim Root As New StackPanel With {.Margin = New Thickness(22, 18, 22, 18)}
        Root.Children.Add(New TextBlock With {
            .Text = TitleText,
            .FontSize = 16,
            .FontWeight = FontWeights.SemiBold,
            .Foreground = FgBrush,
            .Margin = New Thickness(0, 0, 0, 8)
        })
        Root.Children.Add(New TextBlock With {
            .Text = PromptText,
            .FontSize = 12.5,
            .TextWrapping = TextWrapping.Wrap,
            .LineHeight = 19,
            .Foreground = SubBrush,
            .Margin = New Thickness(0, 0, 0, 12)
        })

        Dim PwdBox As New PasswordBox With {
            .Height = 34,
            .FontSize = 13.5,
            .Padding = New Thickness(10, 0, 10, 0),
            .VerticalContentAlignment = VerticalAlignment.Center,
            .Background = InputBg,
            .Foreground = FgBrush,
            .CaretBrush = FgBrush,
            .BorderBrush = InputBorder,
            .BorderThickness = New Thickness(1),
            .Margin = New Thickness(0, 0, 0, 8)
        }
        Root.Children.Add(PwdBox)

        Dim ConfirmBox As PasswordBox = Nothing
        If RequireConfirm Then
            Root.Children.Add(New TextBlock With {
                .Text = LocalizationCore.TranslateText("请再次输入密码以确认："),
                .FontSize = 12,
                .Foreground = SubBrush,
                .Margin = New Thickness(0, 2, 0, 6)
            })
            ConfirmBox = New PasswordBox With {
                .Height = 34,
                .FontSize = 13.5,
                .Padding = New Thickness(10, 0, 10, 0),
                .VerticalContentAlignment = VerticalAlignment.Center,
                .Background = InputBg,
                .Foreground = FgBrush,
                .CaretBrush = FgBrush,
                .BorderBrush = InputBorder,
                .BorderThickness = New Thickness(1),
                .Margin = New Thickness(0, 0, 0, 8)
            }
            Root.Children.Add(ConfirmBox)
        End If

        Dim LabErr As New TextBlock With {
            .Foreground = ErrBrush,
            .FontSize = 12,
            .TextWrapping = TextWrapping.Wrap,
            .Visibility = Visibility.Collapsed,
            .Margin = New Thickness(0, 0, 0, 10)
        }
        Root.Children.Add(LabErr)

        Dim MakeFlatBtnTemplate = Function() As ControlTemplate
                                      Dim Tpl As New ControlTemplate(GetType(Button))
                                      Dim BorderFactory As New FrameworkElementFactory(GetType(Border))
                                      BorderFactory.SetValue(Border.CornerRadiusProperty, New CornerRadius(5))
                                      BorderFactory.SetBinding(Border.BackgroundProperty, New Binding("Background") With {.RelativeSource = New RelativeSource(RelativeSourceMode.TemplatedParent)})
                                      BorderFactory.SetBinding(Border.BorderBrushProperty, New Binding("BorderBrush") With {.RelativeSource = New RelativeSource(RelativeSourceMode.TemplatedParent)})
                                      BorderFactory.SetBinding(Border.BorderThicknessProperty, New Binding("BorderThickness") With {.RelativeSource = New RelativeSource(RelativeSourceMode.TemplatedParent)})
                                      Dim ContentFactory As New FrameworkElementFactory(GetType(ContentPresenter))
                                      ContentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center)
                                      ContentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center)
                                      BorderFactory.AppendChild(ContentFactory)
                                      Tpl.VisualTree = BorderFactory
                                      Return Tpl
                                  End Function

        Dim BtnRow As New StackPanel With {
            .Orientation = Orientation.Horizontal,
            .HorizontalAlignment = HorizontalAlignment.Right,
            .Margin = New Thickness(0, 6, 0, 0)
        }
        Dim BtnOk As New Button With {
            .Content = New TextBlock With {
                .Text = LocalizationCore.TranslateText("确定"),
                .Foreground = Brushes.White,
                .FontSize = 13,
                .FontWeight = FontWeights.Medium,
                .VerticalAlignment = VerticalAlignment.Center
            },
            .Width = 92,
            .Height = 32,
            .Background = AccentBrush,
            .Foreground = Brushes.White,
            .BorderThickness = New Thickness(0),
            .Template = MakeFlatBtnTemplate(),
            .IsDefault = True,
            .Margin = New Thickness(0, 0, 10, 0),
            .Cursor = Cursors.Hand
        }
        AddHandler BtnOk.MouseEnter, Sub() BtnOk.Background = AccentHoverBrush
        AddHandler BtnOk.MouseLeave, Sub() BtnOk.Background = AccentBrush

        Dim BtnCancel As New Button With {
            .Content = New TextBlock With {
                .Text = LocalizationCore.TranslateText("取消"),
                .Foreground = FgBrush,
                .FontSize = 13,
                .VerticalAlignment = VerticalAlignment.Center
            },
            .Width = 84,
            .Height = 32,
            .Background = InputBg,
            .Foreground = FgBrush,
            .BorderBrush = InputBorder,
            .BorderThickness = New Thickness(1),
            .Template = MakeFlatBtnTemplate(),
            .IsCancel = True,
            .Cursor = Cursors.Hand
        }
        AddHandler BtnCancel.MouseEnter, Sub() BtnCancel.Background = CancelHoverBrush
        AddHandler BtnCancel.MouseLeave, Sub() BtnCancel.Background = InputBg

        Dim ResultOk As Boolean = False
        Dim ResultPwd As String = ""
        AddHandler BtnOk.Click,
            Sub()
                Dim Entered = If(PwdBox.Password, "")
                If Not String.IsNullOrEmpty(VerifyAgainstHash) Then
                    If Not VerifyStartupPassword(Entered, VerifyAgainstHash) Then
                        LabErr.Text = LocalizationCore.TranslateText("密码错误，请重试。")
                        LabErr.Visibility = Visibility.Visible
                        PwdBox.Clear()
                        PwdBox.Focus()
                        Return
                    End If
                Else
                    If String.IsNullOrEmpty(Entered) Then
                        LabErr.Text = LocalizationCore.TranslateText("密码不能为空。")
                        LabErr.Visibility = Visibility.Visible
                        PwdBox.Focus()
                        Return
                    End If
                    If RequireConfirm AndAlso ConfirmBox IsNot Nothing AndAlso Not String.Equals(Entered, ConfirmBox.Password, StringComparison.Ordinal) Then
                        LabErr.Text = LocalizationCore.TranslateText("两次输入的密码不一致。")
                        LabErr.Visibility = Visibility.Visible
                        ConfirmBox.Clear()
                        ConfirmBox.Focus()
                        Return
                    End If
                End If
                ResultOk = True
                ResultPwd = Entered
                Dlg.DialogResult = True
                Dlg.Close()
            End Sub

        BtnRow.Children.Add(BtnOk)
        BtnRow.Children.Add(BtnCancel)
        Root.Children.Add(BtnRow)
        Dlg.Content = Root
        AddHandler Dlg.Loaded, Sub() PwdBox.Focus()
        Dlg.ShowDialog()
        Return (ResultOk, ResultPwd)
    End Function

    Private Sub RefreshRollbackButton()
        If BtnRollbackUpdate Is Nothing Then Return
        Dim CurrentExe = If(File.Exists(PathExe), PathExe, Process.GetCurrentProcess().MainModule?.FileName)
        Dim HasBackup = Not String.IsNullOrWhiteSpace(CurrentExe) AndAlso File.Exists(CurrentExe & ".old")
        BtnRollbackUpdate.Visibility = If(HasBackup, Visibility.Visible, Visibility.Collapsed)
    End Sub

    Private Sub BtnRollbackUpdate_Click() Handles BtnRollbackUpdate.Click
        Dim CurrentExe = If(File.Exists(PathExe), PathExe, Process.GetCurrentProcess().MainModule?.FileName)
        Dim BackupExe = CurrentExe & ".old"
        If String.IsNullOrWhiteSpace(CurrentExe) OrElse Not File.Exists(BackupExe) Then
            RefreshRollbackButton()
            Hint("未在当前目录找到可回退的旧版本备份 (.exe.old)。", HintType.Red)
            Return
        End If
        If MyMsgBox($"确定回退到上一版本备份吗？{vbCrLf}将恢复：{Path.GetFileName(BackupExe)} → {Path.GetFileName(CurrentExe)} 并立即重启。", "回退版本确认", "确认回退并重启", "取消", IsWarn:=True) <> 1 Then Return
        Dim CurrentDir = Path.GetDirectoryName(CurrentExe)
        Dim TempOld = Path.Combine(CurrentDir, $".PCLLK_Rollback_{GetUuid()}.tmp")
        Try
            DirectoryUtils.Create(Path.GetDirectoryName(TempOld))
            File.Move(CurrentExe, TempOld)
            Try
                File.Move(BackupExe, CurrentExe)
            Catch
                If Not File.Exists(CurrentExe) AndAlso File.Exists(TempOld) Then File.Move(TempOld, CurrentExe)
                Throw
            End Try
            Hint("正在回退到上一版本并重启…", HintType.Green)
            Process.Start(New ProcessStartInfo(CurrentExe, "--wait") With {
                .UseShellExecute = False,
                .WorkingDirectory = Path.GetDirectoryName(CurrentExe)
            })
            FrmMain.EndProgram(False)
        Catch ex As Exception
            Logger.Error(ex, "回退旧版本失败")
            Hint($"回退失败：{ex.Message}", HintType.Red)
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

    Private Shared _UpdateRateLimitUntilUtc As DateTime = DateTime.MinValue

    Public Shared Sub CheckGitHubUpdateAsync(Optional SilentIfLatest As Boolean = False,
                                             Optional StatusControl As TextBlock = Nothing,
                                             Optional ButtonControl As MyButton = Nothing,
                                             Optional AutoDownloadAndApply As Boolean = False)
        If SilentIfLatest AndAlso DateTime.UtcNow < _UpdateRateLimitUntilUtc Then Return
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

                    Dim SkippedTag = If(Settings.Get(Of String)("SystemSkippedUpdateTag"), "").Trim()
                    If AutoDownloadAndApply AndAlso Not String.IsNullOrEmpty(Res.AssetDownloadUrl) AndAlso BuildType <> BuildTypes.Debug Then
                        If String.Equals(SkippedTag, Res.LatestTag, StringComparison.OrdinalIgnoreCase) Then Return
                        If StatusControl IsNot Nothing Then
                            StatusControl.Text = LocalizationCore.TranslateText($"发现新版本：{Res.LatestTag}（当前 {VersionBaseName}），正在自动下载并覆盖更新…")
                        End If
                        Hint($"发现新版本 {Res.LatestTag}，正在后台自动下载更新并准备重启…", HintType.Green)
                        StartSelfUpdateFromRelease(Res, StatusControl)
                        Return
                    End If

                    If SilentIfLatest Then
                        If String.Equals(SkippedTag, Res.LatestTag, StringComparison.OrdinalIgnoreCase) Then Return
                        Hint($"发现新版本 {Res.LatestTag}！可前往「设置 → 版本与关于」查看更新日志并下载。", HintType.Green)
                    Else
                        Dim HasDlUrl = Not String.IsNullOrEmpty(Res.AssetDownloadUrl)
                        Dim Choice = If(HasDlUrl,
                            MyMsgBox(AssetInfo.ToString().TrimEnd(), "发现 GitHub 新版本", "立即下载并覆盖重启", "打开 Release 页面", "跳过此版本"),
                            MyMsgBox(AssetInfo.ToString().TrimEnd(), "发现 GitHub 新版本", "打开 Release 页面", "跳过此版本"))
                        If HasDlUrl AndAlso Choice = 1 Then
                            Settings.Set("SystemSkippedUpdateTag", "")
                            StartSelfUpdateFromRelease(Res, StatusControl)
                        ElseIf (HasDlUrl AndAlso Choice = 2) OrElse (Not HasDlUrl AndAlso Choice = 1) Then
                            OpenWebsite(Res.HtmlUrl)
                        ElseIf (HasDlUrl AndAlso Choice = 3) OrElse (Not HasDlUrl AndAlso Choice = 2) Then
                            Settings.Set("SystemSkippedUpdateTag", Res.LatestTag)
                            Hint($"已跳过版本 {Res.LatestTag} 的自动更新提示，后续可在「设置 → 版本与关于」随时手动更新。", HintType.Blue)
                        End If
                    End If
                End Sub)
            Catch ex As Exception
                Dim IsRateLimited = TypeOf ex Is MeloongCore.HttpRequestCodeException AndAlso CInt(DirectCast(ex, MeloongCore.HttpRequestCodeException).StatusCode) = 403
                If IsRateLimited Then
                    _UpdateRateLimitUntilUtc = DateTime.UtcNow.AddMinutes(15)
                    Logger.Warn("检查 GitHub Releases 更新触发速率限制（HTTP 403），15 分钟内暂停自动重试。")
                Else
                    Logger.Warn($"检查 GitHub Releases 更新失败：{ex.Message}")
                End If
                RunInUi(
                Sub()
                    If ButtonControl IsNot Nothing Then ButtonControl.IsEnabled = True
                    If StatusControl IsNot Nothing Then
                        StatusControl.Text = If(IsRateLimited,
                            "GitHub API 暂时限流（403），请 15 分钟后重试或手动访问 Releases 页面。",
                            $"检查更新失败：{ex.Message}（若 GitHub 访问较慢可稍后重试，或手动访问 github.com/Luo-Jacob/PCL-Linking/releases）")
                    End If
                    If Not SilentIfLatest Then
                        Hint(If(IsRateLimited, "GitHub API 暂时限流（403），请稍后重试。", $"检查新版本失败：{ex.Message}"), HintType.Red)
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

                Dim KeepBackup = Settings.Get(Of Boolean)("SystemKeepUpdateBackup")
                Dim CurrentDir = Path.GetDirectoryName(CurrentExe)
                Dim BackupExe = If(KeepBackup, CurrentExe & ".old", Path.Combine(CurrentDir, $".PCLLK_Old_{GetUuid()}.tmp"))
                If File.Exists(BackupExe) Then
                    Try
                        File.Delete(BackupExe)
                    Catch exDel As Exception
                        Logger.Warn(exDel, "清理旧版备份失败，尝试继续覆盖")
                    End Try
                End If
                If Not KeepBackup AndAlso File.Exists(CurrentExe & ".old") Then
                    Try
                        File.Delete(CurrentExe & ".old")
                    Catch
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
                RunInUi(
                Sub()
                    If ModWatcher.HasRunningMinecraft Then
                        If StatusControl IsNot Nothing Then
                            StatusControl.Text = LocalizationCore.TranslateText($"更新包 {Res.LatestTag} 已就绪，检测到游戏正在运行，等待确认重启…")
                        End If
                        If MyMsgBox($"新版本 {Res.LatestTag} 已下载并覆盖更新完毕，但检测到当前仍有 Minecraft 游戏在运行。{vbCrLf}{vbCrLf}建议先退出游戏再重启启动器；是否现在就重启？",
                                    "更新已就绪", "立即重启", "稍后手动重启") <> 1 Then
                            IsUpdatingSelf = False
                            If StatusControl IsNot Nothing Then
                                StatusControl.Text = LocalizationCore.TranslateText($"已更新至 {Res.LatestTag}，退出游戏后手动重启启动器即可生效。")
                            End If
                            Hint($"已更新至 {Res.LatestTag}！请稍后手动重启启动器以应用新版本。", HintType.Green)
                            Return
                        End If
                    End If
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
                End Sub)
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

    Private Sub BtnExportMigration_Click() Handles BtnExportMigration.Click
        Dim OutZip = Dialogs.SaveFile(LocalizationCore.TranslateText("导出换机迁移包"), $"PCLLK-Migration-{DateTime.Now:yyyyMMdd}.pcllk-migrate.zip", filter:={("zip", LocalizationCore.TranslateText("PCL Linking 迁移包 (*.pcllk-migrate.zip;*.zip)"))})
        If String.IsNullOrWhiteSpace(OutZip) Then Return
        Try
            Dim Summary = LauncherMigrationCore.ExportMigrationBundle(Paths.Base & "PCL Linking\", OutZip, IncludeSensitive:=False, LauncherVersion:=VersionDisplay)
            LabMigrationStatus.Text = LocalizationCore.TranslateText($"已成功导出迁移包：{Path.GetFileName(Summary.ZipPath)}（包含 {Summary.ExportedIniFiles.Count} 份配置 INI、{Summary.ExportedJsonFiles.Count} 份数据 JSON，已自动脱敏 {Summary.RedactedKeysCount} 个令牌/密码键）。")
            CardMigration.TriggerForceResize()
            If MyMsgBox($"迁移包已导出！{vbCrLf}文件路径：{Summary.ZipPath}{vbCrLf}自动脱敏敏感键：{Summary.RedactedKeysCount} 项", "导出迁移包成功", "打开所在文件夹", "关闭") = 1 Then
                OpenExplorer(Summary.ZipPath)
            End If
        Catch ex As Exception
            Hint($"导出迁移包失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    Private Sub BtnImportMigration_Click() Handles BtnImportMigration.Click
        Dim InZip = Dialogs.SelectFile(LocalizationCore.TranslateText("选择要导入的换机迁移包"), False, filter:={({"zip"}, LocalizationCore.TranslateText("PCL Linking 迁移包 (*.pcllk-migrate.zip;*.zip)"))}).FirstOrDefault()
        If String.IsNullOrWhiteSpace(InZip) Then Return
        If MyMsgBox($"确定从「{Path.GetFileName(InZip)}」导入启动器配置、快捷键、预设清单、好友列表与通用设置模板吗？{vbCrLf}同名设置项将被覆盖，导入后建议重启启动器以应用全部界面设置。", "确认导入迁移包", "确认导入", "取消", IsWarn:=True) <> 1 Then Return
        Try
            Dim Summary = LauncherMigrationCore.ImportMigrationBundle(InZip, Paths.Base & "PCL Linking\")
            LabMigrationStatus.Text = LocalizationCore.TranslateText($"已成功导入迁移包（共合并 {Summary.ImportedFilesCount} 个配置文件，源版本：{Summary.LauncherVersion}），建议重启 PCL Linking 生效全部设置。")
            CardMigration.TriggerForceResize()
            Hint($"迁移包导入完成（共更新 {Summary.ImportedFilesCount} 个文件），建议重启启动器！", HintType.Green)
        Catch ex As Exception
            Hint($"导入迁移包失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

End Class
