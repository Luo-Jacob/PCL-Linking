Public Class PageDownloadServerCore
    Implements IRefreshable

    Private IsFirstLoaded As Boolean = False
    Private LoadVersionSeq As Integer = 0

    Private Sub PageDownloadServerCore_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        If Not IsFirstLoaded Then
            IsFirstLoaded = True
            Dim Saved = PageToolsServer.LoadSavedServerDir()
            If Not String.IsNullOrWhiteSpace(Saved) Then
                TextTargetDir.Text = Saved
            Else
                TextTargetDir.Text = IO.Path.Combine(Paths.Base, "PCL Linking", "Servers", "MyServer")
            End If
            LoadVersionsAsync()
        End If
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        LoadVersionsAsync()
        Hint("正在刷新服务端核心版本列表…", Log:=False)
    End Sub

    Private Sub ComboServerCore_SelectionChanged() Handles ComboServerCore.SelectionChanged
        If Not IsFirstLoaded Then Return
        LoadVersionsAsync()
    End Sub

    Private Sub BtnRefreshVersions_Click() Handles BtnRefreshVersions.Click
        LoadVersionsAsync()
    End Sub

    Private Sub BtnBrowseDir_Click() Handles BtnBrowseDir.Click
        Dim Picked = Dialogs.SelectFolder("选择服务端存放文件夹", False).FirstOrDefault()
        If Not String.IsNullOrWhiteSpace(Picked) Then
            TextTargetDir.Text = Picked.TrimEnd("\"c)
        End If
    End Sub

    Private Function GetSelectedCoreType() As ServerCoreDownloader.ServerCoreType
        Dim Item = TryCast(ComboServerCore?.SelectedItem, MyComboBoxItem)
        Dim TagVal = If(Item IsNot Nothing, CInt(Val(Item.Tag)), 0)
        Return CType(TagVal, ServerCoreDownloader.ServerCoreType)
    End Function

    Private Sub LoadVersionsAsync()
        LoadVersionSeq += 1
        Dim MySeq = LoadVersionSeq
        Dim Core = GetSelectedCoreType()
        LabStatus.Text = $"正在获取 {Core} 支持的 Minecraft 版本…"
        ComboMcVersion.Items.Clear()
        RunInNewThread(
        Sub()
            Try
                Dim Vers = ServerCoreDownloader.GetAvailableVersions(Core)
                RunInUi(
                Sub()
                    If MySeq <> LoadVersionSeq Then Return
                    ComboMcVersion.Items.Clear()
                    For Each V In Vers.Take(50)
                        ComboMcVersion.Items.Add(New MyComboBoxItem With {.Content = V})
                    Next
                    If ComboMcVersion.Items.Count > 0 Then ComboMcVersion.SelectedIndex = 0
                    LabStatus.Text = $"已加载 {Vers.Count} 个可用版本。"
                End Sub)
            Catch ex As Exception
                RunInUi(
                Sub()
                    If MySeq <> LoadVersionSeq Then Return
                    LabStatus.Text = $"加载版本列表失败：{ex.Message}"
                End Sub)
            End Try
        End Sub, "Server Core Versions")
    End Sub

    Private Sub BtnGoToServerMgr_Click() Handles BtnGoToServerMgr.Click
        Dim TargetDir = TextTargetDir.Text.Trim()
        If CheckSetDefaultServer.Checked AndAlso Not String.IsNullOrWhiteSpace(TargetDir) AndAlso IO.Directory.Exists(TargetDir) Then
            PageToolsServer.SaveServerDir(TargetDir)
        End If
        FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsServer)
    End Sub

    Private Sub BtnDownloadCore_Click() Handles BtnDownloadCore.Click
        Dim Core = GetSelectedCoreType()
        Dim McVer = ComboMcVersion.Text.Trim()
        Dim TargetDir = TextTargetDir.Text.Trim()
        If String.IsNullOrWhiteSpace(McVer) Then
            Hint("请先选择或输入 Minecraft 版本！", HintType.Red)
            Return
        End If
        If String.IsNullOrWhiteSpace(TargetDir) Then
            Hint("请填写服务端保存目录！", HintType.Red)
            Return
        End If

        BtnDownloadCore.IsEnabled = False
        LabStatus.Text = $"正在解析 {Core} ({McVer}) 最新构建下载地址…"
        ServerCoreDownloader.DownloadServerCore(Core, McVer, TargetDir, CheckGenScripts.Checked, CheckSetDefaultServer.Checked,
        Sub(Ok As Boolean, Msg As String)
            BtnDownloadCore.IsEnabled = True
            LabStatus.Text = Msg
            Hint(Msg, If(Ok, HintType.Green, HintType.Red))
        End Sub)
    End Sub

End Class
