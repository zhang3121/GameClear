# 清场 GameClear

为 Windows 游戏本设计的 **一键游戏会话工具**：在游戏开始前自动清理无关后台，把内存与显存留给游戏；游戏期间提供实时硬件监控；结束后手动解除限制并恢复系统设置。

[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4?logo=windows11&logoColor=white)](#系统要求)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-2EA043)](LICENSE)
[![Release](https://img.shields.io/github/v/release/zhang3121/GameClear?color=52E4B8)](https://github.com/zhang3121/GameClear/releases/latest)

## 功能特性

- **一键清场**：自动关闭浏览器、影音娱乐、聊天软件、网盘下载器、动态壁纸等非游戏后台，以及占用大量显存的安卓模拟器。
- **可靠的自我保护**：清场程序自身、启动它的宿主/父进程链永远不是清场目标；跨 UAC 提权仍继承该保护，只按精确进程结束，不误伤受保护的控制进程。AI/工作助手默认作为可选清场项，不自动关闭。
- **守卫熔断**：普通程序若在会话中异常自动重启，守卫最多再关闭 2 次便会放行，不会无限追杀死循环、拖高 CPU。
- **手动解除**：再次点击即可停止守卫、还原原电源方案与 Windows 游戏模式，并尝试重新打开此前关闭的普通程序。
- **实时仪表盘**：每秒刷新物理内存占用率、显卡占用率、专用显存、显卡温度与功耗。
- **清晰可控**：首次清场逐项确认；点击列表行可保留或加入清场；设置自动保存；刷新扫描时显示旋转进度、结果摘要与时间戳（清单无变化时也会明确提示）。
- **原生 Windows 体验**：单文件、免安装；单实例运行，再次启动会找回已有窗口；支持最小化到任务栏、常驻托盘与全局热键。
- **自由窗口**：八方向缩放、最大化/还原、响应式自适应布局，支持无抖动的标题栏拖动。
- **五个可用页面**：仪表盘、清场清单、运行记录、清场规则、设置。

## 系统要求

- Windows 10 / 11 x64
- 推荐使用 NVIDIA 独立显卡（显存、温度、功耗数据来自 `nvidia-smi`；无 NVIDIA 显卡时其他功能仍可使用）
- 部分功能需要管理员权限（结束高权限进程、临时切换电源方案）
- 运行时无需安装 .NET；从源码构建需要 .NET 10 SDK

## 下载与运行

前往 [GitHub Releases](https://github.com/zhang3121/GameClear/releases/latest) 下载最新的 `GameClear.exe`，双击即可运行，无需安装。

当前版本 **v0.4.4** 的发布文件为单文件自包含程序，大小约 49.4 MiB。

> 程序目前未做商业代码签名。Windows SmartScreen 可能提示未知发布者，请确认下载来源为当前仓库 Releases，并核对发布页给出的 SHA-256。

## 快速上手

1. 插上电源，保存正在编辑的文档、聊天或游戏进度，然后启动 `GameClear.exe`。
2. 在「仪表盘」查看当前内存、显卡、显存和温度；在「清场清单」检查即将关闭的程序。默认勾选的条目可以逐项取消，点击整行即可切换。
3. 点击 **一键清场**。首次使用会弹窗列出全部目标与注意事项，确认后按 Windows 提示授予管理员权限。
4. 进入橙色的 **游戏模式已开启** 状态后启动游戏。关闭主窗口到任务栏不会解除守卫，仍可通过托盘或 `Ctrl + Alt + G` 找回。
5. 游戏结束后点击 **解除限制**（或按 `Ctrl + Alt + G`）。程序会还原电源方案和游戏模式，并重新打开记录在案的普通应用。

## 仪表盘

右侧信息区会随窗口尺寸自动重排：

| 指标 | 说明 |
|---|---|
| 物理内存 | 占用率、已用/可用容量、使用趋势条 |
| 显卡占用率 | 来自 NVIDIA 驱动的实时 GPU 利用率 |
| 专用显存 | 已用/总量、空闲显存与占比 |
| 显卡温度 | 核心温度、功耗与温度趋势 |

仪表盘还包含当前会话状态、守卫策略、待清场摘要（按私有提交内存排序）以及系统信息（显卡型号、显存总量、内存总量、当前电源方案等）。

## 清场规则

| 类型 | 行为 |
|---|---|
| 默认清场 | 浏览器、抖音/音乐/视频、微信/QQ 等聊天、网盘下载器、动态壁纸、安卓模拟器等非游戏资源占用大户 |
| 持续守卫 | 普通用户程序被关闭后，若自行重启会被再次关闭；异常反复重启时触发熔断并放行 |
| 只关一次 | OBS、Docker、远程控制、NVIDIA 覆盖层等由系统服务或其他软件托管的进程，只尝试关闭一次，不持续追杀 |
| 可选清场 | WorkBuddy、DeepSeek Harness 等 AI/工作助手，以及 OBS、Docker、剪映、远程控制等可能正在工作或影响使用的程序，默认不勾选 |
| 永久保留 | Windows 核心、Defender、反作弊、游戏本体与启动器、硬件驱动、OEM 控制中心、触摸键盘、WindowsApps 应用，以及编辑器/创作软件等 |

规则定义位于 [`GameClear.Core/Catalog.cs`](GameClear.Core/Catalog.cs)，保护逻辑位于 [`GameClear.Core/ProcessScanner.cs`](GameClear.Core/ProcessScanner.cs)。

## 工作原理

1. **保存快照**：记录当前电源方案、游戏模式相关注册表值、待处理程序路径与日志。
2. **进入游戏状态**：需要时切换到高性能电源方案并启用 Windows 游戏模式。
3. **清场**：结束所选程序及其进程树，让系统回收其内存与显存；对普通用户程序启动带熔断的重启守卫。
4. **实时监控**：展示清场前后的可用内存、专用显存等变化。
5. **手动还原**：停止守卫、恢复原始电源/游戏模式设置，并重新启动记录在案的普通应用。异常退出遗留的会话会在下次启动时提示恢复。

清场数据与日志仅保存在本机，不会上传。

## 安全与限制

- **请先保存工作。** 清场会强制结束所选程序；浏览器标签、未保存文档、AI 任务或模拟器进度不会恢复。解除限制只是重新启动普通程序。
- WorkBuddy、DeepSeek Harness 等 AI/工作助手以及 OBS、Docker、远程控制等高风险项默认不勾选；模拟器在默认列表中但会明确提示，关闭后不会自动重新启动虚拟机。
- 清场自身与启动它的宿主链始终受保护，即使宿主是已安装并出现在可选列表中的 AI 助手。扩展自动化/桌面助手场景时请保留 `HostProtectionContext` 的继承保护。
- 程序不会关闭或修改 Defender、反作弊、显卡/音频/网络驱动及游戏本体。
- 释放显存需要真正结束占用显存的进程，不能仅靠冻结。强行清理可能使程序丢失未保存状态。
- 工具的作用是减少后台对内存、显存和 GPU 的竞争；若游戏画质设置本身超出显卡能力（例如显存较小的显卡开启高分辨率光追），仍需在游戏内调整画质。
- 目前已通过 53 项核心引擎、守卫熔断、宿主继承保护、重启恢复自动化测试，并在本机验证界面、缩放、最大化、拖动及单实例行为。实际帧数收益取决于硬件、驱动与具体游戏。

## 数据目录

运行数据保存在 `%LOCALAPPDATA%\GameClear\`：

- `settings.json`：清场列表、确认记录、守卫开关
- `session.json`：活动会话日志（解除后归档到 `history/`）
- `logs\gameclear.log`：运行日志

卸载：先解除活动会话，然后删除程序文件与 `%LOCALAPPDATA%\GameClear\` 即可。程序不安装驱动或系统服务。

## 从源码构建

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```powershell
dotnet build .\GameClear.DummyGame\GameClear.DummyGame.csproj -c Release
dotnet build .\GameClear.SelfTest\GameClear.SelfTest.csproj -c Release
dotnet build .\GameClear.App\GameClear.App.csproj -c Release

dotnet .\GameClear.SelfTest\bin\Release\net10.0-windows\GameClear.SelfTest.dll
```

发布单文件自包含版本：

```powershell
dotnet publish .\GameClear.App\GameClear.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=None -p:DebugSymbols=false -o .\dist
```

## 项目结构

```text
GameClear/
├─ GameClear.App/           WinForms 自绘界面、托盘、全局热键、单实例
│  ├─ MainFormV4.cs         响应式仪表盘与各页面
│  ├─ Controls.cs / Dialogs.cs / Theme.cs / NativeUi.cs
│  └─ Assets/app.ico
├─ GameClear.Core/          进程扫描、保护规则、会话引擎、守卫熔断、电源管理、指标读取
├─ GameClear.SelfTest/      受控进程集成测试（53 项断言）
├─ GameClear.DummyGame/     测试专用休眠程序
├─ tools/make_icon.py       应用图标生成脚本
├─ README.md
└─ LICENSE
```

## 贡献

欢迎提交 Issue 反馈兼容性问题或功能建议，也欢迎提交 Pull Request。涉及进程清理规则的改动，请同时在 `GameClear.SelfTest` 中补充对应测试，并说明对系统关键进程、OEM 软件与自动重启服务的影响。

## 许可证

[MIT License](LICENSE) © 2026 zhang3121
