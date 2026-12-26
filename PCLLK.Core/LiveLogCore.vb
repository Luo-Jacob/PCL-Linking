' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Standalone log sanitization & mclo.gs upload helpers + log level classification.

Imports System.Collections.Generic
Imports System.Net.Http
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports Newtonsoft.Json.Linq

Public Module LiveLogCore

    Public Enum LiveLogLevel
        Info = 0
        Warn = 1
        [Error] = 2
        Raw = 3
    End Enum

    Public Function DetectLevel(Line As String) As LiveLogLevel
        If String.IsNullOrEmpty(Line) Then Return LiveLogLevel.Raw
        If Line.IndexOf("/ERROR]", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
           Line.IndexOf("/FATAL]", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
           Line.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
           Line.IndexOf("[STDERR]", StringComparison.OrdinalIgnoreCase) >= 0 Then
            Return LiveLogLevel.Error
        End If
        If Line.IndexOf("/WARN]", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
           Line.IndexOf("WARNING", StringComparison.OrdinalIgnoreCase) >= 0 Then
            Return LiveLogLevel.Warn
        End If
        If Line.IndexOf("/INFO]", StringComparison.OrdinalIgnoreCase) >= 0 Then
            Return LiveLogLevel.Info
        End If
        Return LiveLogLevel.Raw
    End Function

    ''' <summary>
    ''' Redacts sensitive tokens, session IDs, and local Windows user profile paths before uploading logs.
    ''' </summary>
    Public Function SanitizeLogText(RawText As String) As String
        If String.IsNullOrEmpty(RawText) Then Return ""
        Dim Result = RawText
        Result = Regex.Replace(Result, "(?i)(--accessToken(?:=|\s+)|""access_token""\s*:\s*""|""accessToken""\s*:\s*""|AccessToken[：:]\s*|Bearer\s+)([^\s""']+)", "$1[REDACTED]")
        Result = Regex.Replace(Result, "(?i)([A-Z]:\\Users\\)([^\\/:*?""<>|\r\n]+)", "$1<USER>")
        Return Result
    End Function

    Public Function EncodeFormUrlBody(Key As String, Value As String) As String
        Dim Sb As New System.Text.StringBuilder()
        Sb.Append(Uri.EscapeDataString(Key))
        Sb.Append("="c)
        Const ChunkSize As Integer = 16000
        Dim Offset As Integer = 0
        While Offset < Value.Length
            Dim TakeLen = Math.Min(ChunkSize, Value.Length - Offset)
            If TakeLen = ChunkSize AndAlso Offset + TakeLen < Value.Length AndAlso Char.IsHighSurrogate(Value(Offset + TakeLen - 1)) Then
                TakeLen -= 1
            End If
            Sb.Append(Uri.EscapeDataString(Value.Substring(Offset, TakeLen)))
            Offset += TakeLen
        End While
        Return Sb.ToString()
    End Function

    Public Function UploadToMcloGs(RawLogText As String, Optional TimeoutMs As Integer = 15000) As String
        Dim Sanitized = SanitizeLogText(RawLogText)
        If String.IsNullOrWhiteSpace(Sanitized) Then
            Throw New ArgumentException("日志内容为空，无法上传。", NameOf(RawLogText))
        End If
        Using Client As New HttpClient()
            Client.Timeout = TimeSpan.FromMilliseconds(Math.Max(3000, TimeoutMs))
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Linking/1.3 (github.com/Luo-Jacob/PCL-Linking)")
            Dim EncodedBody = EncodeFormUrlBody("content", Sanitized)
            Using Content As New System.Net.Http.StringContent(EncodedBody, System.Text.Encoding.UTF8, "application/x-www-form-urlencoded"),
                  Resp = Client.PostAsync("https://api.mclo.gs/1/log", Content).GetAwaiter().GetResult()
                Dim Body = Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                If Not Resp.IsSuccessStatusCode Then
                    Throw New Exception($"mclo.gs 返回错误状态 HTTP {CInt(Resp.StatusCode)}：{Body}")
                End If
                Dim Json = JObject.Parse(Body)
                Dim Success = If(Json("success")?.ToObject(Of Boolean), False)
                If Not Success Then
                    Dim ErrMsg = If(Json("error")?.ToString(), "未知错误")
                    Throw New Exception($"mclo.gs 上传被拒绝：{ErrMsg}")
                End If
                Dim Url = Json("url")?.ToString()
                If String.IsNullOrWhiteSpace(Url) Then Throw New Exception("mclo.gs 返回结果缺少 url 字段。")
                Return Url
            End Using
        End Using
    End Function

End Module
