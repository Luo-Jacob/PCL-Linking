' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Zero-dependency Discord Rich Presence over Windows Named Pipe (\\.\pipe\discord-ipc-0..9).

Imports System.Diagnostics
Imports System.IO
Imports System.IO.Pipes
Imports System.Text
Imports System.Threading.Tasks
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module DiscordRpcCore

    Private Const DefaultClientId As String = "1158367764790878228"
    Private ReadOnly SyncLockObj As New Object()
    Private PipeClient As NamedPipeClientStream = Nothing
    Private IsHandshaken As Boolean = False

    Private Const OpHandshake As Integer = 0
    Private Const OpFrame As Integer = 1
    Private Const OpClose As Integer = 2

    ''' <summary>
    ''' 上报 Minecraft 游玩状态到本机 Discord 客户端（无 Discord 运行或发生任何 IO 异常时静默忽略，绝不阻塞主流程）。
    ''' </summary>
    Public Sub UpdatePlayingActivityAsync(InstanceName As String, McVersion As String, LoaderSummary As String)
        Task.Run(
            Sub()
                UpdatePlayingActivity(InstanceName, McVersion, LoaderSummary)
            End Sub)
    End Sub

    Public Sub UpdatePlayingActivity(InstanceName As String, McVersion As String, LoaderSummary As String)
        SyncLock SyncLockObj
            Try
                If Not EnsureConnectedLocked() Then Return
                Dim SafeName = If(String.IsNullOrWhiteSpace(InstanceName), "Minecraft 实例", InstanceName.Trim())
                Dim SafeVer = If(String.IsNullOrWhiteSpace(McVersion), "", McVersion.Trim())
                Dim DetailsText = If(String.IsNullOrEmpty(SafeVer), $"正在游玩 {SafeName}", $"正在游玩 Minecraft {SafeVer}")
                Dim StateText = If(String.IsNullOrWhiteSpace(LoaderSummary), $"实例：{SafeName} | PCL Linking", $"实例：{SafeName} ({LoaderSummary})")
                Dim Payload As New JObject From {
                    {"cmd", "SET_ACTIVITY"},
                    {"nonce", Guid.NewGuid().ToString()},
                    {"args", New JObject From {
                        {"pid", Process.GetCurrentProcess().Id},
                        {"activity", New JObject From {
                            {"details", TruncateForDiscord(DetailsText, 120)},
                            {"state", TruncateForDiscord(StateText, 120)},
                            {"timestamps", New JObject From {
                                {"start", DateTimeOffset.UtcNow.ToUnixTimeSeconds()}
                            }},
                            {"assets", New JObject From {
                                {"large_image", "minecraft"},
                                {"large_text", "PCL Linking 启动器"}
                            }}
                        }}
                    }}
                }
                WriteFrameLocked(OpFrame, Payload.ToString(Formatting.None))
            Catch
                CloseLocked()
            End Try
        End SyncLock
    End Sub

    ''' <summary>
    ''' 清空并断开 Discord Rich Presence 状态。
    ''' </summary>
    Public Sub ClearActivityAsync()
        Task.Run(
            Sub()
                ClearActivity()
            End Sub)
    End Sub

    Public Sub ClearActivity()
        SyncLock SyncLockObj
            Try
                If PipeClient IsNot Nothing AndAlso PipeClient.IsConnected AndAlso IsHandshaken Then
                    Dim Payload As New JObject From {
                        {"cmd", "SET_ACTIVITY"},
                        {"nonce", Guid.NewGuid().ToString()},
                        {"args", New JObject From {
                            {"pid", Process.GetCurrentProcess().Id}
                        }}
                    }
                    WriteFrameLocked(OpFrame, Payload.ToString(Formatting.None))
                End If
            Catch
            Finally
                CloseLocked()
            End Try
        End SyncLock
    End Sub

    Private Function EnsureConnectedLocked() As Boolean
        If PipeClient IsNot Nothing AndAlso PipeClient.IsConnected AndAlso IsHandshaken Then
            Return True
        End If
        CloseLocked()
        For PipeIndex = 0 To 9
            Dim PipeName = $"discord-ipc-{PipeIndex}"
            Dim Candidate As NamedPipeClientStream = Nothing
            Try
                Candidate = New NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.None)
                Candidate.Connect(120)
                Try
                    Candidate.ReadTimeout = 500
                Catch
                End Try
                PipeClient = Candidate
                Candidate = Nothing
                Dim Handshake = New JObject From {
                    {"v", 1},
                    {"client_id", DefaultClientId}
                }
                WriteFrameLocked(OpHandshake, Handshake.ToString(Formatting.None))
                TryReadFrameLocked()
                IsHandshaken = True
                Return True
            Catch
                If Candidate IsNot Nothing Then
                    Try
                        Candidate.Dispose()
                    Catch
                    End Try
                End If
                CloseLocked()
            End Try
        Next
        Return False
    End Function

    Private Sub WriteFrameLocked(Opcode As Integer, JsonBody As String)
        If PipeClient Is Nothing OrElse Not PipeClient.IsConnected Then Throw New IOException("Discord IPC pipe is not connected.")
        Dim BodyBytes = Encoding.UTF8.GetBytes(JsonBody)
        Dim Header(7) As Byte
        Buffer.BlockCopy(BitConverter.GetBytes(Opcode), 0, Header, 0, 4)
        Buffer.BlockCopy(BitConverter.GetBytes(BodyBytes.Length), 0, Header, 4, 4)
        PipeClient.Write(Header, 0, 8)
        PipeClient.Write(BodyBytes, 0, BodyBytes.Length)
        PipeClient.Flush()
    End Sub

    Private Sub TryReadFrameLocked()
        If PipeClient Is Nothing OrElse Not PipeClient.IsConnected Then Return
        Dim Header(7) As Byte
        Dim Read = PipeClient.Read(Header, 0, 8)
        If Read < 8 Then Return
        Dim Len = BitConverter.ToInt32(Header, 4)
        If Len <= 0 OrElse Len > 65536 Then Return
        Dim Buf(Len - 1) As Byte
        Dim Total = 0
        While Total < Len
            Dim Chunk = PipeClient.Read(Buf, Total, Len - Total)
            If Chunk <= 0 Then Exit While
            Total += Chunk
        End While
    End Sub

    Private Sub CloseLocked()
        IsHandshaken = False
        If PipeClient IsNot Nothing Then
            Try
                PipeClient.Dispose()
            Catch
            End Try
            PipeClient = Nothing
        End If
    End Sub

    Private Function TruncateForDiscord(Text As String, MaxLen As Integer) As String
        If String.IsNullOrEmpty(Text) Then Return ""
        If Text.Length <= MaxLen Then Return Text
        Return Text.Substring(0, MaxLen - 1) & "…"
    End Function

End Module
