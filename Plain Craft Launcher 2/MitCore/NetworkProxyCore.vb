' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Standalone network proxy configuration & local HTTP-CONNECT -> SOCKS5 relay for .NET 4.8 HttpClient.

Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Net.Sockets
Imports System.Text
Imports System.Threading

Public Module NetworkProxyCore

    Public Enum ProxyMode
        SystemDefault = 0
        Direct = 1
        Http = 2
        Socks5 = 3
    End Enum

    Private ReadOnly RelayLock As New Object()
    Private ActiveRelay As Socks5ToHttpRelay = Nothing

    Public Function BuildProxyUri(Mode As ProxyMode, Host As String, Port As Integer) As Uri
        If Mode = ProxyMode.SystemDefault OrElse Mode = ProxyMode.Direct Then Return Nothing
        If String.IsNullOrWhiteSpace(Host) Then Throw New ArgumentException("代理主机地址不能为空。", NameOf(Host))
        If Port < 1 OrElse Port > 65535 Then Throw New ArgumentOutOfRangeException(NameOf(Port), "代理端口必须在 1 到 65535 之间。")
        Dim CleanHost = Host.Trim()
        Dim SchemePrefix As String = ""
        Dim SchemeIdx = CleanHost.IndexOf("://", StringComparison.Ordinal)
        If SchemeIdx >= 0 Then
            CleanHost = CleanHost.Substring(SchemeIdx + 3)
        End If
        CleanHost = CleanHost.TrimEnd("/"c)
        Dim Scheme = If(Mode = ProxyMode.Socks5, "socks5", "http")
        SchemePrefix = Scheme & "://"
        If CleanHost.Contains(":") AndAlso Not CleanHost.StartsWith("[", StringComparison.Ordinal) Then
            CleanHost = $"[{CleanHost}]"
        End If
        Return New Uri($"{SchemePrefix}{CleanHost}:{Port}", UriKind.Absolute)
    End Function

    Public Function CreateHttpClientHandler(Mode As ProxyMode, Host As String, Port As Integer,
                                            Optional User As String = "", Optional Pass As String = "",
                                            Optional UseCookies As Boolean = False) As HttpClientHandler
        Dim Handler As New HttpClientHandler With {
            .AutomaticDecompression = DecompressionMethods.Deflate Or DecompressionMethods.GZip,
            .UseCookies = UseCookies
        }
        ConfigureHandler(Handler, Mode, Host, Port, User, Pass)
        Return Handler
    End Function

    Public Sub ConfigureHandler(Handler As HttpClientHandler, Mode As ProxyMode, Host As String, Port As Integer,
                                Optional User As String = "", Optional Pass As String = "")
        If Handler Is Nothing Then Throw New ArgumentNullException(NameOf(Handler))
        Select Case Mode
            Case ProxyMode.Direct
                Handler.UseProxy = False
                Handler.Proxy = Nothing
                StopRelay()
            Case ProxyMode.Http
                StopRelay()
                Dim ProxyUri = BuildProxyUri(ProxyMode.Http, Host, Port)
                Dim Wp As New WebProxy(ProxyUri)
                If Not String.IsNullOrEmpty(User) Then
                    Wp.Credentials = New NetworkCredential(User, If(Pass, ""))
                End If
                Handler.UseProxy = True
                Handler.Proxy = Wp
            Case ProxyMode.Socks5
                ' .NET Framework 4.8 HttpClientHandler cannot speak SOCKS5 natively; bridge via local HTTP proxy.
                Dim TargetUri = BuildProxyUri(ProxyMode.Socks5, Host, Port)
                Dim RelayPort = EnsureSocks5Relay(TargetUri.Host, TargetUri.Port, User, Pass)
                Handler.UseProxy = True
                Handler.Proxy = New WebProxy($"http://127.0.0.1:{RelayPort}")
            Case Else
                StopRelay()
                Handler.UseProxy = True
                Handler.Proxy = Nothing
        End Select
    End Sub

    Public Sub StopRelay()
        SyncLock RelayLock
            If ActiveRelay IsNot Nothing Then
                ActiveRelay.Dispose()
                ActiveRelay = Nothing
            End If
        End SyncLock
    End Sub

    Private Function EnsureSocks5Relay(SocksHost As String, SocksPort As Integer, User As String, Pass As String) As Integer
        SyncLock RelayLock
            If ActiveRelay IsNot Nothing AndAlso ActiveRelay.Matches(SocksHost, SocksPort, User, Pass) Then
                Return ActiveRelay.ListenPort
            End If
            ActiveRelay?.Dispose()
            ActiveRelay = New Socks5ToHttpRelay(SocksHost, SocksPort, User, Pass)
            ActiveRelay.Start()
            Return ActiveRelay.ListenPort
        End SyncLock
    End Function

    Public NotInheritable Class Socks5ToHttpRelay
        Implements IDisposable

        Private ReadOnly _SocksHost As String
        Private ReadOnly _SocksPort As Integer
        Private ReadOnly _User As String
        Private ReadOnly _Pass As String
        Private ReadOnly _Listener As TcpListener
        Private ReadOnly _Cts As New CancellationTokenSource()
        Private _Disposed As Integer

        Public ReadOnly Property ListenPort As Integer

        Public Sub New(SocksHost As String, SocksPort As Integer, User As String, Pass As String)
            _SocksHost = SocksHost
            _SocksPort = SocksPort
            _User = If(User, "")
            _Pass = If(Pass, "")
            _Listener = New TcpListener(IPAddress.Loopback, 0)
            _Listener.Start()
            ListenPort = CType(_Listener.LocalEndpoint, IPEndPoint).Port
        End Sub

        Public Function Matches(Host As String, Port As Integer, User As String, Pass As String) As Boolean
            Return String.Equals(_SocksHost, Host, StringComparison.OrdinalIgnoreCase) AndAlso
                   _SocksPort = Port AndAlso
                   String.Equals(_User, If(User, ""), StringComparison.Ordinal) AndAlso
                   String.Equals(_Pass, If(Pass, ""), StringComparison.Ordinal)
        End Function

        Public Sub Start()
            Dim T As New Thread(AddressOf AcceptLoop) With {.IsBackground = True, .Name = "Socks5HttpRelay"}
            T.Start()
        End Sub

        Private Sub AcceptLoop()
            While Thread.VolatileRead(_Disposed) = 0
                Try
                    If _Cts.IsCancellationRequested Then Exit While
                    Dim Client = _Listener.AcceptTcpClient()
                    Dim Worker As New Thread(Sub() HandleConnection(Client)) With {.IsBackground = True, .Name = "Socks5RelayConn"}
                    Worker.Start()
                Catch ex As ObjectDisposedException
                    Exit While
                Catch
                    If Thread.VolatileRead(_Disposed) <> 0 Then Exit While
                End Try
            End While
        End Sub

        Private Sub HandleConnection(LocalClient As TcpClient)
            Try
                Using LocalClient
                    LocalClient.ReceiveTimeout = 30000
                    LocalClient.SendTimeout = 30000
                    Using LocalStream = LocalClient.GetStream()
                        Dim HeaderBytes = ReadHttpHeaders(LocalStream)
                        If HeaderBytes.Length = 0 Then Return
                        Dim HeaderText = Encoding.ASCII.GetString(HeaderBytes)
                        Dim FirstCrLf = HeaderText.IndexOf(vbCrLf, StringComparison.Ordinal)
                        Dim FirstLine = If(FirstCrLf > 0, HeaderText.Substring(0, FirstCrLf), HeaderText).Trim()
                        Dim Parts = FirstLine.Split(" "c)
                        If Parts.Length < 2 Then Return

                        Dim Method = Parts(0).ToUpperInvariant()
                        Dim Target = Parts(1)
                        Dim DestHost As String = ""
                        Dim DestPort As Integer = 80
                        Dim ForwardFirstRequest As String = Nothing

                        If Method = "CONNECT" Then
                            ParseHostPort(Target, 443, DestHost, DestPort)
                        Else
                            Dim UriObj As Uri = Nothing
                            If Uri.TryCreate(Target, UriKind.Absolute, UriObj) Then
                                DestHost = UriObj.Host
                                DestPort = UriObj.Port
                                Dim Rewritten = HeaderText.Replace(Target, UriObj.PathAndQuery)
                                ForwardFirstRequest = Rewritten
                            Else
                                Return
                            End If
                        End If

                        Using RemoteSocks As New TcpClient()
                            RemoteSocks.Connect(_SocksHost, _SocksPort)
                            RemoteSocks.ReceiveTimeout = 30000
                            RemoteSocks.SendTimeout = 30000
                            Using RemoteStream = RemoteSocks.GetStream()
                                PerformSocks5Connect(RemoteStream, DestHost, DestPort)
                                If Method = "CONNECT" Then
                                    Dim OkResp = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established" & vbCrLf & vbCrLf)
                                    LocalStream.Write(OkResp, 0, OkResp.Length)
                                    LocalStream.Flush()
                                ElseIf ForwardFirstRequest IsNot Nothing Then
                                    Dim ReqBytes = Encoding.ASCII.GetBytes(ForwardFirstRequest)
                                    RemoteStream.Write(ReqBytes, 0, ReqBytes.Length)
                                    RemoteStream.Flush()
                                End If

                                ' Bidirectional pump
                                Dim PumpDown As New Thread(
                                    Sub()
                                        Try
                                            RemoteStream.CopyTo(LocalStream)
                                        Catch
                                        End Try
                                    End Sub) With {.IsBackground = True}
                                PumpDown.Start()
                                Try
                                    LocalStream.CopyTo(RemoteStream)
                                    Try
                                        RemoteSocks.Client.Shutdown(SocketShutdown.Send)
                                    Catch
                                    End Try
                                Catch
                                End Try
                                PumpDown.Join(2500)
                            End Using
                        End Using
                    End Using
                End Using
            Catch
            End Try
        End Sub

        Private Sub PerformSocks5Connect(Stream As Stream, Host As String, Port As Integer)
            Dim HasAuth = Not String.IsNullOrEmpty(_User)
            If HasAuth Then
                Stream.Write(New Byte() {&H5, &H2, &H0, &H2}, 0, 4)
            Else
                Stream.Write(New Byte() {&H5, &H1, &H0}, 0, 3)
            End If
            Stream.Flush()

            Dim MethodResp(1) As Byte
            ReadExact(Stream, MethodResp, 2)
            If MethodResp(0) <> &H5 OrElse MethodResp(1) = &HFF Then Throw New IOException("SOCKS5 handshake rejected.")
            If MethodResp(1) = &H2 Then
                Dim UserB = Encoding.UTF8.GetBytes(_User)
                Dim PassB = Encoding.UTF8.GetBytes(_Pass)
                If UserB.Length > 255 OrElse PassB.Length > 255 Then
                    Throw New IOException("SOCKS5 username/password exceeds 255 bytes.")
                End If
                Dim AuthPkt(3 + UserB.Length + PassB.Length - 1) As Byte
                AuthPkt(0) = &H1
                AuthPkt(1) = CByte(UserB.Length)
                Buffer.BlockCopy(UserB, 0, AuthPkt, 2, UserB.Length)
                AuthPkt(2 + UserB.Length) = CByte(PassB.Length)
                Buffer.BlockCopy(PassB, 0, AuthPkt, 3 + UserB.Length, PassB.Length)
                Stream.Write(AuthPkt, 0, AuthPkt.Length)
                Stream.Flush()
                Dim AuthResp(1) As Byte
                ReadExact(Stream, AuthResp, 2)
                If AuthResp(1) <> 0 Then Throw New IOException("SOCKS5 authentication failed.")
            End If

            Dim HostBytes = Encoding.ASCII.GetBytes(Host)
            If HostBytes.Length > 255 Then Throw New IOException("Target hostname too long for SOCKS5.")
            Dim Req(7 + HostBytes.Length - 1) As Byte
            Req(0) = &H5 ' VER
            Req(1) = &H1 ' CONNECT
            Req(2) = &H0 ' RSV
            Req(3) = &H3 ' DOMAINNAME
            Req(4) = CByte(HostBytes.Length)
            Buffer.BlockCopy(HostBytes, 0, Req, 5, HostBytes.Length)
            Req(5 + HostBytes.Length) = CByte((Port >> 8) And &HFF)
            Req(6 + HostBytes.Length) = CByte(Port And &HFF)
            Stream.Write(Req, 0, Req.Length)
            Stream.Flush()

            Dim RepHead(3) As Byte
            ReadExact(Stream, RepHead, 4)
            If RepHead(1) <> 0 Then Throw New IOException($"SOCKS5 CONNECT failed with code {RepHead(1)}.")
            Select Case RepHead(3)
                Case &H1 ' IPv4 + 2 byte port
                    ReadExact(Stream, New Byte(5) {}, 6)
                Case &H3 ' Domain + 2 byte port
                    Dim LenBuf(0) As Byte
                    ReadExact(Stream, LenBuf, 1)
                    ReadExact(Stream, New Byte(LenBuf(0) + 1) {}, LenBuf(0) + 2)
                Case &H4 ' IPv6 + 2 byte port
                    ReadExact(Stream, New Byte(17) {}, 18)
            End Select
        End Sub

        Private Shared Sub ParseHostPort(Authority As String, DefaultPort As Integer, ByRef OutHost As String, ByRef OutPort As Integer)
            OutPort = DefaultPort
            Dim LastColon = Authority.LastIndexOf(":"c)
            If LastColon > 0 AndAlso Not Authority.EndsWith("]", StringComparison.Ordinal) Then
                OutHost = Authority.Substring(0, LastColon).Trim("["c, "]"c)
                Integer.TryParse(Authority.Substring(LastColon + 1), OutPort)
            Else
                OutHost = Authority.Trim("["c, "]"c)
            End If
        End Sub

        Private Shared Function ReadHttpHeaders(Stream As Stream) As Byte()
            Using Ms As New MemoryStream()
                Dim Prev(3) As Byte
                Do While Ms.Length < 32768
                    Dim B = Stream.ReadByte()
                    If B < 0 Then Exit Do
                    Ms.WriteByte(CByte(B))
                    Prev(0) = Prev(1) : Prev(1) = Prev(2) : Prev(2) = Prev(3) : Prev(3) = CByte(B)
                    If Prev(0) = 13 AndAlso Prev(1) = 10 AndAlso Prev(2) = 13 AndAlso Prev(3) = 10 Then
                        Return Ms.ToArray()
                    End If
                Loop
                Return Array.Empty(Of Byte)()
            End Using
        End Function

        Private Shared Sub ReadExact(Stream As Stream, Buf As Byte(), Count As Integer)
            Dim Off = 0
            While Off < Count
                Dim N = Stream.Read(Buf, Off, Count - Off)
                If N <= 0 Then Throw New EndOfStreamException()
                Off += N
            End While
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            If Interlocked.Exchange(_Disposed, 1) <> 0 Then Return
            Try : _Cts.Cancel() : Catch : End Try
            Try : _Listener.Stop() : Catch : End Try
            Try : _Cts.Dispose() : Catch : End Try
        End Sub
    End Class

End Module
