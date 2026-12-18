Public Class PageInstanceSetup

    Private LoadedFirst As Boolean = False
    Private Sub PageSetupSystem_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded

        '重复加载部分
        PanBack.ScrollToHome()
        RefreshRam(False)

        '由于各个版本不同，每次都需要重新加载
        AniControlEnabled += 1
        Reload()
        AniControlEnabled -= 1

        '非重复加载部分
        If LoadedFirst Then Return
        LoadedFirst = True

        'Java 加载器同步
        AddHandler PageInstanceLeft.CurrentJavaWorker.Started, AddressOf UpdateJavaRelatedUi
        AddHandler PageInstanceLeft.CurrentJavaWorker.Stopped, AddressOf UpdateJavaRelatedUi

        '版本范围校验
        TextArgumentJavaRange.ValidateRules = New ObjectModel.Collection(Of Validate) From {New ValidateFunc(
        Function(Str As String)
            Try
                If String.IsNullOrWhiteSpace(Str) Then Return "不能为空"
                Dim Range = ValueRange(Of Version).FromString(Str, Function(s) StringUtils.ParseVersionWithDefaults(s))
                If Range.IsEmpty Then Return "范围下限的版本号比上限更高，导致该范围无法匹配到任何版本"
                If Range.HasLower AndAlso Range.Lower.Major <= 1 AndAlso (Range.Lower.Minor > 0 OrElse Range.Lower.Build > 0 OrElse Range.Lower.Revision > 0) Then Return "不应使用 1.x 格式进行匹配（例如，若想匹配 Java 17，应填写 17 而非 1.17）"
                If Range.HasUpper AndAlso Range.Upper.Major <= 1 AndAlso (Range.Upper.Minor > 0 OrElse Range.Upper.Build > 0 OrElse Range.Upper.Revision > 0) Then Return "不应使用 1.x 格式进行匹配（例如，若想匹配 Java 17，应填写 17 而非 1.17）"
                If Range.HasUpper AndAlso Range.Upper.Major <= 4 Then Return "该范围所要求的 Java 版本过低"
                If Range.HasUpper AndAlso Range.IsUpperInclusive AndAlso Range.Upper.Minor <= 0 AndAlso Range.Upper.Build <= 0 Then Return $"右侧闭区间的意图并不明确。如果不想允许 Java {Range.Upper.Major}，请改为 {vbLQ}{Range.Upper.Major}){vbRQ}。如果想允许 Java {Range.Upper.Major}，请改为 {vbLQ}{Range.Upper.Major + 1}){vbRQ}。"
                If Range.Intersect(ValueRange(Of Version).OpenClosed(New Version(5, 0), New Version(99, 0))).IsEmpty() Then Return "该范围无法匹配到任何常见的 Java"
                Return ""
            Catch ex As Exception
                Return ex.Message
            End Try
        End Function)}

        '内存自动刷新
        Dim timer As New Threading.DispatcherTimer With {.Interval = New TimeSpan(0, 0, 0, 1)}
        AddHandler timer.Tick, AddressOf RefreshRam
        timer.Start()

    End Sub
    Public Sub Reload()
        AniControlEnabled += 1
        Try

            '启动参数
            Dim _unused = PageInstanceLeft.Instance.PathIndie '触发自动判定
            ComboArgumentIndieV2.SelectedIndex = If(Settings.Get(Of Boolean)("VersionArgumentIndieV2", Instance:=PageInstanceLeft.Instance), 0, 1)
            UpdateJavaList()

            '高级设置
            If Settings.Get(Of Integer)("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance) = 2 Then
                Logger.Info("已迁移老版本的关闭文件校验设置")
                Settings.Reset("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance)
                Settings.Set("VersionAdvanceAssetsV2", True, Instance:=PageInstanceLeft.Instance)
            End If

            SettingService.RefreshSettings(Me)

            '游戏内存
            OnVersionRamTypeChanged(Settings.Get(Of Integer)("VersionRamType", Instance:=PageInstanceLeft.Instance))

            '服务器与外置登录
            UpdateServerLoginUi()

            '场景预设
            RefreshSceneProfilesUi()

            '通用设置模板与 LWJGL 版本检测
            RefreshOptionsAndLwjglUi()

        Catch ex As Exception
            Logger.Error(ex, "重载版本独立设置时出错")
        Finally
            AniControlEnabled -= 1
        End Try
    End Sub

    '初始化
    Public Sub Reset()
        Try

            SettingService.ResetSettings(Me)

            Settings.Reset("VersionArgumentIndieV2", Instance:=PageInstanceLeft.Instance)
            Settings.Reset("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance)
            Configs.JavaForced.Reset(PageInstanceLeft.Instance.Config)
            JavaListRefreshWorker.Start()

            Logger.Info("已初始化版本独立设置")
            Hint("已初始化版本独立设置！", HintType.Green, False)
        Catch ex As Exception
            Logger.Error(ex, "初始化版本独立设置失败", LogBehavior.Alert)
        End Try

        Reload()
    End Sub

#Region "游戏内存"

    Public Shared Sub OnVersionRamTypeChanged(Type As Integer)
        If FrmInstanceSetup Is Nothing Then Return
        FrmInstanceSetup.RamType(Type)
    End Sub

    Public Sub RamType(Type As Integer)
        If SliderRamCustom Is Nothing Then Return
        SliderRamCustom.IsEnabled = (Type = 1)
    End Sub

    ''' <summary>
    ''' 刷新 UI 上的 RAM 显示。
    ''' </summary>
    Public Sub RefreshRam(ShowAnim As Boolean)
        If LabRamGame Is Nothing OrElse LabRamUsed Is Nothing OrElse FrmMain.PageCurrent <> FormMain.PageType.InstanceSetup OrElse FrmInstanceLeft.PageID <> FormMain.PageSubType.InstanceSetup Then Return
        '获取内存情况
        Dim RamGame As Double = Math.Round(GetRam(PageInstanceLeft.Instance), 5)
        Dim RamTotal As Double = Math.Round(My.Computer.Info.TotalPhysicalMemory / 1024 / 1024 / 1024, 1)
        Dim RamAvailable As Double = Math.Round(My.Computer.Info.AvailablePhysicalMemory / 1024 / 1024 / 1024, 1)
        Dim RamGameActual As Double = Math.Round(Math.Min(RamGame, RamAvailable), 5)
        Dim RamUsed As Double = Math.Round(RamTotal - RamAvailable, 5)
        Dim RamEmpty As Double = Math.Round((RamTotal - RamUsed - RamGame).Clamp(0, 1000), 1)
        '设置最大可用内存
        If RamTotal <= 1.5 Then
            SliderRamCustom.MaxValue = Math.Max(Math.Floor((RamTotal - 0.3) / 0.1), 1)
        ElseIf RamTotal <= 8 Then
            SliderRamCustom.MaxValue = Math.Floor((RamTotal - 1.5) / 0.5) + 12
        ElseIf RamTotal <= 16 Then
            SliderRamCustom.MaxValue = Math.Floor((RamTotal - 8) / 1) + 25
        Else
            SliderRamCustom.MaxValue = Math.Floor((RamTotal - 16) / 2) + 33
        End If
        '设置文本
        LabRamGame.Text = If(RamGame = Math.Floor(RamGame), RamGame & ".0", RamGame) & " GB" &
                          If(RamGame <> RamGameActual, " (可用 " & If(RamGameActual = Math.Floor(RamGameActual), RamGameActual & ".0", RamGameActual) & " GB)", "")
        LabRamUsed.Text = If(RamUsed = Math.Floor(RamUsed), RamUsed & ".0", RamUsed) & " GB"
        LabRamTotal.Text = " / " & If(RamTotal = Math.Floor(RamTotal), RamTotal & ".0", RamTotal) & " GB"
        If ShowAnim Then
            '宽度动画
            AniStart({
                AaGridLengthWidth(ColumnRamUsed, RamUsed - ColumnRamUsed.Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong)),
                AaGridLengthWidth(ColumnRamGame, RamGameActual - ColumnRamGame.Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong)),
                AaGridLengthWidth(ColumnRamEmpty, RamEmpty - ColumnRamEmpty.Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong))
            }, "VersionSetup Ram Grid")
        Else
            '宽度设置
            ColumnRamUsed.Width = New GridLength(RamUsed, GridUnitType.Star)
            ColumnRamGame.Width = New GridLength(RamGameActual, GridUnitType.Star)
            ColumnRamEmpty.Width = New GridLength(RamEmpty, GridUnitType.Star)
        End If
    End Sub
    Private Sub RefreshRam() Handles SliderRamCustom.Change, RadioRamType0.Check, RadioRamType1.Check, RadioRamType2.Check
        RefreshRam(True)
    End Sub

    Private RamTextLeft As Integer = 2, RamTextRight As Integer = 1
    ''' <summary>
    ''' 刷新 UI 上的文本位置。
    ''' </summary>
    Private Sub RefreshRamText() Handles RectRamGame.SizeChanged, RectRamEmpty.SizeChanged, LabRamGame.SizeChanged
        '获取宽度信息
        Dim RectUsedWidth = RectRamUsed.ActualWidth
        Dim TotalWidth = PanRamDisplay.ActualWidth
        Dim LabGameWidth = LabRamGame.ActualWidth, LabUsedWidth = LabRamUsed.ActualWidth, LabTotalWidth = LabRamTotal.ActualWidth
        Dim LabGameTitleWidth = LabRamGameTitle.ActualWidth, LabUsedTitleWidth = LabRamUsedTitle.ActualWidth
        '左侧
        Dim Left As Integer
        If RectUsedWidth - 30 < LabUsedWidth OrElse RectUsedWidth - 30 < LabUsedTitleWidth Then
            '全写不下了
            Left = 0
        ElseIf RectUsedWidth - 25 < (LabUsedWidth + LabTotalWidth) Then
            '显示不下完整数据
            Left = 1
        Else
            '正常
            Left = 2
        End If
        If RamTextLeft <> Left Then
            RamTextLeft = Left
            Select Case Left
                Case 0
                    AniStart({
                            AaOpacity(LabRamUsed, -LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, -LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, -LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
                Case 1
                    AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, -LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
                Case 2
                    AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, 1 - LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
            End Select
        End If
        '右侧
        Dim Right As Integer
        If TotalWidth < LabGameWidth + 2 + RectUsedWidth OrElse TotalWidth < LabGameTitleWidth + 2 + RectUsedWidth Then
            '挤到最右边
            Right = 0
        Else
            '正常情况
            Right = 1
        End If
        If Right = 0 Then
            If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("VersionSetup Ram TextRight")) Then
                '需要动画
                AniStart({
                        AaX(LabRamGame, TotalWidth - LabGameWidth - LabRamGame.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, TotalWidth - LabGameTitleWidth - LabRamGameTitle.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak))
                }, "VersionSetup Ram TextRight")
            Else
                '不需要动画
                LabRamGame.Margin = New Thickness(TotalWidth - LabGameWidth, 3, 0, 0)
                LabRamGameTitle.Margin = New Thickness(TotalWidth - LabGameTitleWidth, 0, 0, 5)
            End If
        Else
            If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("VersionSetup Ram TextRight")) Then
                '需要动画
                AniStart({
                        AaX(LabRamGame, 2 + RectUsedWidth - LabRamGame.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, 2 + RectUsedWidth - LabRamGameTitle.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak))
                }, "VersionSetup Ram TextRight")
            Else
                '不需要动画
                LabRamGame.Margin = New Thickness(2 + RectUsedWidth, 3, 0, 0)
                LabRamGameTitle.Margin = New Thickness(2 + RectUsedWidth, 0, 0, 5)
            End If
        End If
        RamTextRight = Right
    End Sub

    ''' <summary>
    ''' 获取当前设置的 RAM 值。单位为 GB。
    ''' </summary>
    Public Shared Function GetRam(Instance As McInstance) As Double
        '跟随全局设置
        If Settings.Get(Of Integer)("VersionRamType", Instance:=Instance) = 2 Then
            Return ModExtra.GetRam(Instance, True)
        End If

        '------------------------------------------
        ' 修改下方代码时需要一并修改 ModExtra.GetRam
        '------------------------------------------

        '使用当前版本的设置
        Dim RamGive As Double
        If Settings.Get(Of Integer)("VersionRamType", Instance:=Instance) = 0 Then
            '自动配置
            Dim RamAvailable As Double = Math.Round(My.Computer.Info.AvailablePhysicalMemory / 1024 / 1024 / 1024 * 10) / 10
            '确定需求的内存值
            Dim RamMininum As Double '无论如何也需要保证的最低限度内存
            Dim RamTarget1 As Double '估计能勉强带动了的内存
            Dim RamTarget2 As Double '估计没啥问题了的内存
            Dim RamTarget3 As Double '安装过多附加组件需要的内存
            If Instance IsNot Nothing AndAlso Not Instance.IsLoaded Then Instance.Load()
            If Instance IsNot Nothing AndAlso Instance.Modable Then
                '可安装 Mod 的版本
                Dim ModDir = DirectoryUtils.GetInfo(Instance.PathIndie & "mods\")
                Dim ModCount As Integer = If(ModDir.Exists, ModDir.GetFiles.Count(Function(f) {".jar", ".zip", ".litemod"}.Contains(f.Extension.Lower)), 0)
                RamMininum = 0.5 + ModCount / 150
                RamTarget1 = 1.5 + ModCount / 90
                RamTarget2 = 2.7 + ModCount / 50
                RamTarget3 = 4.5 + ModCount / 25
            ElseIf Instance IsNot Nothing AndAlso Instance.Version.HasOptiFine Then
                'OptiFine 版本
                RamMininum = 0.5
                RamTarget1 = 1.5
                RamTarget2 = 3
                RamTarget3 = 5
            Else
                '普通版本
                RamMininum = 0.5
                RamTarget1 = 1.5
                RamTarget2 = 2.5
                RamTarget3 = 4
            End If
            Dim RamDelta As Double
            '预分配内存，阶段一，0 ~ T1，100%
            RamDelta = RamTarget1
            RamGive += Math.Min(RamAvailable, RamDelta)
            RamAvailable -= RamDelta
            If RamAvailable < 0.1 Then GoTo PreFin
            '预分配内存，阶段二，T1 ~ T2，70%
            RamDelta = RamTarget2 - RamTarget1
            RamGive += Math.Min(RamAvailable * 0.7, RamDelta)
            RamAvailable -= RamDelta / 0.7
            If RamAvailable < 0.1 Then GoTo PreFin
            '预分配内存，阶段三，T2 ~ T3，40%
            RamDelta = RamTarget3 - RamTarget2
            RamGive += Math.Min(RamAvailable * 0.4, RamDelta)
            RamAvailable -= RamDelta / 0.4
            If RamAvailable < 0.1 Then GoTo PreFin
            '预分配内存，阶段四，T3 ~ T3 * 2，15%
            RamDelta = RamTarget3
            RamGive += Math.Min(RamAvailable * 0.15, RamDelta)
            RamAvailable -= RamDelta / 0.15
            If RamAvailable < 0.1 Then GoTo PreFin
PreFin:
            '不低于最低值
            RamGive = Math.Round(Math.Max(RamGive, RamMininum), 1)
        Else
            '手动配置
            Dim Value As Integer = Settings.Get(Of Integer)("VersionRamCustom", Instance:=Instance)
            If Value <= 12 Then
                RamGive = Value * 0.1 + 0.3
            ElseIf Value <= 25 Then
                RamGive = (Value - 12) * 0.5 + 1.5
            ElseIf Value <= 33 Then
                RamGive = (Value - 25) * 1 + 8
            Else
                RamGive = (Value - 33) * 2 + 16
            End If
        End If
        Return RamGive
    End Function

#End Region

#Region "服务器与外置登录"

    '自动替换标点
    Private Sub TextServerEnter_Change() Handles TextServerEnter.TextChanged
        Dim NewText = TextServerEnter.Text.Replace("：", ":").Replace("。", ".")
        If NewText = TextServerEnter.Text Then Return
        Dim CurrentPosition = TextServerEnter.SelectionStart '重设焦点
        TextServerEnter.Text = NewText
        TextServerEnter.SelectionStart = CurrentPosition
    End Sub

    Private Sub ComboServerLogin_SelectionChanged() Handles ComboServerLogin.SelectionChanged
        UpdateServerLoginUi()
    End Sub
    Private Sub UpdateServerLoginUi()
        If PanServerAuth Is Nothing OrElse ComboServerLogin Is Nothing Then Return
        Dim SelectedItem = TryCast(ComboServerLogin.SelectedItem, DependencyObject)
        Dim SelectedVal As String = SettingService.GetValue(SelectedItem)
        Dim IsAuthSelected As Boolean = (SelectedVal = "3")
        PanServerAuth.Visibility = If(IsAuthSelected, Visibility.Visible, Visibility.Collapsed)
    End Sub

    '一键填入 LittleSkin
    Private Sub BtnServerAuthLittleSkin_Click() Handles BtnServerAuthLittleSkin.Click
        If PageInstanceLeft.Instance Is Nothing Then Return
        TextServerAuthServer.Text = "https://littleskin.cn/api/yggdrasil"
        TextServerAuthName.Text = "LittleSkin"
        TextServerAuthRegister.Text = "https://littleskin.cn/auth/register"
        Settings.Set("VersionServerLogin", 3, Instance:=PageInstanceLeft.Instance)
        Settings.Set("VersionServerAuthServer", "https://littleskin.cn/api/yggdrasil", Instance:=PageInstanceLeft.Instance)
        Settings.Set("VersionServerAuthName", "LittleSkin", Instance:=PageInstanceLeft.Instance)
        Settings.Set("VersionServerAuthRegister", "https://littleskin.cn/auth/register", Instance:=PageInstanceLeft.Instance)
        Settings.Set("CacheAuthAccess", "")
        Settings.Set("CacheAuthUuid", "")
        Settings.Set("CacheAuthName", "")
        If FrmLaunchLeft IsNot Nothing Then FrmLaunchLeft.RefreshPage(True, False)
        Hint("已为当前实例填入 LittleSkin 外置登录配置！", HintType.Green)
    End Sub

    '清空外置登录配置
    Private Sub BtnServerAuthClear_Click() Handles BtnServerAuthClear.Click
        If PageInstanceLeft.Instance Is Nothing Then Return
        TextServerAuthServer.Text = ""
        TextServerAuthName.Text = ""
        TextServerAuthRegister.Text = ""
        Settings.Reset("VersionServerAuthServer", Instance:=PageInstanceLeft.Instance)
        Settings.Reset("VersionServerAuthName", Instance:=PageInstanceLeft.Instance)
        Settings.Reset("VersionServerAuthRegister", Instance:=PageInstanceLeft.Instance)
        If FrmLaunchLeft IsNot Nothing Then FrmLaunchLeft.RefreshPage(True, False)
        Hint("已清空外置登录地址配置", HintType.Blue)
    End Sub

    Private Sub TextServerAuthServer_LostFocus() Handles TextServerAuthServer.LostFocus
        Dim Normalized = TextServerAuthServer.Text.Trim().TrimEnd("/"c)
        If Normalized <> TextServerAuthServer.Text Then TextServerAuthServer.Text = Normalized
    End Sub

    Private Sub BtnServerAuthPresets_Click() Handles BtnServerAuthPresets.Click
        If PageInstanceLeft.Instance Is Nothing Then Return
        Dim Presets As New List(Of (Name As String, Server As String, Register As String, IsCustom As Boolean)) From {
            ("LittleSkin 官方皮肤站", "https://littleskin.cn/api/yggdrasil", "https://littleskin.cn/auth/register", False),
            ("红石皮肤站 (Redstone Skin)", "https://skin.redstone.cn/api/yggdrasil", "https://skin.redstone.cn/auth/register", False)
        }
        Try
            Dim SavedJson = If(Settings.Get(Of String)("LoginAuthPresets"), "[]")
            Dim Arr = Newtonsoft.Json.Linq.JArray.Parse(SavedJson)
            For Each Obj In Arr.OfType(Of Newtonsoft.Json.Linq.JObject)()
                Dim N = If(Obj("name")?.ToString(), "").Trim()
                Dim S = If(Obj("server")?.ToString(), "").Trim()
                Dim R = If(Obj("register")?.ToString(), "").Trim()
                If N <> "" AndAlso S <> "" Then Presets.Add((N, S, R, True))
            Next
        Catch
        End Try

        Dim Radios As New List(Of IMyRadio)
        For Each P In Presets
            Radios.Add(New MyRadioBox With {.Text = $"{P.Name}  ({P.Server}){If(P.IsCustom, " [自定义]", "")}"})
        Next
        Dim SaveIdx = Radios.Count
        Radios.Add(New MyRadioBox With {.Text = "＋ 将当前下方填写的地址保存为自定义预设"})
        Dim Picked = MyMsgBoxSelect(Radios.ToArray(), "选择皮肤站 / Authlib-Injector 预设：", "应用", "取消")
        If Picked Is Nothing Then Return

        If Picked.Value = SaveIdx Then
            Dim CurServer = TextServerAuthServer.Text.Trim().TrimEnd("/"c)
            If String.IsNullOrWhiteSpace(CurServer) Then
                Hint("请先在下方填写 Yggdrasil API 地址后再保存！", HintType.Red)
                Return
            End If
            Dim CustomName = MyMsgBoxInput("保存皮肤站预设", "请输入皮肤站名称：", If(String.IsNullOrWhiteSpace(TextServerAuthName.Text), "自定义皮肤站", TextServerAuthName.Text.Trim()))
            If String.IsNullOrWhiteSpace(CustomName) Then Return
            Try
                Dim Arr = Newtonsoft.Json.Linq.JArray.Parse(If(Settings.Get(Of String)("LoginAuthPresets"), "[]"))
                Arr.Add(New Newtonsoft.Json.Linq.JObject From {
                    {"name", CustomName.Trim()},
                    {"server", CurServer},
                    {"register", TextServerAuthRegister.Text.Trim()}
                })
                Settings.Set("LoginAuthPresets", Arr.ToString(Newtonsoft.Json.Formatting.None))
                Hint($"已保存自定义皮肤站预设「{CustomName.Trim()}」！", HintType.Green)
            Catch ex As Exception
                Hint($"保存预设失败：{ex.Message}", HintType.Red)
            End Try
            Return
        End If

        Dim Chosen = Presets(Picked.Value)
        TextServerAuthServer.Text = Chosen.Server
        TextServerAuthName.Text = Chosen.Name
        TextServerAuthRegister.Text = Chosen.Register
        Settings.Set("VersionServerLogin", 3, Instance:=PageInstanceLeft.Instance)
        Settings.Set("VersionServerAuthServer", Chosen.Server, Instance:=PageInstanceLeft.Instance)
        Settings.Set("VersionServerAuthName", Chosen.Name, Instance:=PageInstanceLeft.Instance)
        Settings.Set("VersionServerAuthRegister", Chosen.Register, Instance:=PageInstanceLeft.Instance)
        Settings.Set("CacheAuthAccess", "")
        Settings.Set("CacheAuthUuid", "")
        Settings.Set("CacheAuthName", "")
        If FrmLaunchLeft IsNot Nothing Then FrmLaunchLeft.RefreshPage(True, False)
        Hint($"已应用皮肤站预设「{Chosen.Name}」！", HintType.Green)
    End Sub

    Private Sub BtnAddJavaAgent_Click() Handles BtnAddJavaAgent.Click
        Dim SelectedJar = Dialogs.SelectFile("选择要注入的 Java Agent (.jar)", False, filter:="Java Agent 文件 (*.jar)|*.jar")?.FirstOrDefault()
        If String.IsNullOrWhiteSpace(SelectedJar) Then Return
        Dim Existing = If(TextAdvanceJavaAgents.Text, "").Trim()
        TextAdvanceJavaAgents.Text = If(Existing = "", SelectedJar, Existing & Environment.NewLine & SelectedJar)
    End Sub

    Private Sub TextAdvanceGroup_LostFocus() Handles TextAdvanceGroup.LostFocus
        LoaderFolderRun(McInstanceListLoader, McFolderSelected, LoaderFolderRunType.ForceRun, MaxDepth:=1, ExtraPath:="versions\")
    End Sub

#End Region

#Region "Java 主类别和预览"

    Private Sub ReloadCurrentJava() Handles ComboArgumentJava.SelectionChanged, TextArgumentJavaRange.ValidatedTextChanged
        PageInstanceLeft.ReloadCurrentJava()
    End Sub

    Private Sub UpdateJavaRelatedUi() Handles ComboArgumentJava.SelectionChanged, TextArgumentJavaRange.TextChanged
        RunInUi(AddressOf _UpdateJavaRelatedUi)
    End Sub
    Private Sub _UpdateJavaRelatedUi()
        Dim JavaWorker = PageInstanceLeft.CurrentJavaWorker
        Select Case ComboArgumentJava.SelectedIndex
            Case 0, 2
                HintArgumentJava.Visibility = Visibility.Visible
                TextArgumentJavaRange.Visibility = Visibility.Collapsed
                PanArgumentJavaSelect.Visibility = Visibility.Collapsed
                '显示当前会选择的 Java
                If Not JavaWorker.LastSucceeded OrElse JavaWorker.Running Then
                    If Not JavaWorker.Running Then JavaWorker.Start()
                    HintArgumentJava.Text = $"正在查找 Java……"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                ElseIf JavaWorker.LastResult Is Nothing Then
                    If ComboArgumentJava.SelectedIndex = 0 Then
                        HintArgumentJava.Text = $"你的电脑上没有可供该实例使用的 Java，PCL Linking 会在启动游戏时自动下载。"
                        HintArgumentJava.Theme = MyHint.Themes.Yellow
                    Else
                        HintArgumentJava.Text = $"该实例的实例文件夹中没有发现任何 Java！{vbCrLf}请点击此处打开实例文件夹，然后将 Java 文件夹复制进去。"
                        HintArgumentJava.Theme = MyHint.Themes.Red
                    End If
                Else
                    HintArgumentJava.Text = $"将会使用：{JavaWorker.LastResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                End If
            Case 1
                HintArgumentJava.Visibility = Visibility.Visible
                TextArgumentJavaRange.Visibility = Visibility.Visible
                PanArgumentJavaSelect.Visibility = Visibility.Collapsed
                '首次设置
                If Not Settings.HasSaved("VersionArgumentJavaRange", PageInstanceLeft.Instance) Then
                    Dim DefaultRange As String = GetJavaRequirement(PageInstanceLeft.Instance).Range.ToString.Replace("-∞", "").Replace("+∞", "")
                    Settings.Set("VersionArgumentJavaRange", DefaultRange, PageInstanceLeft.Instance)
                    TextArgumentJavaRange.Text = DefaultRange
                End If
                '输入的范围有误
                If Not String.IsNullOrEmpty(TextArgumentJavaRange.ValidateResult) Then
                    HintArgumentJava.Text = $"Java 版本范围错误：{TextArgumentJavaRange.ValidateResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Red
                    Return
                End If
                '显示当前会选择的 Java
                If Not JavaWorker.LastSucceeded OrElse JavaWorker.Running Then
                    If Not JavaWorker.Running Then JavaWorker.Start()
                    HintArgumentJava.Text = $"正在查找 Java……"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                ElseIf JavaWorker.LastResult Is Nothing Then
                    HintArgumentJava.Text = $"你的电脑上没有任何 Java 符合该版本范围！{vbCrLf}如果 Mojang 提供了对应版本的 Java，PCL Linking 会在启动游戏时自动下载。"
                    HintArgumentJava.Theme = MyHint.Themes.Yellow
                Else
                    HintArgumentJava.Text = $"将会使用：{JavaWorker.LastResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                End If
            Case 3
                HintArgumentJava.Visibility = Visibility.Collapsed
                TextArgumentJavaRange.Visibility = Visibility.Collapsed
                PanArgumentJavaSelect.Visibility = Visibility.Visible
        End Select
    End Sub
    Private Sub HintArgumentJava_Click(sender As Object, e As MouseButtonEventArgs) Handles HintArgumentJava.Click
        If ComboArgumentJava.SelectedIndex = 2 Then PageInstanceOverall.OpenInstanceFolder(PageInstanceLeft.Instance)
    End Sub

#End Region

#Region "选择特定 Java 的下拉框"
    '注意：修改此处代码时需要同时修改 PageSetupLaunch.xaml.vb

    '刷新 Java 下拉框显示
    Public Sub UpdateJavaList()
        If ComboArgumentJavaSelect Is Nothing OrElse LabArgumentJava Is Nothing OrElse Not ComboArgumentJavaSelect.IsLoaded Then Return
        ComboArgumentJavaSelect.Items.Clear()
        '还需要等待搜索结束
        If JavaListRefreshWorker.Running Then
            BtnArgumentJavaSearch.IsEnabled = False
            ComboArgumentJavaSelect.IsEnabled = False
            LabArgumentJava.Text = "搜索中 …"
            Return
        End If
        '========================================== 显示结果 ==========================================
        BtnArgumentJavaSearch.IsEnabled = True
        ComboArgumentJavaSelect.IsEnabled = True
        Dim SelectedJava As Java = Configs.JavaForced.Get(PageInstanceLeft.Instance.Config)
        '更新下拉框文本
        If Not Configs.JavaList.Get().Any() Then
            LabArgumentJava.Text = "未找到 Java，点击以导入已有的 Java"
        ElseIf SelectedJava Is Nothing Then
            LabArgumentJava.Text = "点击选择 Java …"
        Else
            LabArgumentJava.Text = SelectedJava.ToString
        End If
        '更新列表
        Try
            For Each JavaEntry In Configs.JavaList.Get()
                Dim JavaItem As New MyListItem With {
                    .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Type = MyListItem.CheckType.Clickable,
                    .Tag = JavaEntry, .Title = JavaEntry.ToString}
                AddHandler JavaItem.MouseLeftButtonUp, Sub(sender As Object, e As MouseButtonEventArgs) e.Handled = True
                AddHandler JavaItem.Click,
                Sub()
                    Configs.JavaForced.Set(JavaEntry, PageInstanceLeft.Instance.Config)
                    UpdateJavaList()
                    ComboArgumentJavaSelect.IsDropDownOpen = False
                End Sub
                ComboArgumentJavaSelect.Items.Add(JavaItem)
                Dim Buttons As New List(Of MyIconButton)
                '从列表中移除按钮
                Dim IsOfficial As Boolean = PathUtils.IsParentOf($"{Paths.AppData}.minecraft\runtime\", JavaEntry.Folder)
                Dim DeleteButton As New MyIconButton With {.Logo = Logo.IconButtonStop, .Height = 24, .Width = 24}
                DeleteButton.IsEnabled = Not IsOfficial
                DeleteButton.ToolTip = If(DeleteButton.IsEnabled, "从列表中移除", "无法移除官方 Java")
                AddHandler DeleteButton.Click, Sub() ManuallyRemoveJava(JavaEntry)
                ToolTipService.SetShowOnDisabled(DeleteButton, True)
                Buttons.Add(DeleteButton)
                '打开文件夹按钮
                Dim OpenButton As New MyIconButton With {.Logo = Logo.IconButtonOpen, .LogoScale = 1.1, .Height = 24, .Width = 24}
                OpenButton.ToolTip = "打开文件夹"
                AddHandler OpenButton.Click, Sub() OpenExplorer(JavaEntry.JavaExePath)
                Buttons.Add(OpenButton)
                JavaItem.Buttons = Buttons
            Next
            Dim ImportItem As New MyListItem With {
                .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Title = " 导入电脑中已有的 Java…", .Type = MyListItem.CheckType.Clickable}
            AddHandler ImportItem.MouseLeftButtonUp,
            Sub(sender As Object, e As MouseButtonEventArgs)
                e.Handled = True
                ManuallyImportJava()
            End Sub
            ComboArgumentJavaSelect.Items.Add(ImportItem)
        Catch ex As Exception
            Logger.Error(ex, "更新 Java 下拉框失败")
        End Try
    End Sub
    Private Sub BtnAdvanceJavaSearch_Click() Handles BtnArgumentJavaSearch.Click
        ManuallySearchJava()
    End Sub

#End Region

    '版本隔离
    Private Sub ComboArgumentIndieV2_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboArgumentIndieV2.SelectionChanged
        If AniControlEnabled <> 0 Then Return
        Static IsReverting As Boolean = False
        If IsReverting Then Return
        If MyMsgBox("调整实例隔离设置后，你需要游戏存档、Mod 等文件手动迁移到新的游戏文件夹中。" & vbCrLf &
                    "如果发现存档消失，把这项设置改回来就能恢复。" & vbCrLf &
                    "如果你不会迁移存档，不建议修改这项设置！",
                    "警告", "我知道我在做什么", "取消", IsWarn:=True) = 2 Then
            IsReverting = True
            If e.RemovedItems.Count > 0 Then ComboArgumentIndieV2.SelectedItem = e.RemovedItems(0)
            IsReverting = False
        End If
        '实际应用设置
        Settings.Set("VersionArgumentIndieV2", sender.SelectedIndex = 0, Instance:=PageInstanceLeft.Instance)
    End Sub

    '启动前执行命令
    Private Sub TextAdvanceRun_TextChanged(sender As Object, e As TextChangedEventArgs) Handles TextAdvanceRun.TextChanged
        CheckAdvanceRunWait.Visibility = (TextAdvanceRun.Text <> "").ToVisibility
    End Sub

    '切换到全局设置
    Private Sub BtnSwitch_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSwitch.Click
        FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)
    End Sub

    '去除参数中的回车
    Private Sub ReplaceEnter(sender As MyTextBox, e As TextChangedEventArgs) Handles TextAdvanceJvm.TextChanged, TextAdvanceGame.TextChanged
        Dim NewText = sender.Text.ReplaceLineEndings(" ", mergeMultiple:=True)
        If NewText = sender.Text Then Return
        Dim CaretIndex = sender.CaretIndex
        sender.Text = NewText
        sender.CaretIndex = Math.Max(0, CaretIndex - 1)
    End Sub

    Private Sub BtnJvmPresetBalanced_Click() Handles BtnJvmPresetBalanced.Click
        TextAdvanceJvm.Text = "-XX:+AlwaysPreTouch -XX:+DisableExplicitGC -XX:-OmitStackTraceInFastThrow -Dfile.encoding=UTF-8 -Djdk.lang.Process.allowAmbiguousCommands=True"
        Hint("已填入「低卡顿通用」JVM 参数预设。", HintType.Green)
    End Sub

    Private Sub BtnJvmPresetModpack_Click() Handles BtnJvmPresetModpack.Click
        TextAdvanceJvm.Text = "-XX:+UnlockExperimentalVMOptions -XX:+AlwaysPreTouch -XX:+DisableExplicitGC -XX:+UseStringDeduplication -XX:-OmitStackTraceInFastThrow -Dfile.encoding=UTF-8 -Dfml.ignoreInvalidMinecraftCertificates=True -Dfml.ignorePatchDiscrepancies=True -Djdk.lang.Process.allowAmbiguousCommands=True"
        Hint("已填入「大型整合包」JVM 参数预设。", HintType.Green)
    End Sub

    Private Sub BtnJvmPresetClear_Click() Handles BtnJvmPresetClear.Click
        TextAdvanceJvm.Text = ""
        Hint("已清空实例额外 JVM 参数，将跟随全局设置。", HintType.Blue)
    End Sub

#Region "场景模式预设"

    Private Sub RefreshSceneProfilesUi()
        ComboSceneCustom.Items.Clear()
        If PageInstanceLeft.Instance Is Nothing Then
            BtnSceneApplyCustom.IsEnabled = False
            BtnSceneDeleteCustom.IsEnabled = False
            Return
        End If
        Dim CustomList = ModSceneProfile.ListProfiles(PageInstanceLeft.Instance).Where(Function(p) Not p.IsBuiltIn).ToList()
        For Each P In CustomList
            ComboSceneCustom.Items.Add(New MyComboBoxItem With {.Content = P.Name, .Tag = P.Id, .ToolTip = P.Description})
        Next
        If ComboSceneCustom.Items.Count > 0 Then
            ComboSceneCustom.SelectedIndex = 0
            BtnSceneApplyCustom.IsEnabled = True
            BtnSceneDeleteCustom.IsEnabled = True
        Else
            ComboSceneCustom.Items.Add(New MyComboBoxItem With {.Content = "（暂无自定义预设，可点击上方按钮保存）", .Tag = ""})
            ComboSceneCustom.SelectedIndex = 0
            BtnSceneApplyCustom.IsEnabled = False
            BtnSceneDeleteCustom.IsEnabled = False
        End If
    End Sub

    Private Sub ApplySceneAndRefresh(ProfileId As String)
        If PageInstanceLeft.Instance Is Nothing Then Return
        Dim Res = ModSceneProfile.ApplyProfile(PageInstanceLeft.Instance, ProfileId)
        Reload()
        LabSceneStatus.Text = Res.Summary
        LabSceneStatus.Visibility = Visibility.Visible
        Hint(Res.Summary, If(Res.Success, HintType.Green, HintType.Red))
    End Sub

    Private Sub BtnSceneSoloVisual_Click() Handles BtnSceneSoloVisual.Click
        ApplySceneAndRefresh(ModSceneProfile.BuiltInSoloVisualId)
    End Sub

    Private Sub BtnSceneMultiFps_Click() Handles BtnSceneMultiFps.Click
        ApplySceneAndRefresh(ModSceneProfile.BuiltInMultiFpsId)
    End Sub

    Private Sub BtnSceneSaveCustom_Click() Handles BtnSceneSaveCustom.Click
        If PageInstanceLeft.Instance Is Nothing Then Return
        Dim InputName = MyMsgBoxInput("保存自定义场景方案", "请输入方案名称（将记录当前内存/GC/JVM/options.txt 与 Mod 启用状态）：", $"自定义方案 {DateTime.Now:MM-dd HH:mm}")
        If InputName Is Nothing Then Return
        If String.IsNullOrWhiteSpace(InputName) Then
            Hint("方案名称不能为空！", HintType.Red)
            Return
        End If
        Try
            Dim Created = ModSceneProfile.SaveCurrentAsCustomProfile(PageInstanceLeft.Instance, InputName)
            RefreshSceneProfilesUi()
            For I = 0 To ComboSceneCustom.Items.Count - 1
                Dim Item = TryCast(ComboSceneCustom.Items(I), MyComboBoxItem)
                If Item IsNot Nothing AndAlso CStr(Item.Tag) = Created.Id Then
                    ComboSceneCustom.SelectedIndex = I
                    Exit For
                End If
            Next
            LabSceneStatus.Text = $"已保存自定义场景「{Created.Name}」（已记录启用 Mod {Created.EnabledMods.Count} 个、禁用 Mod {Created.DisabledMods.Count} 个）。"
            LabSceneStatus.Visibility = Visibility.Visible
            Hint($"已保存自定义场景「{Created.Name}」", HintType.Green)
        Catch ex As Exception
            Logger.Warn(ex, "保存自定义场景方案失败")
            Hint($"保存失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    Private Sub BtnSceneApplyCustom_Click() Handles BtnSceneApplyCustom.Click
        Dim Selected = TryCast(ComboSceneCustom.SelectedItem, MyComboBoxItem)
        Dim ProfileId = TryCast(Selected?.Tag, String)
        If String.IsNullOrEmpty(ProfileId) Then Return
        ApplySceneAndRefresh(ProfileId)
    End Sub

    Private Sub BtnSceneDeleteCustom_Click() Handles BtnSceneDeleteCustom.Click
        If PageInstanceLeft.Instance Is Nothing Then Return
        Dim Selected = TryCast(ComboSceneCustom.SelectedItem, MyComboBoxItem)
        Dim ProfileId = TryCast(Selected?.Tag, String)
        If String.IsNullOrEmpty(ProfileId) Then Return
        If ModSceneProfile.DeleteCustomProfile(PageInstanceLeft.Instance, ProfileId) Then
            RefreshSceneProfilesUi()
            LabSceneStatus.Text = "已删除选中的自定义场景方案。"
            LabSceneStatus.Visibility = Visibility.Visible
            Hint("已删除自定义场景方案", HintType.Blue)
        End If
    End Sub

    Private Sub RefreshOptionsAndLwjglUi()
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing Then Return
        Dim Tpl = If(Settings.Get(Of String)("GlobalOptionsTemplate"), "")
        Dim TplCount = If(String.IsNullOrWhiteSpace(Tpl), 0, Tpl.Split({vbCrLf, vbLf}, StringSplitOptions.RemoveEmptyEntries).Length)
        LabOptionsTemplateInfo.Text = LocalizationCore.TranslateText(If(TplCount > 0,
            $"当前已保存通用玩家设置模板（共 {TplCount} 项键位/FOV/音量/语言设置），可一键同步到此实例。",
            "尚未保存全局通用模板；先在一台配置好键位和画质的实例上点击「将当前实例设为通用模板」。"))

        Dim JsonPath = IO.Path.Combine(Instance.PathVersion, $"{Instance.Name}.json")
        If IO.File.Exists(JsonPath) Then
            Try
                Dim CurLwjgl = LwjglPatchCore.DetectLwjglVersion(IO.File.ReadAllText(JsonPath, Encoding.UTF8))
                Dim BakNote = If(LwjglPatchCore.HasLwjglBackup(JsonPath), "（存在 .lwjgl_bak.json 可还原）", "")
                LabCurrentLwjglInfo.Text = LocalizationCore.TranslateText(If(String.IsNullOrEmpty(CurLwjgl),
                    "当前实例 JSON 未包含独立的 org.lwjgl 库条目（可能继承自父版本或无需修改）。",
                    $"当前实例检测到 LWJGL {CurLwjgl}{BakNote}；可在右侧下拉框选择兼容的 3.x 目标版本进行替换。"))
                BtnRestoreLwjgl.IsEnabled = LwjglPatchCore.HasLwjglBackup(JsonPath)
            Catch ex As Exception
                LabCurrentLwjglInfo.Text = LocalizationCore.TranslateText($"读取实例 JSON 失败：{ex.Message}")
                BtnRestoreLwjgl.IsEnabled = False
            End Try
        Else
            LabCurrentLwjglInfo.Text = LocalizationCore.TranslateText("未找到实例主 JSON 文件。")
            BtnRestoreLwjgl.IsEnabled = False
        End If
    End Sub

    Private Sub BtnViewGlobalOptionsTemplate_Click() Handles BtnViewGlobalOptionsTemplate.Click
        Dim Tpl = If(Settings.Get(Of String)("GlobalOptionsTemplate"), "").Trim()
        If String.IsNullOrEmpty(Tpl) Then
            Hint("全局通用 options.txt 模板当前为空，请先点击「将当前实例设为通用模板」。", HintType.Blue)
            Return
        End If
        Dim Lines = Tpl.Split({vbCrLf, vbLf}, StringSplitOptions.RemoveEmptyEntries)
        Dim Preview = String.Join(vbCrLf, Lines.Take(22)) & If(Lines.Length > 22, vbCrLf & $"……等共 {Lines.Length} 项", "")
        MyMsgBox(Preview, $"通用 options.txt 模板 ({Lines.Length} 项)", "关闭")
    End Sub

    Private Sub BtnGotoAutoApplyOptions_Click() Handles BtnGotoAutoApplyOptions.Click
        FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)
    End Sub

    Private Sub BtnSaveGlobalOptionsTemplate_Click() Handles BtnSaveGlobalOptionsTemplate.Click
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing Then Return
        Dim Res = OptionsTemplateCore.ReadInstanceTemplate(Instance.PathIndie)
        If Res.KeyCount = 0 Then
            Hint("当前实例目录下还没有 options.txt，或没有可提取的设置项（请先启动一次游戏保存设置）。", HintType.Red)
            Return
        End If
        Settings.Set("GlobalOptionsTemplate", Res.TemplateText)
        RefreshOptionsAndLwjglUi()
        Hint($"已提取 {Res.KeyCount} 项玩家常用设置并保存为全局通用模板！", HintType.Green)
    End Sub

    Private Sub BtnApplyGlobalOptionsTemplate_Click() Handles BtnApplyGlobalOptionsTemplate.Click
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing Then Return
        Dim Tpl = If(Settings.Get(Of String)("GlobalOptionsTemplate"), "")
        If String.IsNullOrWhiteSpace(Tpl) Then
            Hint("请先从任意实例点击「将当前实例设为通用模板」。", HintType.Blue)
            Return
        End If
        Try
            Dim Updated = OptionsTemplateCore.ApplyTemplateToInstanceDir(Instance.PathIndie, Tpl)
            Hint($"已成功将通用设置模板套用到当前实例（共写入/更新 {Updated} 项）！", HintType.Green)
        Catch ex As Exception
            Hint($"套用通用模板失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    Private Sub BtnPatchLwjgl_Click() Handles BtnPatchLwjgl.Click
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing Then Return
        Dim JsonPath = IO.Path.Combine(Instance.PathVersion, $"{Instance.Name}.json")
        Dim SelItem = TryCast(ComboTargetLwjgl.SelectedItem, MyComboBoxItem)
        Dim TargetVer = If(SelItem?.Content?.ToString(), "3.3.3").Trim()
        If MyMsgBox($"确定将实例「{Instance.Name}」的 LWJGL 库切换为 {TargetVer} 吗？{vbCrLf}首次切换时将自动备份原 JSON 为 .lwjgl_bak.json。", "替换 LWJGL 版本", "确认替换", "取消") <> 1 Then Return
        Try
            Dim Res = LwjglPatchCore.ApplyLwjglPatchToInstance(JsonPath, TargetVer)
            If Not String.IsNullOrEmpty(Res.Warning) Then
                Hint(Res.Warning, HintType.Red)
            Else
                Instance.Load()
                RefreshOptionsAndLwjglUi()
                Hint($"已将 {Res.ReplacedCount} 条 LWJGL 库记录切换至 {TargetVer}（启动游戏时将自动补全对应依赖）！", HintType.Green)
            End If
        Catch ex As Exception
            Hint($"替换 LWJGL 失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    Private Sub BtnRestoreLwjgl_Click() Handles BtnRestoreLwjgl.Click
        Dim Instance = PageInstanceLeft.Instance
        If Instance Is Nothing Then Return
        Dim JsonPath = IO.Path.Combine(Instance.PathVersion, $"{Instance.Name}.json")
        If LwjglPatchCore.RestoreLwjglBackup(JsonPath) Then
            Instance.Load()
            RefreshOptionsAndLwjglUi()
            Hint("已从 .lwjgl_bak.json 还原实例原始 LWJGL 配置！", HintType.Green)
        Else
            Hint("未找到 .lwjgl_bak.json 备份文件。", HintType.Blue)
        End If
    End Sub

#End Region

End Class
