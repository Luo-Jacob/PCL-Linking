' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Instance LWJGL 3.x version inspector, JSON patcher, and .lwjgl_bak.json restorer.

Imports System.Collections.Generic
Imports System.IO
Imports System.Text
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module LwjglPatchCore

    Public ReadOnly RecommendedLwjglVersions As String() = {
        "3.3.1", "3.3.2", "3.3.3", "3.3.4", "3.3.6"
    }

    Private ReadOnly Utf8NoBom As New UTF8Encoding(False)

    ''' <summary>
    ''' 从版本 JSON 内容中检测当前使用的 LWJGL 版本号。
    ''' </summary>
    Public Function DetectLwjglVersion(VersionJsonContent As String) As String
        If String.IsNullOrWhiteSpace(VersionJsonContent) Then Return ""
        Try
            Dim Root = JObject.Parse(VersionJsonContent)
            Dim Libs = TryCast(Root("libraries"), JArray)
            If Libs Is Nothing Then Return ""
            For Each LibObj In Libs
                Dim Name = LibObj("name")?.ToString()
                If String.IsNullOrWhiteSpace(Name) Then Continue For
                If Name.StartsWith("org.lwjgl:lwjgl:", StringComparison.OrdinalIgnoreCase) OrElse
                   Name.StartsWith("org.lwjgl.lwjgl:lwjgl:", StringComparison.OrdinalIgnoreCase) Then
                    Dim Parts = Name.Split(":"c)
                    If Parts.Length >= 3 Then Return Parts(2).Trim()
                End If
            Next
        Catch
        End Try
        Return ""
    End Function

    ''' <summary>
    ''' 将版本 JSON 中的 org.lwjgl:* 库版本替换为指定 LWJGL 3.x 版本，并同步 Maven/artifact URL（同时清理旧校验信息以防哈希不匹配）。
    ''' </summary>
    Public Function PatchLwjglVersionInJson(VersionJsonContent As String, TargetVersion As String) As (PatchedJson As String, ReplacedCount As Integer, Warning As String)
        If String.IsNullOrWhiteSpace(VersionJsonContent) Then Return ("", 0, "版本 JSON 为空")
        If String.IsNullOrWhiteSpace(TargetVersion) OrElse Not TargetVersion.Trim().StartsWith("3.", StringComparison.OrdinalIgnoreCase) Then
            Return (VersionJsonContent, 0, "仅支持切换到 LWJGL 3.x 版本（如 3.3.3 / 3.3.6）")
        End If
        Dim TargetClean = TargetVersion.Trim()

        Dim CurrentVer = DetectLwjglVersion(VersionJsonContent)
        If String.IsNullOrWhiteSpace(CurrentVer) Then
            Return (VersionJsonContent, 0, "当前实例 JSON 中未检测到 org.lwjgl 库记录")
        End If
        If CurrentVer.StartsWith("2.", StringComparison.OrdinalIgnoreCase) Then
            Return (VersionJsonContent, 0, $"当前实例使用 LWJGL {CurrentVer}（2.x），不支持直接替换为 {TargetClean}（不兼容 API）")
        End If

        Dim Root = JObject.Parse(VersionJsonContent)
        Dim Libs = TryCast(Root("libraries"), JArray)
        If Libs Is Nothing Then Return (VersionJsonContent, 0, "JSON 中缺少 libraries 节点")

        Dim Replaced = 0
        For Each LibToken In Libs
            Dim LibObj = TryCast(LibToken, JObject)
            If LibObj Is Nothing Then Continue For
            Dim Name = LibObj("name")?.ToString()
            If String.IsNullOrWhiteSpace(Name) OrElse Not Name.StartsWith("org.lwjgl:", StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If
            Dim Parts = Name.Split(":"c)
            If Parts.Length < 3 Then Continue For
            Dim OldVer = Parts(2)
            If String.Equals(OldVer, TargetClean, StringComparison.OrdinalIgnoreCase) Then Continue For

            Parts(2) = TargetClean
            LibObj("name") = String.Join(":", Parts)

            Dim Downloads = TryCast(LibObj("downloads"), JObject)
            If Downloads IsNot Nothing Then
                UpdateArtifactUrlVersion(TryCast(Downloads("artifact"), JObject), OldVer, TargetClean)
                Dim Classifiers = TryCast(Downloads("classifiers"), JObject)
                If Classifiers IsNot Nothing Then
                    For Each Prop In Classifiers.Properties()
                        UpdateArtifactUrlVersion(TryCast(Prop.Value, JObject), OldVer, TargetClean)
                    Next
                End If
            End If
            Replaced += 1
        Next

        Return (Root.ToString(Formatting.Indented), Replaced, "")
    End Function

    Private Sub UpdateArtifactUrlVersion(ArtifactObj As JObject, OldVer As String, NewVer As String)
        If ArtifactObj Is Nothing Then Return
        Dim Url = ArtifactObj("url")?.ToString()
        Dim OldSeg = $"/{OldVer}/"
        Dim NewSeg = $"/{NewVer}/"
        If Not String.IsNullOrWhiteSpace(Url) AndAlso Url.Contains(OldSeg) Then
            Dim UpdatedUrl = Url.Replace(OldSeg, NewSeg).Replace($"-{OldVer}", $"-{NewVer}")
            ArtifactObj("url") = UpdatedUrl
        ElseIf String.IsNullOrWhiteSpace(Url) Then
            ' 保留 path 让客户端重新组装官方镜像路径
            Dim PathVal = ArtifactObj("path")?.ToString()
            If Not String.IsNullOrWhiteSpace(PathVal) Then
                ArtifactObj("url") = "https://libraries.minecraft.net/" & PathVal.Replace(OldSeg, NewSeg).Replace($"-{OldVer}", $"-{NewVer}")
            End If
        End If
        Dim PathStr = ArtifactObj("path")?.ToString()
        If Not String.IsNullOrWhiteSpace(PathStr) Then
            ArtifactObj("path") = PathStr.Replace(OldSeg, NewSeg).Replace($"-{OldVer}", $"-{NewVer}")
        End If
        ' 移除旧版本 SHA1 与 Size，防止 PCL 校验报旧文件哈希错误
        ArtifactObj.Remove("sha1")
        ArtifactObj.Remove("size")
    End Sub

    ''' <summary>
    ''' 对磁盘上的实例 JSON 应用 LWJGL 版本替换，并在首次替换时自动保存 .lwjgl_bak.json 备份。
    ''' </summary>
    Public Function ApplyLwjglPatchToInstance(InstanceJsonPath As String, TargetVersion As String) As (ReplacedCount As Integer, Warning As String)
        If String.IsNullOrWhiteSpace(InstanceJsonPath) OrElse Not File.Exists(InstanceJsonPath) Then
            Return (0, "未找到实例 JSON 文件")
        End If
        Dim OrigJson = File.ReadAllText(InstanceJsonPath, Encoding.UTF8)
        Dim Res = PatchLwjglVersionInJson(OrigJson, TargetVersion)
        If Not String.IsNullOrEmpty(Res.Warning) Then Return (0, Res.Warning)
        If Res.ReplacedCount = 0 Then Return (0, $"当前实例已经是 LWJGL {TargetVersion.Trim()}")

        Dim BakPath = InstanceJsonPath & ".lwjgl_bak.json"
        If Not File.Exists(BakPath) Then
            File.Copy(InstanceJsonPath, BakPath, False)
        End If
        File.WriteAllText(InstanceJsonPath, Res.PatchedJson, Utf8NoBom)
        Return (Res.ReplacedCount, "")
    End Function

    ''' <summary>
    ''' 还原 .lwjgl_bak.json 备份文件。
    ''' </summary>
    Public Function RestoreLwjglBackup(InstanceJsonPath As String) As Boolean
        If String.IsNullOrWhiteSpace(InstanceJsonPath) Then Return False
        Dim BakPath = InstanceJsonPath & ".lwjgl_bak.json"
        If Not File.Exists(BakPath) Then Return False
        File.Copy(BakPath, InstanceJsonPath, True)
        Return True
    End Function

    Public Function HasLwjglBackup(InstanceJsonPath As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(InstanceJsonPath) AndAlso File.Exists(InstanceJsonPath & ".lwjgl_bak.json")
    End Function

End Module
