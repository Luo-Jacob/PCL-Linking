' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Batch Mod / ResourcePack / ShaderPack update checker and safe .bak updater via Modrinth API.

Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Net.Http
Imports System.Security.Cryptography
Imports System.Text
Imports System.Windows
Imports System.Windows.Controls
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module ResourceBatchUpdaterCore

    Public Class BatchUpdateCandidate
        Public Property Category As String = "Mod"
        Public Property LocalFilePath As String = ""
        Public Property CurrentFileName As String = ""
        Public Property ProjectId As String = ""
        Public Property ProjectName As String = ""
        Public Property NewVersionName As String = ""
        Public Property NewFileName As String = ""
        Public Property DownloadUrl As String = ""
        Public Property ExpectedSha1 As String = ""
    End Class

    Private Function ComputeFileSha1Lower(FilePath As String) As String
        Using Fs = File.OpenRead(FilePath), Sha = SHA1.Create()
            Dim Hash = Sha.ComputeHash(Fs)
            Dim Sb As New StringBuilder(40)
            For Each B In Hash
                Sb.Append(B.ToString("x2"))
            Next
            Return Sb.ToString()
        End Using
    End Function

    Private Function DetectInstanceLoaders(Instance As McInstance) As String()
        Dim List As New List(Of String)
        If Instance IsNot Nothing Then
            If Not Instance.IsLoaded Then Instance.Load()
            If Instance.Version.ModLoaders.HasFlagF(ModLoaders.Fabric) Then List.Add("fabric")
            If Instance.Version.ModLoaders.HasFlagF(ModLoaders.NeoForge) Then List.Add("neoforge")
            If Instance.Version.ModLoaders.HasFlagF(ModLoaders.Forge) Then List.Add("forge")
            If Instance.Version.ModLoaders.HasFlagF(ModLoaders.Quilt) Then List.Add("quilt")
        End If
        If Not List.Any() Then List.AddRange({"fabric", "forge", "neoforge"})
        Return List.ToArray()
    End Function

    Public Function ScanInstanceUpdates(Instance As McInstance) As List(Of BatchUpdateCandidate)
        Dim Results As New List(Of BatchUpdateCandidate)
        If Instance Is Nothing Then Return Results
        If Not Instance.IsLoaded Then Instance.Load()
        Dim McVer = Instance.Version.VanillaName
        Dim Loaders = DetectInstanceLoaders(Instance)

        Dim Buckets As (Category As String, DirPath As String, Exts As String(), LoadersFilter As String())() = {
            ("Mod", Path.Combine(Instance.PathIndie, "mods"), {".jar"}, Loaders),
            ("资源包", Path.Combine(Instance.PathIndie, "resourcepacks"), {".zip"}, {"minecraft"}),
            ("光影包", Path.Combine(Instance.PathIndie, "shaderpacks"), {".zip"}, {"iris", "optifine", "minecraft"})
        }

        Dim HadNetworkError As Boolean = False
        Dim LastNetworkErrorMsg As String = ""
        Dim HashReadErrorCount As Integer = 0
        Dim CheckedFileCount As Integer = 0
        Using Client As New HttpClient(ModNet.BuildConfiguredHandler(UseCookies:=False)) With {.Timeout = TimeSpan.FromSeconds(18)}
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Linking/1.3 (UpdateChecker)")
            For Each Bucket In Buckets
                If Not Directory.Exists(Bucket.DirPath) Then Continue For
                Dim Files = Directory.GetFiles(Bucket.DirPath).
                    Where(Function(f) Bucket.Exts.Any(Function(ex) f.EndsWith(ex, StringComparison.OrdinalIgnoreCase))).ToList()
                If Not Files.Any() Then Continue For

                Dim HashToPath As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
                For Each Fp In Files
                    Try
                        Dim H = ComputeFileSha1Lower(Fp)
                        If Not HashToPath.ContainsKey(H) Then HashToPath(H) = Fp
                        CheckedFileCount += 1
                    Catch exHash As Exception
                        HashReadErrorCount += 1
                        Logger.Warn(exHash, $"读取文件哈希失败：{Fp}")
                    End Try
                Next
                If Not HashToPath.Any() Then Continue For

                Dim AllHashes = HashToPath.Keys.ToList()
                For Offset As Integer = 0 To AllHashes.Count - 1 Step 100
                    Dim BatchHashes = AllHashes.Skip(Offset).Take(100).ToArray()
                    Try
                        Dim PayloadObj As New JObject From {
                            {"hashes", New JArray(BatchHashes)},
                            {"algorithm", "sha1"},
                            {"loaders", New JArray(Bucket.LoadersFilter)},
                            {"game_versions", New JArray(New String() {McVer})}
                        }
                        Dim Body As String
                        Using Content As New StringContent(PayloadObj.ToString(Formatting.None), Encoding.UTF8, "application/json"),
                              Resp = Client.PostAsync("https://api.modrinth.com/v2/version_files/update", Content).GetAwaiter().GetResult()
                            If Not Resp.IsSuccessStatusCode Then
                                HadNetworkError = True
                                LastNetworkErrorMsg = $"HTTP {CInt(Resp.StatusCode)} ({Resp.ReasonPhrase})"
                                Continue For
                            End If
                            Body = Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                        End Using
                        Dim Root = JObject.Parse(Body)
                        Dim MatchProjectIds As New List(Of String)
                        Dim RawMatches As New List(Of (OldHash As String, LocalPath As String, VerObj As JObject))
                        For Each Prop In Root.Properties()
                            Dim LocalPath As String = Nothing
                            If Not HashToPath.TryGetValue(Prop.Name, LocalPath) Then Continue For
                            Dim VerObj = TryCast(Prop.Value, JObject)
                            If VerObj Is Nothing Then Continue For
                            Dim FilesArr = TryCast(VerObj("files"), JArray)
                            Dim FirstFile = If(FilesArr?.OfType(Of JObject)().FirstOrDefault(Function(x) If(x("primary")?.ToObject(Of Boolean)(), False)),
                                               FilesArr?.OfType(Of JObject)().FirstOrDefault())
                            If FirstFile Is Nothing Then Continue For
                            Dim NewSha1 = If(FirstFile("hashes")?("sha1")?.ToString(), "").ToLowerInvariant()
                            If String.Equals(NewSha1, Prop.Name, StringComparison.OrdinalIgnoreCase) Then Continue For
                            Dim Pid = If(VerObj("project_id")?.ToString(), "")
                            If Not String.IsNullOrEmpty(Pid) Then MatchProjectIds.Add(Pid)
                            RawMatches.Add((Prop.Name, LocalPath, VerObj))
                        Next

                        Dim ProjectNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
                        If MatchProjectIds.Any() Then
                            Try
                                Dim IdsJson = JsonConvert.SerializeObject(MatchProjectIds.Distinct().ToArray())
                                Dim ProjText = Client.GetStringAsync("https://api.modrinth.com/v2/projects?ids=" & Uri.EscapeDataString(IdsJson)).GetAwaiter().GetResult()
                                Dim ProjArr = JArray.Parse(ProjText)
                                For Each PObj As JObject In ProjArr
                                    Dim Pid = If(PObj("id")?.ToString(), "")
                                    Dim Title = If(PObj("title")?.ToString(), "")
                                    If Not String.IsNullOrEmpty(Pid) AndAlso Not String.IsNullOrEmpty(Title) Then
                                        ProjectNames(Pid) = Title
                                    End If
                                Next
                            Catch
                            End Try
                        End If

                        For Each Item In RawMatches
                            Dim FilesArr = CType(Item.VerObj("files"), JArray)
                            Dim FirstFile = If(FilesArr.OfType(Of JObject)().FirstOrDefault(Function(x) If(x("primary")?.ToObject(Of Boolean)(), False)),
                                               FilesArr.OfType(Of JObject)().FirstOrDefault())
                            Dim DlUrl = If(FirstFile("url")?.ToString(), "")
                            Dim NewFileName = Path.GetFileName(If(FirstFile("filename")?.ToString(), Path.GetFileName(Item.LocalPath)))
                            If String.IsNullOrWhiteSpace(DlUrl) OrElse String.IsNullOrWhiteSpace(NewFileName) Then Continue For
                            Dim Pid = If(Item.VerObj("project_id")?.ToString(), "")
                            Dim DispName = If(ProjectNames.ContainsKey(Pid), ProjectNames(Pid), Path.GetFileNameWithoutExtension(Item.LocalPath))
                            Results.Add(New BatchUpdateCandidate With {
                                .Category = Bucket.Category,
                                .LocalFilePath = Item.LocalPath,
                                .CurrentFileName = Path.GetFileName(Item.LocalPath),
                                .ProjectId = Pid,
                                .ProjectName = DispName,
                                .NewVersionName = If(Item.VerObj("version_number")?.ToString(), "新版"),
                                .NewFileName = NewFileName,
                                .DownloadUrl = DlUrl,
                                .ExpectedSha1 = If(FirstFile("hashes")?("sha1")?.ToString(), "").ToLowerInvariant()
                            })
                        Next
                    Catch ex As Exception
                        HadNetworkError = True
                        LastNetworkErrorMsg = ex.Message
                        Logger.Warn(ex, $"批量检测 {Bucket.Category} 更新失败")
                    End Try
                Next
            Next
        End Using
        If HadNetworkError AndAlso Results.Count = 0 Then
            Throw New HttpRequestException($"访问 Modrinth 更新接口失败：{LastNetworkErrorMsg}")
        End If
        If HashReadErrorCount > 0 AndAlso CheckedFileCount = 0 AndAlso Results.Count = 0 Then
            Throw New IOException($"有 {HashReadErrorCount} 个文件因被占用或无法读取而未能检测更新。")
        End If
        Return Results
    End Function

    Public Function ApplySelectedUpdates(Candidates As IEnumerable(Of BatchUpdateCandidate)) As (UpdatedCount As Integer, FailedNames As List(Of String))
        Dim Updated As Integer = 0
        Dim Failed As New List(Of String)
        If Candidates Is Nothing Then Return (0, Failed)
        Using Client As New HttpClient(ModNet.BuildConfiguredHandler(UseCookies:=False)) With {.Timeout = TimeSpan.FromSeconds(120)}
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Linking/1.3 (BatchUpdater)")
            For Each C In Candidates
                If C Is Nothing OrElse String.IsNullOrWhiteSpace(C.DownloadUrl) OrElse String.IsNullOrWhiteSpace(C.LocalFilePath) Then Continue For
                Dim Dir = Path.GetDirectoryName(C.LocalFilePath)
                Dim NewDest = Path.Combine(Dir, Path.GetFileName(C.NewFileName))
                Dim TempPath = NewDest & ".tmp_" & Guid.NewGuid().ToString("N").Substring(0, 8)
                Dim BakPath = C.LocalFilePath & ".bak"
                Dim DestBak = NewDest & ".bak"
                Dim MovedOldToBak As Boolean = False
                Dim MovedDestToBak As Boolean = False
                Try
                    Directory.CreateDirectory(Dir)
                    Dim MirrorUrl = DlSourceModGet(C.DownloadUrl)
                    Dim CandidateUrls = New List(Of String) From {MirrorUrl}
                    If Not String.Equals(MirrorUrl, C.DownloadUrl, StringComparison.OrdinalIgnoreCase) Then
                        CandidateUrls.Add(C.DownloadUrl)
                    End If
                    Dim DownloadedOk As Boolean = False
                    Dim LastDlEx As Exception = Nothing
                    Dim ActualSize As Long = 0
                    For Each DlUrl In CandidateUrls
                        Try
                            Using Resp = Client.GetAsync(DlUrl, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult()
                                Resp.EnsureSuccessStatusCode()
                                Using Rs = Resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult(),
                                      Fs As New FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None)
                                    Rs.CopyTo(Fs)
                                    ActualSize = Fs.Length
                                End Using
                            End Using
                            DownloadedOk = True
                            Exit For
                        Catch dlEx As Exception
                            LastDlEx = dlEx
                            Try : If File.Exists(TempPath) Then File.Delete(TempPath)
                            Catch : End Try
                        End Try
                    Next
                    If Not DownloadedOk Then Throw If(LastDlEx, New IOException("下载失败"))
                    If ActualSize < 128 Then Throw New InvalidDataException("下载的文件为空或损坏")
                    If Not String.IsNullOrWhiteSpace(C.ExpectedSha1) Then
                        Dim ActualSha1 = ComputeFileSha1Lower(TempPath)
                        If Not String.Equals(ActualSha1, C.ExpectedSha1.Trim(), StringComparison.OrdinalIgnoreCase) Then
                            Throw New InvalidDataException("下载文件 SHA-1 校验不匹配，已拒绝覆盖原文件")
                        End If
                    End If
                    If File.Exists(C.LocalFilePath) Then
                        If File.Exists(BakPath) Then File.Delete(BakPath)
                        File.Move(C.LocalFilePath, BakPath)
                        MovedOldToBak = True
                    End If
                    If File.Exists(NewDest) Then
                        If File.Exists(DestBak) Then File.Delete(DestBak)
                        File.Move(NewDest, DestBak)
                        MovedDestToBak = True
                    End If
                    File.Move(TempPath, NewDest)
                    Updated += 1
                Catch ex As Exception
                    If MovedDestToBak AndAlso Not File.Exists(NewDest) AndAlso File.Exists(DestBak) Then
                        Try : File.Move(DestBak, NewDest) : Catch : End Try
                    End If
                    If MovedOldToBak AndAlso Not File.Exists(C.LocalFilePath) AndAlso File.Exists(BakPath) Then
                        Try : File.Move(BakPath, C.LocalFilePath) : Catch : End Try
                    End If
                    If File.Exists(TempPath) Then
                        Try : File.Delete(TempPath) : Catch : End Try
                    End If
                    Logger.Warn(ex, $"更新 {C.CurrentFileName} 失败")
                    Failed.Add(C.ProjectName)
                End Try
            Next
        End Using
        Return (Updated, Failed)
    End Function

    Public Sub PromptAndRunBatchUpdate(Instance As McInstance, Optional OnFinished As Action = Nothing)
        If Instance Is Nothing Then
            Hint("请先选择一个游戏实例！", HintType.Red)
            Return
        End If
        Hint($"正在扫描实例「{Instance.Name}」的 Mod / 材质 / 光影更新…", HintType.Blue, Log:=False)
        RunInNewThread(
        Sub()
            Try
                Dim Updates = ScanInstanceUpdates(Instance)
                RunInUi(
                Sub()
                    If Not Updates.Any() Then
                        Hint($"实例「{Instance.Name}」的所有可识别 Mod / 材质 / 光影均已是最新兼容版本！", HintType.Green)
                        OnFinished?.Invoke()
                        Return
                    End If
                    Dim Checks As New List(Of MyCheckBox)
                    For Each U In Updates
                        Checks.Add(New MyCheckBox With {
                            .Text = $"[{U.Category}] {U.ProjectName}：{U.CurrentFileName} → {U.NewVersionName}",
                            .Checked = True,
                            .Margin = New Thickness(0, 3, 0, 3)
                        })
                    Next
                    Dim Panel As New StackPanel With {.Margin = New Thickness(18)}
                    Dim HeaderTb As New TextBlock With {
                        .Text = $"在实例「{Instance.Name}」发现 {Updates.Count} 项可用更新（更新前自动保留旧版 .bak 备份）：",
                        .TextWrapping = TextWrapping.Wrap,
                        .Margin = New Thickness(0, 0, 0, 10)
                    }
                    HeaderTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
                    Panel.Children.Add(HeaderTb)
                    Dim ScrollHost As New ScrollViewer With {.MaxHeight = 360, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto}
                    Dim InnerList As New StackPanel()
                    For Each Cb In Checks
                        InnerList.Children.Add(Cb)
                    Next
                    ScrollHost.Content = InnerList
                    Panel.Children.Add(ScrollHost)
                    Dim Confirmed As Boolean = False
                    Dim Dlg As New Window With {
                        .Title = "Mod / 资源包批量更新检测中心",
                        .Width = 560,
                        .SizeToContent = SizeToContent.Height,
                        .WindowStartupLocation = WindowStartupLocation.CenterOwner,
                        .Owner = FrmMain,
                        .ResizeMode = ResizeMode.NoResize
                    }
                    Dlg.SetResourceReference(Window.BackgroundProperty, "ColorBrushSurface")
                    Dim BtnRow As New WrapPanel With {.HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 12, 0, 0)}
                    Dim BtnOk As New MyButton With {.Text = "更新所选项", .Height = 30, .Padding = New Thickness(14, 0, 14, 0), .ColorType = MyButton.ColorState.Highlight, .Margin = New Thickness(0, 0, 8, 0)}
                    Dim BtnCancel As New MyButton With {.Text = "取消", .Height = 30, .Padding = New Thickness(14, 0, 14, 0)}
                    AddHandler BtnOk.Click, Sub()
                                                Confirmed = True
                                                Dlg.Close()
                                            End Sub
                    AddHandler BtnCancel.Click, Sub() Dlg.Close()
                    BtnRow.Children.Add(BtnOk)
                    BtnRow.Children.Add(BtnCancel)
                    Panel.Children.Add(BtnRow)
                    Dlg.Content = Panel
                    Dlg.ShowDialog()
                    If Not Confirmed Then Return
                    Dim Selected As New List(Of BatchUpdateCandidate)
                    For i As Integer = 0 To Checks.Count - 1
                        If Checks(i).Checked Then Selected.Add(Updates(i))
                    Next
                    If Not Selected.Any() Then
                        Hint("未勾选任何需要更新的项目。", HintType.Blue)
                        Return
                    End If
                    Hint($"正在下载并替换 {Selected.Count} 项更新（旧文件自动保留为 .bak）…", HintType.Blue)
                    RunInNewThread(
                    Sub()
                        Dim Res = ApplySelectedUpdates(Selected)
                        RunInUi(
                        Sub()
                            If Res.FailedNames.Any() Then
                                Hint($"已完成 {Res.UpdatedCount} 项更新，以下 {Res.FailedNames.Count} 项失败：{String.Join("、", Res.FailedNames)}", HintType.Red)
                            Else
                                Hint($"成功更新 {Res.UpdatedCount} 项资源（旧版本均已备份为 .bak）！", HintType.Green)
                            End If
                            OnFinished?.Invoke()
                        End Sub)
                    End Sub, "Apply Batch Updates")
                End Sub)
            Catch ex As Exception
                RunInUi(Sub() Hint($"批量更新检测失败：{ex.Message}", HintType.Red))
            End Try
        End Sub, "Batch Update Scan")
    End Sub

End Module
