' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Standalone ZipSlip and Zip-bomb safe archive extractor & directory copy utilities (no PCL dependencies).

Imports System.IO
Imports System.IO.Compression

Public Module ZipSafetyCore

    Public Sub CopyDirectorySafe(SrcDir As String, DestDir As String)
        Dim Visited As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        CopyDirectorySafeInternal(SrcDir, DestDir, Visited)
    End Sub

    Private Sub CopyDirectorySafeInternal(SrcDir As String, DestDir As String, Visited As HashSet(Of String))
        Dim SrcFull = Path.GetFullPath(SrcDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        If Not Visited.Add(SrcFull) Then Return
        Try
            If (File.GetAttributes(SrcFull) And FileAttributes.ReparsePoint) <> 0 Then Return
        Catch
            Return
        End Try
        Directory.CreateDirectory(DestDir)
        For Each FilePath In Directory.GetFiles(SrcFull)
            If (File.GetAttributes(FilePath) And FileAttributes.ReparsePoint) <> 0 Then Continue For
            File.Copy(FilePath, Path.Combine(DestDir, Path.GetFileName(FilePath)), True)
        Next
        For Each SubDirPath In Directory.GetDirectories(SrcFull)
            If (File.GetAttributes(SubDirPath) And FileAttributes.ReparsePoint) <> 0 Then Continue For
            CopyDirectorySafeInternal(SubDirPath, Path.Combine(DestDir, Path.GetFileName(SubDirPath)), Visited)
        Next
    End Sub

    Public Sub ExtractZipBytesSafely(ZipBytes As Byte(), TargetDir As String, MaxEntries As Integer, MaxUncompressedBytes As Long,
                                     Optional OnPathTraversalBlocked As Action(Of String) = Nothing)
        If ZipBytes Is Nothing OrElse ZipBytes.Length = 0 Then Throw New ArgumentException("压缩包内容为空")
        Using Ms As New MemoryStream(ZipBytes), Zip As New ZipArchive(Ms, ZipArchiveMode.Read)
            ExtractArchiveCore(Zip, TargetDir, MaxEntries, MaxUncompressedBytes, Nothing, OnPathTraversalBlocked)
        End Using
    End Sub

    Public Function ExtractZipFileSafely(ZipFilePath As String, TargetDir As String, MaxEntries As Integer, MaxUncompressedBytes As Long,
                                         Optional AllowedTopFolders As IEnumerable(Of String) = Nothing,
                                         Optional OnEntrySkippedOrBlocked As Action(Of String) = Nothing) As Integer
        If String.IsNullOrWhiteSpace(ZipFilePath) OrElse Not File.Exists(ZipFilePath) Then
            Throw New FileNotFoundException("找不到压缩包文件", ZipFilePath)
        End If
        Using Fs As New FileStream(ZipFilePath, FileMode.Open, FileAccess.Read, FileShare.Read),
              Zip As New ZipArchive(Fs, ZipArchiveMode.Read)
            Return ExtractArchiveCore(Zip, TargetDir, MaxEntries, MaxUncompressedBytes, AllowedTopFolders, OnEntrySkippedOrBlocked)
        End Using
    End Function

    Private Function ExtractArchiveCore(Zip As ZipArchive, TargetDir As String, MaxEntries As Integer, MaxUncompressedBytes As Long,
                                        AllowedTopFolders As IEnumerable(Of String),
                                        OnEntrySkippedOrBlocked As Action(Of String)) As Integer
        Directory.CreateDirectory(TargetDir)
        Dim TargetRoot = Path.GetFullPath(TargetDir).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
        If Zip.Entries.Count > MaxEntries Then
            Throw New InvalidDataException($"压缩包条目数（{Zip.Entries.Count}）超过 {MaxEntries} 安全上限！")
        End If
        Dim AllowSet As HashSet(Of String) = Nothing
        If AllowedTopFolders IsNot Nothing Then
            AllowSet = New HashSet(Of String)(AllowedTopFolders.Where(Function(x) Not String.IsNullOrWhiteSpace(x)), StringComparer.OrdinalIgnoreCase)
        End If

        Dim ExtractedCount As Integer = 0
        Dim TotalDecompressed As Long = 0
        Dim Buf(65535) As Byte
        For Each Entry In Zip.Entries
            If String.IsNullOrEmpty(Entry.Name) Then Continue For
            Dim CleanRel = Entry.FullName.Replace("/"c, "\"c).TrimStart("\"c)
            If String.IsNullOrWhiteSpace(CleanRel) Then Continue For
            If CleanRel.IndexOf(ChrW(0)) >= 0 OrElse CleanRel.Contains(":") Then
                OnEntrySkippedOrBlocked?.Invoke(Entry.FullName)
                Continue For
            End If
            Dim TargetRootFull = Path.GetFullPath(TargetRoot)
            If Not TargetRootFull.EndsWith("\") Then TargetRootFull &= "\"
            Dim DestFull = Path.GetFullPath(Path.Combine(TargetRootFull, CleanRel))
            If Not DestFull.StartsWith(TargetRootFull, StringComparison.OrdinalIgnoreCase) Then
                OnEntrySkippedOrBlocked?.Invoke(Entry.FullName)
                Continue For
            End If
            Dim NormRel = DestFull.Substring(TargetRootFull.Length)
            If String.IsNullOrWhiteSpace(NormRel) Then Continue For
            If AllowSet IsNot Nothing Then
                Dim SepIdx = NormRel.IndexOf("\"c)
                If SepIdx <= 0 Then
                    OnEntrySkippedOrBlocked?.Invoke(Entry.FullName)
                    Continue For
                End If
                Dim TopFolder = NormRel.Substring(0, SepIdx)
                If Not AllowSet.Contains(TopFolder) Then
                    OnEntrySkippedOrBlocked?.Invoke(Entry.FullName)
                    Continue For
                End If
            End If
            If DestFull.Length >= 248 OrElse IsReservedWindowsDevicePath(NormRel) OrElse Directory.Exists(DestFull) Then
                OnEntrySkippedOrBlocked?.Invoke(Entry.FullName)
                Continue For
            End If
            Dim DestParent = Path.GetDirectoryName(DestFull)
            If Not String.IsNullOrEmpty(DestParent) Then Directory.CreateDirectory(DestParent)
            Using SrcStream = Entry.Open(), DestFs As New FileStream(DestFull, FileMode.Create, FileAccess.Write, FileShare.None)
                Do
                    Dim ReadBytes = SrcStream.Read(Buf, 0, Buf.Length)
                    If ReadBytes <= 0 Then Exit Do
                    TotalDecompressed += ReadBytes
                    If TotalDecompressed > MaxUncompressedBytes Then
                        Throw New InvalidDataException($"压缩包解压体积超过 {MaxUncompressedBytes \ (1024 * 1024)} MB 安全上限！")
                    End If
                    DestFs.Write(Buf, 0, ReadBytes)
                Loop
            End Using
            ExtractedCount += 1
        Next
        Return ExtractedCount
    End Function

    Private ReadOnly ReservedDeviceNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    }

    Private Function IsReservedWindowsDevicePath(RelPath As String) As Boolean
        For Each Seg In RelPath.Split(New Char() {"\"c, "/"c}, StringSplitOptions.RemoveEmptyEntries)
            Dim BaseName = Seg.Trim()
            Dim DotIdx = BaseName.IndexOf("."c)
            If DotIdx >= 0 Then BaseName = BaseName.Substring(0, DotIdx)
            If ReservedDeviceNames.Contains(BaseName) Then Return True
        Next
        Return False
    End Function

End Module
