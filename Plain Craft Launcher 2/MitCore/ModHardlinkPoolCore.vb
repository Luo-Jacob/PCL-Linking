' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Content-addressed NTFS hardlink Mod pool (CAS) helpers across Minecraft instances.

Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Security.Cryptography
Imports Microsoft.Win32.SafeHandles

Public Module ModHardlinkPoolCore

    <DllImport("kernel32.dll", SetLastError:=True, CharSet:=CharSet.Unicode)>
    Private Function CreateHardLinkW(lpFileName As String, lpExistingFileName As String, lpSecurityAttributes As IntPtr) As Boolean
    End Function

    <StructLayout(LayoutKind.Sequential)>
    Private Structure BY_HANDLE_FILE_INFORMATION
        Public FileAttributes As UInteger
        Public CreationTimeLow As UInteger
        Public CreationTimeHigh As UInteger
        Public LastAccessTimeLow As UInteger
        Public LastAccessTimeHigh As UInteger
        Public LastWriteTimeLow As UInteger
        Public LastWriteTimeHigh As UInteger
        Public VolumeSerialNumber As UInteger
        Public FileSizeHigh As UInteger
        Public FileSizeLow As UInteger
        Public NumberOfLinks As UInteger
        Public FileIndexHigh As UInteger
        Public FileIndexLow As UInteger
    End Structure

    <DllImport("kernel32.dll", SetLastError:=True)>
    Private Function GetFileInformationByHandle(hFile As SafeFileHandle, ByRef lpFileInformation As BY_HANDLE_FILE_INFORMATION) As Boolean
    End Function

    Public Class ModLibraryEntry
        Public Property FileName As String = ""
        Public Property Sha256 As String = ""
        Public Property SizeBytes As Long
        Public Property InstanceNames As New List(Of String)
        Public Property SamplePath As String = ""
        Public Property AllPaths As New List(Of String)
        Public Property IsPooled As Boolean
    End Class

    Public Class CasScanSummary
        Public Property TotalModFiles As Integer
        Public Property UniqueModCount As Integer
        Public Property DuplicateFileCount As Integer
        Public Property ReclaimableBytes As Long
        Public Property Entries As New List(Of ModLibraryEntry)
    End Class

    Public Class CasActionResult
        Public Property ProcessedCount As Integer
        Public Property HardlinkedCount As Integer
        Public Property SkippedCrossVolumeCount As Integer
        Public Property RestoredCount As Integer
        Public Property SavedBytes As Long
        Public Property Errors As New List(Of String)
    End Class

    Public Function ComputeSha256Hex(FilePath As String) As String
        Using Fs As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Using Sha = SHA256.Create()
                Dim Hash = Sha.ComputeHash(Fs)
                Return BitConverter.ToString(Hash).Replace("-", "").ToLowerInvariant()
            End Using
        End Using
    End Function

    Public Function AreSamePhysicalFile(PathA As String, PathB As String) As Boolean
        If Not File.Exists(PathA) OrElse Not File.Exists(PathB) Then Return False
        Using FsA As New FileStream(PathA, FileMode.Open, FileAccess.Read, FileShare.ReadWrite),
              FsB As New FileStream(PathB, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim InfoA As BY_HANDLE_FILE_INFORMATION
            Dim InfoB As BY_HANDLE_FILE_INFORMATION
            If Not GetFileInformationByHandle(FsA.SafeFileHandle, InfoA) Then Return False
            If Not GetFileInformationByHandle(FsB.SafeFileHandle, InfoB) Then Return False
            Return InfoA.VolumeSerialNumber = InfoB.VolumeSerialNumber AndAlso
                   InfoA.FileIndexHigh = InfoB.FileIndexHigh AndAlso
                   InfoA.FileIndexLow = InfoB.FileIndexLow
        End Using
    End Function

    Public Function GetFileLinkCount(FilePath As String) As Integer
        If Not File.Exists(FilePath) Then Return 0
        Using Fs As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim Info As BY_HANDLE_FILE_INFORMATION
            If Not GetFileInformationByHandle(Fs.SafeFileHandle, Info) Then Return 1
            Return CInt(Info.NumberOfLinks)
        End Using
    End Function

    Public Function TryCreateHardLink(NewLinkPath As String, ExistingTargetPath As String) As Boolean
        Dim UnusedErr As Integer = 0
        Return TryCreateHardLink(NewLinkPath, ExistingTargetPath, UnusedErr)
    End Function

    Public Function TryCreateHardLink(NewLinkPath As String, ExistingTargetPath As String, ByRef OutWin32Error As Integer) As Boolean
        OutWin32Error = 0
        If String.Equals(Path.GetFullPath(NewLinkPath), Path.GetFullPath(ExistingTargetPath), StringComparison.OrdinalIgnoreCase) Then
            Return True
        End If
        Dim Ok = CreateHardLinkW(NewLinkPath, ExistingTargetPath, IntPtr.Zero)
        If Not Ok Then OutWin32Error = Marshal.GetLastWin32Error()
        Return Ok
    End Function

    Private Function IsSameVolume(PathA As String, PathB As String) As Boolean
        Dim RootA = Path.GetPathRoot(Path.GetFullPath(PathA))
        Dim RootB = Path.GetPathRoot(Path.GetFullPath(PathB))
        Return String.Equals(RootA, RootB, StringComparison.OrdinalIgnoreCase)
    End Function

    Public Function ScanAllInstancesMods(McFolder As String, Optional PoolDir As String = Nothing) As CasScanSummary
        Dim Summary As New CasScanSummary()
        If String.IsNullOrWhiteSpace(McFolder) Then Return Summary
        Dim VersionsDir = Path.Combine(McFolder, "versions")
        If Not Directory.Exists(VersionsDir) Then Return Summary

        Dim Groups As New Dictionary(Of String, ModLibraryEntry)(StringComparer.OrdinalIgnoreCase)
        For Each InstDir In Directory.EnumerateDirectories(VersionsDir)
            Dim InstName = Path.GetFileName(InstDir)
            Dim ModsDir = Path.Combine(InstDir, "mods")
            If Not Directory.Exists(ModsDir) Then Continue For
            For Each JarPath In Directory.EnumerateFiles(ModsDir, "*.jar", SearchOption.TopDirectoryOnly)
                Try
                    Dim Fi As New FileInfo(JarPath)
                    Dim Hash = ComputeSha256Hex(JarPath)
                    Summary.TotalModFiles += 1
                    Dim Entry As ModLibraryEntry = Nothing
                    If Not Groups.TryGetValue(Hash, Entry) Then
                        Dim PoolFile = If(Not String.IsNullOrWhiteSpace(PoolDir), Path.Combine(PoolDir, Hash & ".jar"), "")
                        Entry = New ModLibraryEntry With {
                            .FileName = Fi.Name,
                            .Sha256 = Hash,
                            .SizeBytes = Fi.Length,
                            .SamplePath = JarPath,
                            .IsPooled = Not String.IsNullOrEmpty(PoolFile) AndAlso File.Exists(PoolFile)
                        }
                        Groups(Hash) = Entry
                    End If
                    If Not Entry.InstanceNames.Contains(InstName, StringComparer.OrdinalIgnoreCase) Then
                        Entry.InstanceNames.Add(InstName)
                    End If
                    Entry.AllPaths.Add(JarPath)
                Catch
                End Try
            Next
        Next

        ' Also scan root <McFolder>\mods if non-isolated instances exist
        Dim GlobalModsDir = Path.Combine(McFolder, "mods")
        If Directory.Exists(GlobalModsDir) Then
            For Each JarPath In Directory.EnumerateFiles(GlobalModsDir, "*.jar", SearchOption.TopDirectoryOnly)
                Try
                    Dim Fi As New FileInfo(JarPath)
                    Dim Hash = ComputeSha256Hex(JarPath)
                    Summary.TotalModFiles += 1
                    Dim Entry As ModLibraryEntry = Nothing
                    If Not Groups.TryGetValue(Hash, Entry) Then
                        Dim PoolFile = If(Not String.IsNullOrWhiteSpace(PoolDir), Path.Combine(PoolDir, Hash & ".jar"), "")
                        Entry = New ModLibraryEntry With {
                            .FileName = Fi.Name,
                            .Sha256 = Hash,
                            .SizeBytes = Fi.Length,
                            .SamplePath = JarPath,
                            .IsPooled = Not String.IsNullOrEmpty(PoolFile) AndAlso File.Exists(PoolFile)
                        }
                        Groups(Hash) = Entry
                    End If
                    If Not Entry.InstanceNames.Contains("(全局 mods)", StringComparer.OrdinalIgnoreCase) Then
                        Entry.InstanceNames.Add("(全局 mods)")
                    End If
                    Entry.AllPaths.Add(JarPath)
                Catch
                End Try
            Next
        End If

        For Each Entry In Groups.Values
            If Entry.AllPaths.Count > 1 Then
                ' Count distinct physical files beyond the first
                Dim DistinctPhysicalCount = 0
                Dim Seen As New List(Of String)
                For Each P In Entry.AllPaths
                    If Not Seen.Any(Function(s) AreSamePhysicalFile(s, P)) Then
                        Seen.Add(P)
                        DistinctPhysicalCount += 1
                    End If
                Next
                If DistinctPhysicalCount > 1 Then
                    Summary.DuplicateFileCount += (DistinctPhysicalCount - 1)
                    Summary.ReclaimableBytes += CLng(DistinctPhysicalCount - 1) * Entry.SizeBytes
                End If
            End If
        Next
        Summary.Entries = Groups.Values.OrderBy(Function(e) e.FileName, StringComparer.OrdinalIgnoreCase).ToList()
        Summary.UniqueModCount = Summary.Entries.Count
        Return Summary
    End Function

    Public Function DeduplicateToPool(McFolder As String, PoolDir As String) As CasActionResult
        Dim Res As New CasActionResult()
        If String.IsNullOrWhiteSpace(McFolder) OrElse String.IsNullOrWhiteSpace(PoolDir) Then Return Res
        Directory.CreateDirectory(PoolDir)
        Dim Summary = ScanAllInstancesMods(McFolder, PoolDir)
        For Each Entry In Summary.Entries
            If Entry.AllPaths.Count < 2 Then Continue For
            Dim PoolFile = Path.Combine(PoolDir, Entry.Sha256 & ".jar")
            Try
                If Not File.Exists(PoolFile) Then
                    Dim SourceSameVol = Entry.AllPaths.FirstOrDefault(Function(p) IsSameVolume(p, PoolFile))
                    If SourceSameVol IsNot Nothing AndAlso TryCreateHardLink(PoolFile, SourceSameVol) Then
                        ' Hardlinked existing sample into pool directly
                    Else
                        File.Copy(Entry.SamplePath, PoolFile, True)
                    End If
                End If
            Catch ex As Exception
                Res.Errors.Add($"{Entry.FileName}: {ex.Message}")
                Continue For
            End Try

            For Each ModPath In Entry.AllPaths
                Res.ProcessedCount += 1
                If Not IsSameVolume(ModPath, PoolFile) Then
                    Res.SkippedCrossVolumeCount += 1
                    Continue For
                End If
                If AreSamePhysicalFile(ModPath, PoolFile) Then Continue For
                Try
                    ReplaceFileWithHardLink(ModPath, PoolFile)
                    Res.HardlinkedCount += 1
                    Res.SavedBytes += Entry.SizeBytes
                Catch ex As Exception
                    Res.Errors.Add($"{ModPath}: {ex.Message}")
                End Try
            Next
        Next
        Return Res
    End Function

    Public Function RestoreIndependentCopies(McFolder As String, PoolDir As String) As CasActionResult
        Dim Res As New CasActionResult()
        If String.IsNullOrWhiteSpace(McFolder) Then Return Res
        Dim Summary = ScanAllInstancesMods(McFolder, PoolDir)
        For Each Entry In Summary.Entries
            For Each ModPath In Entry.AllPaths
                Res.ProcessedCount += 1
                Dim LinkCount = GetFileLinkCount(ModPath)
                If LinkCount <= 1 Then Continue For
                Dim TmpCopy = ModPath & ".cas_restore"
                Dim BackupOrig = ModPath & ".cas_orig_" & Guid.NewGuid().ToString("N").Substring(0, 6)
                Try
                    File.Copy(ModPath, TmpCopy, True)
                    File.Move(ModPath, BackupOrig)
                    File.Move(TmpCopy, ModPath)
                    Try
                        If File.Exists(BackupOrig) Then File.Delete(BackupOrig)
                    Catch
                    End Try
                    Res.RestoredCount += 1
                Catch ex As Exception
                    Try
                        If Not File.Exists(ModPath) AndAlso File.Exists(BackupOrig) Then File.Move(BackupOrig, ModPath)
                        If File.Exists(TmpCopy) Then File.Delete(TmpCopy)
                    Catch
                    End Try
                    Res.Errors.Add($"{ModPath}: {ex.Message}")
                End Try
            Next
        Next
        Return Res
    End Function

    Public Function InstallModFromLibrary(SourceJar As String, TargetModsDir As String, UseCasPool As Boolean, PoolDir As String) As String
        If String.IsNullOrWhiteSpace(SourceJar) OrElse Not File.Exists(SourceJar) Then
            Throw New FileNotFoundException("找不到源 Mod 文件。", SourceJar)
        End If
        Directory.CreateDirectory(TargetModsDir)
        Dim DestPath = Path.Combine(TargetModsDir, Path.GetFileName(SourceJar))
        If UseCasPool AndAlso Not String.IsNullOrWhiteSpace(PoolDir) AndAlso IsSameVolume(DestPath, PoolDir) Then
            Directory.CreateDirectory(PoolDir)
            Dim Hash = ComputeSha256Hex(SourceJar)
            Dim PoolFile = Path.Combine(PoolDir, Hash & ".jar")
            If Not File.Exists(PoolFile) Then
                If IsSameVolume(SourceJar, PoolFile) Then
                    If Not TryCreateHardLink(PoolFile, SourceJar) Then File.Copy(SourceJar, PoolFile, True)
                Else
                    File.Copy(SourceJar, PoolFile, True)
                End If
            End If
            If File.Exists(DestPath) Then
                If AreSamePhysicalFile(DestPath, PoolFile) Then Return DestPath
                ReplaceFileWithHardLink(DestPath, PoolFile)
            Else
                If Not TryCreateHardLink(DestPath, PoolFile) Then File.Copy(SourceJar, DestPath, True)
            End If
        Else
            File.Copy(SourceJar, DestPath, True)
        End If
        Return DestPath
    End Function

    Private Sub ReplaceFileWithHardLink(TargetPath As String, PoolFile As String)
        Dim Suffix = Guid.NewGuid().ToString("N").Substring(0, 6)
        Dim TmpPath = TargetPath & ".cas_tmp_" & Suffix
        Dim BackupOrig = TargetPath & ".cas_orig_" & Suffix
        Try
            Dim Win32Err As Integer = 0
            If Not TryCreateHardLink(TmpPath, PoolFile, Win32Err) Then
                Throw New IOException($"CreateHardLinkW failed (Win32={Win32Err})")
            End If
            File.Move(TargetPath, BackupOrig)
            File.Move(TmpPath, TargetPath)
            Try
                If File.Exists(BackupOrig) Then File.Delete(BackupOrig)
            Catch
            End Try
        Catch
            Try
                If Not File.Exists(TargetPath) AndAlso File.Exists(BackupOrig) Then File.Move(BackupOrig, TargetPath)
                If File.Exists(TmpPath) Then File.Delete(TmpPath)
            Catch
            End Try
            Throw
        End Try
    End Sub

End Module
