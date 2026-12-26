' SPDX-License-Identifier: MIT
' Copyright (c) 2026 Luo-Jacob / PCL Linking Contributors
' Universal options.txt gameplay/keybind template extractor & safe merger (no UI dependencies).

Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Text

Public Module OptionsTemplateCore

    Private ReadOnly Utf8NoBom As New UTF8Encoding(False)

    Private ReadOnly SyncKeysExact As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        "fov", "mouseSensitivity", "invertYMouse", "autoJump", "toggleCrouch", "toggleSprint",
        "guiScale", "lang", "gamma", "renderDistance", "simulationDistance", "maxFps",
        "enableVsync", "particles", "narrator", "subtitles", "showSubtitles", "rawMouseInput",
        "discrete_mouse_scroll", "mouseWheelSensitivity", "bobView", "attackIndicator",
        "directionalAudio", "chatScale", "chatOpacity", "chatHeightFocused", "chatWidth",
        "autoSuggestions", "reducedDebugInfo", "entityShadows", "renderClouds", "mipmapLevels",
        "biomeBlendRadius", "ao", "graphicsMode", "prioritizeChunkUpdates", "fullscreen",
        "operatorItemsTab"
    }

    Private ReadOnly ExcludedInstanceSpecificKeys As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        "resourcePacks", "incompatibleResourcePacks", "lastServer", "overrideWidth", "overrideHeight",
        "fullscreenResolution", "tutorialStep", "version", "soundDevice"
    }

    ''' <summary>
    ''' 判断 options.txt 中的键是否属于通用玩家设置（键位、音量、视角、语言、通用画质），排除实例专有项。
    ''' </summary>
    Public Function IsTemplateSyncKey(KeyName As String) As Boolean
        If String.IsNullOrWhiteSpace(KeyName) Then Return False
        Dim K = KeyName.Trim()
        If ExcludedInstanceSpecificKeys.Contains(K) Then Return False
        If K.StartsWith("key_", StringComparison.OrdinalIgnoreCase) Then Return True
        If K.StartsWith("soundCategory_", StringComparison.OrdinalIgnoreCase) Then Return True
        Return SyncKeysExact.Contains(K)
    End Function

    ''' <summary>
    ''' 从完整 options.txt 文本中提取通用可同步键值模板。
    ''' </summary>
    Public Function ExtractTemplateFromOptionsText(OptionsContent As String) As String
        If String.IsNullOrWhiteSpace(OptionsContent) Then Return ""
        Dim Lines As New List(Of String)
        Using Sr As New StringReader(OptionsContent)
            Dim Line As String = Sr.ReadLine()
            While Line IsNot Nothing
                Dim SepIdx = Line.IndexOf(":"c)
                If SepIdx > 0 Then
                    Dim Key = Line.Substring(0, SepIdx).Trim()
                    If IsTemplateSyncKey(Key) Then
                        Lines.Add($"{Key}:{Line.Substring(SepIdx + 1)}")
                    End If
                End If
                Line = Sr.ReadLine()
            End While
        End Using
        Return String.Join(Environment.NewLine, Lines)
    End Function

    ''' <summary>
    ''' 将模板键值安全合并到目标实例的 options.txt 内容中（保留实例原有的资源包与服务器等独有字段）。
    ''' </summary>
    Public Function MergeTemplateIntoOptionsText(ExistingContent As String, TemplateContent As String) As (MergedText As String, UpdatedCount As Integer)
        Dim TemplateMap As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        If Not String.IsNullOrWhiteSpace(TemplateContent) Then
            Using Sr As New StringReader(TemplateContent)
                Dim Line As String = Sr.ReadLine()
                While Line IsNot Nothing
                    Dim SepIdx = Line.IndexOf(":"c)
                    If SepIdx > 0 Then
                        Dim Key = Line.Substring(0, SepIdx).Trim()
                        If IsTemplateSyncKey(Key) Then
                            TemplateMap(Key) = Line.Substring(SepIdx + 1)
                        End If
                    End If
                    Line = Sr.ReadLine()
                End While
            End Using
        End If
        If TemplateMap.Count = 0 Then Return (If(ExistingContent, ""), 0)

        Dim OutputLines As New List(Of String)
        Dim AppliedKeys As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim UpdatedCount As Integer = 0

        If Not String.IsNullOrWhiteSpace(ExistingContent) Then
            Using Sr As New StringReader(ExistingContent)
                Dim Line As String = Sr.ReadLine()
                While Line IsNot Nothing
                    Dim SepIdx = Line.IndexOf(":"c)
                    If SepIdx > 0 Then
                        Dim Key = Line.Substring(0, SepIdx).Trim()
                        Dim NewVal As String = Nothing
                        If TemplateMap.TryGetValue(Key, NewVal) Then
                            OutputLines.Add($"{Key}:{NewVal}")
                            AppliedKeys.Add(Key)
                            UpdatedCount += 1
                            Line = Sr.ReadLine()
                            Continue While
                        End If
                    End If
                    OutputLines.Add(Line)
                    Line = Sr.ReadLine()
                End While
            End Using
        End If

        For Each Pair In TemplateMap
            If Not AppliedKeys.Contains(Pair.Key) Then
                OutputLines.Add($"{Pair.Key}:{Pair.Value}")
                UpdatedCount += 1
            End If
        Next

        Return (String.Join(Environment.NewLine, OutputLines) & Environment.NewLine, UpdatedCount)
    End Function

    ''' <summary>
    ''' 从指定实例读取 options.txt 并提取通用模板文本，同时返回提取的键数量。
    ''' </summary>
    Public Function ReadInstanceTemplate(InstanceIndieDir As String) As (TemplateText As String, KeyCount As Integer)
        If String.IsNullOrWhiteSpace(InstanceIndieDir) Then Return ("", 0)
        Dim OptPath = Path.Combine(InstanceIndieDir, "options.txt")
        If Not File.Exists(OptPath) Then Return ("", 0)
        Dim Extracted = ExtractTemplateFromOptionsText(File.ReadAllText(OptPath, Encoding.UTF8))
        If String.IsNullOrWhiteSpace(Extracted) Then Return ("", 0)
        Dim Count = Extracted.Split({vbCrLf, vbLf}, StringSplitOptions.RemoveEmptyEntries).Length
        Return (Extracted, Count)
    End Function

    ''' <summary>
    ''' 将模板文本套用到目标实例目录（若不存在 options.txt 则直接生成）。
    ''' </summary>
    Public Function ApplyTemplateToInstanceDir(InstanceIndieDir As String, TemplateContent As String) As Integer
        If String.IsNullOrWhiteSpace(InstanceIndieDir) OrElse String.IsNullOrWhiteSpace(TemplateContent) Then Return 0
        Directory.CreateDirectory(InstanceIndieDir)
        Dim OptPath = Path.Combine(InstanceIndieDir, "options.txt")
        Dim Existing = If(File.Exists(OptPath), File.ReadAllText(OptPath, Encoding.UTF8), "")
        Dim Merged = MergeTemplateIntoOptionsText(Existing, TemplateContent)
        If Merged.UpdatedCount > 0 Then
            File.WriteAllText(OptPath, Merged.MergedText, Utf8NoBom)
        End If
        Return Merged.UpdatedCount
    End Function

End Module
