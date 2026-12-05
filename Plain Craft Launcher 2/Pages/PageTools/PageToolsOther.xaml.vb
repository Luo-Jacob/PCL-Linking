Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media

Public Class PageToolsOther
    Implements IRefreshable

    Private Sub PageToolsOther_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        FrmToolsSkin3D?.Refresh()
        If TypeOf FrmToolsMcCalc Is IRefreshable AndAlso PanHostCoord.Children.Count + PanHostCircle.Children.Count + PanHostMotd.Children.Count + PanHostUuid.Children.Count > 0 Then
            CType(FrmToolsMcCalc, IRefreshable).Refresh()
        End If
        If FrmToolsCreative IsNot Nothing AndAlso PanHostAudioPack.Children.Count > 0 Then
            FrmToolsCreative.Refresh()
        End If
        Hint("已刷新百宝箱「其他」工具状态", Log:=False)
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

        EnsureSectionMounted(CleanKey)
        TargetCard.IsSwapped = False
        TargetCard.TriggerForceResize()
        RunInUi(Sub() TargetCard.BringIntoView())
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

End Class
