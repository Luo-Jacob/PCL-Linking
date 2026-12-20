' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Third-party modpack source parsers & searchers for FTB, ATLauncher, and Technic.

Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Net.Http
Imports Newtonsoft.Json.Linq

Public Module ThirdPartyModpackCore

    Public Enum ThirdPartyPackPlatform
        FTB = 0
        ATLauncher = 1
        Technic = 2
    End Enum

    Public Class ThirdPartyPackSummary
        Public Property Platform As ThirdPartyPackPlatform
        Public Property Id As String = ""
        Public Property Name As String = ""
        Public Property Summary As String = ""
        Public Property Author As String = ""
        Public Property IconUrl As String = ""
        Public Property LatestVersionId As String = ""
        Public Property LatestVersionName As String = ""
        Public Property DownloadUrl As String = ""
        Public Property McVersion As String = ""
        Public Property LoaderHint As String = ""
    End Class

    Public Class ThirdPartyPackFileEntry
        Public Property RelativePath As String = ""
        Public Property DownloadUrl As String = ""
        Public Property Sha1 As String = ""
        Public Property Size As Long
    End Class

    Public Class ThirdPartyPackVersionManifest
        Public Property Platform As ThirdPartyPackPlatform
        Public Property PackName As String = ""
        Public Property VersionName As String = ""
        Public Property McVersion As String = ""
        Public Property LoaderType As String = ""
        Public Property LoaderVersion As String = ""
        Public Property DirectZipUrl As String = ""
        Public Property Files As New List(Of ThirdPartyPackFileEntry)
    End Class

    Private Function HttpGetJson(Url As String, Optional TimeoutMs As Integer = 15000) As String
        Using Client As New HttpClient()
            Client.Timeout = TimeSpan.FromMilliseconds(TimeoutMs)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Linking/1.2 (github.com/Luo-Jacob/PCLLK)")
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json")
            Dim Resp = Client.GetAsync(Url).GetAwaiter().GetResult()
            Dim Text = Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            If Not Resp.IsSuccessStatusCode Then
                Throw New Exception($"HTTP {CInt(Resp.StatusCode)}: {Url}")
            End If
            Return Text
        End Using
    End Function

    '================ FTB (api.modpacks.ch) ================

    Public Function ParseFtbSearchJson(JsonText As String) As List(Of Integer)
        Dim Ids As New List(Of Integer)
        If String.IsNullOrWhiteSpace(JsonText) Then Return Ids
        Dim Obj = JObject.Parse(JsonText)
        Dim Packs = TryCast(Obj("packs"), JArray)
        If Packs IsNot Nothing Then
            For Each Token In Packs
                Dim Val As Integer
                If Integer.TryParse(Token.ToString(), Val) Then Ids.Add(Val)
            Next
        End If
        Return Ids
    End Function

    Public Function ParseFtbPackDetailJson(JsonText As String) As ThirdPartyPackSummary
        Dim Obj = JObject.Parse(JsonText)
        Dim Name = If(Obj("name")?.ToString(), "").Trim()
        Dim Id = If(Obj("id")?.ToString(), "")
        Dim Synopsis = If(Obj("synopsis")?.ToString(), If(Obj("description")?.ToString(), ""))
        Dim Authors = TryCast(Obj("authors"), JArray)
        Dim Author = If(Authors IsNot Nothing AndAlso Authors.Any(), Authors(0)("name")?.ToString(), "FTB")
        Dim Art = TryCast(Obj("art"), JArray)
        Dim Icon = If(Art IsNot Nothing AndAlso Art.Any(), Art(0)("url")?.ToString(), "")
        Dim Versions = TryCast(Obj("versions"), JArray)
        Dim LatestVerObj = If(Versions IsNot Nothing AndAlso Versions.Any(), TryCast(Versions.LastOrDefault(), JObject), Nothing)
        Dim LatestId = If(LatestVerObj?("id")?.ToString(), "")
        Dim LatestName = If(LatestVerObj?("name")?.ToString(), LatestId)
        Dim McVer = ""
        Dim Specs = TryCast(LatestVerObj?("targets"), JArray)
        If Specs IsNot Nothing Then
            Dim GameT = Specs.OfType(Of JObject)().FirstOrDefault(Function(t) String.Equals(t("type")?.ToString(), "game", StringComparison.OrdinalIgnoreCase))
            McVer = If(GameT?("version")?.ToString(), "")
        End If
        Return New ThirdPartyPackSummary With {
            .Platform = ThirdPartyPackPlatform.FTB,
            .Id = Id,
            .Name = Name,
            .Summary = Synopsis,
            .Author = If(Author, "FTB"),
            .IconUrl = If(Icon, ""),
            .LatestVersionId = LatestId,
            .LatestVersionName = LatestName,
            .McVersion = McVer,
            .LoaderHint = "FTB"
        }
    End Function

    Public Function ParseFtbVersionManifestJson(JsonText As String, PackName As String) As ThirdPartyPackVersionManifest
        Dim Obj = JObject.Parse(JsonText)
        Dim Manifest As New ThirdPartyPackVersionManifest With {
            .Platform = ThirdPartyPackPlatform.FTB,
            .PackName = PackName,
            .VersionName = If(Obj("name")?.ToString(), Obj("id")?.ToString())
        }
        Dim Targets = TryCast(Obj("targets"), JArray)
        If Targets IsNot Nothing Then
            For Each T In Targets.OfType(Of JObject)()
                Dim TType = If(T("type")?.ToString(), "").ToLowerInvariant()
                Dim TName = If(T("name")?.ToString(), "").ToLowerInvariant()
                Dim TVer = If(T("version")?.ToString(), "")
                If TType = "game" AndAlso TName = "minecraft" Then
                    Manifest.McVersion = TVer
                ElseIf TType = "modloader" Then
                    Manifest.LoaderType = TName
                    Manifest.LoaderVersion = TVer
                End If
            Next
        End If
        Dim FilesArr = TryCast(Obj("files"), JArray)
        If FilesArr IsNot Nothing Then
            For Each F In FilesArr.OfType(Of JObject)()
                If If(F("serveronly")?.ToObject(Of Boolean), False) Then Continue For
                Dim PathPart = If(F("path")?.ToString(), "").TrimStart("/"c, "\"c)
                Dim NamePart = If(F("name")?.ToString(), "")
                Dim DlUrl = If(F("url")?.ToString(), "")
                If String.IsNullOrWhiteSpace(DlUrl) OrElse String.IsNullOrWhiteSpace(NamePart) Then Continue For
                Dim Rel = If(String.IsNullOrEmpty(PathPart), NamePart, PathPart.TrimEnd("/"c) & "/" & NamePart)
                Manifest.Files.Add(New ThirdPartyPackFileEntry With {
                    .RelativePath = Rel,
                    .DownloadUrl = DlUrl,
                    .Sha1 = If(F("sha1")?.ToString(), ""),
                    .Size = If(F("size")?.ToObject(Of Long), 0L)
                })
            Next
        End If
        Return Manifest
    End Function

    Public Function SearchFtb(Query As String, Optional Limit As Integer = 10) As List(Of ThirdPartyPackSummary)
        Dim Q = If(Query, "").Trim()
        Dim Url = If(String.IsNullOrEmpty(Q),
            $"https://api.modpacks.ch/public/modpack/popular/installs/{Limit}",
            $"https://api.modpacks.ch/public/modpack/search/{Limit}?term={Uri.EscapeDataString(Q)}")
        Dim SearchRaw = HttpGetJson(Url)
        Dim Ids = ParseFtbSearchJson(SearchRaw)
        Dim IdsToFetch = Ids.Take(Limit).ToList()
        Dim Bag As New Concurrent.ConcurrentBag(Of ThirdPartyPackSummary)
        Dim Opts As New Threading.Tasks.ParallelOptions With {.MaxDegreeOfParallelism = 4}
        Threading.Tasks.Parallel.ForEach(IdsToFetch, Opts,
            Sub(PackId)
                Try
                    Dim DetailRaw = HttpGetJson($"https://api.modpacks.ch/public/modpack/{PackId}")
                    Bag.Add(ParseFtbPackDetailJson(DetailRaw))
                Catch
                End Try
            End Sub)
        Return Bag.ToList()
    End Function

    Public Function FetchFtbVersionManifest(PackId As String, VersionId As String, PackName As String) As ThirdPartyPackVersionManifest
        Dim Raw = HttpGetJson($"https://api.modpacks.ch/public/modpack/{Uri.EscapeDataString(PackId)}/{Uri.EscapeDataString(VersionId)}")
        Return ParseFtbVersionManifestJson(Raw, PackName)
    End Function

    '================ ATLauncher ================

    Public Function ParseAtLauncherPacksJson(JsonText As String) As List(Of ThirdPartyPackSummary)
        Dim Results As New List(Of ThirdPartyPackSummary)
        If String.IsNullOrWhiteSpace(JsonText) Then Return Results
        Dim Arr = JArray.Parse(JsonText)
        For Each Obj In Arr.OfType(Of JObject)()
            If String.Equals(Obj("type")?.ToString(), "PRIVATE", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim Name = If(Obj("name")?.ToString(), "").Trim()
            If String.IsNullOrEmpty(Name) Then Continue For
            Dim SafeName = If(Obj("safeName")?.ToString(), Name.Replace(" ", ""))
            Dim Vers = TryCast(Obj("versions"), JArray)
            Dim LatestVerObj = TryCast(Vers?.FirstOrDefault(), JObject)
            Dim LatestVer = If(LatestVerObj?("version")?.ToString(), "")
            Dim McVer = If(LatestVerObj?("minecraft")?.ToString(), "")
            Results.Add(New ThirdPartyPackSummary With {
                .Platform = ThirdPartyPackPlatform.ATLauncher,
                .Id = SafeName,
                .Name = Name,
                .Summary = If(Obj("description")?.ToString(), ""),
                .Author = "ATLauncher",
                .LatestVersionId = LatestVer,
                .LatestVersionName = LatestVer,
                .McVersion = McVer,
                .LoaderHint = "ATLauncher"
            })
        Next
        Return Results
    End Function

    Public Function SearchAtLauncher(Query As String, Optional Limit As Integer = 20) As List(Of ThirdPartyPackSummary)
        Dim Raw = HttpGetJson("https://download.nodecdn.net/containers/atl/launcher/json/packsnew.json", 20000)
        Dim All = ParseAtLauncherPacksJson(Raw)
        Dim Q = If(Query, "").Trim()
        If String.IsNullOrEmpty(Q) Then Return All.Take(Limit).ToList()
        Return All.Where(Function(p) p.Name.IndexOf(Q, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                                     p.Summary.IndexOf(Q, StringComparison.OrdinalIgnoreCase) >= 0).Take(Limit).ToList()
    End Function

    Public Function FetchAtLauncherManifest(SafePackName As String, Version As String, PackDisplayName As String) As ThirdPartyPackVersionManifest
        Dim Raw = HttpGetJson($"https://download.nodecdn.net/containers/atl/packs/{Uri.EscapeDataString(SafePackName)}/versions/{Uri.EscapeDataString(Version)}/Configs.json")
        Dim Obj = JObject.Parse(Raw)
        Dim Manifest As New ThirdPartyPackVersionManifest With {
            .Platform = ThirdPartyPackPlatform.ATLauncher,
            .PackName = PackDisplayName,
            .VersionName = Version,
            .McVersion = If(Obj("minecraft")?.ToString(), "")
        }
        Dim LoaderObj = TryCast(Obj("loader"), JObject)
        If LoaderObj IsNot Nothing Then
            Manifest.LoaderType = If(LoaderObj("type")?.ToString(), "").ToLowerInvariant()
            Manifest.LoaderVersion = If(LoaderObj("version")?.ToString(), "")
        End If
        Dim Mods = TryCast(Obj("mods"), JArray)
        If Mods IsNot Nothing Then
            For Each M In Mods.OfType(Of JObject)()
                Dim MType = If(M("type")?.ToString(), "").ToLowerInvariant()
                Dim FileName = If(M("file")?.ToString(), "")
                Dim DlUrl = If(M("url")?.ToString(), "")
                If String.IsNullOrWhiteSpace(FileName) OrElse String.IsNullOrWhiteSpace(DlUrl) Then Continue For
                If Not DlUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then
                    DlUrl = "https://download.nodecdn.net/containers/atl/" & DlUrl.TrimStart("/"c)
                End If
                Dim SubDir = If(MType = "resourcepack", "resourcepacks", If(MType = "shaderpack", "shaderpacks", "mods"))
                Dim Sha1Raw = If(M("sha1")?.ToString(), "").Trim()
                Manifest.Files.Add(New ThirdPartyPackFileEntry With {
                    .RelativePath = SubDir & "/" & FileName,
                    .DownloadUrl = DlUrl,
                    .Sha1 = If(Sha1Raw.Length = 40, Sha1Raw, ""),
                    .Size = 0
                })
            Next
        End If
        Return Manifest
    End Function

    '================ Technic (api.technicpack.net) ================

    Public Function ParseTechnicSearchJson(JsonText As String) As List(Of ThirdPartyPackSummary)
        Dim Results As New List(Of ThirdPartyPackSummary)
        If String.IsNullOrWhiteSpace(JsonText) Then Return Results
        Dim Obj = JObject.Parse(JsonText)
        Dim Modpacks = TryCast(Obj("modpacks"), JArray)
        If Modpacks IsNot Nothing Then
            For Each Mp In Modpacks.OfType(Of JObject)()
                Results.Add(New ThirdPartyPackSummary With {
                    .Platform = ThirdPartyPackPlatform.Technic,
                    .Id = If(Mp("slug")?.ToString(), ""),
                    .Name = If(Mp("name")?.ToString(), ""),
                    .Summary = "Technic Solder / Zip 整合包",
                    .Author = "Technic",
                    .LoaderHint = "Technic"
                })
            Next
        End If
        Return Results
    End Function

    Public Function ParseTechnicPackDetailJson(JsonText As String) As ThirdPartyPackSummary
        Dim Obj = JObject.Parse(JsonText)
        Return New ThirdPartyPackSummary With {
            .Platform = ThirdPartyPackPlatform.Technic,
            .Id = If(Obj("name")?.ToString(), ""),
            .Name = If(Obj("displayName")?.ToString(), Obj("name")?.ToString()),
            .Summary = If(Obj("description")?.ToString(), ""),
            .Author = If(Obj("user")?.ToString(), "Technic"),
            .IconUrl = If(Obj("icon")?("url")?.ToString(), ""),
            .LatestVersionId = If(Obj("version")?.ToString(), "latest"),
            .LatestVersionName = If(Obj("version")?.ToString(), "latest"),
            .DownloadUrl = If(Obj("url")?.ToString(), ""),
            .McVersion = If(Obj("minecraft")?.ToString(), ""),
            .LoaderHint = "Technic"
        }
    End Function

    Public Function SearchTechnic(Query As String, Optional Limit As Integer = 12) As List(Of ThirdPartyPackSummary)
        Dim Q = If(Query, "").Trim()
        If String.IsNullOrEmpty(Q) Then Q = "tekkit"
        Dim Raw = HttpGetJson($"https://api.technicpack.net/search?q={Uri.EscapeDataString(Q)}&build=400")
        Dim List = ParseTechnicSearchJson(Raw)
        Dim Detailed As New List(Of ThirdPartyPackSummary)
        For Each Item In List.Take(Limit)
            Try
                Dim DetailRaw = HttpGetJson($"https://api.technicpack.net/modpack/{Uri.EscapeDataString(Item.Id)}?build=400")
                Detailed.Add(ParseTechnicPackDetailJson(DetailRaw))
            Catch
                Detailed.Add(Item)
            End Try
        Next
        Return Detailed
    End Function

End Module
