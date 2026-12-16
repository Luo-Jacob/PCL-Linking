' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Server list storage & SLP helper wrapper delegating TCP probing to SlpProbeEngine.

Imports System.Collections.Generic
Imports System.Linq
Imports System.Text.RegularExpressions
Imports Newtonsoft.Json

Public Module McServerPingCore

    Public Class ServerConfigEntry
        Public Property Name As String = ""
        Public Property Address As String = ""
    End Class

    Public Function ParseServerConfigList(RawJson As String) As List(Of ServerConfigEntry)
        Dim List As New List(Of ServerConfigEntry)
        If String.IsNullOrWhiteSpace(RawJson) Then Return List
        Try
            Dim Parsed = JsonConvert.DeserializeObject(Of List(Of ServerConfigEntry))(RawJson)
            If Parsed IsNot Nothing Then
                For Each Entry In Parsed
                    If Entry Is Nothing OrElse String.IsNullOrWhiteSpace(Entry.Address) Then Continue For
                    List.Add(New ServerConfigEntry With {
                        .Name = If(Entry.Name, "").Trim(),
                        .Address = Entry.Address.Trim()
                    })
                Next
            End If
        Catch
        End Try
        Return List
    End Function

    Public Function SerializeServerConfigList(Servers As IEnumerable(Of ServerConfigEntry)) As String
        If Servers Is Nothing Then Return "[]"
        Dim Clean = Servers.Where(Function(s) s IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(s.Address)).
            Select(Function(s) New ServerConfigEntry With {
                .Name = If(s.Name, "").Trim(),
                .Address = s.Address.Trim()
            }).ToList()
        Return JsonConvert.SerializeObject(Clean)
    End Function

    Public Function StripMinecraftColorCodes(RawText As String) As String
        If String.IsNullOrEmpty(RawText) Then Return ""
        Return Regex.Replace(RawText, "§[0-9a-fklmnorx]", "", RegexOptions.IgnoreCase).Trim()
    End Function

    Public Function ProbeServer(Address As String, Optional TimeoutMs As Integer = 3500) As SlpProbeEngine.ServerProbeResult
        Return SlpProbeEngine.ProbeMinecraftServer(Address, TimeoutMs)
    End Function

End Module
