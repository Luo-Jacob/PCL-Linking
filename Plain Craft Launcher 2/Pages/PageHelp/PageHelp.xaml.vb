Public Class PageHelp
    Implements IRefreshable

    Private Class HelpTopic
        Public Property Category As String
        Public Property Title As String
        Public Property Badge As String
        Public Property Summary As String
        Public Property Steps As String()
        Public Property Tip As String
        Public Property ActionText As String
        Public Property ActionCallback As Action
        Public Property SecondaryActionText As String = ""
        Public Property SecondaryCallback As Action = Nothing
    End Class

    Private CurrentCategory As String = "ALL"
    Private IsInitializedUi As Boolean = False
    Private Topics As List(Of HelpTopic) = Nothing

    Private Sub PageHelp_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        If Not IsInitializedUi Then
            IsInitializedUi = True
            InitTopics()
            For Each Rb In PanHelpCategories.Children.OfType(Of MyRadioButton)()
                Rb.LabText.Margin = New Thickness(-2, 0, 8, 0)
            Next
        End If
        RenderHelpCards()
    End Sub

    Public Sub Refresh() Implements IRefreshable.Refresh
        SearchBox.Text = ""
        CurrentCategory = "ALL"
        BtnCatAll.Checked = True
        RenderHelpCards()
        Hint("已刷新帮助指南页面", Log:=False)
    End Sub

    Private Shared Sub OpenSelectedInstanceSubPage(SubPage As FormMain.PageSubType)
        If McInstanceSelected Is Nothing Then
            Hint("请先在「实例选择」中选中一个游戏实例！", HintType.Blue)
            FrmMain.PageChange(FormMain.PageType.InstanceSelect)
            Return
        End If
        If McInstanceLock.IsLocked(McInstanceSelected) Then
            Hint("当前实例正在被修改或运行中，请稍后再试！", HintType.Red)
            Return
        End If
        PageInstanceLeft.Instance = McInstanceSelected
        FrmMain.PageChange(FormMain.PageType.InstanceSetup, SubPage)
    End Sub

    Private Shared Sub OpenToolsOtherSection(SectionKey As String)
        FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsOther)
        RunInUi(Sub() FrmToolsOther?.ExpandSection(SectionKey))
    End Sub

    Private Sub InitTopics()
        Topics = New List(Of HelpTopic) From {
            New HelpTopic With {
                .Category = "安装启动",
                .Title = "1. 下载游戏本体、Mod 加载器与整合包安装",
                .Badge = "原版 / 加载器 / 整合包",
                .Summary = "在「下载 → 原版游戏」选定 Minecraft 版本并顺带装好 Fabric、Forge、NeoForge、OptiFine 或 LiteLoader；也支持在线检索或直接拖入整合包快速安装。",
                .Steps = {
                    "① 原版与加载器：打开顶部「下载 → 原版游戏」，选一个 MC 版本后在右侧勾选需要的 Mod 加载器或 OptiFine，点「开始安装」即会自动补全核心与依赖库。",
                    "② 整合包安装：可前往「下载 → 整合包」在线搜索安装，或把本地 .zip / .mrpack 整合包压缩包直接拖进 PCL Linking 主窗口触发安装向导。",
                    "③ 已有实例补装：如果想给已安装的原版实例追加或切换加载器，在「实例设置 → 修改」中直接勾选新版本加载器覆盖即可。"
                },
                .Tip = "安装完成后若启动前需要检查 Java，保持全局「自动匹配 Java」开启一般无需手动配置。",
                .ActionText = "去安装游戏",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadInstall),
                .SecondaryActionText = "搜整合包",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadPack)
            },
            New HelpTopic With {
                .Category = "安装启动",
                .Title = "2. 账号管理：正版登录、离线皮肤与外置登录",
                .Badge = "正版 / 离线 / 外置登录",
                .Summary = "支持微软正版登录（原生 OAuth 或官方 PCL 代验证）、多离线昵称切换、64×64 自定义离线皮肤，以及 Authlib-Injector 外置皮肤站登录，并可按单个实例独立覆盖登录方式。",
                .Steps = {
                    "① 正版登录：在启动页切到「正版」，若已填写经 Mojang 审核的微软 Client ID（可在设置填写或使用环境变量 PCL_MS_CLIENT_ID）可直接走设备码登录、换皮肤/披风与自动续期；未配置时可点「官方 PCL 代验证」调用本地官方 PCL 登录并启动，期间联机、好友与实用工具集均保持可用。",
                    "② 离线与皮肤：切到「离线」可直接输入或管理多个游戏名；在「设置 → 启动 → 离线皮肤」可选择 Steve / Alex / 随机默认模板，或指定本地 64×64 CustomSkin.png。",
                    "③ 外置登录与单实例指定：可将外置认证服务器（如 LittleSkin）链接直接拖入主窗口添加；若某个实例固定需正版/离线/指定皮肤站，可在对应实例「实例设置 → 设置 → 服务器与登录」单独覆盖全局账号与直连服务器地址。"
                },
                .Tip = "微软令牌与自定义 Client ID 均经 Windows DPAPI 绑定当前用户加密保存在本地；多离线账号可配合「更多 → 全局快捷键」一键轮换。",
                .ActionText = "回到启动页",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Launch),
                .SecondaryActionText = "前往启动设置",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)
            },
            New HelpTopic With {
                .Category = "安装启动",
                .Title = "3. 多游戏目录、实例隔离、收藏与桌面快捷方式",
                .Badge = "实例列表 / 快捷启动",
                .Summary = "支持管理多个 .minecraft 文件夹、独立控制实例隔离策略、星标收藏或隐藏实例，还能导出启动脚本或生成直进单机世界的桌面快捷方式。",
                .Steps = {
                    "① 多目录与实例选择：打开启动页左下角「实例选择」，左侧栏支持自动扫描、手动添加或新建多个 .minecraft 路径并随时切换。",
                    "② 实例整理：在「实例设置 → 概览」可改名、换图标、设为星标收藏或隐藏实例（在实例列表页按 F11 可临时显示已隐藏实例）。",
                    "③ 快捷方式与启动脚本：在「实例总览 → 高级管理」可生成桌面快捷方式或导出批处理启动脚本；在「世界存档」页还能为特定存档单独生成跳过主菜单直进世界的快捷方式。"
                },
                .Tip = "建议在全局设置保持「隔离可安装 Mod 的实例」开启，防止不同整合包的 mods 与 config 互相干扰。",
                .ActionText = "打开实例选择",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.InstanceSelect),
                .SecondaryActionText = "当前实例总览",
                .SecondaryCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceOverall)
            },
            New HelpTopic With {
                .Category = "安装启动",
                .Title = "4. 下载任务队列、测速择优、链接直达、整合包增量更新与下载历史",
                .Badge = "测速 / 链接 / 历史控制",
                .Summary = "支持批量下载队列、外部链接直达安装、已装整合包增量升级、一键全线路测速切换最快镜像，以及可按需关闭的本地下载历史与失败重试。",
                .Steps = {
                    "① 批量下载队列（默认关闭，可在设置开启）：去「设置 → 全局设置 → 下载选项」开启「启用添加到下载队列」后，在搜索列表点右侧「+」（或详情页「加入下载队列」）即可统一收集，再到「下载 → 下载管理与工具」批量装入同一实例。",
                    "② 外部链接直达与增量更新：在搜索页点「粘贴链接直达」（或下载管理页输入栏）粘贴 Modrinth / CurseForge 网址或 .mrpack/.zip 直链一键跳转；新装的 Modrinth / CurseForge 整合包支持「检测新版并增量更新」，自动对比变更并保留本地存档与自装 Mod。",
                    "③ 测速择优与可选下载历史：点「开始全线路测速 → 切换至最优线路」自动调优下载源；下方「下载历史记录」支持失败一键重试、重装到其他实例，也可随时取消勾选「记录下载历史」或到「设置 → 下载选项」关闭记录。"
                },
                .Tip = "国内网络初次使用「联机」拉取 EasyTier 时，启动器也会自动优先走已校验哈希的 GitHub 国内镜像（gh-proxy / ghfast）。",
                .ActionText = "打开下载管理与工具",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadManage),
                .SecondaryActionText = "打开任务管理",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.TaskManager)
            },
            New HelpTopic With {
                .Category = "联机社交",
                .Title = "5. EasyTier 免管理员联机、实时延迟与虚网加密侧通道",
                .Badge = "P2P / 侧通道同步",
                .Summary = "基于 EasyTier 用户态组网（--no-tun），无需安装虚拟网卡与管理员权限即可创建/加入房间，并内置 TCP 41729 加密侧通道自动核对 Mod、点对点拉取私有文件与直传存档。",
                .Steps = {
                    "① 创建与加入房间：房主在游戏内「对局域网开放」后进「联机 → 创建房间」填入端口，把邀请码与验证码发给好友（或一键群发）；好友进「加入房间」连入后，点「写入服务器列表」或「启动游戏并直连」即可开玩。",
                    "② 实时状态监控：房间内显示最近 30 秒延迟折线图、抖动统计、各成员直连/中继状态、丢包率与 NAT 类型，成员进出自带提示。",
                    "③ 虚网加密侧通道（HMAC + AES-256）：队友加入后后台自动静默核对房主 Mod 一致性（不一致会提示补齐：公开 Mod 在线下载，私有 Mod 与 config/ 支持经 EasyTier 虚网点对点从房主拉取）。",
                    "④ 虚网不限体积直传：点击房间内「虚网直传 / 世界存档移交」可互传任意大小的完整世界存档（自动跳过 session.lock、防 ZipSlip 并校对 SHA-256）或整合包大文件，也能一键同步房主 config/。"
                },
                .Tip = "首次联机缺少 EasyTier.zip 时会自动从国内镜像或 GitHub 官方源拉取并用内置 SHA-256 强制验真；如社区节点接口波动会自动触发 120 秒冷却回退内置可用节点。",
                .ActionText = "前往「联机」页面",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Link, FormMain.PageSubType.LinkMain)
            },
            New HelpTopic With {
                .Category = "联机社交",
                .Title = "6. 局域网存档扫描、剪贴板一键进房、固定房码与收藏夹",
                .Badge = "组局提速 / 收藏",
                .Summary = "免去手抄端口、拆解长段分享文案的繁琐操作，支持一键扫端口建房、剪贴板自动识别进房、固定车队房码以及常用房间收藏夹。",
                .Steps = {
                    "① 扫描建房：单人游戏开启局域网或本地服务端启动后，点联机大厅下方「扫描局域网存档」，自动捕获 4445 广播端口与本地开服端口一键建房。",
                    "② 剪贴板一键进房：复制朋友发来的整段带中文分享文案，点击「剪贴板一键进房」（或在加入弹窗直接粘贴）即可自动提取邀请码与验证码连入。",
                    "③ 固定房间码与收藏夹：在「设置 → 联机设置」开启「固定房主房间码」后每次用同端口建房码保持不变；加入过的房间会自动存于联机大厅底部「历史房间与收藏夹」，支持标星置顶、改名与一键重连。"
                },
                .Tip = "需要更换固定车队房码时，去「设置 → 联机设置」点一次「重置固定码」即可重新生成。",
                .ActionText = "前往「联机」页面",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Link, FormMain.PageSubType.LinkMain),
                .SecondaryActionText = "打开「联机设置」",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLink)
            },
            New HelpTopic With {
                .Category = "联机社交",
                .Title = "7. 网络与防火墙诊断（UAC 放行）、多端口穿透与断线重连",
                .Badge = "防火墙放行 / 排障",
                .Summary = "遇到连不上、局域网开放无响应、语音 Mod 不通或中继卡顿时，可用内置「网络与防火墙诊断」一键排查、UAC 放行规则，并支持语音/地图多端口与自动重连。",
                .Steps = {
                    "① 网络与防火墙诊断：在联机大厅点「网络与防火墙诊断」，或进房间后点监控卡右上角「连通性自检」，可一次性检查 EasyTier 组件完整度、easytier-core.exe 与 javaw.exe Windows 防火墙规则、节点 TCP RTT 与 Minecraft SLP 端口可达性。",
                    "② 一键 UAC 放行与报障：若检出防火墙规则缺失，直接在诊断报告窗口点「一键放行防火墙 (UAC)」后台提权添加；也可点「复制脱敏诊断报告」发给群友或房主快速定位。",
                    "③ 节点择优与多端口穿透：点「节点测速与择优」自动测出并应用最快前 3 个节点；在「设置 → 联机设置」可填入 Simple Voice Chat 语音端口 24454 或网页地图端口，并开启「断线 3 秒自动重连」。"
                },
                .Tip = "房主与好友尽量选用同一批低延迟节点或自建自定义节点，能显著提升 P2P 直连成功率。",
                .ActionText = "打开「联机设置」",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLink),
                .SecondaryActionText = "前往「联机」页面",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Link, FormMain.PageSubType.LinkMain)
            },
            New HelpTopic With {
                .Category = "联机社交",
                .Title = "8. 好友私聊、加密群聊、名片验密与「置顶重要卡片」栏",
                .Badge = "端到端加密 / 置顶栏",
                .Summary = "无自建中心服务器，靠双方名片与群密钥派生会话密钥并逐条 HMAC-SHA256 验密；支持多人群聊、失败重发、黑名单与聊天顶部折叠「置顶重要卡片」栏。",
                .Steps = {
                    "① 互加好友与握手：复制左上角「我的名片」发给朋友，点「+ 添加」（自动识别剪贴板名片），后台自动双向握手并在互通好友头像旁打上「✓」；可随时设昵称、改备注、设密码、重置密码或拉黑。",
                    "② 加密群聊：在「+ 添加 → 创建群聊」生成 G 开头的 8 位群号与 24 位密钥，进群后点「群名片」或「邀请成员」直接发入群卡片（单条消息最多 2000 字，Shift+Enter 换行，失败消息旁可「⚠ 重发」）。",
                    "③ 置顶重要卡片栏：群聊或私聊刷屏后不用翻历史，聊天区顶部「置顶重要卡片」栏会自动固定显示最新联机邀请、接力存档、实例同步与大文件入口，支持一键展开或收起。"
                },
                .Tip = "左下方「中继」默认使用公共 ntfy.sh（仅密文暂存约 12 小时）；网络受限可换成自建 ntfy 服务地址，拉黑好友后群内也会同步隐藏其消息。",
                .ActionText = "前往「好友与群聊」",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Friends)
            },
            New HelpTopic With {
                .Category = "联机社交",
                .Title = "9. >10 MB 离线大文件传输、多云后端（Pixeldrain / WebDAV / S3）与断点续传",
                .Badge = "无限分片 / 提取码 / 续传",
                .Summary = "解除 10 MB 限制：支持大文件流式 AES-256-CBC 分片加密与分片/整包双层 SHA-256 校验，可对接 Pixeldrain、WebDAV/Alist 或 S3 兼容存储长期保存，并支持断点续传与离线提取码。",
                .Steps = {
                    "① 发送文件与截图：点输入栏「文件」、直接把文件拖进聊天区或 Ctrl+V 粘贴截图即可流式分片加密发送；≤10 MB 走单包兼容旧版，>10 MB 默认按 8 MB 分片走 ntfy（约 3 小时有效）。",
                    "② 配置长期/永久存储：点左下角「中继」可切换后端并配置 Pixeldrain API Key（120 天保留、64 MB 分片、好友免账号直下）、WebDAV/Alist（支持配公开直链前缀实现永久保留）或 S3 兼容存储（Cloudflare R2 / MinIO / 阿里云 OSS，本机 SigV4 签名并生成 7 天只读预签名链接），所有凭据均经 DPAPI 本机加密。",
                    "③ 离线提取码与卡片重发：每张大文件卡片都能点「复制提取码」（PCLLK-FILE-V1:...）发给 QQ/微信，对方随时点输入栏「提取码」拉取解密；发送方也能免重传一键「重发卡片」。",
                    "④ 断点续传与审计：下载大文件意外中断时会自动在同路径保留 .pcllk.part 与 .pcllk.resume.json，下次保存到同一路径自动跳过已完成分片；「中继 → 大文件传输记录 / 审计」可清理残余缓存与查看事件总线审计。"
                },
                .Tip = "接收任何外链均经过 SSRF 与公网 HTTPS 白名单校验（严禁重定向与私网 IP 访问），并校验分片及整包 SHA-256。",
                .ActionText = "前往「好友」传文件",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Friends)
            },
            New HelpTopic With {
                .Category = "联机社交",
                .Title = "10. 实例自动同步、整合包环境快照打包与多主机轮换存档同步",
                .Badge = "环境快照 / 世界存档移交",
                .Summary = "面向固定联机小队的三大协同工具：订阅制实例同步（启动自动对齐 Mod+Config）、一键打包发送「整合包环境快照」，以及房主退游后把世界交棒给下一位房主的「世界存档移交」。",
                .Steps = {
                    "① 实例自动同步：选中好友或群后点「实例同步 → 设为发布源」，接收方点卡片绑定本地实例后，每次启动 PCL Linking 自动检测更新并同步 Mod 与可选 config/（覆盖前滚动备份 3 份），也能随时在绑定管理中手动触发。",
                    "② 整合包环境快照：点「实例同步 → 打包整合包环境快照发给好友」，按需选「核心环境（mods+config+defaultconfigs+kubejs）」「差分精简包（自动跳过 Modrinth 在线可下 Mod）」或「完整含材质光影」，好友点卡片「应用环境包到当前实例」即可防 ZipSlip 安全解压应用。",
                    "③ 多主机轮换存档同步：房主开启过联机并在正常退出 Minecraft 时若检测到 saves\\ 变更，会自动弹窗确认是否打包上传「世界存档移交卡片」（也可在实例同步菜单手动发起）；队友点击「接力导入到当前实例」前会自动滚动备份本地同名存档。"
                },
                .Tip = "环境快照与世界存档移交同样走你配置的大文件存储（Pixeldrain/WebDAV/S3 长期保留），即使房主下线，队友也能随时上线接力开玩。",
                .ActionText = "前往「好友」协同",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Friends)
            },
            New HelpTopic With {
                .Category = "联机社交",
                .Title = "11. 游戏内轻量消息浮窗与 Win32 无边框全屏切换",
                .Badge = "免切屏 / 无边框",
                .Summary = "无需 Alt+Tab 切出游戏：收到私信、群消息、世界存档移交或联机邀请时屏幕右上角弹出半透明浮窗，支持直接回消息、接邀请和一键切换运行中游戏的无边框全屏。",
                .Steps = {
                    "① 自动弹出与信息栏：收到新消息时自动浮现（8 秒无操作自动收起），顶部实时展示联机人数、延迟及当前游戏内存占用。",
                    "② 免切屏切会话回复：点顶部的 ‹ / › 切换好友与群聊，输入后按 Enter 直接发送加密消息；收到联机邀请点按钮直接加入。",
                    "③ 无边框全屏：点击右上角「无边框」可将运行中的 Minecraft 窗口全屏无标题栏贴合显示器（再点一次还原），多显示器下游戏设为「窗口化」切屏完全不黑屏。"
                },
                .Tip = "推荐去「更多 → 全局快捷键」绑定一个顺手组合键，随时呼出/收起浮窗或秒切无边框。",
                .ActionText = "呼出浮层看看",
                .ActionCallback = Sub() WinInGameOverlay.ToggleOverlay(),
                .SecondaryActionText = "去绑快捷键",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsHotkeys)
            },
            New HelpTopic With {
                .Category = "开服运维",
                .Title = "12. 本地一键开服（6 种核心）并与联机房间直接对接",
                .Badge = "Paper / Fabric 等",
                .Summary = "支持 Paper、Purpur、Vanilla、Fabric、NeoForge、Forge 一键生成与管理本地服务端，免路由器端口映射，开服后点一下就能接入 EasyTier 房间分享给朋友。",
                .Steps = {
                    "① 一键建服：打开「更多 → 服务器生成/管理」，留空目录默认建在 PCL Linking\\Servers\\核心-版本\\ 并自动识别历史已有服务端。",
                    "② 可视化参数：设定核心、MC 版本、Java 路径，直接图形化调整端口（默认 25565）、最大人数、MOTD、游戏模式、正版验证 (online-mode) 与分配内存。",
                    "③ 启动与分享联机：点击生成后「启动服务端」，启动就绪后点「共享至联机房间」，自动按当前开服端口开启 EasyTier 房间并复制邀请码。"
                },
                .Tip = "离线玩家或混合账号小队联机时，记得把「开启正版验证 (online-mode)」设为关闭。",
                .ActionText = "前往本地开服",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsServer)
            },
            New HelpTopic With {
                .Category = "开服运维",
                .Title = "13. 服务端崩溃守护、定时备份、插件更新与性能调优",
                .Badge = "运维管理 / ZGC",
                .Summary = "集成崩溃 5 秒自动拉起、定时世界备份、实时 PID/内存看板、OP/白名单管理、插件安装查更新、Aikar/ZGC 启动预设与客户端 Mod/存档同步。",
                .Steps = {
                    "① 守护与定时备份：勾选「崩溃自动重启（上限 3 次）」异常退出 5 秒后自启并留存 crash 日志；勾选「定时自动备份世界」定期压缩到 backups\\ 并滚动留最新 10 份。",
                    "② 控制台与玩家权限：提供进程内存/PID 仪表盘、常用指令快捷栏（say / kick / ban）以及图形化 OP / 白名单管理。",
                    "③ 插件管理与查更新：可在「已安装插件管理」查看核心兼容性与缺失前置、一键启停删改，支持通过 Modrinth + Hangar 批量检测新版覆盖升级；点「下载插件 / Mod」直装至 plugins\\ 或 mods\\。",
                    "④ JVM 与性能预设：内置「原版平衡」「联机流畅」「低配省内存」预设与「Aikar's Flags」「Generational ZGC」启动参数，图形化调视距、模拟距离、网络压缩与 Paper 实体参数。",
                    "⑤ 客户端互通：支持把当前客户端实例的非纯客户端 Mod 或单机世界存档直接同步到服务端。"
                },
                .Tip = "批量更新插件或同步客户端 Mod / 存档前，请先在控制台执行 stop 停稳服务端。",
                .ActionText = "前往本地开服",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsServer),
                .SecondaryActionText = "去下服务端插件",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadPlugin)
            },
            New HelpTopic With {
                .Category = "开服运维",
                .Title = "14. Minecraft 服务器状态探测 (SLP 1.7+) 与关注巡检",
                .Badge = "TCP 探针 / 巡检",
                .Summary = "不用启动游戏，直接发起原生 TCP SLP 握手获取任何服务器的在线人数、RTT 延迟、版本、MOTD 与在线玩家样本，支持一键写回服务器列表。",
                .Steps = {
                    "① 填写目标地址：进入「更多 → 服务器状态探测」，手动输入 IP:端口，或一键自动填入本地开服地址 / 当前已加入的 EasyTier 虚网映射地址。",
                    "② 探活与关注列表：点击「立即探测」查看实时反馈；常用外服可加入「关注列表」，下次点击「全部刷新」批量巡检全部关注服状态。",
                    "③ 写服或直连：探测成功后支持直接「写入当前实例服务器列表 (servers.dat)」或「用当前实例直连启动」。"
                },
                .Tip = "探测好友创建的 EasyTier 联机房间前，需要先在「联机」页加入该房间。",
                .ActionText = "打开服务器探测",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsServerPing),
                .SecondaryActionText = "前往本地开服",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsServer)
            },
            New HelpTopic With {
                .Category = "Mod排雷",
                .Title = "15. 多平台资源下载、前置与光影联动及「常用配置清单」",
                .Badge = "配置清单 / 前置 / 光影联动",
                .Summary = "汇集 Modrinth、CurseForge、Hangar 与 SpigotMC 检索，支持实例锁定筛选、「仅显示最新资源」、一键下载必需/可选前置、光影引擎联动与「常用配置清单」（Mod+材质+光影+数据包）。",
                .Steps = {
                    "① 实例锁定与快捷筛选（默认保持原版简洁体验）：搜索页可勾选「锁定当前实例」带入版本/加载器；如需详情页「仅显示最新资源」与「自动安装必需依赖」，可在「设置 → 全局设置 → 下载选项」开启，未开启时下载流程与原版 PCL 一致。",
                    "② 光影引擎联动与好友分享：下载光影包若检测到实例缺失 Iris / Oculus / OptiFine 会提示一键补装引擎；任意详情页点「分享至好友 / 群组」可发分享卡片给队友直达安装。",
                    "③ 常用配置清单：进入「下载 → 常用配置清单」可管理包含 Mod、资源包、光影包与数据包的个人配置方案，支持从实例提取、发卡片给好友、以及选定版本后一键全自动部署。"
                },
                .Tip = "可以在「设置 → 全局设置 → 下载选项」按需开启或关闭「仅显示最新资源」「自动安装必需依赖」「添加到下载队列」「锁定当前实例」与「记录下载历史」。",
                .ActionText = "管理常用配置清单",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadPresets),
                .SecondaryActionText = "去搜 Mod",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadMod)
            },
            New HelpTopic With {
                .Category = "Mod排雷",
                .Title = "16. 实例 Mod 管理、启动前 6 类体检与跨版本兼容预检",
                .Badge = "防崩体检 / 跨版预检",
                .Summary = "支持本地 Mod 启停、批量升级与检索，并在游戏启动前静态扫描 .jar 元数据，拦截重复、缺前置与错放加载器等隐患，也能预评估整合包向高版本 MC 升级的可行性。",
                .Steps = {
                    "① 6 类启动前体检：在「实例设置 → Mod 管理」默认开启「启动前自动体检冲突」，点「报错选项」或去「设置 → 启动」可分别开关 6 项检测（重复 Mod ID、加载器错放、缺失前置、MC 版本不匹配默认拦截；Breaks 声明冲突与误装纯服务端 Mod 默认仅作参考提醒）。",
                    "② 一键处理：体检弹出后支持一键把重复或错放的 Mod 改名为 .disabled 禁用而不直接删文件，避免误删自制资源。",
                    "③ 跨版本兼容预检：在 Mod 管理页点「跨版本兼容预检」，选定目标新版本与加载器后即可列出已支持新版、有替代和尚未适配的 Mod 清单。"
                },
                .Tip = "如使用了 Sinytra Connector 等跨加载器转接模组，建议在体检提醒开关里临时取消对应误报拦截项。",
                .ActionText = "打开当前实例 Mod 管理",
                .ActionCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceMod)
            },
            New HelpTopic With {
                .Category = "Mod排雷",
                .Title = "17. 实时日志监控、实用工具集离线崩溃分析与脱敏崩溃诊断摘要",
                .Badge = "实时监控 / 脱敏报障",
                .Summary = "游戏运行中实时过滤捕获异常流，游戏关闭或几小时后再启动也能在实用工具集随时扫描历史 crash-reports / hs_err / latest.log 并一键复制已脱敏路径的「脱敏崩溃诊断摘要」。",
                .Steps = {
                    "① 实时日志窗口：点标题栏右侧日志按钮或「实例总览 → 打开实时日志」，支持多进程切换、WARN/ERROR/Mod报错分级过滤、正则搜索、一键智能诊断与导出完整 .log。",
                    "② 离线崩溃分析：打开「更多 → Minecraft 崩溃与日志智能分析」，点「分析当前实例日志」（突破 3 分钟时间限制）自动扫描最新 crash-reports、hs_err 与 latest.log，或点「导入日志 / 崩溃包分析」手动挑选 .txt / .log / .zip（也可直接拖进启动器主窗口）。",
                    "③ 脱敏脱敏崩溃诊断摘要：诊断结果弹框点「复制脱敏崩溃诊断摘要」，自动整理实例版本、加载器、核心结论及堆栈，并将本机 Windows 用户名替换为 %USERPROFILE% 保护隐私。"
                },
                .Tip = "去交流群报 Bug 或求助时优先复制「脱敏崩溃诊断摘要」，既清楚又不会泄露电脑用户名。",
                .ActionText = "打开「更多 → 实用工具集」分析",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsToolbox),
                .SecondaryActionText = "打开实时日志",
                .SecondaryCallback = Sub() WinGameLog.ShowOrActivate()
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "18. 修改实例加载器、导出整合包 (.zip / .mrpack) 与资源管理",
                .Badge = "加载器修改 / 导出打包",
                .Summary = "无需重下整个版本，即可直接加装、升级或卸载实例的 Mod 加载器，也能导出成完整整合包或轻量 .mrpack，并统一检查更新资源包与光影包。",
                .Steps = {
                    "① 修改加载器：打开实例「实例设置 → 修改」，支持给现有实例安全安装、升级或卸除 Forge、NeoForge、Fabric 与 OptiFine。",
                    "② 导出整合包：进入「实例设置 → 导出」，选择需包含的目录、配置文件或附带 PCL 启动器后即可一键导出标准 .zip；不附带启动器时还能选择导出跨平台 .mrpack 格式。",
                    "③ 材质与光影更新：在「实例设置 → 资源与光影」统一管理该实例的资源包和光影包并在线检查新版更新。"
                },
                .Tip = "仅做朋友间传输环境配置而不需要带启动器本体时，推荐使用「好友 → 实例同步 → 打包环境快照」或导出 .mrpack。",
                .ActionText = "打开实例「修改」",
                .ActionCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceModify),
                .SecondaryActionText = "打开实例「导出」",
                .SecondaryCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceExport)
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "19. 实例对比 (Diff)、键位与设置迁移、按键冲突检测与瘦身",
                .Badge = "Diff / 键位迁移 / 瘦身",
                .Summary = "装了多个整合包后快速找出双实例差异、免重配把旧版本顺手的快捷键与画面设置迁移过来，并按实际按下的按键排查 Mod 快捷键冲突。",
                .Steps = {
                    "① 实例对比 (Diff)：进入「实例总览 → 高级管理 → 实例对比 (Diff)」，选择对比目标实例后并排展示两边独有 Mod 及 config 差异，可勾选缺掉的在线 Mod 一键补齐。",
                    "② 键位与设置迁移：点「迁移键位与设置」，勾选只迁移按键绑定 (key_*)、画面设置或音频滑条即可安全合并进目标 options.txt（写入前自动保留 .bak 备份）。",
                    "③ 按键冲突检测与瘦身：点「按键冲突检测」按触发键聚合并支持一键解绑冲突的 Mod 按键；点「清理缓存与冗余文件」可批量清掉该实例陈旧日志与残留缓存释放磁盘空间。"
                },
                .Tip = "联机前如果自己单独加过客户端优化 Mod 怕影响对齐，Diff 是最快查明多了哪个文件的方法。",
                .ActionText = "打开「实例总览」",
                .ActionCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceOverall),
                .SecondaryActionText = "查看资源与光影",
                .SecondaryCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceAssets)
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "20. 世界存档管理、NBT 编辑、卡服救援与区块剪裁备份",
                .Badge = "GameRules / 卡服救援",
                .Summary = "不用进游戏即可修改世界名称/难度/种子与常用 GameRules、安全将掉虚空或崩溃区卡死的玩家传回出生点、按停留时长瘦身废区块，并支持退出自动备份 saves。",
                .Steps = {
                    "① GameRules 与种子修改：进入「实例设置 → 世界存档」，选中任意存档后可开关死亡不掉落、昼夜/天气与常用规则，点击「修改种子 / 自定义规则…」即可直接改写 level.dat 并保留 level.dat_old 备份。",
                    "② 卡服玩家救援：展开下方「玩家状态、背包概览与卡服救援」，能预览玩家所在维度、坐标与生命值；遇玩家卡崩溃区或掉虚空，点击「重置玩家坐标至出生点」自动重置安全坐标、清空速度与火焰并备份 _old 文件。",
                    "③ 区块瘦身与退出自动备份：跑图后存档过大可用区块剪裁删掉低停留时间的 region/*.mca（默认备份到 RegionBackups）；在「实例设置 / 快照」勾上「退出自动备份存档」后正常退游且 saves 有变更会自动打备份。"
                },
                .Tip = "仅进游戏主界面就退出时不会重复创建冗余空备份，且写 level.dat 前请先关闭游戏或单机世界。",
                .ActionText = "打开「世界存档」",
                .ActionCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceSaves),
                .SecondaryActionText = "打开「实例设置」",
                .SecondaryCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceSetup)
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "21. 实例增量快照 (ModSnapshot) 与崩溃一键回滚",
                .Badge = "快照还原 / 启动备份",
                .Summary = "折腾测试新 Mod 或改复杂配置前随手打个本地增量快照，若更新翻车哪怕游戏崩溃弹窗中也能直接一键恢复到修改前的稳定状态。",
                .Steps = {
                    "① 创建与自动保护：进入「实例设置 → 实例快照」，自选打包范围（mods / config / resourcepacks / shaderpacks / options / saves）与备注后生成快照；支持开启每次启动游戏前自动备份。",
                    "② 一键恢复与崩溃回滚：点击历史快照的「恢复」会先在后台完整校验并解压到临时目录，安全通过后再替换原文件；当游戏闪退触发崩溃分析窗时也能直接选恢复最近可用快照。"
                },
                .Tip = "快照全部保存在实例目录的 PCL Linking\\Snapshots\\ 下，不会污染原版文件结构。",
                .ActionText = "打开「实例快照」",
                .ActionCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceSnapshot)
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "22. 游玩时长统计榜单与「单人画质 / 多人联机」场景切换",
                .Badge = "时长排行 / 场景预设",
                .Summary = "精准记录每个实例的历史游玩时长与启动次数，且能在「单人高画质」和「多人高帧联机」之间一键切换 JVM 参数、视距、帧率上限以及光影 Mod 开关。",
                .Steps = {
                    "① 游玩时长排行：正常启动和游玩结束后会自动把本次时长写入 PCL Linking\\Playtime.json，在「实例总览」顶部即可看到当前实例时长与「全部实例统计排行」。",
                    "② 一键场景预设：进入「实例设置 → 设置」顶部「场景预设模式」栏，「单人画质向」自动拉高视距与优化 GC 并启用 Iris/Oculus 光影 Mod；「多人高帧联机向」调低视距并把纯客户端光影 Mod 改为 .disabled 提升帧数。",
                    "③ 保存个人预设：自己微调出最佳配置组合后点「将当前配置存为自定义预设」，随时一键套用。"
                },
                .Tip = "内置场景预设只调性能与视觉项，不会禁用会影响联机配方或生物群系的核心玩法 Mod。",
                .ActionText = "打开「实例设置」",
                .ActionCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceSetup),
                .SecondaryActionText = "查看游玩统计",
                .SecondaryCallback = Sub() OpenSelectedInstanceSubPage(FormMain.PageSubType.InstanceOverall)
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "23. 实用工具集实用工具、3D 皮肤头像导出与多资源包冲突合并",
                .Badge = "实用工具集 / 3D皮肤 / 合并",
                .Summary = "「更多」顶部栏与左侧栏整合了实用工具、快捷键、开服与探测、Java 管理与社区扩展中心，并在「其他」分组提供皮肤 3D 预览、资源包合并、MC 计算与地图画制作。",
                .Steps = {
                    "① 实用工具集常规工具：支持一键「清理垃圾」（只清临时文件与 7 天前旧压缩日志，绝不删存档与 Mod）、今日人品、生成桌面快捷方式、打开便携目录、HTTP/HTTPS 断点可取消下载，以及自定义标题文字生成高清像素风格「Minecraft 成就图标 PNG」。",
                    "② 3D 皮肤预览与头像导出：进入「更多 → 其他 → 皮肤 3D 预览」，可加载当前账号、本地 PNG 或在线查询正版玩家名皮肤；支持细臂/粗臂 (Alex/Steve)、显示披风与鞘翅预览，并导出 3D 截图或 64×64 / 96×96 / 128×128 像素头像 PNG。",
                    "③ 资源包冲突合并：在「更多 → 其他 → 资源包合并」导入多个 .zip 或文件夹并调整上下覆盖顺序；若发现同名贴图或模型文件冲突，可点击逐项选定保留哪个包的资产，一键合成为全新单个资源包。"
                },
                .Tip = "顶部栏「帮助」（位于「更多」与「设置」之间）可随时查看全功能指南；「更多」底部提供直达 logs / GitHub Issues 的「反馈与日志」。",
                .ActionText = "打开「更多」",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsToolbox),
                .SecondaryActionText = "打开「皮肤 3D 预览」",
                .SecondaryCallback = Sub() OpenToolsOtherSection("skin3d")
            },
            New HelpTopic With {
                .Category = "常见排查",
                .Title = "24. 全局设置：Java 内存、中英切换、主题外观与主页定制",
                .Badge = "Java / EN / 主题主页",
                .Summary = "支持智能匹配与下载 Java、动态物理内存分配、简体中文与 English 实时无重启切换、浅色/深色/跟随系统主题、背景图/音乐及丰富预设与自定义 Custom.xaml 主页。",
                .Steps = {
                    "① Java 与内存分配：在「设置 → 全局设置」默认由系统按 Minecraft 版本智能匹配本地或自动下载 JDK；可按需改为手动指定固定 Java、调整游戏内存上下限或全局 JVM 参数。",
                    "② 界面语言与主题：在「设置 → 个性化」支持 简体中文 / English 随时切换（所有界面与资源列表实时同步翻译），以及切换主题配色、跟随 Windows 系统浅/深色、调节窗体透明度和背景音乐/壁纸文件夹。",
                    "③ 主页市场与定制：提供内置新闻主页、更新日志、每日整合包推荐等多套在线预设，以及读取本地 Custom.xaml 实现个性化启动页。"
                },
                .Tip = "如果在英文界面下想切回中文，在「Settings → Personalization → Language」直接选回「简体中文」即可。",
                .ActionText = "前往「全局设置」",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch),
                .SecondaryActionText = "前往「个性化」",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupUI)
            },
            New HelpTopic With {
                .Category = "常见排查",
                .Title = "25. 全局快捷键 (17 项)、便携目录保护、更新与常见问题",
                .Badge = "17 种热键 / 隐私 / 更新",
                .Summary = "支持为 17 项核心操作录制全局快捷键，全部个人数据均采用便携目录与 Windows DPAPI 保护；提供 GitHub 版本检查更新与高频故障标准排查路径。",
                .Steps = {
                    "① 17 项全局快捷键：前往「更多 → 全局快捷键」，支持录制快捷启动选中实例、打开最新日志、打开目录、轮换离线账号、显隐启动器、切换游戏内浮窗、切换无边框全屏及直跳页面等 17 个动作（可勾选仅窗体聚焦时响应，默认全空防抢热键）。",
                    "② 便携目录与安全架构：全部配置、好友记录、事件总线安全审计与日志均保存在启动器同级 PCL Linking\\ 文件夹；所有令牌与存储密钥（微软 / CurseForge / 粘性房码 / Pixeldrain / WebDAV / S3）全量经 Windows DPAPI 加密，无内置遥测。",
                    "③ 版本自动更新与排障速查：在「设置 → 版本与关于」默认开启「自动下载 GitHub 最新版并覆盖重启」（关闭需二次确认），检测到 GitHub Releases 新版本后会自动校验 SHA-256 下载覆盖当前程序并重启（默认不保留 .exe.old 备份，需要时可勾选开启）；遇联机不通先跑大厅「网络与防火墙诊断 + UAC 放行 + 节点测速」；遇游戏闪退先跑「Mod 体检 + 崩溃分析」再考虑快照回滚。"
                },
                .Tip = "如需向社区群反馈 Bug，建议附带「更多崩溃分析」或「联机诊断」生成的脱敏摘要以及 Log1.txt（切勿包含个人私钥）。",
                .ActionText = "配置「全局快捷键」",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsHotkeys),
                .SecondaryActionText = "打开「设置 → 版本与关于」",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupAbout)
            },
            New HelpTopic With {
                .Category = "开服运维",
                .Title = "26. 下载页一键获取服务端核心（Paper / Purpur / Leaf / Fabric / NeoForge）",
                .Badge = "服务端核心直下",
                .Summary = "除实用工具集完整开服面板外，现在在「下载 → 服务端核心」也可直接选择目标核心与 MC 版本一键拉取最新构建 Jar 或服务端安装器。",
                .Steps = {
                    "① 选择核心与版本：进入「下载 → 服务端核心」，支持 Paper、Purpur、Leaf（高优化分支）、Fabric Server 与 NeoForge Server 安装器，自动在线拉取对应可用 MC 版本。",
                    "② 自动脚本与目录联动：默认自动在保存目录生成已同意协议的 eula.txt 与启动脚本 start.bat，并一键绑定为「服务器管理」默认目录。",
                    "③ 搭配插件直装：设置好服务端目录后，前往「下载 → 插件」挑选任意插件时详情页按钮即可直接将插件装入该服务端的 plugins\\。"
                },
                .Tip = "如果需要使用图形化改端口/白名单/插件升级/定时备份控制台，下载完核心后直接打开「更多 → 服务器生成/管理」即可。",
                .ActionText = "下载服务端核心",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadServerCore),
                .SecondaryActionText = "去下服务端插件",
                .SecondaryCallback = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadPlugin)
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "27. 实用工具集 MC 计算器、圆/椭圆网格、MOTD 渐变与 UUID 查询",
                .Badge = "坐标 / 建材 / MOTD / UUID",
                .Summary = "打开「更多 → 其他」，内含相互独立的折叠卡片：坐标/区块/建材换算、圆/椭圆像素网格生成器、彩色 MOTD / /tellraw / Hex 渐变生成器以及 UUID / 玩家名查询。",
                .Steps = {
                    "① 坐标、区块与建材：主世界与下界 1:8 双向互算、定位区块坐标与 r.x.z.mca 区域文件名；输入方块总数实时拆分成潜影盒 + 组 + 个。",
                    "② 圆/椭圆像素生成：设定横向/纵向半径及空心或实心填充，生成高清网格并统计总方块数量。",
                    "③ MOTD 渐变与 UUID：可视化插入 § 颜色码或启用双色 Hex RGB 渐变并一键复制 § / /tellraw / MiniMessage；支持即时计算离线 UUIDv3 与联网查询正版 UUID 及皮肤地址。"
                },
                .Tip = "改存档 playerdata 或加白名单时，按服务器 online-mode 开关分别选用「正版 UUID」或「离线 UUIDv3」。",
                .ActionText = "打开实用计算与文字",
                .ActionCallback = Sub() OpenToolsOtherSection("mccalc")
            },
            New HelpTopic With {
                .Category = "实例定制",
                .Title = "28. 图片转地图画 / .litematic 投影，以及自定义唱片资源包",
                .Badge = "Litematica 投影 / .ogg 唱片包",
                .Summary = "在「更多 → 其他」各自展开对应独立卡片即可完成本地图片量化转标准 .litematic 投影文件或 .nbt 结构，或把 .ogg / MP3 / WAV 音轨打包为可即插即用的唱片资源包。",
                .Steps = {
                    "① 图片转地图画与 .litematic：选择图片与尺寸（64×64、1×1/1×2/2×2 地图等），勾选「仅用生存易获取方块」和「Floyd-Steinberg 抖动」后生成像素预览与材料统计，可直接导出 Litematica v6 (.litematic)、原版结构 (.nbt) 或预览 PNG。",
                    "② 自定义音频唱片包：直接导入 .ogg 可零依赖一键生成资源包 .zip；导入 MP3/WAV/FLAC 时如本机未装 ffmpeg，点一次「下载便携版 ffmpeg」即可自动转码打包，并可选直接放进当前实例 resourcepacks\\。"
                },
                .Tip = "导出的 .litematic 投影放入当前实例 schematics\\ 后，在游戏内配合 Litematica 投影 Mod 即可直接渲染或自动建造地图画。",
                .ActionText = "打开地图画与唱片",
                .ActionCallback = Sub() OpenToolsOtherSection("creative")
            },
            New HelpTopic With {
                .Category = "常见排查",
                .Title = "29. Java 环境健康体检与 Temurin 8 / 17 / 21 一键安装",
                .Badge = "Java 体检 / 一键安装",
                .Summary = "集中体检本机 Java 8、17、21 完备情况，支持一键便携下载 Eclipse Temurin 对应版本并自动校验 SHA-256 与注册，也可估算磁盘占用并卸载无用便携 Java。",
                .Steps = {
                    "① 健康看板与扫描：进入「更多 → Java 环境管理」直观查看 1.16.5-(Java 8)、1.17~1.20.4(Java 17)、1.20.5+(Java 21) 就绪状态，可点击「重新扫描本机 Java」或手动导入 java.exe。",
                    "② 一键便携安装与清理：缺少任意主版本直接点击「下载 Java 8 / 17 / 21」，将从 Adoptium 自动拉取、安全解压到 PCL Linking\\Java\\ 并注册；点击列表条目可计算文件夹体积并安全卸载便携版本。"
                },
                .Tip = "老版本 Forge（如 1.12.2）切记保留 Java 8，现代整合包（1.20.5+）优先使用 Java 21。",
                .ActionText = "打开 Java 环境管理",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsJava)
            },
            New HelpTopic With {
                .Category = "常见排查",
                .Title = "30. PCLLK 社区扩展中心（支持任意内容扩展与可选 DLL 插件）",
                .Badge = "全能双轨扩展",
                .Summary = "扩展可以是任何内容：下载源、自定义 UI 面板/页面、快捷工作流、主题配色、常用配置预设、实用工具或第三方 .NET DLL 插件。声明式扩展默认安全运行，DLL 扩展默认拦截。",
                .Steps = {
                    "① 安装与管理：进入「更多 → 社区扩展中心」，可导入 .pcllkext / .zip 扩展包，或点「新建空白扩展模板」按需编写扩展并随时启停或卸载。",
                    "② 扩展任意内容：声明式扩展可自定义任意 kind 分类标签，注册下载条目与镜像站，注入安全 XAML 卡片、自定义扩展页面与按钮动作（打开网页、HTTPS 下载、解析 Modrinth/CurseForge 链接、跳转功能页、切换配色、打开目录、复制文本等）。",
                    "③ 高级 DLL 代码扩展：只有当你完全信任某开源/开发者扩展并手动勾选「允许加载第三方 .NET DLL 代码扩展」后，启动器才会加载实现了 IPcllkExtension 的程序集（支持事件发布与完整宿主 API）。"
                },
                .Tip = "建议优先使用免代码的声明式 JSON+XAML 扩展包；导入未知来源含 DLL 的扩展前请务必谨慎核验。",
                .ActionText = "打开社区扩展中心",
                .ActionCallback = Sub() FrmMain.PageChange(FormMain.PageType.Tools, FormMain.PageSubType.ToolsExtensions)
            }
        }
    End Sub

    Private Sub Category_Changed(sender As MyRadioButton, raiseByMouse As Boolean) Handles BtnCatAll.Check, BtnCatLaunch.Check, BtnCatMulti.Check, BtnCatServer.Check, BtnCatModDiag.Check, BtnCatInstance.Check, BtnCatFaq.Check
        If Not IsInitializedUi Then Return
        CurrentCategory = If(sender.Tag?.ToString(), "ALL")
        RenderHelpCards()
    End Sub

    Private Sub SearchBox_TextChanged() Handles SearchBox.TextChanged
        If Not IsInitializedUi Then Return
        RenderHelpCards()
    End Sub

    Private Sub RenderHelpCards()
        If Topics Is Nothing OrElse PanHelpCards Is Nothing Then Return
        Dim Kw = If(SearchBox.Text, "").Trim()
        Dim Matched = Topics.Where(
        Function(t)
            If CurrentCategory <> "ALL" AndAlso Not String.Equals(t.Category, CurrentCategory, StringComparison.OrdinalIgnoreCase) Then
                Return False
            End If
            If Kw.Length = 0 Then Return True
            Return t.Title.IndexOf(Kw, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   t.Summary.IndexOf(Kw, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   t.Tip.IndexOf(Kw, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   t.Badge.IndexOf(Kw, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   t.Steps.Any(Function(s) s.IndexOf(Kw, StringComparison.OrdinalIgnoreCase) >= 0)
        End Function).ToList()

        PanHelpCards.Children.Clear()
        LabHelpCount.Text = If(Kw = "" AndAlso CurrentCategory = "ALL",
                               LocalizationCore.TranslateText("共 ") & Matched.Count & LocalizationCore.TranslateText(" 项功能指南"),
                               LocalizationCore.TranslateText("匹配显示 ") & Matched.Count & LocalizationCore.TranslateText(" 项功能指南"))
        CardHelpEmpty.Visibility = If(Matched.Any(), Visibility.Collapsed, Visibility.Visible)

        For Each Item In Matched
            PanHelpCards.Children.Add(BuildHelpCard(Item))
        Next
    End Sub

    Private Function BuildHelpCard(Topic As HelpTopic) As MyCard
        Dim Card As New MyCard With {
            .Title = Topic.Title,
            .Margin = New Thickness(0, 0, 0, 14),
            .CornerRadius = New CornerRadius(6)
        }
        Dim Body As New StackPanel With {.Margin = New Thickness(25, 38, 25, 16)}

        '顶部简介与标签行
        Dim TagRow As New StackPanel With {.Orientation = Orientation.Horizontal, .Margin = New Thickness(0, 0, 0, 8)}
        Dim TagBorder As New Border With {
            .CornerRadius = New CornerRadius(4),
            .Padding = New Thickness(7, 2, 7, 2),
            .Margin = New Thickness(0, 0, 8, 0),
            .VerticalAlignment = VerticalAlignment.Center
        }
        TagBorder.SetResourceReference(Border.BackgroundProperty, "ColorBrush3")
        TagBorder.Child = New TextBlock With {
            .Text = Topic.Category,
            .Foreground = Brushes.White,
            .FontSize = 11,
            .FontWeight = FontWeights.Bold
        }
        TagRow.Children.Add(TagBorder)

        Dim BadgeBorder As New Border With {
            .CornerRadius = New CornerRadius(4),
            .Padding = New Thickness(7, 2, 7, 2),
            .VerticalAlignment = VerticalAlignment.Center
        }
        BadgeBorder.SetResourceReference(Border.BackgroundProperty, "ColorBrush7")
        Dim BadgeLab As New TextBlock With {
            .Text = Topic.Badge,
            .FontSize = 11,
            .FontWeight = FontWeights.SemiBold
        }
        BadgeLab.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
        BadgeBorder.Child = BadgeLab
        TagRow.Children.Add(BadgeBorder)
        Body.Children.Add(TagRow)

        Dim SumTb As New TextBlock With {
            .Text = Topic.Summary,
            .TextWrapping = TextWrapping.Wrap,
            .FontSize = 13,
            .LineHeight = 19,
            .Margin = New Thickness(0, 0, 0, 10)
        }
        SumTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
        Body.Children.Add(SumTb)

        '操作步骤区
        Dim StepsBox As New Border With {
            .CornerRadius = New CornerRadius(6),
            .Padding = New Thickness(13, 10, 13, 10),
            .Margin = New Thickness(0, 0, 0, 10)
        }
        StepsBox.SetResourceReference(Border.BackgroundProperty, "ColorBrushSurface")
        Dim StepsStack As New StackPanel()
        For i As Integer = 0 To Topic.Steps.Length - 1
            Dim StepTb As New TextBlock With {
                .Text = Topic.Steps(i),
                .TextWrapping = TextWrapping.Wrap,
                .FontSize = 12.5,
                .LineHeight = 19,
                .Margin = If(i < Topic.Steps.Length - 1, New Thickness(0, 0, 0, 5), New Thickness(0))
            }
            StepTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray1")
            StepsStack.Children.Add(StepTb)
        Next
        StepsBox.Child = StepsStack
        Body.Children.Add(StepsBox)

        '底栏：小贴士 + 一键跳转按钮
        Dim FooterGrid As New Grid()
        FooterGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        FooterGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim TipTb As New TextBlock With {
            .Text = LocalizationCore.TranslateText("提示：") & Topic.Tip,
            .TextWrapping = TextWrapping.Wrap,
            .FontSize = 12,
            .VerticalAlignment = VerticalAlignment.Center,
            .Margin = New Thickness(0, 0, 14, 0)
        }
        TipTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray3")
        Grid.SetColumn(TipTb, 0)
        FooterGrid.Children.Add(TipTb)

        Dim BtnPanel As New StackPanel With {.Orientation = Orientation.Horizontal, .VerticalAlignment = VerticalAlignment.Center}
        If Topic.ActionCallback IsNot Nothing Then
            Dim CapturedMain = Topic.ActionCallback
            Dim BtnMain As New MyButton With {
                .Text = Topic.ActionText,
                .Height = 28,
                .Padding = New Thickness(12, 0, 12, 0),
                .ColorType = MyButton.ColorState.Highlight
            }
            AddHandler BtnMain.Click, Sub() CapturedMain()
            BtnPanel.Children.Add(BtnMain)
        End If
        If Topic.SecondaryCallback IsNot Nothing AndAlso Not String.IsNullOrEmpty(Topic.SecondaryActionText) Then
            Dim CapturedSec = Topic.SecondaryCallback
            Dim BtnSec As New MyButton With {
                .Text = Topic.SecondaryActionText,
                .Height = 28,
                .Padding = New Thickness(12, 0, 12, 0),
                .Margin = New Thickness(8, 0, 0, 0)
            }
            AddHandler BtnSec.Click, Sub() CapturedSec()
            BtnPanel.Children.Add(BtnSec)
        End If
        Grid.SetColumn(BtnPanel, 1)
        FooterGrid.Children.Add(BtnPanel)

        Body.Children.Add(FooterGrid)
        Card.Children.Add(Body)
        Return Card
    End Function

    Private Sub BtnSearchWiki_Click() Handles BtnSearchWiki.Click
        Dim Kw = If(TextSearchWiki.Text, "").Trim()
        If String.IsNullOrWhiteSpace(Kw) Then
            Hint("请输入要搜索的 Minecraft 中文关键词！", HintType.Blue)
            Return
        End If
        BtnSearchWiki.IsEnabled = False
        Hint($"正在检索中文 Minecraft Wiki：{Kw}……", HintType.Blue)
        RunInNewThread(
        Sub()
            Try
                Dim Entries = WikiAndCommunityCore.SearchZhMcWiki(Kw, 12)
                RunInUi(
                Sub()
                    PanWikiResults.Children.Clear()
                    If Not Entries.Any() Then
                        Dim EmptyWikiTb As New TextBlock With {
                            .Text = LocalizationCore.TranslateText("未在中文 Minecraft Wiki 中检索到相关词条，可尝试更简短的关键词。")
                        }
                        EmptyWikiTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
                        PanWikiResults.Children.Add(EmptyWikiTb)
                    Else
                        For Each It In Entries
                            Dim LocalIt = It
                            Dim Row As New Border With {
                                .Margin = New Thickness(0, 0, 0, 6),
                                .Padding = New Thickness(10, 7, 10, 7),
                                .CornerRadius = New CornerRadius(6)
                            }
                            Row.SetResourceReference(Border.BackgroundProperty, "ColorBrushHalfWhite")
                            Dim G As New Grid()
                            G.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
                            G.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
                            Dim Left As New StackPanel()
                            Left.Children.Add(New TextBlock With {
                                .Text = LocalIt.Title,
                                .FontWeight = FontWeights.SemiBold,
                                .TextTrimming = TextTrimming.CharacterEllipsis
                            })
                            If Not String.IsNullOrEmpty(LocalIt.Snippet) Then
                                Dim SnipTb As New TextBlock With {
                                    .Text = LocalIt.Snippet,
                                    .FontSize = 11.5,
                                    .TextWrapping = TextWrapping.Wrap
                                }
                                SnipTb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
                                Left.Children.Add(SnipTb)
                            End If
                            Grid.SetColumn(Left, 0)
                            G.Children.Add(Left)
                            Dim BtnOpen As New MyButton With {
                                .Text = LocalizationCore.TranslateText("打开词条"),
                                .Height = 26,
                                .Padding = New Thickness(10, 0, 10, 0),
                                .Margin = New Thickness(8, 0, 0, 0),
                                .VerticalAlignment = VerticalAlignment.Center
                            }
                            AddHandler BtnOpen.Click, Sub() OpenWebsite(LocalIt.Url)
                            Grid.SetColumn(BtnOpen, 1)
                            G.Children.Add(BtnOpen)
                            Row.Child = G
                            PanWikiResults.Children.Add(Row)
                        Next
                    End If
                    CardHelpWikiSearch.TriggerForceResize()
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "搜索中文 Minecraft Wiki 失败")
                RunInUi(Sub() Hint($"搜索中文 Wiki 失败：{ex.Message}", HintType.Red))
            Finally
                RunInUi(Sub() BtnSearchWiki.IsEnabled = True)
            End Try
        End Sub, "Search ZhMcWiki")
    End Sub

End Class
