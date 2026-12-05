Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.IO
Imports System.Text
Imports System.Windows.Media
Imports System.Windows.Media.Imaging

''' <summary>
''' 本地图片转 Minecraft 地图画 / 像素画、材料统计以及 .litematic（Litematica v6 投影）与 .nbt 结构导出模块。
''' </summary>
Public Module MapArtSchematicCore

    Public Class MapArtBlock
        Public Property NameZh As String
        Public Property BlockId As String
        Public Property R As Byte
        Public Property G As Byte
        Public Property B As Byte
        Public Property SurvivalFriendly As Boolean

        Public Sub New(nameZh As String, blockId As String, r As Byte, g As Byte, b As Byte, Optional survivalFriendly As Boolean = True)
            Me.NameZh = nameZh
            Me.BlockId = blockId
            Me.R = r
            Me.G = g
            Me.B = b
            Me.SurvivalFriendly = survivalFriendly
        End Sub
    End Class

    Public Class MapArtResult
        Public Property Width As Integer
        Public Property Height As Integer
        Public Property PreviewBitmap As WriteableBitmap
        Public Property Grid As Integer(,) '索引指向 Palette
        Public Property Palette As New List(Of MapArtBlock)
        Public Property Counts As New Dictionary(Of Integer, Integer) 'PaletteIndex -> Count
    End Class

    Public ReadOnly FullPalette As List(Of MapArtBlock) = New List(Of MapArtBlock) From {
        New MapArtBlock("白色羊毛", "minecraft:white_wool", 233, 236, 236, True),
        New MapArtBlock("淡灰色羊毛", "minecraft:light_gray_wool", 142, 142, 134, True),
        New MapArtBlock("灰色羊毛", "minecraft:gray_wool", 62, 68, 71, True),
        New MapArtBlock("黑色羊毛", "minecraft:black_wool", 20, 21, 25, True),
        New MapArtBlock("棕色羊毛", "minecraft:brown_wool", 114, 71, 40, True),
        New MapArtBlock("红色羊毛", "minecraft:red_wool", 161, 39, 34, True),
        New MapArtBlock("橙色羊毛", "minecraft:orange_wool", 240, 118, 19, True),
        New MapArtBlock("黄色羊毛", "minecraft:yellow_wool", 248, 198, 39, True),
        New MapArtBlock("黄绿色羊毛", "minecraft:lime_wool", 112, 185, 25, True),
        New MapArtBlock("绿色羊毛", "minecraft:green_wool", 84, 109, 27, True),
        New MapArtBlock("青色羊毛", "minecraft:cyan_wool", 21, 137, 145, True),
        New MapArtBlock("淡蓝色羊毛", "minecraft:light_blue_wool", 58, 175, 217, True),
        New MapArtBlock("蓝色羊毛", "minecraft:blue_wool", 53, 57, 157, True),
        New MapArtBlock("紫色羊毛", "minecraft:purple_wool", 121, 42, 172, True),
        New MapArtBlock("品红色羊毛", "minecraft:magenta_wool", 189, 68, 179, True),
        New MapArtBlock("粉红色羊毛", "minecraft:pink_wool", 237, 141, 172, True),
        New MapArtBlock("白色混凝土", "minecraft:white_concrete", 207, 213, 214, True),
        New MapArtBlock("淡灰色混凝土", "minecraft:light_gray_concrete", 125, 125, 115, True),
        New MapArtBlock("灰色混凝土", "minecraft:gray_concrete", 54, 57, 61, True),
        New MapArtBlock("黑色混凝土", "minecraft:black_concrete", 8, 10, 15, True),
        New MapArtBlock("棕色混凝土", "minecraft:brown_concrete", 96, 59, 31, True),
        New MapArtBlock("红色混凝土", "minecraft:red_concrete", 142, 32, 32, True),
        New MapArtBlock("橙色混凝土", "minecraft:orange_concrete", 224, 97, 0, True),
        New MapArtBlock("黄色混凝土", "minecraft:yellow_concrete", 240, 175, 21, True),
        New MapArtBlock("黄绿色混凝土", "minecraft:lime_concrete", 94, 168, 24, True),
        New MapArtBlock("绿色混凝土", "minecraft:green_concrete", 73, 91, 36, True),
        New MapArtBlock("青色混凝土", "minecraft:cyan_concrete", 21, 119, 136, True),
        New MapArtBlock("淡蓝色混凝土", "minecraft:light_blue_concrete", 35, 137, 198, True),
        New MapArtBlock("蓝色混凝土", "minecraft:blue_concrete", 44, 46, 143, True),
        New MapArtBlock("紫色混凝土", "minecraft:purple_concrete", 100, 31, 156, True),
        New MapArtBlock("品红色混凝土", "minecraft:magenta_concrete", 169, 48, 159, True),
        New MapArtBlock("粉红色混凝土", "minecraft:pink_concrete", 213, 101, 142, True),
        New MapArtBlock("白桦木板", "minecraft:birch_planks", 192, 175, 121, True),
        New MapArtBlock("橡木木板", "minecraft:oak_planks", 162, 130, 78, True),
        New MapArtBlock("云杉木板", "minecraft:spruce_planks", 114, 84, 48, True),
        New MapArtBlock("深色橡木木板", "minecraft:dark_oak_planks", 66, 43, 20, True),
        New MapArtBlock("圆石", "minecraft:cobblestone", 127, 127, 127, True),
        New MapArtBlock("砂岩", "minecraft:sandstone", 216, 203, 155, True),
        New MapArtBlock("红砂岩", "minecraft:red_sandstone", 186, 99, 29, True),
        New MapArtBlock("海晶石", "minecraft:prismarine", 99, 156, 151, False),
        New MapArtBlock("金块", "minecraft:gold_block", 246, 208, 61, False),
        New MapArtBlock("钻石块", "minecraft:diamond_block", 98, 237, 228, False),
        New MapArtBlock("绿宝石块", "minecraft:emerald_block", 42, 203, 87, False),
        New MapArtBlock("青金石块", "minecraft:lapis_block", 30, 67, 140, False),
        New MapArtBlock("下界岩", "minecraft:netherrack", 97, 38, 38, True),
        New MapArtBlock("紫珀块", "minecraft:purpur_block", 169, 125, 169, False),
        New MapArtBlock("陶瓦", "minecraft:terracotta", 152, 93, 67, True)
    }

    Private Function FindNearestPaletteIndex(r As Integer, g As Integer, b As Integer, palette As List(Of MapArtBlock)) As Integer
        Dim BestIdx As Integer = 0
        Dim BestDist As Long = Long.MaxValue
        For i As Integer = 0 To palette.Count - 1
            Dim P = palette(i)
            Dim Dr As Long = r - CInt(P.R)
            Dim Dg As Long = g - CInt(P.G)
            Dim Db As Long = b - CInt(P.B)
            Dim Dist As Long = Dr * Dr * 2L + Dg * Dg * 4L + Db * Db * 3L
            If Dist < BestDist Then
                BestDist = Dist
                BestIdx = i
            End If
        Next
        Return BestIdx
    End Function

    Public Function ConvertImageToMapArt(ImagePath As String, WidthBlocks As Integer, HeightBlocks As Integer,
                                         SurvivalOnly As Boolean, UseDithering As Boolean) As MapArtResult
        If String.IsNullOrWhiteSpace(ImagePath) OrElse Not File.Exists(ImagePath) Then
            Throw New FileNotFoundException("找不到源图片文件", ImagePath)
        End If
        WidthBlocks = Math.Max(8, Math.Min(512, WidthBlocks))
        HeightBlocks = Math.Max(8, Math.Min(512, HeightBlocks))

        Dim ActivePalette = If(SurvivalOnly, FullPalette.Where(Function(p) p.SurvivalFriendly).ToList(), FullPalette.ToList())
        Dim Result As New MapArtResult With {
            .Width = WidthBlocks,
            .Height = HeightBlocks,
            .Palette = ActivePalette
        }
        Dim Grid(WidthBlocks - 1, HeightBlocks - 1) As Integer
        Dim RgbBuf(WidthBlocks - 1, HeightBlocks - 1, 2) As Double

        Using SrcBmp As New System.Drawing.Bitmap(ImagePath),
              Scaled As New System.Drawing.Bitmap(WidthBlocks, HeightBlocks, System.Drawing.Imaging.PixelFormat.Format32bppArgb)
            Using G = System.Drawing.Graphics.FromImage(Scaled)
                G.InterpolationMode = InterpolationMode.HighQualityBicubic
                G.Clear(System.Drawing.Color.White)
                G.DrawImage(SrcBmp, 0, 0, WidthBlocks, HeightBlocks)
            End Using

            For z As Integer = 0 To HeightBlocks - 1
                For x As Integer = 0 To WidthBlocks - 1
                    Dim Px = Scaled.GetPixel(x, z)
                    Dim AlphaFactor = Px.A / 255.0
                    RgbBuf(x, z, 0) = Px.R * AlphaFactor + 255.0 * (1.0 - AlphaFactor)
                    RgbBuf(x, z, 1) = Px.G * AlphaFactor + 255.0 * (1.0 - AlphaFactor)
                    RgbBuf(x, z, 2) = Px.B * AlphaFactor + 255.0 * (1.0 - AlphaFactor)
                Next
            Next
        End Using

        Dim Wb As New WriteableBitmap(WidthBlocks, HeightBlocks, 96, 96, PixelFormats.Bgra32, Nothing)
        Dim Pixels(WidthBlocks * HeightBlocks * 4 - 1) As Byte

        For z As Integer = 0 To HeightBlocks - 1
            For x As Integer = 0 To WidthBlocks - 1
                Dim OldR = Math.Max(0, Math.Min(255, CInt(Math.Round(RgbBuf(x, z, 0)))))
                Dim OldG = Math.Max(0, Math.Min(255, CInt(Math.Round(RgbBuf(x, z, 1)))))
                Dim OldB = Math.Max(0, Math.Min(255, CInt(Math.Round(RgbBuf(x, z, 2)))))
                Dim Idx = FindNearestPaletteIndex(OldR, OldG, OldB, ActivePalette)
                Grid(x, z) = Idx
                Dim Chosen = ActivePalette(Idx)

                Dim Cnt As Integer = 0
                Result.Counts.TryGetValue(Idx, Cnt)
                Result.Counts(Idx) = Cnt + 1

                Dim POff = (z * WidthBlocks + x) * 4
                Pixels(POff + 0) = Chosen.B
                Pixels(POff + 1) = Chosen.G
                Pixels(POff + 2) = Chosen.R
                Pixels(POff + 3) = 255

                If UseDithering Then
                    Dim ErrR = RgbBuf(x, z, 0) - Chosen.R
                    Dim ErrG = RgbBuf(x, z, 1) - Chosen.G
                    Dim ErrB = RgbBuf(x, z, 2) - Chosen.B
                    If x + 1 < WidthBlocks Then
                        RgbBuf(x + 1, z, 0) += ErrR * (7.0 / 16.0)
                        RgbBuf(x + 1, z, 1) += ErrG * (7.0 / 16.0)
                        RgbBuf(x + 1, z, 2) += ErrB * (7.0 / 16.0)
                    End If
                    If z + 1 < HeightBlocks Then
                        If x - 1 >= 0 Then
                            RgbBuf(x - 1, z + 1, 0) += ErrR * (3.0 / 16.0)
                            RgbBuf(x - 1, z + 1, 1) += ErrG * (3.0 / 16.0)
                            RgbBuf(x - 1, z + 1, 2) += ErrB * (3.0 / 16.0)
                        End If
                        RgbBuf(x, z + 1, 0) += ErrR * (5.0 / 16.0)
                        RgbBuf(x, z + 1, 1) += ErrG * (5.0 / 16.0)
                        RgbBuf(x, z + 1, 2) += ErrB * (5.0 / 16.0)
                        If x + 1 < WidthBlocks Then
                            RgbBuf(x + 1, z + 1, 0) += ErrR * (1.0 / 16.0)
                            RgbBuf(x + 1, z + 1, 1) += ErrG * (1.0 / 16.0)
                            RgbBuf(x + 1, z + 1, 2) += ErrB * (1.0 / 16.0)
                        End If
                    End If
                End If
            Next
        Next

        Wb.WritePixels(New Int32Rect(0, 0, WidthBlocks, HeightBlocks), Pixels, WidthBlocks * 4, 0)
        Wb.Freeze()
        Result.PreviewBitmap = Wb
        Result.Grid = Grid
        Return Result
    End Function

    Public Function FormatMaterialListText(Res As MapArtResult) As String
        If Res Is Nothing Then Return ""
        Dim Sb As New StringBuilder()
        Dim Total = Res.Width * Res.Height
        Sb.AppendLine($"PCL Linking 地图画/像素画材料清单（尺寸：{Res.Width} × {Res.Height}，共 {Total} 个方块）")
        Sb.AppendLine(New String("-"c, 60))
        For Each Kv In Res.Counts.OrderByDescending(Function(p) p.Value)
            Dim B = Res.Palette(Kv.Key)
            Dim Count = Kv.Value
            Dim Shulkers = Count \ 1728
            Dim Stacks = (Count Mod 1728) \ 64
            Dim RemBlocks = Count Mod 64
            Dim DetailParts As New List(Of String)
            If Shulkers > 0 Then DetailParts.Add($"{Shulkers} 潜影盒")
            If Stacks > 0 Then DetailParts.Add($"{Stacks} 组")
            If RemBlocks > 0 OrElse DetailParts.Count = 0 Then DetailParts.Add($"{RemBlocks} 个")
            Sb.AppendLine($"{B.NameZh} ({B.BlockId}): {Count} 块 = {String.Join(" ", DetailParts)}")
        Next
        Return Sb.ToString()
    End Function

    Private Function MakeCompound(ParamArray Entries() As NbtTag) As NbtTag
        Dim Dict As New Dictionary(Of String, NbtTag)(StringComparer.Ordinal)
        For Each E In Entries
            If E IsNot Nothing AndAlso E.Name IsNot Nothing Then Dict(E.Name) = E
        Next
        Return New NbtTag With {.Type = NbtTagType.Compound, .Value = Dict}
    End Function

    Private Function MakeList(Name As String, ElemType As NbtTagType, Items As IEnumerable(Of NbtTag)) As NbtTag
        Return New NbtTag With {
            .Type = NbtTagType.List,
            .Name = Name,
            .ListElementType = ElemType,
            .Value = Items.ToList()
        }
    End Function

    ''' <summary>
    ''' 导出标准 Litematica v6 (.litematic) 投影文件，可直接放入 .minecraft\schematics\ 在投影 Mod 中加载预览/自动建造。
    ''' </summary>
    Public Sub ExportToLitematic(Res As MapArtResult, OutPath As String, Optional SchematicName As String = "PCL_MapArt")
        If Res Is Nothing Then Throw New ArgumentNullException(NameOf(Res))
        Dim UsedIndices = Res.Counts.Keys.OrderBy(Function(i) i).ToList()
        'Litematica BlockStatePalette: index 0 固定为 minecraft:air
        Dim PaletteTags As New List(Of NbtTag) From {
            MakeCompound(New NbtTag With {.Type = NbtTagType.[String], .Name = "Name", .Value = "minecraft:air"})
        }
        Dim PaletteMap As New Dictionary(Of Integer, Integer)
        For i As Integer = 0 To UsedIndices.Count - 1
            Dim OrigIdx = UsedIndices(i)
            PaletteMap(OrigIdx) = i + 1
            PaletteTags.Add(MakeCompound(
                New NbtTag With {.Type = NbtTagType.[String], .Name = "Name", .Value = Res.Palette(OrigIdx).BlockId}
            ))
        Next

        Dim TotalBlocks As Integer = Res.Width * Res.Height
        Dim BitsPerEntry As Integer = Math.Max(2, CInt(Math.Ceiling(Math.Log(PaletteTags.Count, 2.0))))
        Dim TotalBits As Long = CLng(TotalBlocks) * BitsPerEntry
        Dim LongCount As Integer = CInt((TotalBits + 63L) \ 64L)
        Dim ULongBuf(LongCount - 1) As ULong

        Dim LinearIdx As Integer = 0
        For z As Integer = 0 To Res.Height - 1
            For x As Integer = 0 To Res.Width - 1
                Dim PVal As ULong = CULng(PaletteMap(Res.Grid(x, z)))
                Dim StartBit As Long = CLng(LinearIdx) * BitsPerEntry
                Dim StartLong As Integer = CInt(StartBit \ 64L)
                Dim BitOffset As Integer = CInt(StartBit Mod 64L)
                ULongBuf(StartLong) = ULongBuf(StartLong) Or (PVal << BitOffset)
                If BitOffset + BitsPerEntry > 64 Then
                    ULongBuf(StartLong + 1) = ULongBuf(StartLong + 1) Or (PVal >> (64 - BitOffset))
                End If
                LinearIdx += 1
            Next
        Next

        Dim SignedLongs(LongCount - 1) As Long
        For i As Integer = 0 To LongCount - 1
            SignedLongs(i) = BitConverter.ToInt64(BitConverter.GetBytes(ULongBuf(i)), 0)
        Next

        Dim NowMs As Long = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        Dim MetadataTag = MakeCompound(
            New NbtTag With {.Type = NbtTagType.[String], .Name = "Name", .Value = If(String.IsNullOrWhiteSpace(SchematicName), "PCL_MapArt", SchematicName)},
            New NbtTag With {.Type = NbtTagType.[String], .Name = "Author", .Value = "PCL Linking"},
            New NbtTag With {.Type = NbtTagType.[String], .Name = "Description", .Value = $"{Res.Width}x{Res.Height} MapArt generated by PCL Linking"},
            New NbtTag With {.Type = NbtTagType.[Long], .Name = "TimeCreated", .Value = NowMs},
            New NbtTag With {.Type = NbtTagType.[Long], .Name = "TimeModified", .Value = NowMs},
            New NbtTag With {.Type = NbtTagType.[Int], .Name = "TotalVolume", .Value = TotalBlocks},
            New NbtTag With {.Type = NbtTagType.[Int], .Name = "TotalBlocks", .Value = TotalBlocks},
            New NbtTag With {.Type = NbtTagType.[Int], .Name = "RegionCount", .Value = 1},
            New NbtTag With {
                .Type = NbtTagType.Compound,
                .Name = "EnclosingSize",
                .Value = New Dictionary(Of String, NbtTag)(StringComparer.Ordinal) From {
                    {"x", New NbtTag With {.Type = NbtTagType.[Int], .Name = "x", .Value = Res.Width}},
                    {"y", New NbtTag With {.Type = NbtTagType.[Int], .Name = "y", .Value = 1}},
                    {"z", New NbtTag With {.Type = NbtTagType.[Int], .Name = "z", .Value = Res.Height}}
                }
            }
        )
        MetadataTag.Name = "Metadata"

        Dim MainRegion = MakeCompound(
            New NbtTag With {
                .Type = NbtTagType.Compound, .Name = "Position",
                .Value = New Dictionary(Of String, NbtTag)(StringComparer.Ordinal) From {
                    {"x", New NbtTag With {.Type = NbtTagType.[Int], .Name = "x", .Value = 0}},
                    {"y", New NbtTag With {.Type = NbtTagType.[Int], .Name = "y", .Value = 0}},
                    {"z", New NbtTag With {.Type = NbtTagType.[Int], .Name = "z", .Value = 0}}
                }
            },
            New NbtTag With {
                .Type = NbtTagType.Compound, .Name = "Size",
                .Value = New Dictionary(Of String, NbtTag)(StringComparer.Ordinal) From {
                    {"x", New NbtTag With {.Type = NbtTagType.[Int], .Name = "x", .Value = Res.Width}},
                    {"y", New NbtTag With {.Type = NbtTagType.[Int], .Name = "y", .Value = 1}},
                    {"z", New NbtTag With {.Type = NbtTagType.[Int], .Name = "z", .Value = Res.Height}}
                }
            },
            MakeList("BlockStatePalette", NbtTagType.Compound, PaletteTags),
            New NbtTag With {.Type = NbtTagType.LongArray, .Name = "BlockStates", .Value = SignedLongs},
            MakeList("Entities", NbtTagType.Compound, Array.Empty(Of NbtTag)()),
            MakeList("TileEntities", NbtTagType.Compound, Array.Empty(Of NbtTag)()),
            MakeList("PendingBlockTicks", NbtTagType.Compound, Array.Empty(Of NbtTag)()),
            MakeList("PendingFluidTicks", NbtTagType.Compound, Array.Empty(Of NbtTag)())
        )
        MainRegion.Name = "Main"

        Dim RegionsTag = MakeCompound(MainRegion)
        RegionsTag.Name = "Regions"

        Dim Root = MakeCompound(
            New NbtTag With {.Type = NbtTagType.[Int], .Name = "MinecraftDataVersion", .Value = 3953},
            New NbtTag With {.Type = NbtTagType.[Int], .Name = "Version", .Value = 6},
            New NbtTag With {.Type = NbtTagType.[Int], .Name = "SubVersion", .Value = 1},
            MetadataTag,
            RegionsTag
        )
        Root.Name = ""
        Dim ParentDir = Path.GetDirectoryName(OutPath)
        If Not String.IsNullOrWhiteSpace(ParentDir) Then Directory.CreateDirectory(ParentDir)
        ModNbt.WriteNbtFile(OutPath, Root, BackupOld:=False, Compress:=True)
    End Sub

    ''' <summary>
    ''' 导出原版结构方块可读取的 .nbt 结构文件。
    ''' </summary>
    Public Sub ExportToStructureNbt(Res As MapArtResult, OutPath As String)
        If Res Is Nothing Then Throw New ArgumentNullException(NameOf(Res))
        Dim UsedIndices = Res.Counts.Keys.OrderBy(Function(i) i).ToList()
        Dim PaletteTags As New List(Of NbtTag)
        Dim PaletteMap As New Dictionary(Of Integer, Integer)
        For i As Integer = 0 To UsedIndices.Count - 1
            Dim OrigIdx = UsedIndices(i)
            PaletteMap(OrigIdx) = i
            PaletteTags.Add(MakeCompound(
                New NbtTag With {.Type = NbtTagType.[String], .Name = "Name", .Value = Res.Palette(OrigIdx).BlockId}
            ))
        Next

        Dim BlockTags As New List(Of NbtTag)
        For z As Integer = 0 To Res.Height - 1
            For x As Integer = 0 To Res.Width - 1
                Dim PosList = MakeList("pos", NbtTagType.[Int], {
                    New NbtTag With {.Type = NbtTagType.[Int], .Value = x},
                    New NbtTag With {.Type = NbtTagType.[Int], .Value = 0},
                    New NbtTag With {.Type = NbtTagType.[Int], .Value = z}
                })
                BlockTags.Add(MakeCompound(
                    PosList,
                    New NbtTag With {.Type = NbtTagType.[Int], .Name = "state", .Value = PaletteMap(Res.Grid(x, z))}
                ))
            Next
        Next

        Dim SizeList = MakeList("size", NbtTagType.[Int], {
            New NbtTag With {.Type = NbtTagType.[Int], .Value = Res.Width},
            New NbtTag With {.Type = NbtTagType.[Int], .Value = 1},
            New NbtTag With {.Type = NbtTagType.[Int], .Value = Res.Height}
        })

        Dim Root = MakeCompound(
            New NbtTag With {.Type = NbtTagType.[Int], .Name = "DataVersion", .Value = 3953},
            SizeList,
            MakeList("palette", NbtTagType.Compound, PaletteTags),
            MakeList("blocks", NbtTagType.Compound, BlockTags),
            MakeList("entities", NbtTagType.Compound, Array.Empty(Of NbtTag)())
        )
        Root.Name = ""
        Dim ParentDir = Path.GetDirectoryName(OutPath)
        If Not String.IsNullOrWhiteSpace(ParentDir) Then Directory.CreateDirectory(ParentDir)
        ModNbt.WriteNbtFile(OutPath, Root, BackupOld:=False, Compress:=True)
    End Sub

End Module
