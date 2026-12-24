namespace GameClear.Core;

/// <summary>
/// Curated clear-out list. Consumer background apps and the emulator are
/// included by default. Work/AI assistants are opt-in because killing them may
/// interrupt active work or a hosting automation environment. Service-backed
/// and self-restarting programs are never put behind the respawn guard.
/// </summary>
public static class Catalog
{
    public static IReadOnlyList<CatalogEntry> All { get; } = Build();

    private static IReadOnlyList<CatalogEntry> Build()
    {
        var list = new List<CatalogEntry>
        {
            Auto("edge", "Microsoft Edge", ["msedge"], "浏览器", "释放多标签浏览占用的内存与显存；解除后会重新打开浏览器。", "中", "E", "#55B8FF", "msedge"),
            Auto("chrome", "Google Chrome", ["chrome"], "浏览器", "关闭所有 Chrome 窗口及其后台常驻进程。", "中", "C", "#FFCC66", "chrome"),
            Auto("firefox", "Mozilla Firefox", ["firefox"], "浏览器", "关闭所有 Firefox 窗口及其后台常驻进程。", "中", "F", "#FF8A4C", "firefox"),
            Auto("brave", "Brave 浏览器", ["brave"], "浏览器", "关闭所有 Brave 窗口及其后台常驻进程。", "中", "B", "#FF8A4C", "brave"),
            Auto("douyin", "抖音", ["douyin"], "影音娱乐", "关闭抖音桌面端及其视频、直播辅助进程。", "中", "抖", "#63F2FF", "douyin"),
            Auto("wallpaper_engine", "Wallpaper Engine 动态壁纸", ["wallpaper64", "wallpaper32", "webwallpaper64", "webwallpaper32", "wallpaper_engine"], "桌面装饰", "游戏时不需要持续渲染动态壁纸；释放显存并停止 GPU 合成。", "低", "W", "#4EA8FF", "wallpaper64"),
            Auto("weixin", "微信", ["weixin", "wechatappex", "wechatplayer", "wechatutility"], "通讯社交", "关闭微信及小程序进程，暂停消息提醒；解除后会重新打开微信。", "中", "微", "#46D884", "weixin"),
            Auto("qq", "QQ", ["qq", "qqexternal", "txplatform", "txbugreport"], "通讯社交", "关闭 QQ 及附属进程，暂停消息提醒；解除后会重新打开 QQ。", "中", "Q", "#58C7FF", "qq"),
            Auto("dingtalk", "钉钉", ["dingtalk"], "通讯社交", "关闭钉钉桌面端。", "中", "钉", "#4BA8FF", "dingtalk"),
            Auto("feishu", "飞书", ["feishu"], "通讯社交", "关闭飞书桌面端。", "中", "飞", "#53D4FF", "feishu"),
            Auto("wxwork", "企业微信", ["wxwork"], "通讯社交", "关闭企业微信桌面端。", "中", "企", "#58C7FF", "wxwork"),
            Auto("cloudmusic", "网易云音乐", ["cloudmusic"], "影音娱乐", "关闭网易云音乐，停止后台播放与系统媒体组件。", "低", "云", "#FF6B73", "cloudmusic"),
            Auto("qqmusic", "QQ 音乐", ["qqmusic"], "影音娱乐", "关闭 QQ 音乐及歌词、播放辅助进程。", "低", "乐", "#5EE59A", "qqmusic"),
            Auto("kugou", "酷狗音乐", ["kugou"], "影音娱乐", "关闭酷狗音乐及后台播放组件。", "低", "酷", "#6EA8FF", "kugou"),
            Auto("baidunetdisk", "百度网盘", ["baidunetdisk", "baidunetdiskhost"], "下载云盘", "关闭百度网盘，暂停上传、下载与后台同步。", "中", "盘", "#7BA7FF", "baidunetdisk"),
            Auto("thunder", "迅雷", ["thunder", "thunderstart"], "下载云盘", "关闭迅雷，暂停正在进行的下载任务。", "中", "迅", "#45B7FF", "thunder"),
            Auto("ds_emulator", "安卓模拟器（VBoxHeadless / GLEmulator）", ["vboxheadless", "glemulator", "glevboxsvc"], "安卓模拟器", "实测本机该模拟器占用约 2 GB 专用显存和约 7 GB 提交内存，是最大的可清理对象。会强制结束虚拟机，未保存的手游进度可能丢失，解除后不自动重启。", "高", "模", "#FFC857", "", guard: false),
        };

        // Useful during a game, service-backed, or automatically restarted: opt-in
        // close-once only. They are deliberately excluded from the respawn guard.
        list.Add(Optional("workbuddy", "WorkBuddy（工作助手）", ["workbuddy"], "工作助手", "关闭 WorkBuddy 及其子进程可释放大量私有提交。会退出当前助手任务，解除后会尝试重新打开 WorkBuddy；默认不勾选，由你决定是否清场。", "高", "W", "#6FE3D2", "workbuddy", guard: false));
        list.Add(Optional("deepseek_harness", "DeepSeek Harness（AI 助手）", ["deepseek harness"], "工作助手", "关闭 DeepSeek Harness 的全部进程会中断当前对话或任务，解除后会尝试重新打开。它可能是桌面自动化或其他程序的宿主，因此默认不勾选；若它是启动清场的宿主则整组受保护。", "高", "深", "#62E4CF", "deepseek harness", guard: false));
        list.Add(Optional("obs", "OBS Studio", ["obs64", "obs32"], "直播录制", "仅在你不直播、不录制时勾选；关闭会中断正在进行的直播或录制。", "高", "OBS", "#B68CFF", "obs64", guard: false));
        list.Add(Optional("ldplayer", "雷电模拟器", ["dnplayer", "ld9boxheadless", "ldvboxheadless", "ldplayer"], "安卓模拟器", "会结束模拟器及正在运行的手游；未保存的进度可能丢失。只关闭一次，不持续屏蔽。", "高", "雷", "#FFC857", "dnplayer", guard: false));
        list.Add(Optional("todesk", "ToDesk 远程控制", ["todesk", "todesk_service", "todesk_session"], "远控与串流", "仅在本地游戏且不需要远控时勾选；可能断开远程连接。受系统服务拉起，只尝试关闭一次，不持续屏蔽。", "高", "远", "#A9B7D0", "todesk", guard: false));
        list.Add(Optional("aweasy", "向日葵远程控制", ["awesun", "awesun_guard", "awesunservice", "sunloginclient"], "远控与串流", "仅在本地游戏且不需要远控时勾选；可能断开远程连接。带有守护进程，只尝试关闭一次，不持续屏蔽。", "高", "葵", "#FFA75C", "awesun", guard: false));
        list.Add(Optional("gameviewer", "网易 GameViewer 远程/串流", ["gameviewer", "gameviewerservice", "gameviewerserver", "gameviewerhealthd"], "远控与串流", "会断开串流；由自动启动的 Windows 服务拉起，旧版反复结束它导致了卡顿。现在只尝试关闭一次，绝不重复结束。", "高", "G", "#FFA75C", "", guard: false));
        list.Add(Optional("nvidia_overlay", "NVIDIA App 覆盖层", ["nvidia overlay", "nvidia share"], "游戏覆盖层", "由 NVIDIA App 自动拉起，结束进程无法稳定屏蔽。建议在 NVIDIA App > 设置 > 功能 中关闭“覆盖”。这里只尝试关闭一次，不持续屏蔽。", "低", "N", "#76D672", "", guard: false));
        list.Add(Optional("capcut", "剪映专业版", ["jianyingpro", "capcut"], "创作工具", "关闭剪映桌面端；正在导出或编辑时不要勾选。", "中", "剪", "#C7B7FF", "jianyingpro"));
        list.Add(Optional("docker_desktop", "Docker Desktop", ["docker desktop", "com.docker.backend", "docker.backend"], "开发工具", "关闭 Docker Desktop 及其后台；正在运行的容器会被停止。只关闭一次，不持续屏蔽。", "高", "D", "#4DB8FF", "docker desktop", guard: false));
        list.Add(Optional("chatgpt_desktop", "ChatGPT 桌面端", ["chatgpt"], "工作助手", "关闭 ChatGPT 桌面端和它启动的辅助进程。", "中", "AI", "#7FDECA", "chatgpt"));
        return list;

        static CatalogEntry Auto(string id, string name, string[] names, string category, string desc, string risk, string glyph, string accent, string relaunch = "", bool guard = true)
        {
            return new CatalogEntry
            {
                Id = id, DisplayName = name, ProcessNames = names, Category = category, Description = desc,
                Risk = risk, Glyph = glyph, Accent = accent, AutoClean = true, Guard = guard,
                Relaunch = !string.IsNullOrEmpty(relaunch), RelaunchProcess = relaunch
            };
        }

        static CatalogEntry Optional(string id, string name, string[] names, string category, string desc, string risk, string glyph, string accent, string relaunch, bool guard = true)
        {
            return new CatalogEntry
            {
                Id = id, DisplayName = name, ProcessNames = names, Category = category, Description = desc,
                Risk = risk, Glyph = glyph, Accent = accent, AutoClean = false, Guard = guard,
                Relaunch = !string.IsNullOrEmpty(relaunch), RelaunchProcess = relaunch
            };
        }
    }
}
