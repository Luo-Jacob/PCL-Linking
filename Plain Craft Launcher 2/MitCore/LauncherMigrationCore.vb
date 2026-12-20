' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Cross-PC launcher configuration migration pack (.pcllk-migrate.zip) with token redaction & ZipSafetyCore.

Imports System.Collections.Generic
Imports System.IO
Imports System.IO.Compression
Imports System.Linq
Imports System.Text
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module LauncherMigrationCore

    Public Class MigrationSummary
        Public Property ZipPath As String = ""
        Public Property RedactedKeysCount As Integer = 0
        Public Property ExportedIniFiles As New List(Of String)
        Public Property ExportedJsonFiles As New List(Of String)
        Public Property ImportedFilesCount As Integer = 0
        Public Property LauncherVersion As String = ""
        Public Property ExportedAtUtc As String = ""
    End Class

    Private ReadOnly Utf8NoBom As New UTF8Encoding(False)

    Private ReadOnly SensitiveKeyFragments As String() = {
        "token", "refresh", "access", "pass", "secret", "apikey", "cachems", "loginms", "stickysecret"
    }

    Private ReadOnly PortableIniFileNames As String() = {
        "Setup.ini", "Global.ini"
    }

    Private ReadOnly PortableJsonAndTextRelPaths As String() = {
        "Hotkeys.json",
        "ModPresets.json",
        "DownloadHistory.json",
        "Friends\Friends.json"
    }

    ''' <summary>
    ''' 判断设置键是否为登录令牌/密码/密钥等敏感键（默认脱敏不导出）。
    ''' </summary>
    Public Function IsSensitiveSettingKey(Key As String) As Boolean
        If String.IsNullOrWhiteSpace(Key) Then Return False
        Dim K = Key.Trim()
        ' 允许导出第三方认证预设列表名称（不包含密码）或登录类型选择
        If String.Equals(K, "LoginAuthPresets", StringComparison.OrdinalIgnoreCase) Then Return False
        If String.Equals(K, "LoginType", StringComparison.OrdinalIgnoreCase) Then Return False
        If String.Equals(K, "LoginPageType", StringComparison.OrdinalIgnoreCase) Then Return False
        For Each Fragment In SensitiveKeyFragments
            If K.IndexOf(Fragment, StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
        Next
        Return False
    End Function

    ''' <summary>
    ''' 对 .ini 文件文本中的敏感 Key 进行脱敏过滤（纯函数，可直接用于测试）。
    ''' </summary>
    Public Function RedactSensitiveIniText(IniText As String, Optional IncludeSensitive As Boolean = False) As (CleanText As String, RedactedCount As Integer)
        If String.IsNullOrEmpty(IniText) Then Return ("", 0)
        If IncludeSensitive Then Return (IniText, 0)
        Dim Lines As New List(Of String)
        Dim Redacted = 0
        Using Sr As New StringReader(IniText)
            Dim Line As String = Sr.ReadLine()
            While Line IsNot Nothing
                Dim SepIdx = Line.IndexOf(":"c)
                If SepIdx > 0 Then
                    Dim Key = Line.Substring(0, SepIdx).Trim()
                    If IsSensitiveSettingKey(Key) Then
                        Redacted += 1
                        Line = Sr.ReadLine()
                        Continue While
                    End If
                End If
                Lines.Add(Line)
                Line = Sr.ReadLine()
            End While
        End Using
        Return (String.Join(Environment.NewLine, Lines) & Environment.NewLine, Redacted)
    End Function

    ''' <summary>
    ''' 从指定启动器数据目录（如 Paths.Base &amp; "PCL Linking\"）导出换机迁移包 .pcllk-migrate.zip。
    ''' </summary>
    Public Function ExportMigrationBundle(LauncherDataDir As String, OutputZipPath As String,
                                          Optional IncludeSensitive As Boolean = False,
                                          Optional LauncherVersion As String = "PCL Linking") As MigrationSummary
        If String.IsNullOrWhiteSpace(LauncherDataDir) Then Throw New ArgumentException("数据目录不能为空")
        If String.IsNullOrWhiteSpace(OutputZipPath) Then Throw New ArgumentException("导出路径不能为空")

        Dim Summary As New MigrationSummary With {
            .ZipPath = OutputZipPath,
            .LauncherVersion = LauncherVersion,
            .ExportedAtUtc = DateTime.UtcNow.ToString("o")
        }

        Dim OutParent = Path.GetDirectoryName(OutputZipPath)
        If Not String.IsNullOrEmpty(OutParent) Then Directory.CreateDirectory(OutParent)
        If File.Exists(OutputZipPath) Then File.Delete(OutputZipPath)

        Using Fs As New FileStream(OutputZipPath, FileMode.Create, FileAccess.Write, FileShare.None),
              Zip As New ZipArchive(Fs, ZipArchiveMode.Create, False, Utf8NoBom)

            For Each IniName In PortableIniFileNames
                Dim FullIni = Path.Combine(LauncherDataDir, IniName)
                If Not File.Exists(FullIni) Then Continue For
                Dim RawText = File.ReadAllText(FullIni, Encoding.UTF8)
                Dim Cleaned = RedactSensitiveIniText(RawText, IncludeSensitive)
                Summary.RedactedKeysCount += Cleaned.RedactedCount
                WriteZipTextEntry(Zip, "config/" & IniName, Cleaned.CleanText)
                Summary.ExportedIniFiles.Add(IniName)
            Next

            For Each RelPath In PortableJsonAndTextRelPaths
                Dim FullFile = Path.Combine(LauncherDataDir, RelPath)
                If Not File.Exists(FullFile) Then Continue For
                Dim EntryName = "config/" & RelPath.Replace("\"c, "/"c)
                Dim RawContent = File.ReadAllText(FullFile, Encoding.UTF8)
                If Not IncludeSensitive AndAlso RelPath.EndsWith("Friends.json", StringComparison.OrdinalIgnoreCase) Then
                    RawContent = RedactFriendsJson(RawContent, Summary.RedactedKeysCount)
                End If
                WriteZipTextEntry(Zip, EntryName, RawContent)
                Summary.ExportedJsonFiles.Add(RelPath)
            Next

            ' 同时包含扩展清单（若有）
            Dim ExtDir = Path.Combine(LauncherDataDir, "Extensions")
            If Directory.Exists(ExtDir) Then
                For Each JsonFile In Directory.GetFiles(ExtDir, "*.json", SearchOption.TopDirectoryOnly)
                    Dim Rel = "config/Extensions/" & Path.GetFileName(JsonFile)
                    WriteZipTextEntry(Zip, Rel, File.ReadAllText(JsonFile, Encoding.UTF8))
                    Summary.ExportedJsonFiles.Add("Extensions\" & Path.GetFileName(JsonFile))
                Next
            End If

            Dim Manifest As New JObject From {
                {"format", "pcllk-migration-v1"},
                {"launcherVersion", Summary.LauncherVersion},
                {"exportedAtUtc", Summary.ExportedAtUtc},
                {"redactedKeys", Summary.RedactedKeysCount},
                {"includeSensitive", IncludeSensitive},
                {"iniFiles", New JArray(Summary.ExportedIniFiles)},
                {"jsonFiles", New JArray(Summary.ExportedJsonFiles)}
            }
            WriteZipTextEntry(Zip, "manifest.json", Manifest.ToString(Formatting.Indented))
        End Using

        Return Summary
    End Function

    ''' <summary>
    ''' 安全校验并导入换机迁移包中的配置到目标启动器数据目录。
    ''' </summary>
    Public Function ImportMigrationBundle(ZipPath As String, TargetLauncherDataDir As String) As MigrationSummary
        If String.IsNullOrWhiteSpace(ZipPath) OrElse Not File.Exists(ZipPath) Then
            Throw New FileNotFoundException("找不到迁移包文件", ZipPath)
        End If
        If String.IsNullOrWhiteSpace(TargetLauncherDataDir) Then Throw New ArgumentException("目标数据目录不能为空")

        Dim TempExtract = Path.Combine(Path.GetTempPath(), "pcllk_mig_" & Guid.NewGuid().ToString("N").Substring(0, 8))
        Try
            ZipSafetyCore.ExtractZipFileSafely(ZipPath, TempExtract, 256, 32L * 1024 * 1024)
            Dim ManifestPath = Path.Combine(TempExtract, "manifest.json")
            If Not File.Exists(ManifestPath) Then
                Throw New InvalidDataException("所选压缩包缺少 manifest.json，不是有效的 PCL Linking 迁移包。")
            End If
            Dim Manifest = JObject.Parse(File.ReadAllText(ManifestPath, Encoding.UTF8))
            If Not String.Equals(Manifest("format")?.ToString(), "pcllk-migration-v1", StringComparison.OrdinalIgnoreCase) Then
                Throw New InvalidDataException("不支持的迁移包格式版本。")
            End If

            Dim ConfigRoot = Path.Combine(TempExtract, "config")
            If Not Directory.Exists(ConfigRoot) Then
                Throw New InvalidDataException("迁移包中缺少 config 目录。")
            End If

            Dim Summary As New MigrationSummary With {
                .ZipPath = ZipPath,
                .LauncherVersion = If(Manifest("launcherVersion")?.ToString(), ""),
                .ExportedAtUtc = If(Manifest("exportedAtUtc")?.ToString(), ""),
                .RedactedKeysCount = If(Manifest("redactedKeys")?.ToObject(Of Integer)(), 0)
            }

            Directory.CreateDirectory(TargetLauncherDataDir)
            For Each SrcFile In Directory.GetFiles(ConfigRoot, "*.*", SearchOption.AllDirectories)
                Dim Rel = SrcFile.Substring(ConfigRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                Dim Dest = Path.Combine(TargetLauncherDataDir, Rel)
                Dim DestDir = Path.GetDirectoryName(Dest)
                If Not String.IsNullOrEmpty(DestDir) Then Directory.CreateDirectory(DestDir)

                If String.Equals(Path.GetExtension(SrcFile), ".ini", StringComparison.OrdinalIgnoreCase) Then
                    MergeIniFile(Dest, SrcFile)
                    Summary.ExportedIniFiles.Add(Rel)
                Else
                    File.Copy(SrcFile, Dest, True)
                    Summary.ExportedJsonFiles.Add(Rel)
                End If
                Summary.ImportedFilesCount += 1
            Next

            Return Summary
        Finally
            Try
                If Directory.Exists(TempExtract) Then Directory.Delete(TempExtract, True)
            Catch
            End Try
        End Try
    End Function

    Private Sub MergeIniFile(DestIniPath As String, IncomingIniPath As String)
        Dim MergedMap As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Dim Order As New List(Of String)
        For Each Src In {DestIniPath, IncomingIniPath}
            If Not File.Exists(Src) Then Continue For
            For Each Line In File.ReadAllLines(Src, Encoding.UTF8)
                Dim Sep = Line.IndexOf(":"c)
                If Sep <= 0 Then Continue For
                Dim Key = Line.Substring(0, Sep).Trim()
                Dim Val = Line.Substring(Sep + 1)
                If Not MergedMap.ContainsKey(Key) Then Order.Add(Key)
                MergedMap(Key) = Val
            Next
        Next
        Dim OutLines = Order.Select(Function(k) $"{k}:{MergedMap(k)}").ToArray()
        File.WriteAllLines(DestIniPath, OutLines, Utf8NoBom)
    End Sub

    Private Function RedactFriendsJson(RawJson As String, ByRef RedactedCount As Integer) As String
        If String.IsNullOrWhiteSpace(RawJson) Then Return RawJson
        Try
            Dim Obj = JObject.Parse(RawJson)
            For Each TopKey In {"MyPassword", "PixeldrainApiKeyEnc", "WebDavConfigEnc", "S3ConfigEnc"}
                If Obj(TopKey) IsNot Nothing AndAlso Not String.IsNullOrEmpty(Obj(TopKey).ToString()) Then
                    Obj(TopKey) = ""
                    RedactedCount += 1
                End If
            Next
            Dim FriendsArr = TryCast(Obj("Friends"), JArray)
            If FriendsArr IsNot Nothing Then
                For Each Item In FriendsArr.OfType(Of JObject)()
                    If Item("Password") IsNot Nothing AndAlso Not String.IsNullOrEmpty(Item("Password").ToString()) Then
                        Item("Password") = ""
                        RedactedCount += 1
                    End If
                Next
            End If
            Dim GroupsArr = TryCast(Obj("Groups"), JArray)
            If GroupsArr IsNot Nothing Then
                For Each Item In GroupsArr.OfType(Of JObject)()
                    If Item("Password") IsNot Nothing AndAlso Not String.IsNullOrEmpty(Item("Password").ToString()) Then
                        Item("Password") = ""
                        RedactedCount += 1
                    End If
                Next
            End If
            Return Obj.ToString(Newtonsoft.Json.Formatting.Indented)
        Catch
            Return RawJson
        End Try
    End Function

    Private Sub WriteZipTextEntry(Zip As ZipArchive, EntryName As String, Content As String)
        Dim Entry = Zip.CreateEntry(EntryName, CompressionLevel.Optimal)
        Using S = Entry.Open(), Sw As New StreamWriter(S, Utf8NoBom)
            Sw.Write(Content)
        End Using
    End Sub

End Module
