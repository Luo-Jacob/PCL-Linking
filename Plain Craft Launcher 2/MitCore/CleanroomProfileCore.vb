' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Standalone Cleanroom (1.12.2 modern Java 21+ runtime) metadata & profile helpers.

Imports System.Globalization
Imports Newtonsoft.Json.Linq

Public Module CleanroomProfileCore

    Public Const CleanroomRepoUrl As String = "https://repo.cleanroommc.com/releases/"

    Public NotInheritable Class CleanroomReleaseEntry
        Public Property VersionName As String = ""
        Public Property TagName As String = ""
        Public Property ReleaseTime As DateTime = DateTime.MinValue
        Public Property IsPrerelease As Boolean = False
        Public Property InstallerUrl As String = ""
        Public Property MmcZipUrl As String = ""
    End Class

    Public Function ParseCleanroomReleasesJson(JsonText As String) As List(Of CleanroomReleaseEntry)
        Dim Results As New List(Of CleanroomReleaseEntry)
        If String.IsNullOrWhiteSpace(JsonText) Then Return Results
        Dim Arr = JArray.Parse(JsonText)
        For Each Token In Arr.OfType(Of JObject)()
            Dim Tag = If(Token("tag_name")?.ToString(), "").Trim()
            If String.IsNullOrEmpty(Tag) Then Continue For
            Dim Ver = Tag.TrimStart("v"c, "V"c)
            Dim IsPre = If(Token("prerelease")?.ToObject(Of Boolean), False)
            Dim Published As DateTime = DateTime.MinValue
            Dim PubStr = Token("published_at")?.ToString()
            If Not String.IsNullOrEmpty(PubStr) Then
                DateTime.TryParse(PubStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal Or DateTimeStyles.AssumeUniversal, Published)
                If Published <> DateTime.MinValue Then Published = Published.ToLocalTime()
            End If
            Dim InstallerUrl As String = ""
            Dim MmcUrl As String = ""
            Dim Assets = TryCast(Token("assets"), JArray)
            If Assets IsNot Nothing Then
                For Each Asset In Assets.OfType(Of JObject)()
                    Dim Name = If(Asset("name")?.ToString(), "")
                    Dim DlUrl = If(Asset("browser_download_url")?.ToString(), "")
                    If String.IsNullOrWhiteSpace(DlUrl) Then Continue For
                    If Name.EndsWith("-installer.jar", StringComparison.OrdinalIgnoreCase) AndAlso String.IsNullOrEmpty(InstallerUrl) Then
                        InstallerUrl = DlUrl
                    ElseIf Name.EndsWith("-MMC.zip", StringComparison.OrdinalIgnoreCase) AndAlso String.IsNullOrEmpty(MmcUrl) Then
                        MmcUrl = DlUrl
                    End If
                Next
            End If
            If String.IsNullOrEmpty(InstallerUrl) AndAlso String.IsNullOrEmpty(MmcUrl) Then Continue For
            Results.Add(New CleanroomReleaseEntry With {
                .VersionName = Ver,
                .TagName = Tag,
                .ReleaseTime = Published,
                .IsPrerelease = IsPre,
                .InstallerUrl = InstallerUrl,
                .MmcZipUrl = MmcUrl
            })
        Next
        Return Results
    End Function

    Public Function NormalizeCleanroomVersionJson(VersionJson As JObject, CleanroomVersion As String) As JObject
        If VersionJson Is Nothing Then Throw New ArgumentNullException(NameOf(VersionJson))
        Dim Normalized = CType(VersionJson.DeepClone(), JObject)
        Normalized("id") = $"cleanroom-{CleanroomVersion}"
        If String.IsNullOrWhiteSpace(Normalized("inheritsFrom")?.ToString()) Then
            Normalized("inheritsFrom") = "1.12.2"
        End If
        Dim Libs = TryCast(Normalized("libraries"), JArray)
        If Libs IsNot Nothing Then
            For Each LibObj In Libs.OfType(Of JObject)()
                EnsureLibraryUrl(LibObj)
            Next
        End If
        Return Normalized
    End Function

    Public Function ConvertMultiMcPatchToMojangProfile(PatchJson As JObject, CleanroomVersion As String) As JObject
        If PatchJson Is Nothing Then Throw New ArgumentNullException(NameOf(PatchJson))
        Dim Profile As New JObject From {
            {"id", $"cleanroom-{CleanroomVersion}"},
            {"inheritsFrom", "1.12.2"}
        }
        Dim MainClass = PatchJson("mainClass")?.ToString()
        If Not String.IsNullOrWhiteSpace(MainClass) Then
            Profile("mainClass") = MainClass
        End If

        Dim Args As String = If(PatchJson("minecraftArguments")?.ToString(), "").Trim()
        Dim Tweakers = TryCast(PatchJson("+tweakers"), JArray)
        If Tweakers IsNot Nothing Then
            For Each T In Tweakers
                Dim TStr = If(T?.ToString(), "").Trim()
                If Not String.IsNullOrEmpty(TStr) AndAlso Not Args.Contains(TStr) Then
                    Args = (Args & $" --tweakClass {TStr}").Trim()
                End If
            Next
        End If
        If Not String.IsNullOrEmpty(Args) Then
            Profile("minecraftArguments") = Args
        End If

        Dim Libs As New JArray()
        Dim PatchLibs = TryCast(PatchJson("libraries"), JArray)
        If PatchLibs IsNot Nothing Then
            For Each RawLib In PatchLibs.OfType(Of JObject)()
                Dim CopyLib = CType(RawLib.DeepClone(), JObject)
                EnsureLibraryUrl(CopyLib)
                Libs.Add(CopyLib)
            Next
        End If
        Profile("libraries") = Libs
        Return Profile
    End Function

    Private Sub EnsureLibraryUrl(LibObj As JObject)
        Dim HasArtifactUrl = Not String.IsNullOrWhiteSpace(LibObj("downloads")?("artifact")?("url")?.ToString())
        Dim ExistingUrl = LibObj("url")?.ToString()
        If HasArtifactUrl OrElse Not String.IsNullOrWhiteSpace(ExistingUrl) Then Return
        Dim Name = If(LibObj("name")?.ToString(), "")
        If Name.StartsWith("com.cleanroommc:", StringComparison.OrdinalIgnoreCase) OrElse
           Name.StartsWith("zone.rong:", StringComparison.OrdinalIgnoreCase) Then
            LibObj("url") = CleanroomRepoUrl
        End If
    End Sub

End Module
