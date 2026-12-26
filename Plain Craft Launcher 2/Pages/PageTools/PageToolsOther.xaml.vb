Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media

Public Class PageToolsOther
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False
    Private IsApplyingFilterOrRestore As Boolean = False
    Private PendingExpandKey As String = Nothing

    Private ReadOnly ToolEntries As (Key As String, CardFunc As Func(Of PageToolsOther, MyCard), Title As String, Keywords As String)() = {
        ("skin3d", Function(p) p.CardOtherSkin3D, "皮肤 3D 预览", "皮肤 3d 预览 披风 动作 模型 skin cape player 3d"),
        ("resourcemerge", Function(p) p.CardOtherResourceMerge, "资源包合并", "资源包 资源包 合并 去重 冲突 打包 resourcepack merge zip"),
        ("coord", Function(p) p.CardOtherCoord, "主世界 / 下界坐标与区块换算", "坐标 下界 主世界 区块 区域 coord nether chunk region"),
        ("distance", Function(p) p.CardOtherDistance, "两点坐标测距", "测距 距离 坐标 直线 曼哈顿 等效下界 distance"),
        ("storage", Function(p) p.CardOtherStorage, "方块与箱盒 / 潜影盒换算", "潜影盒 箱盒 大箱子 方块 组 换算 shulker box stack"),
        ("circle", Function(p) p.CardOtherCircle, "圆 / 椭圆像素网格生成器", "圆 椭圆 像素 网格 建筑 圆环 circle ellipse pixel grid"),
        ("motd", Function(p) p.CardOtherMotd, "彩色文字 / MOTD / Hex 渐变生成", "motd 彩色 文字 hex 渐变 颜色 服务端 color gradient text"),
        ("uuid", Function(p) p.CardOtherUuid, "正版 / 离线 UUID 查询", "uuid 正版 离线 玩家 皮肤 查询 mojang offline uuid"),
        ("mapart", Function(p) p.CardOtherMapArt, "图片转地图画 / .litematic 投影", "地图画 投影 litematic litematica nbt 像素画 结构 mapart schematic"),
        ("audiopack", Function(p) p.CardOtherAudioPack, "自定义音频转唱片资源包", "音频 唱片 音乐 资源包 ogg ffmpeg 资源包 music disc resourcepack audio")
    }

    Private Sub PageToolsOther_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        If Not IsFirstLoaded Then
            IsFirstLoaded = True
            RestoreRememberedExpandedCards()
        End If
        If Not String.IsNullOrWhiteSpace(PendingExpandKey) Then
            Dim KeyToExpand = PendingExpandKey
            PendingExpandKey = Nothing
            ExpandSection(KeyToExpand)
        End If
    End Sub

    Private Function GetCardByKey(Key As String) As MyCard
        For Each Item In ToolEntries
            If String.Equals(Item.Key, Key, StringComparison.OrdinalIgnoreCase) Then
                Return Item.CardFunc(Me)
            End If
        Next
        Return Nothing
    End Function

    Private Sub RestoreRememberedExpandedCards()
        Dim Raw = If(Settings.Get(Of String)("ToolsOtherExpandedKeys"), "").Trim()
        Dim Remembered As New HashSet(Of String)(
            Raw.Split({","c, ";"c}, StringSplitOptions.RemoveEmptyEntries).Select(Function(s) s.Trim().ToLowerInvariant()),
            StringComparer.OrdinalIgnoreCase)
        IsApplyingFilterOrRestore = True
        Try
            For Each Item In ToolEntries
                Dim Card = Item.CardFunc(Me)
                If Card Is Nothing Then Continue For
                Dim ShouldExpand = Remembered.Contains(Item.Key)
                If ShouldExpand Then
                    EnsureSectionMounted(Item.Key)
                    Card.IsSwapped = False
                Else
                    Card.IsSwapped = True
                End If
                Card.TriggerForceResize()
            Next
        Finally
            IsApplyingFilterOrRestore = False
        End Try
    End Sub

    Private Sub SaveExpandedKeys()
        If IsApplyingFilterOrRestore Then Return
        If SearchToolsBox IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(SearchToolsBox.Text) Then Return
        Dim Expanded As New List(Of String)
        For Each Item In ToolEntries
            Dim Card = Item.CardFunc(Me)
            If Card IsNot Nothing AndAlso Not Card.IsSwapped Then
                Expanded.Add(Item.Key)
            End If
        Next
        Settings.Set("ToolsOtherExpandedKeys", String.Join(",", Expanded))
    End Sub

    Private Sub SearchToolsBox_TextChanged() Handles SearchToolsBox.TextChanged
        ApplyToolFilter(If(SearchToolsBox.Text, ""))
    End Sub

    Private Sub ApplyToolFilter(RawQuery As String)
        Dim Tokens = If(RawQuery, "").Trim().ToLowerInvariant().Split({" "c, "　"c}, StringSplitOptions.RemoveEmptyEntries)
        IsApplyingFilterOrRestore = True
        Try
            If Tokens.Length = 0 Then
                For Each Item In ToolEntries
                    Dim Card = Item.CardFunc(Me)
                    If Card IsNot Nothing Then Card.Visibility = Visibility.Visible
                Next
                LabToolsSearchEmpty.Visibility = Visibility.Collapsed
                LabToolsFilterStatus.Text = LocalizationCore.TranslateText("提示：默认折叠全部工具卡片，你也可以展开常用卡片，下次打开会自动记住你的展开习惯。")
                RestoreRememberedExpandedCards()
                Return
            End If

            Dim Matched As New List(Of (Key As String, Card As MyCard))
            For Each Item In ToolEntries
                Dim Card = Item.CardFunc(Me)
                If Card Is Nothing Then Continue For
                Dim Haystack = $"{Item.Title} {Item.Keywords}".ToLowerInvariant()
                Dim Hit = Tokens.All(Function(t) Haystack.Contains(t))
                Card.Visibility = If(Hit, Visibility.Visible, Visibility.Collapsed)
                If Hit Then Matched.Add((Item.Key, Card))
            Next

            LabToolsSearchEmpty.Visibility = If(Matched.Count = 0, Visibility.Visible, Visibility.Collapsed)
            LabToolsFilterStatus.Text = If(Matched.Count = 0,
                LocalizationCore.TranslateText("未找到匹配的工具卡片。"),
                LocalizationCore.TranslateText($"已筛选出 {Matched.Count} / {ToolEntries.Length} 个匹配工具（清空搜索框即可恢复原状态）。"))
            If Matched.Count >= 1 AndAlso Matched.Count <= 3 Then
                For Each M In Matched
                    EnsureSectionMounted(M.Key)
                    M.Card.IsSwapped = False
                    M.Card.TriggerForceResize()
                Next
            End If
        Finally
            IsApplyingFilterOrRestore = False
        End Try
    End Sub

    Private Sub BtnExpandAllOther_Click() Handles BtnExpandAllOther.Click
        IsApplyingFilterOrRestore = True
        Try
            For Each Item In ToolEntries
                Dim Card = Item.CardFunc(Me)
                If Card Is Nothing OrElse Card.Visibility <> Visibility.Visible Then Continue For
                EnsureSectionMounted(Item.Key)
                Card.IsSwapped = False
                Card.TriggerForceResize()
            Next
        Finally
            IsApplyingFilterOrRestore = False
        End Try
        SaveExpandedKeys()
    End Sub

    Private Sub BtnCollapseAllOther_Click() Handles BtnCollapseAllOther.Click
        IsApplyingFilterOrRestore = True
        Try
            For Each Item In ToolEntries
                Dim Card = Item.CardFunc(Me)
                If Card Is Nothing Then Continue For
                Card.IsSwapped = True
                Card.TriggerForceResize()
            Next
        Finally
            IsApplyingFilterOrRestore = False
        End Try
        SaveExpandedKeys()
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        FrmToolsSkin3D?.Refresh()
        If TypeOf FrmToolsMcCalc Is IRefreshable AndAlso PanHostCoord.Children.Count + PanHostDistance.Children.Count + PanHostStorage.Children.Count + PanHostCircle.Children.Count + PanHostMotd.Children.Count + PanHostUuid.Children.Count > 0 Then
            CType(FrmToolsMcCalc, IRefreshable).Refresh()
        End If
        If FrmToolsCreative IsNot Nothing AndAlso PanHostAudioPack.Children.Count > 0 Then
            FrmToolsCreative.Refresh()
        End If
        Hint("已刷新实用工具集「其他」工具状态", Log:=False)
    End Sub

    Private Sub MountEmbeddedPage(HostPanel As StackPanel, SubPage As MyPageRight)
        If HostPanel Is Nothing OrElse SubPage Is Nothing Then Return
        If HostPanel.Children.Count > 0 Then Return

        If SubPage.Parent IsNot Nothing Then
            Dim OldPanel = TryCast(SubPage.Parent, Panel)
            If OldPanel IsNot Nothing Then
                OldPanel.Children.Remove(SubPage)
            Else
                SubPage.SetValue(ContentPresenter.ContentProperty, Nothing)
            End If
        End If

        Dim InnerScroll = TryCast(SubPage.Child, MyScrollViewer)
        If InnerScroll IsNot Nothing Then
            InnerScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            Dim InnerBody = TryCast(InnerScroll.Content, FrameworkElement)
            If InnerBody IsNot Nothing Then
                InnerBody.Margin = New Thickness(8, 4, 8, 8)
                Dim InnerPanel = TryCast(InnerBody, Panel)
                If InnerPanel IsNot Nothing AndAlso InnerPanel.Children.Count > 0 Then
                    Dim LastTb = TryCast(InnerPanel.Children(InnerPanel.Children.Count - 1), TextBlock)
                    If LastTb IsNot Nothing AndAlso LastTb.Text IsNot Nothing AndAlso LastTb.Text.Contains("PCL Linking") Then
                        LastTb.Visibility = Visibility.Collapsed
                    End If
                End If
            End If
            If Not Equals(InnerScroll.Tag, "WheelForwarded") Then
                InnerScroll.Tag = "WheelForwarded"
                AddHandler InnerScroll.PreviewMouseWheel,
                Sub(sender2 As Object, ev As MouseWheelEventArgs)
                    If ev.Handled Then Return
                    Dim Cur = TryCast(ev.OriginalSource, DependencyObject)
                    While Cur IsNot Nothing
                        If TypeOf Cur Is Viewport3D Then Return
                        Cur = VisualTreeHelper.GetParent(Cur)
                    End While
                    ev.Handled = True
                    Dim ParentArgs As New MouseWheelEventArgs(ev.MouseDevice, ev.Timestamp, ev.Delta) With {
                        .RoutedEvent = UIElement.MouseWheelEvent,
                        .Source = sender2
                    }
                    PanBack.RaiseEvent(ParentArgs)
                End Sub
            End If
        End If

        HostPanel.Children.Add(SubPage)
    End Sub

    Private Sub MountDetachedBody(HostPanel As StackPanel, Body As FrameworkElement)
        If HostPanel Is Nothing OrElse Body Is Nothing Then Return
        If HostPanel.Children.Count > 0 Then Return
        Dim OldParent = TryCast(Body.Parent, Panel)
        If OldParent IsNot Nothing Then OldParent.Children.Remove(Body)
        HostPanel.Children.Add(Body)
        LocalizationService.TranslateElement(Body)
    End Sub

    Private Sub EnsureSectionMounted(SectionKey As String)
        Select Case If(SectionKey, "").Trim().ToLowerInvariant()
            Case "skin3d"
                If FrmToolsSkin3D Is Nothing Then FrmToolsSkin3D = New PageToolsSkin3D
                MountEmbeddedPage(PanHostSkin3D, FrmToolsSkin3D)
            Case "resourcemerge"
                If FrmToolsResourceMerge Is Nothing Then FrmToolsResourceMerge = New PageToolsResourceMerge
                MountEmbeddedPage(PanHostResourceMerge, FrmToolsResourceMerge)
            Case "coord"
                If FrmToolsMcCalc Is Nothing Then FrmToolsMcCalc = New PageToolsMcCalc
                MountDetachedBody(PanHostCoord, FrmToolsMcCalc.DetachCardBody("coord"))
            Case "distance"
                If FrmToolsMcCalc Is Nothing Then FrmToolsMcCalc = New PageToolsMcCalc
                MountDetachedBody(PanHostDistance, FrmToolsMcCalc.DetachCardBody("distance"))
            Case "storage"
                If FrmToolsMcCalc Is Nothing Then FrmToolsMcCalc = New PageToolsMcCalc
                MountDetachedBody(PanHostStorage, FrmToolsMcCalc.DetachCardBody("storage"))
            Case "circle"
                If FrmToolsMcCalc Is Nothing Then FrmToolsMcCalc = New PageToolsMcCalc
                MountDetachedBody(PanHostCircle, FrmToolsMcCalc.DetachCardBody("circle"))
            Case "motd"
                If FrmToolsMcCalc Is Nothing Then FrmToolsMcCalc = New PageToolsMcCalc
                MountDetachedBody(PanHostMotd, FrmToolsMcCalc.DetachCardBody("motd"))
            Case "uuid"
                If FrmToolsMcCalc Is Nothing Then FrmToolsMcCalc = New PageToolsMcCalc
                MountDetachedBody(PanHostUuid, FrmToolsMcCalc.DetachCardBody("uuid"))
            Case "mapart"
                If FrmToolsCreative Is Nothing Then FrmToolsCreative = New PageToolsCreative
                MountDetachedBody(PanHostMapArt, FrmToolsCreative.DetachCardBody("mapart"))
            Case "audiopack"
                If FrmToolsCreative Is Nothing Then FrmToolsCreative = New PageToolsCreative
                MountDetachedBody(PanHostAudioPack, FrmToolsCreative.DetachCardBody("audiopack"))
        End Select
    End Sub

    Public Sub ExpandSection(SectionKey As String)
        Dim TargetCard As MyCard = Nothing
        Dim CleanKey = If(SectionKey, "").Trim().ToLowerInvariant()
        Select Case CleanKey
            Case "skin3d"
                TargetCard = CardOtherSkin3D
            Case "resourcemerge"
                TargetCard = CardOtherResourceMerge
            Case "coord", "mccalc"
                CleanKey = "coord"
                TargetCard = CardOtherCoord
            Case "distance"
                TargetCard = CardOtherDistance
            Case "storage"
                TargetCard = CardOtherStorage
            Case "circle"
                TargetCard = CardOtherCircle
            Case "motd"
                TargetCard = CardOtherMotd
            Case "uuid"
                TargetCard = CardOtherUuid
            Case "mapart", "creative"
                CleanKey = "mapart"
                TargetCard = CardOtherMapArt
            Case "audiopack"
                TargetCard = CardOtherAudioPack
        End Select
        If TargetCard Is Nothing Then Return
        If Not IsFirstLoaded OrElse Not Me.IsLoaded Then
            PendingExpandKey = CleanKey
            Return
        End If

        EnsureSectionMounted(CleanKey)
        If TargetCard.Visibility <> Visibility.Visible Then TargetCard.Visibility = Visibility.Visible
        TargetCard.IsSwapped = False
        TargetCard.TriggerForceResize()
        SaveExpandedKeys()
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, New Action(Sub() TargetCard.BringIntoView()))
    End Sub

    Private Sub CardOtherSkin3D_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherSkin3D.PreviewSwap
        If CardOtherSkin3D.IsSwapped Then EnsureSectionMounted("skin3d")
    End Sub

    Private Sub CardOtherResourceMerge_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherResourceMerge.PreviewSwap
        If CardOtherResourceMerge.IsSwapped Then EnsureSectionMounted("resourcemerge")
    End Sub

    Private Sub CardOtherCoord_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherCoord.PreviewSwap
        If CardOtherCoord.IsSwapped Then EnsureSectionMounted("coord")
    End Sub

    Private Sub CardOtherDistance_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherDistance.PreviewSwap
        If CardOtherDistance.IsSwapped Then EnsureSectionMounted("distance")
    End Sub

    Private Sub CardOtherStorage_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherStorage.PreviewSwap
        If CardOtherStorage.IsSwapped Then EnsureSectionMounted("storage")
    End Sub

    Private Sub CardOtherCircle_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherCircle.PreviewSwap
        If CardOtherCircle.IsSwapped Then EnsureSectionMounted("circle")
    End Sub

    Private Sub CardOtherMotd_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherMotd.PreviewSwap
        If CardOtherMotd.IsSwapped Then EnsureSectionMounted("motd")
    End Sub

    Private Sub CardOtherUuid_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherUuid.PreviewSwap
        If CardOtherUuid.IsSwapped Then EnsureSectionMounted("uuid")
    End Sub

    Private Sub CardOtherMapArt_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherMapArt.PreviewSwap
        If CardOtherMapArt.IsSwapped Then EnsureSectionMounted("mapart")
    End Sub

    Private Sub CardOtherAudioPack_PreviewSwap(sender As Object, e As RouteEventArgs) Handles CardOtherAudioPack.PreviewSwap
        If CardOtherAudioPack.IsSwapped Then EnsureSectionMounted("audiopack")
    End Sub

    Private Sub CardOtherAny_Swap(sender As Object, e As RouteEventArgs) Handles CardOtherSkin3D.Swap, CardOtherResourceMerge.Swap, CardOtherCoord.Swap, CardOtherDistance.Swap, CardOtherStorage.Swap, CardOtherCircle.Swap, CardOtherMotd.Swap, CardOtherUuid.Swap, CardOtherMapArt.Swap, CardOtherAudioPack.Swap
        SaveExpandedKeys()
    End Sub

End Class
