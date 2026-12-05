Imports System.Diagnostics
Imports System.IO
Imports System.IO.Compression
Imports System.Text
Imports Newtonsoft.Json.Linq

''' <summary>
''' 自定义音频转 Minecraft 唱片资源包模块（原生打包 .ogg，或调用本机/一键下载的 ffmpeg 将 MP3/WAV/FLAC 转码为 .ogg）。
''' </summary>
Public Module AudioResourcePackCore

    Public Class AudioTrackMapping
        Public Property SourceFilePath As String = ""
        Public Property DiscKey As String = "pigstep"
        Public Property CustomDisplayName As String = ""
    End Class

    Public ReadOnly MusicDiscChoices As (Key As String, Label As String)() = {
        ("pigstep", "Pigstep (猪步)"),
        ("otherside", "otherside (彼岸)"),
        ("cat", "cat"),
        ("13", "13"),
        ("blocks", "blocks"),
        ("chirp", "chirp"),
        ("far", "far"),
        ("mall", "mall"),
        ("mellohi", "mellohi"),
        ("stal", "stal"),
        ("strad", "strad"),
        ("ward", "ward"),
        ("wait", "wait"),
        ("5", "5"),
        ("relic", "Relic"),
        ("creator", "Creator"),
        ("precipice", "Precipice")
    }

    Public ReadOnly Property PortableFfmpegDir As String
        Get
            Return Path.Combine(Paths.Base, "PCL Linking", "Tools", "ffmpeg")
        End Get
    End Property

    Public Function FindFfmpegPath() As String
        Dim Candidates As New List(Of String) From {
            Path.Combine(PortableFfmpegDir, "ffmpeg.exe"),
            Path.Combine(PortableFfmpegDir, "bin", "ffmpeg.exe")
        }
        For Each C In Candidates
            If File.Exists(C) Then Return C
        Next
        Dim EnvPath = If(Environment.GetEnvironmentVariable("PATH"), "")
        For Each EnvDir As String In EnvPath.Split(";"c)
            Dim Trimmed = EnvDir.Trim().Trim(""""c)
            If String.IsNullOrWhiteSpace(Trimmed) Then Continue For
            Dim Exe = Path.Combine(Trimmed, "ffmpeg.exe")
            If File.Exists(Exe) Then Return Exe
        Next
        Return Nothing
    End Function

    Public Sub DownloadFfmpegAsync(OnStatus As Action(Of String), OnDone As Action(Of Boolean, String))
        Dim TempZip = Path.Combine(PathTemp, "Cache", $"ffmpeg_{GetUuid()}.zip")
        Dim ExtractDir = Path.Combine(PathTemp, "Cache", $"ffmpeg_ext_{GetUuid()}")
        DirectoryUtils.Create(Path.GetDirectoryName(TempZip))
        DirectoryUtils.Create(PortableFfmpegDir)

        Dim Urls As New List(Of String) From {
            "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip",
            "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip"
        }

        OnStatus?.Invoke("正在创建 ffmpeg 下载任务…")
        Dim Loaders As New List(Of LoaderBase) From {
            New LoaderDownload("下载精简 ffmpeg 转码组件", {
                New NetFile(Urls, TempZip, New FileChecker With {.MinSize = 1024 * 1024}, SimulateBrowserHeaders:=True)
            }) With {.ProgressWeight = 9, .Block = True},
            New LoaderTask(Of Integer, Integer)("安全解压 ffmpeg.exe",
            Sub()
                OnStatus?.Invoke("正在解压 ffmpeg.exe 到 PCL Linking\Tools\ffmpeg\…")
                ZipSafetyCore.ExtractZipFileSafely(TempZip, ExtractDir, 10000, 1024L * 1024 * 1024)
                Dim FoundExe = Directory.GetFiles(ExtractDir, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault()
                If String.IsNullOrEmpty(FoundExe) OrElse Not Path.GetFileName(FoundExe).Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase) Then
                    Throw New Exception("下载的压缩包内未找到有效的 ffmpeg.exe！")
                End If
                Directory.CreateDirectory(PortableFfmpegDir)
                File.Copy(FoundExe, Path.Combine(PortableFfmpegDir, "ffmpeg.exe"), True)
            End Sub) With {.ProgressWeight = 1}
        }

        Dim MainLoader As New LoaderCombo(Of Integer)("安装 ffmpeg 音频转码工具", Loaders)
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
                OnDone?.Invoke(True, "ffmpeg 下载并安装完成！")
            ElseIf L.State = LoadState.Failed Then
                OnDone?.Invoke(False, $"下载 ffmpeg 失败：{L.Error?.Message}")
            End If
        End Sub
        MainLoader.Start(1)
        LoaderTaskbarAdd(MainLoader)
        FrmMain.BtnExtraDownload.ShowRefresh()
        FrmMain.BtnExtraDownload.Ribble()
    End Sub

    Private ReadOnly AllowedAudioExts As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        ".ogg", ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma"
    }

    Private Sub TranscodeToOgg(FfmpegExe As String, SrcFile As String, DestOgg As String)
        If String.IsNullOrWhiteSpace(FfmpegExe) OrElse Not File.Exists(FfmpegExe) OrElse
           Not Path.GetFileName(FfmpegExe).Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase) Then
            Throw New Security.SecurityException("ffmpeg 可执行文件校验失败！")
        End If
        Dim Ext = Path.GetExtension(SrcFile)
        If Not AllowedAudioExts.Contains(Ext) Then
            Throw New ArgumentException($"不支持的音频扩展名：{Ext}")
        End If
        If SrcFile.IndexOfAny({""""c, ChrW(10), ChrW(13)}) >= 0 OrElse DestOgg.IndexOfAny({""""c, ChrW(10), ChrW(13)}) >= 0 Then
            Throw New ArgumentException("音频文件路径包含非法字符！")
        End If
        Dim Psi As New ProcessStartInfo(FfmpegExe) With {
            .Arguments = $"-y -nostdin -i ""{SrcFile}"" -vn -c:a libvorbis -q:a 5 -ar 44100 ""{DestOgg}""",
            .UseShellExecute = False,
            .CreateNoWindow = True,
            .RedirectStandardError = True,
            .RedirectStandardOutput = False
        }
        Using Proc = Process.Start(Psi)
            If Proc Is Nothing Then Throw New Exception("无法启动 ffmpeg 进程！")
            Dim ErrTask = Proc.StandardError.ReadToEndAsync()
            If Not Proc.WaitForExit(180000) Then
                Try
                    Proc.Kill()
                Catch
                End Try
                Throw New TimeoutException($"转码超时：{Path.GetFileName(SrcFile)}")
            End If
            ErrTask.Wait(3000)
            Dim ErrText = If(ErrTask.IsCompleted, ErrTask.Result, "")
            If Proc.ExitCode <> 0 OrElse Not File.Exists(DestOgg) Then
                Throw New Exception($"ffmpeg 转码 {Path.GetFileName(SrcFile)} 失败（退出码 {Proc.ExitCode}）：{ErrText.Substring(Math.Max(0, ErrText.Length - 220))}")
            End If
        End Using
    End Sub

    Public Sub BuildAudioResourcePack(Tracks As List(Of AudioTrackMapping), PackName As String, PackDesc As String,
                                      OutputZipPath As String, OnStatus As Action(Of String))
        If Tracks Is Nothing OrElse Not Tracks.Any() Then Throw New ArgumentException("请先至少添加一条音轨！")
        Dim NeedTranscode = Tracks.Any(Function(t) Not Path.GetExtension(t.SourceFilePath).Equals(".ogg", StringComparison.OrdinalIgnoreCase))
        Dim FfmpegExe = If(NeedTranscode, FindFfmpegPath(), Nothing)
        If NeedTranscode AndAlso String.IsNullOrEmpty(FfmpegExe) Then
            Throw New Exception("包含 MP3 / WAV / FLAC 等非 .ogg 音频，需要先安装 ffmpeg（或只使用 .ogg 文件）。")
        End If

        Dim StageDir = Path.Combine(PathTemp, "Cache", $"AudioPack_{GetUuid()}")
        Directory.CreateDirectory(StageDir)
        Try
            Dim RecordsDir = Path.Combine(StageDir, "assets", "minecraft", "sounds", "records")
            Directory.CreateDirectory(RecordsDir)

            Dim SoundsJson As New JObject
            Dim UsedDiscs As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            For i As Integer = 0 To Tracks.Count - 1
                Dim T = Tracks(i)
                If String.IsNullOrWhiteSpace(T.SourceFilePath) OrElse Not File.Exists(T.SourceFilePath) Then
                    Throw New FileNotFoundException("找不到音频源文件", T.SourceFilePath)
                End If
                Dim Disc = If(String.IsNullOrWhiteSpace(T.DiscKey), "pigstep", T.DiscKey.Trim().ToLowerInvariant())
                If Not UsedDiscs.Add(Disc) Then
                    Throw New Exception($"唱片「{Disc}」被重复绑定，请为每首歌选择不同的目标唱片！")
                End If
                Dim DestOgg = Path.Combine(RecordsDir, $"{Disc}.ogg")
                OnStatus?.Invoke($"正在处理第 {i + 1}/{Tracks.Count} 首：{Path.GetFileName(T.SourceFilePath)} → {Disc}.ogg")
                If Path.GetExtension(T.SourceFilePath).Equals(".ogg", StringComparison.OrdinalIgnoreCase) Then
                    File.Copy(T.SourceFilePath, DestOgg, True)
                Else
                    TranscodeToOgg(FfmpegExe, T.SourceFilePath, DestOgg)
                End If

                Dim SoundObj As New JObject From {
                    {"replace", True},
                    {"sounds", New JArray(New JObject From {
                        {"name", $"records/{Disc}"},
                        {"stream", True}
                    })}
                }
                SoundsJson($"music_disc.{Disc}") = SoundObj
            Next

            Dim PackMcMeta As New JObject From {
                {"pack", New JObject From {
                    {"pack_format", 34},
                    {"supported_formats", New JArray(15, 64)},
                    {"description", If(String.IsNullOrWhiteSpace(PackDesc), $"{If(PackName, "自定义唱片包")} - Created with PCL Linking", PackDesc)}
                }}
            }
            File.WriteAllText(Path.Combine(StageDir, "pack.mcmeta"), PackMcMeta.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))
            File.WriteAllText(Path.Combine(StageDir, "assets", "minecraft", "sounds.json"), SoundsJson.ToString(Newtonsoft.Json.Formatting.Indented), New UTF8Encoding(False))

            If File.Exists(OutputZipPath) Then File.Delete(OutputZipPath)
            Directory.CreateDirectory(Path.GetDirectoryName(OutputZipPath))
            ZipFile.CreateFromDirectory(StageDir, OutputZipPath, CompressionLevel.Optimal, False)
        Finally
            Try
                If Directory.Exists(StageDir) Then Directory.Delete(StageDir, True)
            Catch
            End Try
        End Try
    End Sub

End Module
