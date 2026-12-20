' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Standalone Scaffolding-MC (Terracotta / 陶瓦) multiplayer protocol core:
' - U/NNNN-NNNN-SSSS-SSSS room code generation, normalization, base-34 & mod-7 validation
' - EasyTier network name/secret derivation and scaffolding-mc-server-<port> hostname parsing
' - Binary TCP packet framing and lightweight host/guest client implementation (no PCL UI deps)

Imports System.Collections.Concurrent
Imports System.IO
Imports System.Net
Imports System.Net.Sockets
Imports System.Numerics
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module ScaffoldingProtocolCore

    Public Const TerracottaHostIp As String = "10.144.144.1"
    Public Const TerracottaPublicPeer As String = "tcp://us01.225284.xyz:11010"
    Public ReadOnly TerracottaPublicPeers As String() = {
        "tcp://us01.225284.xyz:11010",
        "tcp://et-hk.clickor.click:11010"
    }
    Public Const ScaffoldingHostnamePrefix As String = "scaffolding-mc-server-"
    Public Const RoomAlphabet As String = "0123456789ABCDEFGHJKLMNPQRSTUVWXYZ"
    Private Const MaxFrameBodyBytes As Integer = 1 * 1024 * 1024

    Private ReadOnly SupportedProtocolNames As String() = {
        "c:ping",
        "c:protocols",
        "c:server_port",
        "c:player_ping",
        "c:player_profiles_list"
    }

    Public NotInheritable Class ScaffoldingPlayerProfile
        <JsonProperty("name")>
        Public Property Name As String = ""
        <JsonProperty("machine_id")>
        Public Property MachineId As String = ""
        <JsonProperty("vendor")>
        Public Property Vendor As String = ""
        <JsonProperty("kind")>
        Public Property Kind As String = "GUEST"
        <JsonProperty("easytier_id", NullValueHandling:=NullValueHandling.Ignore)>
        Public Property EasyTierId As String = Nothing
        <JsonIgnore>
        Public Property LastSeenUtc As DateTime = DateTime.UtcNow
    End Class

    Public Structure ScaffoldingRequestFrame
        Public RequestType As String
        Public Body As Byte()
    End Structure

    Public Structure ScaffoldingResponseFrame
        Public Status As Byte
        Public Body As Byte()
    End Structure

    Public Function IsTerracottaCode(Code As String) As Boolean
        Dim Trimmed = NormalizeWrapper(Code)
        Return Trimmed.StartsWith("U/", StringComparison.OrdinalIgnoreCase)
    End Function

    Public Function NormalizeRoomCode(Code As String) As String
        Dim Trimmed = NormalizeWrapper(Code)
        If String.IsNullOrEmpty(Trimmed) Then Return ""
        Return Trimmed.ToUpperInvariant()
    End Function

    Private Function NormalizeWrapper(Raw As String) As String
        If String.IsNullOrWhiteSpace(Raw) Then Return ""
        Dim S = Raw.Trim()
        If S.StartsWith("【", StringComparison.Ordinal) AndAlso S.EndsWith("】", StringComparison.Ordinal) AndAlso S.Length >= 2 Then
            S = S.Substring(1, S.Length - 2).Trim()
        ElseIf S.StartsWith("[", StringComparison.Ordinal) AndAlso S.EndsWith("]", StringComparison.Ordinal) AndAlso S.Length >= 2 Then
            S = S.Substring(1, S.Length - 2).Trim()
        End If
        Return S
    End Function

    ''' <summary>
    ''' Validates a Scaffolding-MC / Terracotta room code (U/NNNN-NNNN-SSSS-SSSS).
    ''' Returns Nothing when valid, or a localized error message when invalid.
    ''' </summary>
    Public Function ValidateRoomCode(Code As String) As String
        If String.IsNullOrWhiteSpace(Code) Then Return "陶瓦邀请码为空！"
        Dim Norm = NormalizeRoomCode(Code)
        If Not Norm.StartsWith("U/", StringComparison.Ordinal) Then
            Return "陶瓦邀请码必须以 U/ 开头！"
        End If
        Dim Body = Norm.Substring(2)
        Dim Groups = Body.Split("-"c)
        If Groups.Length <> 4 OrElse Groups.Any(Function(g) g.Length <> 4) Then
            Return "陶瓦邀请码格式应为 U/XXXX-XXXX-XXXX-XXXX！"
        End If
        Dim Compact = String.Concat(Groups)
        Dim Value As BigInteger = BigInteger.Zero
        Dim Factor As BigInteger = BigInteger.One
        For Each Ch In Compact
            Dim Idx = RoomAlphabet.IndexOf(Ch)
            If Idx < 0 Then
                Return $"陶瓦邀请码包含无效字符「{Ch}」（不能包含字母 I 或 O）！"
            End If
            Value += Idx * Factor
            Factor *= 34
        Next
        If Value Mod 7 <> BigInteger.Zero Then
            Return "陶瓦邀请码校验失败，请核对是否漏字或错字！"
        End If
        Return Nothing
    End Function

    ''' <summary>
    ''' Generates a cryptographically random, mod-7 valid Terracotta room code (U/NNNN-NNNN-SSSS-SSSS).
    ''' </summary>
    Public Function GenerateRoomCode() As String
        Dim Indices(15) As Integer
        Using Rng = RandomNumberGenerator.Create()
            Dim Raw(31) As Byte
            Rng.GetBytes(Raw)
            For I = 0 To 15
                Dim U16 = BitConverter.ToUInt16(Raw, I * 2)
                Indices(I) = CInt(U16 Mod 34US)
            Next
        End Using

        ' Adjust first little-endian base-34 digit so the 16-char integer is divisible by 7.
        Dim Value As BigInteger = BigInteger.Zero
        Dim Factor As BigInteger = BigInteger.One
        For I = 0 To 15
            Value += Indices(I) * Factor
            Factor *= 34
        Next
        Dim RemMod7 = CInt(Value Mod 7)
        If RemMod7 <> 0 Then
            If Indices(0) >= RemMod7 Then
                Indices(0) -= RemMod7
            Else
                Indices(0) += 7 - RemMod7
            End If
        End If

        Dim Sb As New StringBuilder(22)
        Sb.Append("U/")
        For I = 0 To 15
            If I > 0 AndAlso I Mod 4 = 0 Then Sb.Append("-"c)
            Sb.Append(RoomAlphabet(Indices(I)))
        Next
        Return Sb.ToString()
    End Function

    Public Function GetEasyTierNetworkName(Code As String) As String
        Dim Norm = NormalizeRoomCode(Code)
        Dim Err = ValidateRoomCode(Norm)
        If Err IsNot Nothing Then Throw New ArgumentException(Err, NameOf(Code))
        Dim Groups = Norm.Substring(2).Split("-"c)
        Return "scaffolding-mc-" & Groups(0) & "-" & Groups(1)
    End Function

    Public Function GetEasyTierNetworkSecret(Code As String) As String
        Dim Norm = NormalizeRoomCode(Code)
        Dim Err = ValidateRoomCode(Norm)
        If Err IsNot Nothing Then Throw New ArgumentException(Err, NameOf(Code))
        Dim Groups = Norm.Substring(2).Split("-"c)
        Return Groups(2) & "-" & Groups(3)
    End Function

    Public Function TryExtractTerracottaCode(RawText As String, ByRef OutCode As String) As Boolean
        OutCode = ""
        If String.IsNullOrWhiteSpace(RawText) Then Return False
        Dim Matches = Regex.Matches(RawText, "(?<![A-Za-z0-9])(U/[0-9A-Za-z]{4}-[0-9A-Za-z]{4}-[0-9A-Za-z]{4}-[0-9A-Za-z]{4})(?![A-Za-z0-9])", RegexOptions.IgnoreCase)
        For Each M As Match In Matches
            Dim Candidate = NormalizeRoomCode(M.Groups(1).Value)
            If ValidateRoomCode(Candidate) Is Nothing Then
                OutCode = Candidate
                Return True
            End If
        Next
        Return False
    End Function

    Public Function TryParseScaffoldingHostPort(Hostname As String, ByRef OutPort As Integer) As Boolean
        OutPort = 0
        If String.IsNullOrWhiteSpace(Hostname) Then Return False
        Dim Trimmed = Hostname.Trim()
        If Not Trimmed.StartsWith(ScaffoldingHostnamePrefix, StringComparison.OrdinalIgnoreCase) Then Return False
        Dim PortStr = Trimmed.Substring(ScaffoldingHostnamePrefix.Length)
        Dim Parsed As Integer
        If Integer.TryParse(PortStr, Parsed) AndAlso Parsed >= 1 AndAlso Parsed <= 65535 Then
            OutPort = Parsed
            Return True
        End If
        Return False
    End Function

    Public Function StripCidrSuffix(IpOrCidr As String) As String
        If String.IsNullOrWhiteSpace(IpOrCidr) Then Return ""
        Dim S = IpOrCidr.Trim()
        Dim Slash = S.IndexOf("/"c)
        If Slash >= 0 Then S = S.Substring(0, Slash)
        Return S
    End Function

    Public Function EncodeRequest(ReqType As String, Optional Body As Byte() = Nothing) As Byte()
        If String.IsNullOrEmpty(ReqType) Then Throw New ArgumentException("Request type cannot be empty.", NameOf(ReqType))
        Dim TypeBytes = Encoding.ASCII.GetBytes(ReqType)
        If TypeBytes.Length > 255 Then Throw New ArgumentException("Request type length exceeds 255 bytes.", NameOf(ReqType))
        Dim Payload = If(Body, Array.Empty(Of Byte)())
        Dim Result(1 + TypeBytes.Length + 4 + Payload.Length - 1) As Byte
        Result(0) = CByte(TypeBytes.Length)
        Buffer.BlockCopy(TypeBytes, 0, Result, 1, TypeBytes.Length)
        WriteUInt32BigEndian(Result, 1 + TypeBytes.Length, CUInt(Payload.Length))
        If Payload.Length > 0 Then
            Buffer.BlockCopy(Payload, 0, Result, 1 + TypeBytes.Length + 4, Payload.Length)
        End If
        Return Result
    End Function

    Public Function EncodeResponse(Status As Byte, Optional Body As Byte() = Nothing) As Byte()
        Dim Payload = If(Body, Array.Empty(Of Byte)())
        Dim Result(1 + 4 + Payload.Length - 1) As Byte
        Result(0) = Status
        WriteUInt32BigEndian(Result, 1, CUInt(Payload.Length))
        If Payload.Length > 0 Then
            Buffer.BlockCopy(Payload, 0, Result, 5, Payload.Length)
        End If
        Return Result
    End Function

    Public Function ReadRequest(Stream As Stream) As ScaffoldingRequestFrame?
        Dim TypeLenByte = Stream.ReadByte()
        If TypeLenByte < 0 Then Return Nothing
        Dim TypeLen = TypeLenByte
        If TypeLen = 0 Then Throw New InvalidDataException("Scaffolding request type length cannot be zero.")
        Dim TypeBytes = ReadExact(Stream, TypeLen)
        Dim LenBytes = ReadExact(Stream, 4)
        Dim BodyLen = ReadUInt32BigEndian(LenBytes, 0)
        If BodyLen > MaxFrameBodyBytes Then Throw New InvalidDataException($"Scaffolding request body too large: {BodyLen}")
        Dim Body = If(BodyLen > 0, ReadExact(Stream, CInt(BodyLen)), Array.Empty(Of Byte)())
        Return New ScaffoldingRequestFrame With {
            .RequestType = Encoding.ASCII.GetString(TypeBytes),
            .Body = Body
        }
    End Function

    Public Function ReadResponse(Stream As Stream) As ScaffoldingResponseFrame
        Dim StatusByte = Stream.ReadByte()
        If StatusByte < 0 Then Throw New EndOfStreamException("Unexpected EOF while reading Scaffolding response status.")
        Dim LenBytes = ReadExact(Stream, 4)
        Dim BodyLen = ReadUInt32BigEndian(LenBytes, 0)
        If BodyLen > MaxFrameBodyBytes Then Throw New InvalidDataException($"Scaffolding response body too large: {BodyLen}")
        Dim Body = If(BodyLen > 0, ReadExact(Stream, CInt(BodyLen)), Array.Empty(Of Byte)())
        Return New ScaffoldingResponseFrame With {
            .Status = CByte(StatusByte),
            .Body = Body
        }
    End Function

    Private Function ReadExact(Stream As Stream, Length As Integer) As Byte()
        Dim Buffer(Length - 1) As Byte
        Dim Offset = 0
        While Offset < Length
            Dim ReadCount = Stream.Read(Buffer, Offset, Length - Offset)
            If ReadCount <= 0 Then Throw New EndOfStreamException("Unexpected EOF while reading Scaffolding frame.")
            Offset += ReadCount
        End While
        Return Buffer
    End Function

    Private Sub WriteUInt32BigEndian(Dest As Byte(), Offset As Integer, Value As UInteger)
        Dest(Offset) = CByte((Value >> 24) And &HFFUI)
        Dest(Offset + 1) = CByte((Value >> 16) And &HFFUI)
        Dest(Offset + 2) = CByte((Value >> 8) And &HFFUI)
        Dest(Offset + 3) = CByte(Value And &HFFUI)
    End Sub

    Private Function ReadUInt32BigEndian(Src As Byte(), Offset As Integer) As UInteger
        Return (CUInt(Src(Offset)) << 24) Or
               (CUInt(Src(Offset + 1)) << 16) Or
               (CUInt(Src(Offset + 2)) << 8) Or
               CUInt(Src(Offset + 3))
    End Function

    Public NotInheritable Class ScaffoldingHostServer
        Implements IDisposable

        Private ReadOnly _Listener As TcpListener
        Private ReadOnly _Players As New ConcurrentDictionary(Of String, ScaffoldingPlayerProfile)(StringComparer.OrdinalIgnoreCase)
        Private ReadOnly _Cts As New CancellationTokenSource()
        Private ReadOnly _ListenPort As Integer
        Private _Started As Boolean = False
        Private _AcceptThread As Thread
        Private _Disposed As Integer

        Public Property Port As Integer
        Public Property MinecraftPort As Integer
        Public Property HostPlayerName As String
        Public Property HostMachineId As String
        Public Property HostVendor As String = "PCL Linking"
        Public Property OnPlayerListChanged As Action(Of List(Of ScaffoldingPlayerProfile))

        Public Sub New(Optional ListenPort As Integer = 0, Optional MinecraftPort As Integer = 0, Optional HostPlayerName As String = "Host", Optional HostMachineId As String = "")
            Me._ListenPort = ListenPort
            Me.MinecraftPort = MinecraftPort
            Me.HostPlayerName = If(String.IsNullOrWhiteSpace(HostPlayerName), "Host", HostPlayerName.Trim())
            Me.HostMachineId = If(String.IsNullOrWhiteSpace(HostMachineId), Environment.MachineName, HostMachineId.Trim())
            _Listener = New TcpListener(IPAddress.Loopback, ListenPort)
            Port = ListenPort
        End Sub

        Public Sub Start()
            If Thread.VolatileRead(_Disposed) <> 0 Then Return
            If _AcceptThread IsNot Nothing Then Return
            If Not _Started Then
                _Listener.Start()
                Port = CType(_Listener.LocalEndpoint, IPEndPoint).Port
                _Started = True
            End If
            _AcceptThread = New Thread(AddressOf AcceptLoop) With {
                .IsBackground = True,
                .Name = "ScaffoldingHostAccept"
            }
            _AcceptThread.Start()
        End Sub

        Public Function GetPlayersSnapshot() As List(Of ScaffoldingPlayerProfile)
            Dim NowUtc = DateTime.UtcNow
            For Each Key In _Players.Keys.ToList()
                Dim Existing As ScaffoldingPlayerProfile = Nothing
                If _Players.TryGetValue(Key, Existing) AndAlso (NowUtc - Existing.LastSeenUtc).TotalSeconds > 20 Then
                    _Players.TryRemove(Key, Existing)
                End If
            Next
            Dim List As New List(Of ScaffoldingPlayerProfile) From {
                New ScaffoldingPlayerProfile With {
                    .Name = HostPlayerName,
                    .MachineId = HostMachineId,
                    .Vendor = HostVendor,
                    .Kind = "HOST"
                }
            }
            For Each Guest In _Players.Values
                List.Add(New ScaffoldingPlayerProfile With {
                    .Name = Guest.Name,
                    .MachineId = Guest.MachineId,
                    .Vendor = Guest.Vendor,
                    .Kind = "GUEST",
                    .EasyTierId = Guest.EasyTierId
                })
            Next
            Return List
        End Function

        Private Sub AcceptLoop()
            While Thread.VolatileRead(_Disposed) = 0
                Try
                    If _Cts.IsCancellationRequested Then Exit While
                    Dim Client = _Listener.AcceptTcpClient()
                    Dim Worker As New Thread(Sub() HandleClient(Client)) With {
                        .IsBackground = True,
                        .Name = "ScaffoldingHostClient"
                    }
                    Worker.Start()
                Catch ex As SocketException
                    If Thread.VolatileRead(_Disposed) <> 0 Then Exit While
                Catch ex As ObjectDisposedException
                    Exit While
                Catch
                    If Thread.VolatileRead(_Disposed) <> 0 Then Exit While
                End Try
            End While
        End Sub

        Private Sub HandleClient(Client As TcpClient)
            Try
                Using Client
                    Client.ReceiveTimeout = 15000
                    Client.SendTimeout = 10000
                    Using Stream = Client.GetStream()
                        While Thread.VolatileRead(_Disposed) = 0
                            Dim Req = ReadRequest(Stream)
                            If Not Req.HasValue Then Exit While
                            Dim Resp = ProcessRequest(Req.Value)
                            Dim Bytes = EncodeResponse(Resp.Status, Resp.Body)
                            Stream.Write(Bytes, 0, Bytes.Length)
                            Stream.Flush()
                        End While
                    End Using
                End Using
            Catch
            End Try
        End Sub

        Private Function ProcessRequest(Req As ScaffoldingRequestFrame) As ScaffoldingResponseFrame
            Select Case Req.RequestType
                Case "c:ping"
                    Return New ScaffoldingResponseFrame With {.Status = 0, .Body = If(Req.Body, Array.Empty(Of Byte)())}
                Case "c:protocols"
                    Dim Text = String.Join(vbNullChar, SupportedProtocolNames)
                    Return New ScaffoldingResponseFrame With {.Status = 0, .Body = Encoding.ASCII.GetBytes(Text)}
                Case "c:server_port"
                    If MinecraftPort > 0 AndAlso MinecraftPort <= 65535 Then
                        Dim PortVal = CUShort(MinecraftPort)
                        Dim Body(1) As Byte
                        Body(0) = CByte((PortVal >> 8) And &HFF)
                        Body(1) = CByte(PortVal And &HFF)
                        Return New ScaffoldingResponseFrame With {.Status = 0, .Body = Body}
                    End If
                    Return New ScaffoldingResponseFrame With {.Status = 32, .Body = Array.Empty(Of Byte)()}
                Case "c:player_ping"
                    Try
                        Dim JsonText = Encoding.UTF8.GetString(If(Req.Body, Array.Empty(Of Byte)()))
                        Dim Obj = JObject.Parse(JsonText)
                        Dim Name = If(Obj("name")?.ToString(), "").Trim()
                        Dim MachineId = If(Obj("machine_id")?.ToString(), "").Trim()
                        Dim Vendor = If(Obj("vendor")?.ToString(), "").Trim()
                        Dim EasyTierId = Obj("easytier_id")?.ToString()
                        Dim Key = If(Not String.IsNullOrEmpty(MachineId), MachineId, Name)
                        If Not String.IsNullOrEmpty(Key) AndAlso (_Players.Count < 128 OrElse _Players.ContainsKey(Key)) Then
                            If Name.Length > 48 Then Name = Name.Substring(0, 48)
                            _Players(Key) = New ScaffoldingPlayerProfile With {
                                .Name = If(Name = "", "Guest", Name),
                                .MachineId = MachineId,
                                .Vendor = Vendor,
                                .Kind = "GUEST",
                                .EasyTierId = EasyTierId,
                                .LastSeenUtc = DateTime.UtcNow
                            }
                            Dim Callback = OnPlayerListChanged
                            If Callback IsNot Nothing Then Callback(GetPlayersSnapshot())
                        End If
                        Return New ScaffoldingResponseFrame With {.Status = 0, .Body = Array.Empty(Of Byte)()}
                    Catch ex As Exception
                        Return New ScaffoldingResponseFrame With {.Status = 255, .Body = Encoding.UTF8.GetBytes("Invalid player_ping payload: " & ex.Message)}
                    End Try
                Case "c:player_profiles_list"
                    Dim SafeList = GetPlayersSnapshot().Select(Function(p) New With {
                        .Name = p.Name,
                        .Kind = p.Kind,
                        .LastSeenUtc = p.LastSeenUtc
                    }).ToList()
                    Dim Json = JsonConvert.SerializeObject(SafeList)
                    Return New ScaffoldingResponseFrame With {.Status = 0, .Body = Encoding.UTF8.GetBytes(Json)}
                Case Else
                    Return New ScaffoldingResponseFrame With {.Status = 255, .Body = Encoding.UTF8.GetBytes("Unsupported protocol: " & Req.RequestType)}
            End Select
        End Function

        Public Sub Dispose() Implements IDisposable.Dispose
            If Interlocked.Exchange(_Disposed, 1) <> 0 Then Return
            Try
                _Cts.Cancel()
            Catch
            End Try
            Try
                _Listener.Stop()
            Catch
            End Try
            Try
                _Cts.Dispose()
            Catch
            End Try
        End Sub
    End Class

    Public NotInheritable Class ScaffoldingGuestClient
        Implements IDisposable

        Private _HeartbeatCts As CancellationTokenSource
        Private _HeartbeatThread As Thread
        Private _Disposed As Integer

        Public Shared Function SendSingleRequest(Host As String, Port As Integer, ReqType As String, Optional Body As Byte() = Nothing, Optional TimeoutMs As Integer = 4000) As ScaffoldingResponseFrame
            Using Client As New TcpClient()
                Dim Ar = Client.BeginConnect(Host, Port, Nothing, Nothing)
                Using Wh = Ar.AsyncWaitHandle
                    If Not Wh.WaitOne(TimeoutMs, False) Then
                        Throw New TimeoutException($"连接 Scaffolding 服务 {Host}:{Port} 超时")
                    End If
                End Using
                Client.EndConnect(Ar)
                Client.ReceiveTimeout = TimeoutMs
                Client.SendTimeout = TimeoutMs
                Using Stream = Client.GetStream()
                    Dim Packet = EncodeRequest(ReqType, Body)
                    Stream.Write(Packet, 0, Packet.Length)
                    Stream.Flush()
                    Return ReadResponse(Stream)
                End Using
            End Using
        End Function

        Public Shared Function Ping(Host As String, Port As Integer, Optional TimeoutMs As Integer = 3000) As Boolean
            Dim Probe = Encoding.UTF8.GetBytes("ping")
            Dim Resp = SendSingleRequest(Host, Port, "c:ping", Probe, TimeoutMs)
            Return Resp.Status = 0 AndAlso Resp.Body IsNot Nothing AndAlso Resp.Body.SequenceEqual(Probe)
        End Function

        Public Shared Function QueryProtocols(Host As String, Port As Integer, Optional TimeoutMs As Integer = 3000) As String()
            Dim Resp = SendSingleRequest(Host, Port, "c:protocols", Nothing, TimeoutMs)
            If Resp.Status <> 0 Then Throw New Exception($"c:protocols failed with status {Resp.Status}")
            Dim Text = Encoding.ASCII.GetString(If(Resp.Body, Array.Empty(Of Byte)()))
            Return Text.Split(New Char() {ChrW(0)}, StringSplitOptions.RemoveEmptyEntries)
        End Function

        ''' <summary>
        ''' Queries the remote Minecraft LAN/server port. Returns 0 when host status is 32 (server not started yet).
        ''' </summary>
        Public Shared Function QueryServerPort(Host As String, Port As Integer, Optional TimeoutMs As Integer = 4000) As Integer
            Dim Resp = SendSingleRequest(Host, Port, "c:server_port", Nothing, TimeoutMs)
            If Resp.Status = 32 Then Return 0
            If Resp.Status <> 0 Then
                Dim ErrMsg = If(Resp.Body IsNot Nothing AndAlso Resp.Body.Length > 0, Encoding.UTF8.GetString(Resp.Body), $"status={Resp.Status}")
                Throw New Exception($"c:server_port 返回错误：{ErrMsg}")
            End If
            If Resp.Body Is Nothing OrElse Resp.Body.Length < 2 Then
                Throw New InvalidDataException("c:server_port 响应长度不足 2 字节")
            End If
            Return (CInt(Resp.Body(0)) << 8) Or CInt(Resp.Body(1))
        End Function

        Public Shared Sub SendPlayerPing(Host As String, Port As Integer, PlayerName As String, MachineId As String, Vendor As String, Optional EasyTierId As String = Nothing, Optional TimeoutMs As Integer = 4000)
            Dim PayloadObj As New JObject From {
                {"name", If(PlayerName, "Player")},
                {"machine_id", If(MachineId, Environment.MachineName)},
                {"vendor", If(Vendor, "PCL Linking")}
            }
            If Not String.IsNullOrWhiteSpace(EasyTierId) Then PayloadObj("easytier_id") = EasyTierId
            Dim Body = Encoding.UTF8.GetBytes(PayloadObj.ToString(Formatting.None))
            Dim Resp = SendSingleRequest(Host, Port, "c:player_ping", Body, TimeoutMs)
            If Resp.Status <> 0 Then Throw New Exception($"c:player_ping failed with status {Resp.Status}")
        End Sub

        Public Shared Function QueryPlayerProfiles(Host As String, Port As Integer, Optional TimeoutMs As Integer = 4000) As List(Of ScaffoldingPlayerProfile)
            Dim Resp = SendSingleRequest(Host, Port, "c:player_profiles_list", Nothing, TimeoutMs)
            If Resp.Status <> 0 Then Throw New Exception($"c:player_profiles_list failed with status {Resp.Status}")
            Dim Json = Encoding.UTF8.GetString(If(Resp.Body, Array.Empty(Of Byte)()))
            Dim List = JsonConvert.DeserializeObject(Of List(Of ScaffoldingPlayerProfile))(Json)
            Return If(List, New List(Of ScaffoldingPlayerProfile)())
        End Function

        Public Sub StartHeartbeat(Host As String, Port As Integer, PlayerName As String, MachineId As String, Vendor As String, Optional IntervalMs As Integer = 5000, Optional OnPlayerListUpdated As Action(Of List(Of ScaffoldingPlayerProfile)) = Nothing)
            StopHeartbeat()
            If Thread.VolatileRead(_Disposed) <> 0 Then Return
            Dim Cts = New CancellationTokenSource()
            _HeartbeatCts = Cts
            _HeartbeatThread = New Thread(
                Sub()
                    Do
                        Try
                            If Cts.IsCancellationRequested Then Exit Do
                        Catch ex As ObjectDisposedException
                            Exit Do
                        End Try
                        Try
                            SendPlayerPing(Host, Port, PlayerName, MachineId, Vendor, TimeoutMs:=3000)
                            If OnPlayerListUpdated IsNot Nothing Then
                                Dim Profiles = QueryPlayerProfiles(Host, Port, TimeoutMs:=3000)
                                OnPlayerListUpdated(Profiles)
                            End If
                        Catch
                        End Try
                        Try
                            If Cts.Token.WaitHandle.WaitOne(IntervalMs) Then Exit Do
                        Catch ex As ObjectDisposedException
                            Exit Do
                        End Try
                    Loop
                End Sub) With {
                    .IsBackground = True,
                    .Name = "ScaffoldingGuestHeartbeat"
                }
            _HeartbeatThread.Start()
        End Sub

        Public Sub StopHeartbeat()
            Dim OldCts = Interlocked.Exchange(_HeartbeatCts, Nothing)
            Dim OldThread = Interlocked.Exchange(_HeartbeatThread, Nothing)
            If OldCts IsNot Nothing Then
                Try
                    OldCts.Cancel()
                Catch
                End Try
                If OldThread IsNot Nothing AndAlso OldThread.IsAlive Then
                    Try
                        OldThread.Join(300)
                    Catch
                    End Try
                End If
                Try
                    OldCts.Dispose()
                Catch
                End Try
            End If
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            If Interlocked.Exchange(_Disposed, 1) <> 0 Then Return
            StopHeartbeat()
        End Sub
    End Class

End Module
