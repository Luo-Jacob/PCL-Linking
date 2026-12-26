Imports System.IO
Imports System.IO.Compression
Imports System.Reflection
Imports System.Windows.Threading

Public Class Application

    '开始
    Private Sub Application_Startup(sender As Object, e As StartupEventArgs) Handles Me.Startup
        Try
            '核心初始化
            RegisterGlobalExceptionHandlers()
            MeloongCore.Main.Init("PCL Linking")
            MeloongCore.Wpf.Main.Init()
            PendingCliLaunch = ParseLaunchCliArgs(e.Args)
            WaitingMutex(e)
            Logger.Instance = New PclLogger With {.logFolder = Paths.BaseThenName, .MinLevel = If(ModeDebug, LogLevel.Trace, LogLevel.Info)}
            '提升主线程优先级
            Thread.CurrentThread.Priority = ThreadPriority.Highest
            '执行开发版测试
            If BuildType = BuildTypes.Debug Then
                Try
                    ModDevelop.Start()
                Catch ex As Exception
                    Logger.Error(ex, "开发者模式测试出错", LogBehavior.Alert)
                End Try
            End If
            '检查 .NET Framework 版本
            Try
                If CInt(RegistryUtils.TryRead("HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release", 999999)) < 528040 Then OldEnvironmentAssert()
            Catch ex As Exception
                Logger.Warn(ex, "检查 .NET Framework 版本失败")
            End Try
            '修复 WPF 字体加载（#3467，仅作用于当前进程，避免修改系统注册表环境变量）
            Try
                Dim _unused As New FormattedText("", Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Fonts.SystemTypefaces.First, 96, New MyColor, DPI)
            Catch ex As UriFormatException
                Environment.SetEnvironmentVariable("windir", Environment.GetEnvironmentVariable("SystemRoot"), EnvironmentVariableTarget.Process)
                Dim _unused As New FormattedText("", Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Fonts.SystemTypefaces.First, 96, New MyColor, DPI)
            End Try
            '初始化文件结构
            Try
                DirectoryUtils.Create(Paths.Base & "PCL Linking\Pictures\")
                DirectoryUtils.Create(Paths.Base & "PCL Linking\Musics\")
                CheckPermissionWithException(Paths.Base & "PCL Linking\")
            Catch ex As Exception
                MsgBox($"PCL Linking 没有对当前文件夹的权限（{Paths.Base}PCL Linking\），请尝试：" & vbCrLf &
                  "1. 将 PCL Linking 移动到其他文件夹" & If(PathUtils.GetDiskName(Paths.Base) = "C"c, "，例如 C 盘和桌面以外的其他位置。", "。") & vbCrLf &
                  "2. 删除当前目录中的 PCL Linking 文件夹，然后再试。" & vbCrLf &
                  "3. 右键 PCL Linking 选择属性，打开 兼容性 中的 以管理员身份运行此程序。",
                MsgBoxStyle.Critical, "运行环境错误")
                Environment.[Exit](ProcessReturnValues.Cancel)
            End Try
RetryCacheCheck:
            Try
                DirectoryUtils.Create(PathTemp)
                CheckPermissionWithException(PathTemp)
            Catch ex As Exception
                If PathUtils.IsSame(PathTemp, Path.GetTempPath() & "PCL Linking\") Then
                    MyMsgBox("PCL Linking 无法访问缓存文件夹，可能导致程序出错或无法正常使用！" & vbCrLf & vbCrLf & "错误原因：" & ex.GetDisplay(True), "缓存文件夹不可用")
                Else
                    MyMsgBox("手动设置的缓存文件夹不可用，PCL Linking 将使用默认缓存文件夹。" & vbCrLf & vbCrLf & "错误原因：" & ex.GetDisplay(True), "缓存文件夹不可用")
                    Settings.Set("SystemSystemCache", "")
                    PathTemp = Path.GetTempPath() & "PCL Linking\"
                    GoTo RetryCacheCheck
                End If
            End Try
            DirectoryUtils.Create(PathTemp & "Cache\")
            DirectoryUtils.Create(Paths.BaseThenName)
            LocalizationService.InitLocalizationHooks()
            '设置 ToolTipService 默认值
            ToolTipService.InitialShowDelayProperty.OverrideMetadata(GetType(DependencyObject), New FrameworkPropertyMetadata(100))
            '设置网络配置默认值
            ServicePointManager.Expect100Continue = False
            ServicePointManager.DefaultConnectionLimit = 10000
            ServicePointManager.UseNagleAlgorithm = False
            ServicePointManager.EnableDnsRoundRobin = True
            ServicePointManager.ReusePort = True
            If Environment.OSVersion.Version < New Version(6, 2) Then 'Windows 7 回退（#8519）
                ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol Or SecurityProtocolType.Tls12
            End If
            ShouldValidateSslCertificateOnLogin(Settings.Get(Of Boolean)("ToolDownloadCert"))
            '可选启动器密码锁：验证通过前不显示闪屏或主界面任何功能（不允许任何参数绕过）
            If Settings.Get(Of Boolean)("SystemStartupLockEnabled") Then
                Dim LockHash As String = If(Settings.Get(Of String)("SystemStartupLockHash"), "").Trim()
                If String.IsNullOrEmpty(LockHash) Then
                    MsgBox("检测到启动器密码锁已开启，但校验数据缺失或损坏！为保护启动器安全已阻止进入。" & vbCrLf & "如确认重置，请删除同级目录下的 PCL Linking 文件夹（设置也会一并清除）。", MsgBoxStyle.Critical, "PCL Linking 启动验证")
                    FormMain.EndProgramForce(ProcessReturnValues.Cancel)
                End If
                Dim PromptRes = PageSetupAbout.ShowStartupPasswordPrompt(
                    LocalizationCore.TranslateText("PCL Linking 启动验证"),
                    LocalizationCore.TranslateText("请输入启动器密码以解锁（删除 PCL Linking 文件夹可重置，但设置也会一并清除）："),
                    VerifyAgainstHash:=LockHash,
                    RequireConfirm:=False)
                If Not PromptRes.Ok Then
                    FormMain.EndProgramForce(ProcessReturnValues.Cancel)
                End If
            End If
            '设置初始窗口
            If Settings.Get(Of Boolean)("UiLauncherLogo") Then
                FrmStart = New SplashScreen("Images/splash.png") 'PCL Linking：启动闪屏改用菱形图标
                FrmStart.Show(False, True)
            End If
            '基础信息
            Logger.Info($"程序版本：{VersionDisplay} ({VersionCode}{If(CommitHash = "", "", $"，#{CommitHash}")})")
            If BuildType = BuildTypes.Snapshot Then
                Logger.Info($"识别码：{Identify}{If(ThemeCheckOne(9), "，已解锁反馈主题", "，未解锁反馈主题")}")
            Else
                Logger.Info($"识别码：{Identify}")
            End If
            Logger.Info($"程序路径：{PathExe}")
            Logger.Info($"系统编码：{Encoding.Default.HeaderName} ({Encoding.Default.CodePage}, GBK={IsGBKEncoding})")
            Logger.Info($"管理员权限：{WindowsUtils.HasAdminRole()}")
            '检测异常环境
            If Paths.Base.Contains(Path.GetTempPath()) OrElse Paths.Base.Contains("AppData\Local\Temp\") Then
                MyMsgBox("请将 PCL Linking 从压缩包中解压后再使用！" & vbCrLf & "如果不会解压，可以在网上寻找教程。", "需要解压！", "我知道了", IsWarn:=True, ForceWait:=True)
                FormMain.EndProgramForce(ProcessReturnValues.Cancel)
            End If
            If Not Environment.Is64BitOperatingSystem Then
                MyMsgBox("PCL Linking 和新版 Minecraft 均不再支持 32 位系统，请重装为 64 位系统后再进行游戏！", "环境警告", "我知道了", IsWarn:=True, ForceWait:=True)
                FormMain.EndProgramForce(ProcessReturnValues.Cancel)
            End If
            '计时
            Logger.Info($"第一阶段加载用时：{GetTimeMs() - ApplicationStartTick} ms")
            ApplicationStartTick = GetTimeMs()
            AniControlEnabled += 1
        Catch ex As Exception
            Dim FilePath As String = Nothing
            Try
                FilePath = PathExe
            Catch
            End Try
            MsgBox(ex.GetDisplay(True) & vbCrLf & "PCL Linking 所在路径：" & If(String.IsNullOrEmpty(FilePath), "获取失败", FilePath), MsgBoxStyle.Critical, "PCL Linking 初始化错误")
            FormMain.EndProgramForce(ProcessReturnValues.Exception)
        End Try
    End Sub
    ''' <summary>
    ''' 要求程序以单例运行。
    ''' 如果已在运行，则将其窗口拖出来并播放提示音，然后结束当前进程。
    ''' </summary>
    Private Shared Sub WaitingMutex(e As StartupEventArgs)
        If BuildType = BuildTypes.Debug Then Return
        Try
            Dim MutexCreatedNew As Boolean
            PclMutex = New Mutex(True, "PCLLK_SingletonMutex", MutexCreatedNew)
            If MutexCreatedNew Then Return
            Logger.Warn("已有一个 PCL Linking 实例正在运行")
            '等待已有的 PCL Linking 退出
            If e.Args.Length > 0 AndAlso e.Args(0) = "--wait" Then
                Try
                    If PclMutex.WaitOne(10000) Then Return '等待至多 10 秒
                Catch Ignored As AbandonedMutexException
                    Return '已有实例异常退出，继续启动
                End Try
            End If
            '将已有的 PCL Linking 窗口拖出来（若带快捷启动参数则先通过管道转发）
            Dim Forwarded As Boolean = False
            If PendingCliLaunch IsNot Nothing Then
                Forwarded = TryForwardLaunchToExistingInstance(PendingCliLaunch)
            End If
            Dim WindowHwnd As IntPtr = FindWindow(Nothing, "PCL Linking")
            If WindowHwnd <> IntPtr.Zero Then ShowWindowToTop(WindowHwnd)
            '播放提示音并退出
            If Not Forwarded Then Beep()
            Environment.[Exit](ProcessReturnValues.Cancel)
        Catch ex As Exception
            Logger.Warn(ex, "单例检查失败")
        End Try
    End Sub
    Private Shared PclMutex As Mutex

    '结束
    Private Sub Application_SessionEnding(sender As Object, e As SessionEndingCancelEventArgs) Handles Me.SessionEnding
        FrmMain?.EndProgram(False)
    End Sub

    '异常
    Private Sub RegisterGlobalExceptionHandlers()
        AddHandler AppDomain.CurrentDomain.UnhandledException,
            Sub(s, args)
                Try
                    Dim ex = TryCast(args.ExceptionObject, Exception)
                    If ex IsNot Nothing Then Logger.Error(ex, "捕获到未处理的后台域异常")
                Catch
                End Try
            End Sub
        AddHandler TaskScheduler.UnobservedTaskException,
            Sub(s, args)
                Try
                    Logger.Warn(args.Exception, "捕获到未观察的任务异常")
                    args.SetObserved()
                Catch
                End Try
            End Sub
    End Sub

    Private Sub Application_DispatcherUnhandledException(sender As Object, e As DispatcherUnhandledExceptionEventArgs) Handles Me.DispatcherUnhandledException
        On Error Resume Next
        '触发页面的 Dispatcher
        If FrmMain?.PageLeft IsNot Nothing AndAlso TypeOf FrmMain.PageLeft Is IDispatcherUnhandledException Then
            CType(FrmMain.PageLeft, IDispatcherUnhandledException).DispatcherUnhandledException(sender, e)
            If e.Handled Then Return
        End If
        If FrmMain?.PageRight IsNot Nothing AndAlso TypeOf FrmMain.PageRight Is IDispatcherUnhandledException Then
            CType(FrmMain.PageRight, IDispatcherUnhandledException).DispatcherUnhandledException(sender, e)
            If e.Handled Then Return
        End If
        '正常处理
        e.Handled = True
        If IsProgramEnding Then Return
        FeedbackInfo()
        Dim Detail As String = e.Exception.GetDisplay(True)
        If Detail.Contains("System.Windows.Threading.Dispatcher.Invoke") OrElse Detail.Contains("MS.Internal.AppModel.ITaskbarList.HrInit") OrElse Detail.Contains("未能加载文件或程序集") OrElse
           Detail.Contains(".NET Framework") Then ' “自动错误判断” 的结果分析
            OldEnvironmentAssert(e.Exception)
        Else
            Logger.Error(e.Exception, "程序出现未知错误", LogBehavior.AlertThenCrash)
        End If
    End Sub
    Private Shared Sub OldEnvironmentAssert(Optional ex As Exception = Nothing)
        OpenWebsite("https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/thank-you/net48-offline-installer")
        If ex Is Nothing Then
            Logger.Error($"你的 .NET Framework 版本过低或损坏，请下载并重新安装 .NET Framework 4.8！{vbCrLf}若安装失败，可以先卸载高版本的 .NET Framework 然后再试。", LogBehavior.AlertThenCrash)
        Else
            Logger.Error(ex, $"你的 .NET Framework 版本过低或损坏，请下载并重新安装 .NET Framework 4.8！{vbCrLf}若安装失败，可以先卸载高版本的 .NET Framework 然后再试。", LogBehavior.AlertThenCrash)
        End If
    End Sub

    '动态 DLL 加载
    Private Sub New() '这里必须尽早调用，且不能使用任何库，否则加载 MeloongCore 就会导致崩溃
        Static Prefixes As String() = {"NAudio", "Newtonsoft.Json", "Imazen.WebP", "ThrottleDebounce", "Microsoft.Win32.Registry", "PCLCS", "PCLLK.Core", "MeloongCore.Wpf", "MeloongCore"}
        Static LoadedAssemblies As New ConcurrentDictionary(Of String, Lazy(Of Assembly))(StringComparer.Ordinal) '缓存
        AddHandler AppDomain.CurrentDomain.AssemblyResolve,
        Function(sender As Object, Args As ResolveEventArgs) As Assembly
            Dim CommaIdx = If(Args.Name, "").IndexOf(","c)
            Dim SimpleName = If(CommaIdx >= 0, Args.Name.Substring(0, CommaIdx), If(Args.Name, "")).Trim()
            Dim Prefix As String = Prefixes.FirstOrDefault(Function(p) String.Equals(SimpleName, p, StringComparison.OrdinalIgnoreCase))
            If Prefix Is Nothing Then Return Nothing
            Dim LazyAssembly = LoadedAssemblies.GetOrAdd(Prefix, Function(p) New Lazy(Of Assembly)(
            Function()
                Dim LoadedAssembly As Assembly = TryLoadCachedBundleAssembly(p)
                If LoadedAssembly Is Nothing Then
                    LoadedAssembly = Assembly.Load(LoadEmbeddedPayload(p))
                End If
                If p = "Imazen.WebP" Then ExtractLibwebp() 'WebP 特判
                Return LoadedAssembly
            End Function, LazyThreadSafetyMode.ExecutionAndPublication))
            Try
                Return LazyAssembly.Value
            Catch
                Dim Removed As Lazy(Of Assembly) = Nothing
                LoadedAssemblies.TryRemove(Prefix, Removed)
                Throw
            End Try
        End Function
    End Sub
    Private Shared ReadOnly SolidBundle As New Lazy(Of Dictionary(Of String, Byte()))(AddressOf LoadSolidBundle, LazyThreadSafetyMode.ExecutionAndPublication)

    Private Shared ReadOnly BundleCacheDir As New Lazy(Of String)(
        Function()
            Try
                Dim ExePath = Assembly.GetExecutingAssembly().Location
                If String.IsNullOrEmpty(ExePath) OrElse Not File.Exists(ExePath) Then Return ""
                Dim BaseDir = Path.GetDirectoryName(ExePath)
                Dim Fi As New FileInfo(ExePath)
                Dim Tag = $"{Fi.Length:X}_{Fi.LastWriteTimeUtc.Ticks:X}"
                Return Path.Combine(BaseDir, "PCL Linking", "Runtime", "bundle_" & Tag)
            Catch
                Return ""
            End Try
        End Function, LazyThreadSafetyMode.ExecutionAndPublication)

    Private Shared Function TryLoadCachedBundleAssembly(Key As String) As Assembly
        If Key = "NAudio" OrElse Key = "Imazen.WebP" OrElse Key = "libwebp64" Then Return Nothing
        Try
            Dim Dir = BundleCacheDir.Value
            If String.IsNullOrEmpty(Dir) Then Return Nothing
            Dim ReadyFlag = Path.Combine(Dir, ".ready")
            If Not File.Exists(ReadyFlag) Then Return Nothing
            Dim DllPath = Path.Combine(Dir, Key & ".dll")
            If File.Exists(DllPath) Then
                Return Assembly.LoadFrom(DllPath)
            Else
                Try : File.Delete(ReadyFlag) : Catch : End Try
            End If
        Catch
            Try
                Dim Dir = BundleCacheDir.Value
                If Not String.IsNullOrEmpty(Dir) Then
                    Dim ReadyFlag = Path.Combine(Dir, ".ready")
                    If File.Exists(ReadyFlag) Then File.Delete(ReadyFlag)
                End If
            Catch
            End Try
        End Try
        Return Nothing
    End Function

    Private Shared _BundlePersistStarted As Integer = 0
    Private Shared Sub PersistSolidBundleAsync(Dict As Dictionary(Of String, Byte()))
        If Interlocked.CompareExchange(_BundlePersistStarted, 1, 0) <> 0 Then Return
        Dim Snapshot = New Dictionary(Of String, Byte())(Dict, StringComparer.Ordinal)
        Task.Run(
            Sub()
                Try
                    Dim Dir = BundleCacheDir.Value
                    If String.IsNullOrEmpty(Dir) Then Return
                    Dim ReadyFlag = Path.Combine(Dir, ".ready")
                    If File.Exists(ReadyFlag) Then Return
                    Dim ParentDir = Path.GetDirectoryName(Dir)
                    If Directory.Exists(ParentDir) Then
                        For Each OldDir In Directory.GetDirectories(ParentDir, "bundle_*")
                            If Not String.Equals(OldDir, Dir, StringComparison.OrdinalIgnoreCase) Then
                                Try : Directory.Delete(OldDir, True) : Catch : End Try
                            End If
                        Next
                    End If
                    Directory.CreateDirectory(Dir)
                    For Each Kv In Snapshot
                        Dim OutName = If(Kv.Key.EndsWith(".json", StringComparison.OrdinalIgnoreCase), Kv.Key, Kv.Key & ".dll")
                        Dim OutPath = Path.Combine(Dir, OutName)
                        Dim TmpPath = OutPath & ".tmp"
                        File.WriteAllBytes(TmpPath, Kv.Value)
                        If File.Exists(OutPath) Then File.Delete(OutPath)
                        File.Move(TmpPath, OutPath)
                    Next
                    File.WriteAllText(ReadyFlag, "ok")
                Catch
                End Try
            End Sub)
    End Sub

    Private Shared Function LoadSolidBundle() As Dictionary(Of String, Byte())
        Dim Dict As New Dictionary(Of String, Byte())(StringComparer.Ordinal)
        '启动加速：优先直接读取已按 EXE 指纹缓存的解压文件，跳过 LZMA 解压
        Try
            Dim CacheDir = BundleCacheDir.Value
            If Not String.IsNullOrEmpty(CacheDir) AndAlso File.Exists(Path.Combine(CacheDir, ".ready")) Then
                For Each Fp In Directory.GetFiles(CacheDir)
                    Dim Fn = Path.GetFileName(Fp)
                    If Fn = ".ready" OrElse Fn.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) Then Continue For
                    Dim Key = If(Fn.EndsWith(".dll", StringComparison.OrdinalIgnoreCase), Fn.Substring(0, Fn.Length - 4), Fn)
                    Dict(Key) = File.ReadAllBytes(Fp)
                Next
                If Dict.Count > 0 Then Return Dict
            End If
        Catch
            Dict.Clear()
        End Try
        Dim Asm = Assembly.GetExecutingAssembly()
        Dim RawBytes As Byte() = Nothing
        Using S = Asm.GetManifestResourceStream("PCL.Compressed.Solid.lzma")
            If S IsNot Nothing Then
                Using Ms As New MemoryStream()
                    S.CopyTo(Ms)
                    RawBytes = LzmaDecoder.Decompress(Ms.ToArray())
                End Using
            End If
        End Using
        If RawBytes Is Nothing Then
            Using S = Asm.GetManifestResourceStream("PCL.Compressed.Solid.deflate")
                If S Is Nothing Then Return Dict
                Using Ds As New DeflateStream(S, CompressionMode.Decompress), Ms As New MemoryStream()
                    Ds.CopyTo(Ms)
                    RawBytes = Ms.ToArray()
                End Using
            End Using
        End If
        Using Ms As New MemoryStream(RawBytes), Br As New BinaryReader(Ms, System.Text.Encoding.UTF8)
            Dim Count = Br.ReadInt32()
            For i As Integer = 0 To Count - 1
                Dim KeyLen = Br.ReadInt32()
                Dim Key = System.Text.Encoding.UTF8.GetString(Br.ReadBytes(KeyLen))
                Dim DataLen = Br.ReadInt32()
                Dict(Key) = Br.ReadBytes(DataLen)
            Next
        End Using
        If Dict.Count > 0 Then PersistSolidBundleAsync(Dict)
        Return Dict
    End Function

    Private Shared Function ComputeSha256HexUpper(Bytes As Byte()) As String
        Using Sha = System.Security.Cryptography.SHA256.Create()
            Return BitConverter.ToString(Sha.ComputeHash(Bytes)).Replace("-", "").ToUpperInvariant()
        End Using
    End Function

    Private Shared Function EnsureOnDemandRuntimeFile(Key As String) As Byte()
        Dim FileName As String
        Dim ExpectedSha As String
        Dim Urls As String()
        Dim IsZip As Boolean = False
        Dim ZipEntrySuffix As String = ""

        Select Case Key
            Case "NAudio"
                FileName = "NAudio.dll"
                ExpectedSha = "332D9CAF9C0172AABD7FF8CA909967D31DC17329B64B65D1FB13B84C6CA5A729"
                IsZip = True
                ZipEntrySuffix = "lib/net35/NAudio.dll"
                Urls = {
                    "https://api.nuget.org/v3-flatcontainer/naudio/1.7.3/naudio.1.7.3.nupkg",
                    "https://raw.githubusercontent.com/Luo-Jacob/PCL-Linking/main/Plain%20Craft%20Launcher%202/Resources/NAudio.dll"
                }
            Case "Imazen.WebP"
                FileName = "Imazen.WebP.dll"
                ExpectedSha = "4BB54A73BA8957FD71772DA3D499944BDE1337B08668EC5ED5909EA2B2E45AD1"
                IsZip = True
                ZipEntrySuffix = "Imazen.WebP.dll"
                Urls = {
                    "https://api.nuget.org/v3-flatcontainer/imazen.webp/10.0.1/imazen.webp.10.0.1.nupkg",
                    "https://raw.githubusercontent.com/Luo-Jacob/PCL-Linking/main/Plain%20Craft%20Launcher%202/Resources/Imazen.WebP.dll"
                }
            Case "libwebp64"
                FileName = "libwebp64.dll"
                ExpectedSha = "DC14A3500D5A7763191D1CED09EFBEEB7DBE79A762811EA2CDB1D2F47F1032A6"
                Urls = {
                    "https://raw.githubusercontent.com/Luo-Jacob/PCL-Linking/main/Plain%20Craft%20Launcher%202/Resources/libwebp64.dll"
                }
            Case Else
                Return Nothing
        End Select

        Dim RuntimeDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PCL Linking", "Runtime")
        Dim LocalPath = Path.Combine(RuntimeDir, FileName)
        Try
            If File.Exists(LocalPath) Then
                Dim Cached = File.ReadAllBytes(LocalPath)
                If String.Equals(ComputeSha256HexUpper(Cached), ExpectedSha, StringComparison.OrdinalIgnoreCase) Then
                    Return Cached
                End If
            End If
        Catch
        End Try

        Try
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12 Or CType(12288, System.Net.SecurityProtocolType)
        Catch
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12
        End Try

        For Each Url In Urls
            Try
                Dim Downloaded As Byte()
                Dim Req = CType(System.Net.WebRequest.Create(Url), System.Net.HttpWebRequest)
                Req.UserAgent = "PCL-Linking"
                Req.Timeout = 20000
                Req.ReadWriteTimeout = 20000
                Try
                    If System.Net.WebRequest.DefaultWebProxy IsNot Nothing Then Req.Proxy = System.Net.WebRequest.DefaultWebProxy
                Catch
                End Try
                Using Resp = Req.GetResponse(), Rs = Resp.GetResponseStream(), OutMs As New MemoryStream()
                    Rs.CopyTo(OutMs)
                    Downloaded = OutMs.ToArray()
                End Using
                Dim Extracted As Byte() = Downloaded
                If IsZip AndAlso Url.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase) Then
                    Extracted = Nothing
                    Using Ms As New MemoryStream(Downloaded), Zip As New ZipArchive(Ms, ZipArchiveMode.Read)
                        For Each Entry In Zip.Entries
                            If Entry.FullName.EndsWith(ZipEntrySuffix, StringComparison.OrdinalIgnoreCase) Then
                                Using Es = Entry.Open(), OutMs As New MemoryStream()
                                    Es.CopyTo(OutMs)
                                    Extracted = OutMs.ToArray()
                                End Using
                                Exit For
                            End If
                        Next
                    End Using
                End If
                If Extracted IsNot Nothing AndAlso String.Equals(ComputeSha256HexUpper(Extracted), ExpectedSha, StringComparison.OrdinalIgnoreCase) Then
                    Try
                        Directory.CreateDirectory(RuntimeDir)
                        File.WriteAllBytes(LocalPath, Extracted)
                    Catch
                    End Try
                    Return Extracted
                End If
            Catch
            End Try
        Next
        Throw New FileNotFoundException($"未能下载或校验按需运行库 {FileName}（SHA-256 校验未通过或网络不可达）。", LocalPath)
    End Function

    Private Shared Function LoadEmbeddedPayload(Key As String) As Byte()
        If Key = "NAudio" OrElse Key = "Imazen.WebP" OrElse Key = "libwebp64" Then
            Return EnsureOnDemandRuntimeFile(Key)
        End If
        Dim BundleBytes As Byte() = Nothing
        If SolidBundle.Value.TryGetValue(Key, BundleBytes) AndAlso BundleBytes IsNot Nothing Then
            Return BundleBytes
        End If
        '若磁盘缓存损坏/缺少单个 DLL，删除 .ready 并直接从内嵌 Solid.lzma 还原
        Try
            Dim Dir = BundleCacheDir.Value
            If Not String.IsNullOrEmpty(Dir) Then
                Dim ReadyFlag = Path.Combine(Dir, ".ready")
                If File.Exists(ReadyFlag) Then File.Delete(ReadyFlag)
            End If
            Using S = Assembly.GetExecutingAssembly().GetManifestResourceStream("PCL.Compressed.Solid.lzma")
                If S IsNot Nothing Then
                    Dim RawBytes As Byte()
                    Using Ms As New MemoryStream()
                        S.CopyTo(Ms)
                        RawBytes = LzmaDecoder.Decompress(Ms.ToArray())
                    End Using
                    Using Ms As New MemoryStream(RawBytes), Br As New BinaryReader(Ms, System.Text.Encoding.UTF8)
                        Dim Count = Br.ReadInt32()
                        For i As Integer = 0 To Count - 1
                            Dim KeyLen = Br.ReadInt32()
                            Dim EntryKey = System.Text.Encoding.UTF8.GetString(Br.ReadBytes(KeyLen))
                            Dim DataLen = Br.ReadInt32()
                            Dim DataBytes = Br.ReadBytes(DataLen)
                            If String.Equals(EntryKey, Key, StringComparison.Ordinal) Then Return DataBytes
                        Next
                    End Using
                End If
            End Using
        Catch
        End Try
        Dim ResName = "PCL.Compressed." & Key & ".deflate"
        Using S = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResName)
            If S IsNot Nothing Then
                Using Ds As New DeflateStream(S, CompressionMode.Decompress), Ms As New MemoryStream()
                    Ds.CopyTo(Ms)
                    Return Ms.ToArray()
                End Using
            End If
        End Using
        Return DirectCast(My.Resources.ResourceManager.GetObject(Key), Byte())
    End Function
    Private Shared Sub ExtractLibwebp() '这个方法会调用 ModBase，进而调用 MeloongCore，所以不能放在 New 里
        Dim PureDir As String = PathUtils.RemoveSlashSuffix(PathPure.Value)
        Dim CurrentPath As String = If(Environment.GetEnvironmentVariable("PATH"), "")
        If Not CurrentPath.Contains(PureDir) Then
            Environment.SetEnvironmentVariable("PATH", PureDir & ";" & CurrentPath, EnvironmentVariableTarget.Process)
        End If
        Try
            Const ExpectedLibwebpSha As String = "DC14A3500D5A7763191D1CED09EFBEEB7DBE79A762811EA2CDB1D2F47F1032A6"
            Dim DestPath = PathPure.Value & "libwebp.dll"
            Dim NeedExtract As Boolean = True
            If File.Exists(DestPath) Then
                Try
                    Dim ExistingBytes = File.ReadAllBytes(DestPath)
                    If ExistingBytes.Length > 0 AndAlso String.Equals(ComputeSha256HexUpper(ExistingBytes), ExpectedLibwebpSha, StringComparison.OrdinalIgnoreCase) Then
                        NeedExtract = False
                    End If
                Catch
                    NeedExtract = True
                End Try
            End If
            If NeedExtract Then
                Dim Bytes = EnsureOnDemandRuntimeFile("libwebp64")
                If Bytes IsNot Nothing AndAlso Bytes.Length > 0 Then
                    Directory.CreateDirectory(PathPure.Value)
                    Dim TmpPath = DestPath & ".tmp_" & Guid.NewGuid().ToString("N").Substring(0, 6)
                    Try
                        File.WriteAllBytes(TmpPath, Bytes)
                        If File.Exists(DestPath) Then
                            File.Copy(TmpPath, DestPath, True)
                        Else
                            File.Move(TmpPath, DestPath)
                        End If
                    Finally
                        If File.Exists(TmpPath) Then
                            Try : File.Delete(TmpPath) : Catch : End Try
                        End If
                    End Try
                End If
            End If
        Catch ex As Exception
            Logger.Warn(ex, "写入 libwebp.dll 失败")
            Throw '交由 AssemblyResolve 清理失败的 Lazy 缓存，以便恢复网络后重试
        End Try
    End Sub

    '控件模板事件（点击账号条目旁的删除按钮）
    Private Sub MyIconButton_Click(sender As Object, e As EventArgs)
        Dim LoginTypeNow = Settings.Get(Of McLoginType)("LoginType")
        If LoginTypeNow = McLoginType.Ms Then
            Dim AccountToRemove As String = If(sender.Tag, "").ToString()
            Dim MsJson As JObject = Settings.Get(Of String)("LoginMsJson").DeserializeJson()
            MsJson.Remove(AccountToRemove)
            Settings.Set("LoginMsJson", MsJson.ToString(Newtonsoft.Json.Formatting.None))
            If FrmLoginMs IsNot Nothing Then
                Dim TargetItem = FrmLoginMs.ComboAccounts.Items.OfType(Of MyListItem)().FirstOrDefault(Function(it) it.Title = AccountToRemove)
                If TargetItem IsNot Nothing Then
                    Dim WasSelected As Boolean = (FrmLoginMs.ComboAccounts.SelectedItem Is TargetItem)
                    FrmLoginMs.ComboAccounts.Items.Remove(TargetItem)
                    If WasSelected AndAlso FrmLoginMs.ComboAccounts.Items.Count > 0 Then
                        FrmLoginMs.ComboAccounts.SelectedIndex = 0
                    End If
                End If
            End If
            Return
        End If
        If LoginTypeNow = McLoginType.Auth Then
            Dim EmailToRemove As String = If(sender.Tag, "").ToString()
            Dim Emails As New List(Of String)
            Dim Passes As New List(Of String)
            Dim RawEmails As String = If(Settings.Get(Of String)("LoginAuthEmail"), "")
            Dim RawPasses As String = If(Settings.Get(Of String)("LoginAuthPass"), "")
            If Not String.IsNullOrEmpty(RawEmails) Then Emails.AddRange(RawEmails.Split("¨"c))
            If Not String.IsNullOrEmpty(RawPasses) Then Passes.AddRange(RawPasses.Split("¨"c))
            Dim RemoveIdx As Integer = Emails.IndexOf(EmailToRemove)
            If RemoveIdx >= 0 Then
                Emails.RemoveAt(RemoveIdx)
                If RemoveIdx < Passes.Count Then Passes.RemoveAt(RemoveIdx)
            End If
            Settings.Set("LoginAuthEmail", Emails.Join("¨"c))
            Settings.Set("LoginAuthPass", Passes.Join("¨"c))
            If FrmLoginAuth IsNot Nothing Then
                FrmLoginAuth.ComboName.ItemsSource = If(Emails.Any, Emails, Nothing)
                FrmLoginAuth.ComboName.Text = If(Emails.Any, Emails(0), "")
                If Emails.Any AndAlso Settings.Get(Of Boolean)("LoginRemember") AndAlso Passes.Any Then
                    FrmLoginAuth.TextPass.Password = Passes(0).Trim
                Else
                    FrmLoginAuth.TextPass.Password = ""
                End If
            End If
            Return
        End If
        '离线登录：从保存的账号列表里移除被点击的那个名字
        Dim Names As New List(Of String)
        Names.AddRange(If(Settings.Get(Of String)("LoginLegacyName"), "").Split("¨"c))
        Names.Remove(If(sender.Tag, "").ToString())
        Settings.Set("LoginLegacyName", Names.Join("¨"c))
        If FrmLoginLegacy IsNot Nothing Then
            FrmLoginLegacy.ComboName.ItemsSource = Names
            FrmLoginLegacy.ComboName.Text = If(Names.Any, Names(0), "")
        End If
    End Sub

End Class
