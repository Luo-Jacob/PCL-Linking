Imports System.IO
Imports System.Net.Http
Imports System.Windows.Media
Imports Newtonsoft.Json.Linq

Public Class PageToolsJava
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False

    Private ReadOnly Property PortableJavaRoot As String
        Get
            Return Path.Combine(Paths.Base, "PCL Linking", "Java")
        End Get
    End Property

    Private Sub PageToolsJava_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        If Not IsFirstLoaded Then
            IsFirstLoaded = True
        End If
        RefreshJavaView()
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        RefreshJavaView()
        Hint("已刷新 Java 环境体检视图", Log:=False)
    End Sub

    Public Sub RefreshJavaView()
        Dim List = Configs.JavaList.Get().ToList()
        Dim HasJ8 = List.Any(Function(j) j.Version IsNot Nothing AndAlso j.Version.Major = 8)
        Dim HasJ17 = List.Any(Function(j) j.Version IsNot Nothing AndAlso j.Version.Major = 17)
        Dim HasJ21 = List.Any(Function(j) j.Version IsNot Nothing AndAlso j.Version.Major >= 21)
        Dim HasJ25 = List.Any(Function(j) j.Version IsNot Nothing AndAlso j.Version.Major >= 25)

        UpdateHealthBadge(BadgeJava8, LabJava8, "Java 8 (1.16.5-)", HasJ8)
        UpdateHealthBadge(BadgeJava17, LabJava17, "Java 17 (1.17~1.20.4)", HasJ17)
        UpdateHealthBadge(BadgeJava21, LabJava21, "Java 21 (1.20.5~1.21+)", HasJ21)
        UpdateHealthBadge(BadgeJava25, LabJava25, "JDK 25 (26.x+)", HasJ25)

        CardJavaList.Title = LocalizationCore.TranslateText($"已识别 Java 列表与磁盘清理 ({List.Count} 个)")
        HintJavaEmpty.Visibility = If(List.Any(), Visibility.Collapsed, Visibility.Visible)
        PanJavaItems.Children.Clear()

        For Each Entry In List
            Dim LocalEntry = Entry
            Dim VerStr = If(LocalEntry.Version IsNot Nothing, LocalEntry.Version.ToString(), "待检测")
            Dim RootDir = Directory.GetParent(LocalEntry.Folder.TrimEnd("\"c))?.FullName
            Dim IsPortable = Not String.IsNullOrEmpty(RootDir) AndAlso PathUtils.IsParentOf(PortableJavaRoot, RootDir)

            Dim Row As New MyListItem With {
                .Title = $"Java {VerStr}  {If(IsPortable, "[便携安装]", "[系统/自选]")}",
                .Info = $"路径：{LocalEntry.Folder}  (点击异步测算占用空间)",
                .Height = 46,
                .Type = MyListItem.CheckType.Clickable,
                .Logo = "pack://application:,,,/images/Blocks/Anvil.png"
            }
            AddHandler Row.Click,
            Sub()
                Dim MeasureDir = If(Not String.IsNullOrEmpty(RootDir), RootDir, LocalEntry.Folder)
                Row.Info = $"路径：{LocalEntry.Folder}  |  正在计算占用体积…"
                RunInNewThread(
                Sub()
                    Dim Bytes As Long = 0
                    Try
                        For Each F In Directory.EnumerateFiles(MeasureDir, "*", SearchOption.AllDirectories)
                            Bytes += New FileInfo(F).Length
                        Next
                    Catch
                    End Try
                    Dim MbText = $"{Math.Round(Bytes / (1024.0 * 1024.0), 1)} MB"
                    RunInUi(Sub() Row.Info = $"路径：{LocalEntry.Folder}  |  占用空间：{MbText}")
                End Sub, "Calc Java Folder Size")
            End Sub

            Dim BtnOpen As New MyIconButton With {.ToolTip = "打开所在文件夹", .Logo = Logo.IconButtonOpen}
            AddHandler BtnOpen.Click, Sub() OpenExplorer(LocalEntry.Folder)

            Dim BtnDelete As New MyIconButton With {.ToolTip = If(IsPortable, "卸载并删除便携 Java 文件", "从识别列表中移除"), .Logo = Logo.IconButtonDelete}
            AddHandler BtnDelete.Click,
            Sub()
                If IsPortable AndAlso Not String.IsNullOrEmpty(RootDir) AndAlso Directory.Exists(RootDir) Then
                    If MyMsgBox($"确定要彻底卸载并删除便携 Java「{VerStr}」吗？{vbCrLf}目录：{RootDir}", "卸载便携 Java", "彻底删除", "取消", IsWarn:=True) <> 1 Then Return
                    ModJava.ManuallyRemoveJava(LocalEntry)
                    Try
                        Directory.Delete(RootDir, True)
                    Catch ex As Exception
                        Hint($"已移出列表，但部分文件删除失败（可能正被占用）：{ex.Message}", HintType.Red)
                    End Try
                Else
                    ModJava.ManuallyRemoveJava(LocalEntry)
                End If
                RefreshJavaView()
            End Sub

            Row.Buttons = {BtnOpen, BtnDelete}
            PanJavaItems.Children.Add(Row)
        Next
    End Sub

    Private Shared Sub UpdateHealthBadge(BorderCtrl As Border, LabCtrl As TextBlock, Label As String, IsOk As Boolean)
        Dim IsDark = IsThemeDark()
        If IsOk Then
            BorderCtrl.Background = New SolidColorBrush(Color.FromArgb(If(IsDark, &H38, &H22), &H16, &HA3, &H4A))
            LabCtrl.Foreground = New SolidColorBrush(If(IsDark, Color.FromRgb(&H4A, &HDE, &H80), Color.FromRgb(&H15, &H80, &H3D)))
            LabCtrl.Text = LocalizationCore.TranslateText($"✓ {Label} 已就绪")
        Else
            BorderCtrl.Background = New SolidColorBrush(Color.FromArgb(If(IsDark, &H38, &H22), &HD9, &H77, &H6))
            LabCtrl.Foreground = New SolidColorBrush(If(IsDark, Color.FromRgb(&HFB, &HBF, &H24), Color.FromRgb(&HB4, &H53, &H9)))
            LabCtrl.Text = LocalizationCore.TranslateText($"! 缺少 {Label}")
        End If
    End Sub

    Private Sub BtnRescanJava_Click() Handles BtnRescanJava.Click
        ModJava.ManuallySearchJava()
        RunInNewThread(
        Sub()
            Thread.Sleep(1200)
            RunInUi(Sub() RefreshJavaView())
        End Sub, "Java Rescan Refresh")
    End Sub

    Private Sub BtnImportJava_Click() Handles BtnImportJava.Click
        ModJava.ManuallyImportJava()
        RefreshJavaView()
    End Sub

    Private Sub BtnInstallJ8_Click() Handles BtnInstallJ8.Click
        DownloadAdoptiumJava(8)
    End Sub
    Private Sub BtnInstallJ17_Click() Handles BtnInstallJ17.Click
        DownloadAdoptiumJava(17)
    End Sub
    Private Sub BtnInstallJ21_Click() Handles BtnInstallJ21.Click
        DownloadAdoptiumJava(21)
    End Sub
    Private Sub BtnInstallJ25_Click() Handles BtnInstallJ25.Click
        DownloadAdoptiumJava(25, PreferJdk:=True)
    End Sub

    Private Sub DownloadAdoptiumJava(MajorVer As Integer, Optional PreferJdk As Boolean = False)
        Dim KindLabel = If(PreferJdk, $"JDK {MajorVer}", $"Java {MajorVer}")
        LabJavaActionStatus.Visibility = Visibility.Visible
        LabJavaActionStatus.Text = $"正在从 Eclipse Adoptium API 查询 Temurin {KindLabel} (Windows x64) 最新包…"
        Hint($"正在获取 {KindLabel} 下载地址…", HintType.Blue)

        RunInNewThread(
        Sub()
            Try
                Dim FirstType = If(PreferJdk, "jdk", "jre")
                Dim FallbackType = If(PreferJdk, "jre", "jdk")
                Dim ApiUrl = $"https://api.adoptium.net/v3/assets/latest/{MajorVer}/hotspot?architecture=x64&image_type={FirstType}&os=windows"
                Dim Raw = NetRequestByClient(ApiUrl, HttpMethod.Get, Timeout:=15000, Accept:="application/json")
                Dim Arr = JArray.Parse(Raw)
                If Arr Is Nothing OrElse Not Arr.Any() Then
                    ApiUrl = $"https://api.adoptium.net/v3/assets/latest/{MajorVer}/hotspot?architecture=x64&image_type={FallbackType}&os=windows"
                    Raw = NetRequestByClient(ApiUrl, HttpMethod.Get, Timeout:=15000, Accept:="application/json")
                    Arr = JArray.Parse(Raw)
                End If
                If Arr Is Nothing OrElse Not Arr.Any() Then Throw New Exception($"未找到 {KindLabel} 可用构建")

                Dim BinObj = Arr(0)("binary")("package")
                Dim DlUrl = BinObj("link").ToString()
                Dim Sha256 = If(BinObj("checksum")?.ToString(), "").ToLowerInvariant()
                Dim RelName = If(Arr(0)("release_name")?.ToString(), $"temurin-{MajorVer}")
                Dim SafeName = RelName.Replace("+"c, "_"c).Replace(":"c, "_"c)
                Dim TempZip = Path.Combine(PathTemp, "Cache", $"Temurin_{MajorVer}_{GetUuid()}.zip")
                Dim ExtractDir = Path.Combine(PathTemp, "Cache", $"TemurinExt_{MajorVer}_{GetUuid()}")
                Dim DestRoot = Path.Combine(PortableJavaRoot, SafeName)
                DirectoryUtils.Create(Path.GetDirectoryName(TempZip))

                Dim Urls As New List(Of String) From {DlUrl}

                RunInUi(
                Sub()
                    LabJavaActionStatus.Text = $"已创建 Java {MajorVer} ({RelName}) 下载安装任务，可在任务管理查看进度…"
                    Dim Checker As New FileChecker With {.MinSize = 1024 * 1024}
                    If Not String.IsNullOrEmpty(Sha256) Then Checker.Hash = Sha256
                    Dim MainLoader As New LoaderCombo(Of Integer)($"安装便携 Java {MajorVer} ({RelName})", {
                        New LoaderDownload($"下载 Temurin {MajorVer}", {
                            New NetFile(Urls, TempZip, Checker, SimulateBrowserHeaders:=True)
                        }) With {.ProgressWeight = 8, .Block = True},
                        New LoaderTask(Of Integer, Integer)("解压并注册到可用 Java 列表",
                        Sub()
                            ZipSafetyCore.ExtractZipFileSafely(TempZip, ExtractDir, 20000, 1024L * 1024 * 1024)
                            Dim TopDirs = Directory.GetDirectories(ExtractDir)
                            Dim SrcRoot = If(TopDirs.Length = 1, TopDirs(0), ExtractDir)
                            If Directory.Exists(DestRoot) Then Directory.Delete(DestRoot, True)
                            ZipSafetyCore.CopyDirectorySafe(SrcRoot, DestRoot)
                            Dim JavaExe = Directory.GetFiles(DestRoot, "java.exe", SearchOption.AllDirectories).FirstOrDefault()
                            If String.IsNullOrEmpty(JavaExe) Then Throw New Exception("解压后未找到 java.exe！")
                            Dim BinFolder = Path.GetDirectoryName(JavaExe) & "\"
                            Dim NewJava As New Java(BinFolder)
                            If NewJava.CheckAsync().Run() Then
                                Configs.JavaRemovedList.Edit(Sub(ByRef List) List.RemoveIf(Function(f) PathUtils.IsSame(f, NewJava.Folder)))
                                Configs.JavaList.Edit(
                                Sub(ByRef List)
                                    List.Remove(NewJava)
                                    List.Insert(0, NewJava)
                                End Sub)
                                ModJava.UpdateJavaLists()
                            End If
                        End Sub) With {.ProgressWeight = 2}
                    })
                    MainLoader.OnStateChanged =
                    Sub(L As LoaderBase)
                        LoaderStateChangedHintOnly(L)
                        If L.State = LoadState.Finished OrElse L.State = LoadState.Failed OrElse L.State = LoadState.Canceled Then
                            Try
                                If File.Exists(TempZip) Then File.Delete(TempZip)
                                If Directory.Exists(ExtractDir) Then Directory.Delete(ExtractDir, True)
                            Catch
                            End Try
                        End If
                        If L.State = LoadState.Finished Then
                            LabJavaActionStatus.Text = $"Java {MajorVer} ({RelName}) 已下载安装并注册成功！"
                            RefreshJavaView()
                        ElseIf L.State = LoadState.Failed Then
                            LabJavaActionStatus.Text = $"安装 Java {MajorVer} 失败：{L.Error?.Message}"
                        End If
                    End Sub
                    MainLoader.Start(1)
                    LoaderTaskbarAdd(MainLoader)
                    FrmMain.BtnExtraDownload.ShowRefresh()
                    FrmMain.BtnExtraDownload.Ribble()
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    LabJavaActionStatus.Text = $"获取 Java {MajorVer} 下载信息失败：{ex.Message}"
                    Hint($"下载 Java {MajorVer} 失败：{ex.Message}", HintType.Red)
                End Sub)
            End Try
        End Sub, $"Download Java {MajorVer}")
    End Sub

End Class
