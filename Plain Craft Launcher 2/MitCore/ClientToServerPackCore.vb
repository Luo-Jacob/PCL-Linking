' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Client-only mod detector & Client-to-Server pack builder (standalone, unit-testable).

Imports System.Collections.Generic
Imports System.IO
Imports System.IO.Compression
Imports System.Linq
Imports System.Text
Imports System.Text.RegularExpressions
Imports Newtonsoft.Json.Linq

Public Module ClientToServerPackCore

    Public Class ClientModInspectResult
        Public Property FilePath As String = ""
        Public Property FileName As String = ""
        Public Property ModId As String = ""
        Public Property IsClientOnly As Boolean = False
        Public Property Reason As String = ""
    End Class

    Public Class ServerBuildSummary
        Public Property OutputDir As String = ""
        Public Property TotalScanned As Integer = 0
        Public Property KeptCount As Integer = 0
        Public Property ExcludedMods As New List(Of ClientModInspectResult)
        Public Property CopiedConfigCount As Integer = 0
    End Class

    Private ReadOnly KnownClientOnlyModIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        "iris", "oculus", "sodium", "embeddium", "rubidium", "optifine", "optifabric",
        "xaerominimap", "xaeroworldmap", "journeymap", "voxelmap", "litematica", "minihud",
        "tweakeroo", "itemscroller", "malilib", "modmenu", "immediatelyfast", "entityculling",
        "lambdynamiclights", "dynamiclights", "soundphysics", "sound_physics_remastered",
        "presencefootsteps", "blur", "chat_heads", "skinlayers3d", "notenoughanimations",
        "firstperson", "waveycapes", "euphoria_patcher", "controlling", "mousewheelie",
        "shulkerboxtooltip", "zoomify", "ok_zoomer", "reeses_sodium_options", "sodium-extra",
        "embeddiumplus", "rubidium_extras", "textrues_embeddium_options", "continuity",
        "indium", "citresewn", "animatica", "cem", "fabricskyboxes", "betterf3",
        "fancymenu", "drippyloadingscreen", "customskinloader", "distanthorizons",
        "nvidium", "moreculling", "cullleaves", "entity_texture_features", "entity_model_features",
        "legendarytooltips", "iceberg", "prism", "highlight", "toastcontrol", "nochatreports"
    }

    Private ReadOnly KnownClientOnlyNamePrefixes As String() = {
        "iris-", "oculus-", "sodium-", "embeddium-", "rubidium-", "optifine", "xaeros_minimap",
        "xaerosminimap", "xaerosworldmap", "xaeros_world_map", "journeymap-", "litematica-",
        "minihud-", "tweakeroo-", "itemscroller-", "modmenu-", "immediatelyfast-", "entityculling-",
        "lambdynamiclights-", "presencefootsteps-", "chat_heads-", "skinlayers3d-",
        "notenoughanimations-", "waveycapes-", "zoomify-", "continuity-", "indium-",
        "betterf3-", "fancymenu-", "customskinloader"
    }

    Private ReadOnly TomlClientSideRegex As New Regex("(?im)^\s*clientSideOnly\s*=\s*true\b|^\s*side\s*=\s*[""']CLIENT[""']", RegexOptions.Compiled)
    Private ReadOnly TomlModIdRegex As New Regex("(?im)^\s*modId\s*=\s*[""']([A-Za-z0-9_\-]+)[""']", RegexOptions.Compiled)

    ''' <summary>
    ''' 检测单个 Mod .jar 是否为纯客户端模组（基于 Fabric/Quilt/Forge 元数据及常见客户端 Mod 清单）。
    ''' </summary>
    Public Function InspectModJar(JarPath As String) As ClientModInspectResult
        Dim Res As New ClientModInspectResult With {
            .FilePath = If(JarPath, ""),
            .FileName = Path.GetFileName(If(JarPath, ""))
        }
        If String.IsNullOrWhiteSpace(JarPath) OrElse Not File.Exists(JarPath) Then Return Res

        Try
            Using Archive As ZipArchive = ZipFile.OpenRead(JarPath)
                Dim FabricEntry = Archive.GetEntry("fabric.mod.json")
                If FabricEntry Is Nothing Then FabricEntry = Archive.GetEntry("quilt.mod.json")
                If FabricEntry IsNot Nothing Then
                    Dim JsonText = ReadZipEntryUtf8(FabricEntry, 512 * 1024)
                    If Not String.IsNullOrWhiteSpace(JsonText) Then
                        Dim Root = JObject.Parse(JsonText)
                        Dim IdVal = If(Root("id")?.ToString(), Root("quilt_loader")?("id")?.ToString())
                        If Not String.IsNullOrWhiteSpace(IdVal) Then Res.ModId = IdVal.Trim()
                        Dim EnvVal = If(Root("environment")?.ToString(), Root("quilt_loader")?("environment")?.ToString())
                        If String.Equals(EnvVal?.Trim(), "client", StringComparison.OrdinalIgnoreCase) Then
                            Res.IsClientOnly = True
                            Res.Reason = "fabric/quilt.mod.json: environment=client"
                            Return Res
                        End If
                    End If
                End If

                Dim ModsToml = Archive.GetEntry("META-INF/mods.toml")
                If ModsToml Is Nothing Then ModsToml = Archive.GetEntry("META-INF/neoforge.mods.toml")
                If ModsToml IsNot Nothing Then
                    Dim TomlText = ReadZipEntryUtf8(ModsToml, 512 * 1024)
                    If Not String.IsNullOrWhiteSpace(TomlText) Then
                        Dim IdMatch = TomlModIdRegex.Match(TomlText)
                        If IdMatch.Success AndAlso String.IsNullOrEmpty(Res.ModId) Then
                            Res.ModId = IdMatch.Groups(1).Value.Trim()
                        End If
                        If TomlClientSideRegex.IsMatch(TomlText) Then
                            Res.IsClientOnly = True
                            Res.Reason = "mods.toml: clientSideOnly=true / side=CLIENT"
                            Return Res
                        End If
                    End If
                End If
            End Using
        Catch
            ' 非标准压缩或损坏条目时回退到文件名匹配
        End Try

        If Not String.IsNullOrWhiteSpace(Res.ModId) AndAlso KnownClientOnlyModIds.Contains(Res.ModId) Then
            Res.IsClientOnly = True
            Res.Reason = $"内置客户端模组名单 ({Res.ModId})"
            Return Res
        End If

        Dim LowerName = Res.FileName.ToLowerInvariant()
        For Each Prefix In KnownClientOnlyNamePrefixes
            If LowerName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) Then
                Res.IsClientOnly = True
                Res.Reason = $"常见客户端模组文件名 ({Prefix}*)"
                Return Res
            End If
        Next
        Return Res
    End Function

    ''' <summary>
    ''' 扫描实例 mods 目录中的所有启用 Mod 并标记客户端专用 Mod。
    ''' </summary>
    Public Function ScanInstanceModsForServer(InstanceIndieDir As String) As List(Of ClientModInspectResult)
        Dim Results As New List(Of ClientModInspectResult)
        If String.IsNullOrWhiteSpace(InstanceIndieDir) Then Return Results
        Dim ModsDir = Path.Combine(InstanceIndieDir, "mods")
        If Not Directory.Exists(ModsDir) Then Return Results
        For Each JarPath In Directory.GetFiles(ModsDir, "*.jar", SearchOption.TopDirectoryOnly)
            Results.Add(InspectModJar(JarPath))
        Next
        Return Results.OrderByDescending(Function(r) r.IsClientOnly).ThenBy(Function(r) r.FileName, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    ''' <summary>
    ''' 基于客户端实例目录构建精简服务端包（过滤客户端 Mod、复制配置并生成 eula.txt / start.bat）。
    ''' </summary>
    Public Function BuildServerPack(InstanceIndieDir As String, OutputDir As String, McVersion As String, LoaderSummary As String,
                                    IncludeConfig As Boolean, Optional ExcludedFileNames As IEnumerable(Of String) = Nothing,
                                    Optional MemoryGb As Integer = 4) As ServerBuildSummary
        If String.IsNullOrWhiteSpace(InstanceIndieDir) Then Throw New ArgumentException("实例目录不能为空")
        If String.IsNullOrWhiteSpace(OutputDir) Then Throw New ArgumentException("输出目录不能为空")
        If MemoryGb < 1 Then MemoryGb = 2
        If MemoryGb > 64 Then MemoryGb = 64

        Directory.CreateDirectory(OutputDir)
        Dim OutModsDir = Path.Combine(OutputDir, "mods")
        Directory.CreateDirectory(OutModsDir)

        Dim Scanned = ScanInstanceModsForServer(InstanceIndieDir)
        Dim CustomExclude As HashSet(Of String) = Nothing
        If ExcludedFileNames IsNot Nothing Then
            CustomExclude = New HashSet(Of String)(ExcludedFileNames, StringComparer.OrdinalIgnoreCase)
        End If

        Dim Summary As New ServerBuildSummary With {
            .OutputDir = OutputDir,
            .TotalScanned = Scanned.Count
        }

        For Each Item In Scanned
            Dim ShouldExclude As Boolean = If(CustomExclude IsNot Nothing, CustomExclude.Contains(Item.FileName), Item.IsClientOnly)
            If ShouldExclude Then
                Summary.ExcludedMods.Add(Item)
            Else
                File.Copy(Item.FilePath, Path.Combine(OutModsDir, Item.FileName), True)
                Summary.KeptCount += 1
            End If
        Next

        If IncludeConfig Then
            For Each SubName In {"config", "defaultconfigs"}
                Dim SrcConfig = Path.Combine(InstanceIndieDir, SubName)
                If Directory.Exists(SrcConfig) Then
                    Summary.CopiedConfigCount += CopyDirectoryCount(SrcConfig, Path.Combine(OutputDir, SubName))
                End If
            Next
        End If

        Dim EulaPath = Path.Combine(OutputDir, "eula.txt")
        If Not File.Exists(EulaPath) Then
            File.WriteAllText(EulaPath,
                "# Generated by PCL Linking Client-to-Server Pack Builder" & Environment.NewLine &
                "# By running the server you indicate agreement to Mojang's Minecraft EULA (https://aka.ms/MinecraftEULA)." & Environment.NewLine &
                "eula=true" & Environment.NewLine, New UTF8Encoding(False))
        End If

        Dim StartBatPath = Path.Combine(OutputDir, "start.bat")
        If Not File.Exists(StartBatPath) Then
            Dim SafeMc = If(String.IsNullOrWhiteSpace(McVersion), "未知版本", McVersion)
            Dim SafeLoader = If(String.IsNullOrWhiteSpace(LoaderSummary), "请搭配对应服务端核心", LoaderSummary)
            Dim StartBat = String.Join(Environment.NewLine, {
                "@echo off",
                "chcp 65001 >nul",
                $"echo [PCL Linking] 服务端目录 ({SafeMc} / {SafeLoader})",
                "if not exist server.jar (",
                "    echo 请将对应版本的服务端核心命名为 server.jar 放入本目录后再运行（可在「下载 -> 服务器核心」一键下载）。",
                "    pause",
                "    exit /b 1",
                ")",
                $"java -Xms{Math.Max(1, MemoryGb \ 2)}G -Xmx{MemoryGb}G -jar server.jar nogui",
                "pause"
            }) & Environment.NewLine
            File.WriteAllText(StartBatPath, StartBat, New UTF8Encoding(False))
        End If

        Return Summary
    End Function

    Private Function CopyDirectoryCount(SrcDir As String, DestDir As String, Optional Visited As HashSet(Of String) = Nothing) As Integer
        If Visited Is Nothing Then Visited = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim SrcFull = Path.GetFullPath(SrcDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        If Not Visited.Add(SrcFull) Then Return 0
        Try
            If (File.GetAttributes(SrcFull) And FileAttributes.ReparsePoint) <> 0 Then Return 0
        Catch
            Return 0
        End Try
        Directory.CreateDirectory(DestDir)
        Dim Count = 0
        For Each F In Directory.GetFiles(SrcFull)
            If F.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) Then Continue For
            Try
                If (File.GetAttributes(F) And FileAttributes.ReparsePoint) <> 0 Then Continue For
                File.Copy(F, Path.Combine(DestDir, Path.GetFileName(F)), True)
                Count += 1
            Catch
            End Try
        Next
        For Each D In Directory.GetDirectories(SrcFull)
            Dim Name = Path.GetFileName(D)
            If String.Equals(Name, "world", StringComparison.OrdinalIgnoreCase) Then Continue For
            Try
                If (File.GetAttributes(D) And FileAttributes.ReparsePoint) <> 0 Then Continue For
                Count += CopyDirectoryCount(D, Path.Combine(DestDir, Name), Visited)
            Catch
            End Try
        Next
        Return Count
    End Function

    Private Function ReadZipEntryUtf8(Entry As ZipArchiveEntry, MaxBytes As Integer) As String
        If Entry Is Nothing OrElse Entry.Length > MaxBytes Then Return ""
        Using S = Entry.Open(), Sr As New StreamReader(S, Encoding.UTF8, True)
            Return Sr.ReadToEnd()
        End Using
    End Function

End Module
