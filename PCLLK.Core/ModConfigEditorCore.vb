' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Visual Mod config scanner, parser, and .bak-safe writer (.toml / .properties / .cfg / .json / .json5).

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports System.Text.RegularExpressions
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module ModConfigEditorCore

    Public Class ConfigFileInfo
        Public Property RelativePath As String = ""
        Public Property FullPath As String = ""
        Public Property Format As String = ""
        Public Property SizeBytes As Long = 0
        Public Property LastModified As DateTime = DateTime.MinValue
        Public ReadOnly Property HasBackup As Boolean
            Get
                Return Not String.IsNullOrEmpty(FullPath) AndAlso File.Exists(FullPath & ".bak")
            End Get
        End Property
    End Class

    Public Enum ConfigValueType
        [Boolean]
        Number
        [String]
    End Enum

    Public Class ConfigEntryItem
        Public Property Key As String = ""
        Public Property Section As String = ""
        Public Property RawValue As String = ""
        Public Property OriginalRawValue As String = ""
        Public Property ValueType As ConfigValueType = ConfigValueType.[String]
        Public Property Comment As String = ""
        Public Property LineIndex As Integer = -1
        Public Property Format As String = ""
    End Class

    Private ReadOnly Utf8NoBom As New UTF8Encoding(False)
    Private ReadOnly SupportedExtensions As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        ".toml", ".properties", ".cfg", ".json", ".json5", ".conf"
    }
    Private ReadOnly CfgTypedLineRegex As New Regex("^\s*([BIDS]):([""]?[^=\r\n""]+[""]?)\s*=\s*(.*)$", RegexOptions.Compiled)

    ''' <summary>
    ''' 扫描实例 config/ 与 defaultconfigs/ 目录中的可编辑配置文件（上限 500 个）。
    ''' </summary>
    Public Function ScanConfigFiles(InstanceIndieDir As String, Optional Keyword As String = "") As List(Of ConfigFileInfo)
        Dim Results As New List(Of ConfigFileInfo)
        If String.IsNullOrWhiteSpace(InstanceIndieDir) Then Return Results

        Dim Roots = {
            ("config", Path.Combine(InstanceIndieDir, "config")),
            ("defaultconfigs", Path.Combine(InstanceIndieDir, "defaultconfigs"))
        }
        For Each Pair In Roots
            Dim Prefix = Pair.Item1
            Dim RootDir = Pair.Item2
            If Not Directory.Exists(RootDir) Then Continue For
            Try
                For Each FilePath In Directory.EnumerateFiles(RootDir, "*.*", SearchOption.AllDirectories)
                    If Results.Count >= 500 Then Exit For
                    Dim Ext = Path.GetExtension(FilePath)
                    If Not SupportedExtensions.Contains(Ext) Then Continue For
                    Dim Fi As New FileInfo(FilePath)
                    If Fi.Length > 2 * 1024 * 1024 Then Continue For
                    Dim Rel = Prefix & "\" & FilePath.Substring(RootDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    If Not String.IsNullOrWhiteSpace(Keyword) AndAlso Rel.IndexOf(Keyword.Trim(), StringComparison.OrdinalIgnoreCase) < 0 Then
                        Continue For
                    End If
                    Results.Add(New ConfigFileInfo With {
                        .RelativePath = Rel,
                        .FullPath = FilePath,
                        .Format = Ext.TrimStart("."c).ToLowerInvariant(),
                        .SizeBytes = Fi.Length,
                        .LastModified = Fi.LastWriteTime
                    })
                Next
            Catch
            End Try
        Next

        Return Results.OrderBy(Function(f) f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    ''' <summary>
    ''' 解析配置文件中的可编辑键值列表（自动识别 .json 与行级 .toml/.properties/.cfg）。
    ''' </summary>
    Public Function ParseConfigEntries(FilePath As String) As List(Of ConfigEntryItem)
        If String.IsNullOrWhiteSpace(FilePath) OrElse Not File.Exists(FilePath) Then Return New List(Of ConfigEntryItem)
        Dim Ext = Path.GetExtension(FilePath).ToLowerInvariant()
        Dim Content = File.ReadAllText(FilePath, Encoding.UTF8)
        If Ext = ".json" Then
            Return ParseJsonEntries(Content)
        End If
        Return ParseLineConfigEntries(Content, Ext.TrimStart("."c))
    End Function

    Private Function ParseJsonEntries(Content As String) As List(Of ConfigEntryItem)
        Dim Entries As New List(Of ConfigEntryItem)
        Try
            Dim Root = JToken.Parse(Content)
            FlattenJsonToken(Root, "", Entries)
        Catch
            ' 若是非标准 JSON5（含注释），回退到行解析器
            Return ParseLineConfigEntries(Content, "json5")
        End Try
        Return Entries
    End Function

    Private Sub FlattenJsonToken(Token As JToken, PathPrefix As String, Output As List(Of ConfigEntryItem))
        If Output.Count >= 400 Then Return
        If TypeOf Token Is JObject Then
            For Each Prop In CType(Token, JObject).Properties()
                Dim NextPath = If(String.IsNullOrEmpty(PathPrefix), Prop.Name, $"{PathPrefix}.{Prop.Name}")
                FlattenJsonToken(Prop.Value, NextPath, Output)
            Next
        ElseIf TypeOf Token Is JValue AndAlso Not String.IsNullOrEmpty(PathPrefix) Then
            Dim Jv = CType(Token, JValue)
            Dim ValType = ConfigValueType.[String]
            Dim ValStr = If(Jv.Value Is Nothing, "", Jv.Value.ToString())
            If Jv.Type = JTokenType.Boolean Then
                ValType = ConfigValueType.[Boolean]
                ValStr = If(Jv.Value(Of Boolean)(), "true", "false")
            ElseIf Jv.Type = JTokenType.Integer OrElse Jv.Type = JTokenType.Float Then
                ValType = ConfigValueType.Number
                ValStr = Convert.ToString(Jv.Value, CultureInfo.InvariantCulture)
            End If
            Output.Add(New ConfigEntryItem With {
                .Key = PathPrefix,
                .Section = If(PathPrefix.Contains("."), PathPrefix.Substring(0, PathPrefix.LastIndexOf("."c)), "root"),
                .RawValue = ValStr,
                .OriginalRawValue = ValStr,
                .ValueType = ValType,
                .Format = "json"
            })
        End If
    End Sub

    Private Function ParseLineConfigEntries(Content As String, Format As String) As List(Of ConfigEntryItem)
        Dim Entries As New List(Of ConfigEntryItem)
        Dim Lines = Content.Replace(vbCrLf, vbLf).Split({vbLf}, StringSplitOptions.None)
        Dim CurrentSection = ""
        Dim PendingComments As New List(Of String)

        For i = 0 To Lines.Length - 1
            Dim RawLine = Lines(i)
            Dim Trimmed = RawLine.Trim()
            If String.IsNullOrEmpty(Trimmed) Then
                PendingComments.Clear()
                Continue For
            End If
            If Trimmed.StartsWith("#") OrElse Trimmed.StartsWith(";") OrElse Trimmed.StartsWith("//") Then
                Dim CommentBody = Trimmed.TrimStart("#"c, ";"c, "/"c).Trim()
                If Not String.IsNullOrEmpty(CommentBody) Then PendingComments.Add(CommentBody)
                Continue For
            End If
            If Trimmed.StartsWith("[") AndAlso Trimmed.EndsWith("]") AndAlso Not Trimmed.Contains("=") Then
                CurrentSection = Trimmed.Trim("["c, "]"c).Trim()
                PendingComments.Clear()
                Continue For
            End If

            ' Forge .cfg S:/B:/I:/D: 类型语法
            Dim CfgMatch = CfgTypedLineRegex.Match(RawLine)
            If CfgMatch.Success Then
                Dim Kind = CfgMatch.Groups(1).Value.ToUpperInvariant()
                Dim KeyName = CfgMatch.Groups(2).Value.Trim(""""c, " "c)
                Dim ValStr = UnquoteValue(CfgMatch.Groups(3).Value.Trim())
                Dim Vt = ConfigValueType.[String]
                If Kind = "B" Then Vt = ConfigValueType.[Boolean]
                If Kind = "I" OrElse Kind = "D" Then Vt = ConfigValueType.Number
                Entries.Add(New ConfigEntryItem With {
                    .Key = KeyName,
                    .Section = CurrentSection,
                    .RawValue = ValStr,
                    .OriginalRawValue = ValStr,
                    .ValueType = Vt,
                    .Comment = String.Join(" ", PendingComments.Take(2)),
                    .LineIndex = i,
                    .Format = Format
                })
                PendingComments.Clear()
                Continue For
            End If

            ' 标准 key = value 或 key: value（仅当不是大括号开头的多行结构时）
            Dim EqIdx = RawLine.IndexOf("="c)
            If EqIdx <= 0 AndAlso (Format = "properties" OrElse Format = "json5") Then
                EqIdx = RawLine.IndexOf(":"c)
            End If
            If EqIdx > 0 Then
                Dim Left = RawLine.Substring(0, EqIdx).Trim().Trim(""""c, "'"c)
                If String.IsNullOrWhiteSpace(Left) OrElse Left.Contains("{") Then
                    PendingComments.Clear()
                    Continue For
                End If
                Dim RightAndComment = SplitValueAndInlineComment(RawLine.Substring(EqIdx + 1).Trim())
                Dim CleanVal = UnquoteValue(RightAndComment.ValuePart.TrimEnd(","c))
                ' 跳过多行数组开头 "["
                If CleanVal.StartsWith("[") AndAlso Not CleanVal.EndsWith("]") Then
                    PendingComments.Clear()
                    Continue For
                End If
                Dim Vt = InferValueType(CleanVal)
                Dim Note = If(Not String.IsNullOrEmpty(RightAndComment.InlineComment), RightAndComment.InlineComment, String.Join(" ", PendingComments.Take(2)))
                Entries.Add(New ConfigEntryItem With {
                    .Key = Left,
                    .Section = CurrentSection,
                    .RawValue = CleanVal,
                    .OriginalRawValue = CleanVal,
                    .ValueType = Vt,
                    .Comment = Note,
                    .LineIndex = i,
                    .Format = Format
                })
                PendingComments.Clear()
            End If
        Next
        Return Entries
    End Function

    ''' <summary>
    ''' 保存修改后的配置项（写入前自动创建 .bak 备份），返回实际修改的条目数。
    ''' </summary>
    Public Function SaveConfigEntriesWithBackup(FilePath As String, Entries As IEnumerable(Of ConfigEntryItem)) As Integer
        If String.IsNullOrWhiteSpace(FilePath) OrElse Not File.Exists(FilePath) Then Throw New FileNotFoundException("找不到配置文件", FilePath)
        Dim Changed = Entries.Where(Function(e) Not String.Equals(e.RawValue, e.OriginalRawValue, StringComparison.Ordinal)).ToList()
        If Changed.Count = 0 Then Return 0

        File.Copy(FilePath, FilePath & ".bak", True)

        Dim Ext = Path.GetExtension(FilePath).ToLowerInvariant()
        If Ext = ".json" Then
            Try
                Dim Root = JToken.Parse(File.ReadAllText(FilePath, Encoding.UTF8))
                Dim Applied = 0
                For Each Entry In Changed
                    Dim TargetToken = SelectJsonPropertyParentAndKey(Root, Entry.Key)
                    If TargetToken.Parent IsNot Nothing Then
                        TargetToken.Parent(TargetToken.PropName) = ConvertValueToJToken(Entry.RawValue, Entry.ValueType)
                        Applied += 1
                    End If
                Next
                If Applied > 0 Then
                    File.WriteAllText(FilePath, Root.ToString(Formatting.Indented), Utf8NoBom)
                    For Each Entry In Changed
                        Entry.OriginalRawValue = Entry.RawValue
                    Next
                    Return Applied
                End If
            Catch
            End Try
        End If

        Dim RawText = File.ReadAllText(FilePath, Encoding.UTF8)
        Dim Eol = If(RawText.Contains(vbCrLf), vbCrLf, vbLf)
        Dim Lines = RawText.Replace(vbCrLf, vbLf).Split({vbLf}, StringSplitOptions.None)
        Dim UpdatedCount = 0

        For Each Entry In Changed
            If Entry.LineIndex < 0 OrElse Entry.LineIndex >= Lines.Length Then Continue For
            Dim OrigLine = Lines(Entry.LineIndex)
            Dim EqIdx = OrigLine.IndexOf("="c)
            Dim SepChar = "="c
            If EqIdx <= 0 AndAlso (Entry.Format = "properties" OrElse Entry.Format = "json5") Then
                EqIdx = OrigLine.IndexOf(":"c)
                SepChar = ":"c
            End If
            If EqIdx <= 0 Then Continue For

            Dim LeftPart = OrigLine.Substring(0, EqIdx + 1)
            Dim RightRaw = OrigLine.Substring(EqIdx + 1)
            Dim RightInfo = SplitValueAndInlineComment(RightRaw.Trim())
            Dim HadTrailingComma = RightInfo.ValuePart.Trim().EndsWith(",")
            Dim HadQuotes = RightInfo.ValuePart.Trim().StartsWith("""")
            Dim FormattedVal = FormatValueForWrite(Entry.RawValue, Entry.ValueType, HadQuotes OrElse Entry.Format = "toml" OrElse Entry.Format = "json5")
            If HadTrailingComma Then FormattedVal &= ","
            Dim CommentMarker = If(Entry.Format = "json5", " // ", " # ")
            Dim CommentSuffix = If(String.IsNullOrEmpty(RightInfo.InlineComment), "", CommentMarker & RightInfo.InlineComment)
            Lines(Entry.LineIndex) = $"{LeftPart} {FormattedVal}{CommentSuffix}"
            Entry.OriginalRawValue = Entry.RawValue
            UpdatedCount += 1
        Next

        File.WriteAllText(FilePath, String.Join(Eol, Lines), Utf8NoBom)
        Return UpdatedCount
    End Function

    ''' <summary>
    ''' 从 .bak 备份还原配置文件。
    ''' </summary>
    Public Function RestoreConfigBackup(FilePath As String) As Boolean
        Dim BakPath = FilePath & ".bak"
        If Not File.Exists(BakPath) Then Return False
        File.Copy(BakPath, FilePath, True)
        Return True
    End Function

    Private Function SelectJsonPropertyParentAndKey(Root As JToken, DottedKey As String) As (Parent As JObject, PropName As String)
        Dim Parts = DottedKey.Split("."c)
        Dim Current As JToken = Root
        For i = 0 To Parts.Length - 2
            If Not (TypeOf Current Is JObject) Then Return (Nothing, "")
            Current = CType(Current, JObject)(Parts(i))
            If Current Is Nothing Then Return (Nothing, "")
        Next
        If TypeOf Current Is JObject Then
            Return (CType(Current, JObject), Parts(Parts.Length - 1))
        End If
        Return (Nothing, "")
    End Function

    Private Function ConvertValueToJToken(RawVal As String, Vt As ConfigValueType) As JToken
        If Vt = ConfigValueType.[Boolean] Then
            Dim B As Boolean
            If Boolean.TryParse(RawVal, B) Then Return New JValue(B)
        ElseIf Vt = ConfigValueType.Number Then
            Dim L As Long
            If Long.TryParse(RawVal, NumberStyles.Integer, CultureInfo.InvariantCulture, L) Then Return New JValue(L)
            Dim D As Double
            If Double.TryParse(RawVal, NumberStyles.Float, CultureInfo.InvariantCulture, D) Then Return New JValue(D)
        End If
        Return New JValue(If(RawVal, ""))
    End Function

    Private Function InferValueType(ValStr As String) As ConfigValueType
        If String.Equals(ValStr, "true", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(ValStr, "false", StringComparison.OrdinalIgnoreCase) Then
            Return ConfigValueType.[Boolean]
        End If
        Dim Num As Double
        If Double.TryParse(ValStr, NumberStyles.Float, CultureInfo.InvariantCulture, Num) Then
            Return ConfigValueType.Number
        End If
        Return ConfigValueType.[String]
    End Function

    Private Function SplitValueAndInlineComment(Text As String) As (ValuePart As String, InlineComment As String)
        Dim InQuote As Boolean = False
        Dim QuoteChar As Char = ChrW(0)
        For i = 0 To Text.Length - 1
            Dim Ch = Text(i)
            If InQuote Then
                If Ch = QuoteChar AndAlso (i = 0 OrElse Text(i - 1) <> "\"c) Then InQuote = False
            Else
                If Ch = """"c OrElse Ch = "'"c Then
                    InQuote = True
                    QuoteChar = Ch
                ElseIf Ch = "#"c Then
                    Return (Text.Substring(0, i).Trim(), Text.Substring(i + 1).Trim())
                End If
            End If
        Next
        Return (Text.Trim(), "")
    End Function

    Private Function UnquoteValue(ValStr As String) As String
        Dim T = ValStr.Trim()
        If T.Length >= 2 AndAlso ((T.StartsWith("""") AndAlso T.EndsWith("""")) OrElse (T.StartsWith("'") AndAlso T.EndsWith("'"))) Then
            Return T.Substring(1, T.Length - 2)
        End If
        Return T
    End Function

    Private Function FormatValueForWrite(ValStr As String, Vt As ConfigValueType, QuoteStrings As Boolean) As String
        If Vt = ConfigValueType.[Boolean] Then
            Return If(String.Equals(ValStr.Trim(), "true", StringComparison.OrdinalIgnoreCase), "true", "false")
        End If
        If Vt = ConfigValueType.Number Then
            Dim D As Double
            If Double.TryParse(ValStr.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, D) Then
                Return ValStr.Trim()
            End If
        End If
        Dim Clean = If(ValStr, "").Replace(vbCr, "").Replace(vbLf, "")
        If QuoteStrings Then Return """" & Clean.Replace("""", "\""") & """"
        Return Clean
    End Function

End Module
