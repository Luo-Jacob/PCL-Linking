' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Thread-safe bounded LRU + TTL cache for community resource search results.

Imports System.Collections.Generic

Public Module ResourceSearchCache

    Private Class CacheItem
        Public Property Key As String
        Public Property Value As Object
        Public Property CreatedUtc As DateTime
    End Class

    Private Const DefaultCapacity As Integer = 30
    Private ReadOnly DefaultTtl As TimeSpan = TimeSpan.FromMinutes(3)
    Private ReadOnly CacheLock As New Object()
    Private ReadOnly Map As New Dictionary(Of String, LinkedListNode(Of CacheItem))(StringComparer.Ordinal)
    Private ReadOnly OrderList As New LinkedList(Of CacheItem)()

    Public Function TryGet(Of T)(Key As String, ByRef Value As T,
                                 Optional CustomTtl As TimeSpan? = Nothing,
                                 Optional NowUtc As DateTime? = Nothing) As Boolean
        Value = Nothing
        If String.IsNullOrEmpty(Key) Then Return False
        Dim Ttl = If(CustomTtl.HasValue, CustomTtl.Value, DefaultTtl)
        Dim CurrentUtc = If(NowUtc.HasValue, NowUtc.Value, DateTime.UtcNow)
        SyncLock CacheLock
            Dim Node As LinkedListNode(Of CacheItem) = Nothing
            If Not Map.TryGetValue(Key, Node) Then Return False
            If CurrentUtc - Node.Value.CreatedUtc > Ttl Then
                OrderList.Remove(Node)
                Map.Remove(Key)
                Return False
            End If
            ' Promote most-recently accessed entry
            OrderList.Remove(Node)
            OrderList.AddFirst(Node)
            If TypeOf Node.Value.Value Is T Then
                Value = DirectCast(Node.Value.Value, T)
                Return True
            End If
            Return False
        End SyncLock
    End Function

    Public Sub Put(Key As String, Value As Object,
                   Optional MaxCapacity As Integer = DefaultCapacity,
                   Optional NowUtc As DateTime? = Nothing)
        If String.IsNullOrEmpty(Key) OrElse Value Is Nothing Then Return
        Dim Cap = Math.Max(1, MaxCapacity)
        Dim CurrentUtc = If(NowUtc.HasValue, NowUtc.Value, DateTime.UtcNow)
        SyncLock CacheLock
            Dim Existing As LinkedListNode(Of CacheItem) = Nothing
            If Map.TryGetValue(Key, Existing) Then
                OrderList.Remove(Existing)
                Map.Remove(Key)
            End If
            Dim Entry As New CacheItem With {.Key = Key, .Value = Value, .CreatedUtc = CurrentUtc}
            Dim NewNode = OrderList.AddFirst(Entry)
            Map(Key) = NewNode
            While Map.Count > Cap AndAlso OrderList.Last IsNot Nothing
                Dim Oldest = OrderList.Last
                OrderList.RemoveLast()
                Map.Remove(Oldest.Value.Key)
            End While
        End SyncLock
    End Sub

    Public Function Count() As Integer
        SyncLock CacheLock
            Return Map.Count
        End SyncLock
    End Function

    Public Sub Clear()
        SyncLock CacheLock
            Map.Clear()
            OrderList.Clear()
        End SyncLock
    End Sub

End Module
