# 清场 GameClear

为 Windows 游戏本设计的 **游戏会话与进程管理工具**：列出所有运行中的程序，由你选择要暂时屏蔽的非必要后台，把内存与显存留给游戏；游戏期间提供实时硬件监控；结束后手动解除限制并只恢复系统设置，不会擅自打开任何软件。

[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4?logo=windows11&logoColor=white)](#系统要求)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-2EA043)](LICENSE)
[![Release](https://img.shields.io/github/v/release/zhang3121/GameClear?color=52E4B8)](https://github.com/zhang3121/GameClear/releases/latest)

## 功能特性

- **全量进程扫描 + 手动选择**：列出当前所有运行中的程序并按应用/进程名合并；未锁定的普通程序默认全部不勾选，由你决定屏蔽哪些，勾选状态自动保存。清单右上角提供真正的「全选 / 取消全选」，一键选中当前全部可选项，不会选中锁定项。清单右侧滚动条支持按住拖动、点击轨道跳转和鼠标滚轮，拖动只改变列表显示位置，不改变勾选。
- **默认禁用与高级模式**：OEM/硬件辅助、可选 Windows 组件、商店组件及不可访问的进程默认显示为禁用行。设置中的「高级模式 · 解禁默认禁用项」默认关闭；开启后这些行变为橙色可手动勾选，开启本身不会自动选择，关闭会清空所有高级选择。内核、桌面外壳、核心服务、Defender 与 `GameClear.exe` 自身仍永久保护，高级模式也不能解除。
- **普通程序全部可选**：浏览器、聊天、游戏与启动器、反作弊、模拟器、远程控制、WorkBuddy、DeepSeek Harness、办公/创作软件等都属于普通运行程序，由你手动勾选。只有 `GameClear.exe` 自身永远排除在清场目标之外，不会把启动它的 DeepSeek 或自动化父进程当成“自己”锁定。
- **清场后处理由你点选**：仪表盘把「只关一次」和「持续屏蔽」做成可直接点击的单选项。只关一次：清场后不追关，可手动重新打开；持续屏蔽：普通用户程序自动重启会再次关闭，最多再关 2 次便熔断放行，不会无限追杀死循环、拖高 CPU。服务型、远程控制、AI 助手等始终只关一次。
- **远程检查与安全自更新**：启动后自动查询 GitHub Releases 最新正式版，也可在设置页手动检查。发现更高版本会先弹窗展示更新说明，经你同意才在 HTTPS 下载并校验大小与 SHA-256；验证通过后替换原程序并重启，失败则保留旧版且不会执行未校验文件。
- **只恢复系统的手动解除**：再次点击仅停止守卫、还原原电源方案与 Windows 游戏模式；被屏蔽的软件不会在解除时自动弹出或启动，之后由你按需手动打开。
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

当前版本 **v0.7.1** 的发布文件为单文件自包含程序，大小约 49.4 MiB。

> 程序目前未做商业代码签名。Windows SmartScreen 可能提示未知发布者，请确认下载来源为当前仓库 Releases，并核对发布页给出的 SHA-256。

## 自动更新

清场使用公开仓库的 GitHub Releases 作为更新源，不依赖自建服务器。

### 用户侧流程

1. **自动检查**：正常启动约 2 秒后查询一次 `releases/latest`；之后每 6 小时可在待机时再次检查。请求附带时间戳与 no-cache 头，避免新版本刚发布时读到旧缓存。设置页 **检查更新** 可随时手动检查。自动检查失败只写本地日志，不打断使用；手动检查会显示失败原因或“已是最新版本”。
2. **询问而非静默安装**：只有远端正式版版本号高于当前程序版本时才提示，弹窗显示当前版本、新版本、安装包大小与更新说明。点“稍后”不会下载。游戏模式进行中、正在恢复会话或正在执行其他操作时不会弹更新。
3. **HTTPS 下载与校验**：下载到 `%LOCALAPPDATA%\GameClear\updates\vX.Y.Z\GameClear.exe.part`，要求 GitHub 发布资产提供有效的 `sha256:` 摘要与 HTTPS 地址。界面先显示“正在连接更新服务器…”，收到数据后显示下载百分比；建立连接/等待响应超过 15 秒或连续 15 秒收不到数据，会换新连接自动重试，最多 4 次、单次最长 2 分钟。下载完成后同时核对字节数和 SHA-256；通过后才改名为待安装文件，不匹配则立即终止且不重试、不运行它。
4. **自替换并重启**：已校验的新版本以 `--apply-update` 启动为更新器，再次核对自己的 SHA-256 并等待旧清场退出；随后复制到原程序目录旁的临时文件、替换原 `GameClear.exe`、校验落盘文件并重新启动。若原程序目录需要管理员写入权限，会在这一步请求 UAC。
5. **失败保护**：下载、校验或替换失败时不会运行损坏文件；旧程序未被替换成功时会以 `--skip-update-check` 重新打开，避免立刻再次弹同一个更新。未完成的下载与旧的待安装目录会在下次正常启动时清理。

更新只读取公开 Release 信息与下载安装包，不上传用户数据。当前摘要由 GitHub Release API 提供，能防止传输损坏或下载内容被替换，但不等同于独立代码签名；若需要抵御发布账号本身被攻破，应进一步为可执行文件做受信任的代码签名并在客户端验签。

### 发布新版本

1. 提高 `GameClear.App.csproj` 中的 `Version` / `FileVersion` / `InformationalVersion`，并同步界面显示的版本号。
2. 按下方“从源码构建”的发布命令生成新的单文件 `GameClear.exe`，计算其 SHA-256。
3. 在 GitHub 创建**非 draft、非 prerelease** 的 Release，标签使用更高的语义化版本号（例如 `v0.6.1`），并上传名为 `GameClear.exe` 的资产。GitHub 会为资产生成 `digest` 字段。
4. 已运行的旧版本在下一次启动、定时检查或手动检查时读取 `releases/latest`，比较版本号后弹出更新提示。不需要向旧客户端推送额外通知。

## 快速上手

1. 插上电源，保存正在编辑的文档、聊天或游戏进度，然后启动 `GameClear.exe`。
2. 在「仪表盘」查看当前内存、显卡、显存和温度；打开「清场清单」，这里会列出全部运行中的程序。点击可选择的程序行来勾选或取消；带锁的驱动、系统关键与 OEM 项无法选择。
3. 点击 **一键清场**。首次使用会弹窗列出全部目标与注意事项，确认后按 Windows 提示授予管理员权限。
4. 进入橙色的 **游戏模式已开启** 状态后启动游戏。关闭主窗口到任务栏不会解除守卫，仍可通过托盘或 `Ctrl + Alt + G` 找回。
5. 游戏结束后点击 **解除限制**（或按 `Ctrl + Alt + G`）。程序只还原电源方案和游戏模式，不会自动打开之前被关闭的软件；需要时请自行从开始菜单或快捷方式打开。

## 仪表盘

右侧信息区会随窗口尺寸自动重排：

| 指标 | 说明 |
|---|---|
| 物理内存 | 占用率、已用/可用容量、使用趋势条 |
| 显卡占用率 | 来自 NVIDIA 驱动的实时 GPU 利用率 |
| 专用显存 | 已用/总量、空闲显存与占比 |
| 显卡温度 | 核心温度、功耗与温度趋势 |

仪表盘还包含当前会话状态、清场后处理方式、待清场摘要（按私有提交内存排序）以及系统信息（显卡型号、显存总量、内存总量、当前电源方案等）。

## 清场规则

| 类型 | 行为 |
|---|---|
| 可选择程序 | 所有未锁定的运行中程序；普通程序默认全部不勾选，勾选后立即保存，下次启动/刷新仍保留 |
| 持久屏蔽 | 被勾选的普通程序若在会话期间自行重启，守卫会再次关闭；30 秒内累计 2 次后自动熔断放行 |
| 只关一次 | 模拟器、OBS、Docker、远程控制、NVIDIA 覆盖层、AI/工作助手等服务型或高风险程序，只尝试关闭一次，不持续追杀 |
| 永久锁定不可选 | Windows 内核、桌面外壳与核心服务、Defender 等安全组件，以及清场自身；高级模式也不能解除 |
| 高级模式（默认关闭） | 明确开启后，OEM/硬件辅助、可选 Windows/商店组件等默认禁用行才可由用户逐项勾选；橙色标识、不自动选中、不进持续守卫，关闭高级模式即清空高级选择。永久核心保护项始终不可选 |

规则定义位于 [`GameClear.Core/Catalog.cs`](GameClear.Core/Catalog.cs)，保护逻辑位于 [`GameClear.Core/ProcessScanner.cs`](GameClear.Core/ProcessScanner.cs)。

## 工作原理

1. **保存快照**：记录当前电源方案、游戏模式相关注册表值、被选中程序与日志。
2. **进入游戏状态**：需要时切换到高性能电源方案并启用 Windows 游戏模式。
3. **清场**：只结束你勾选的未锁定程序；自行计算后代并始终排除 `GameClear.exe` 自身 PID 后精确终止，让系统回收内存与显存；对普通程序启动带熔断的重启守卫。
4. **实时监控**：展示清场前后的可用内存、专用显存等变化。
5. **手动还原**：停止守卫、恢复原始电源/游戏模式设置。**不重新启动、不自动打开任何被关闭的程序。** 异常退出遗留的会话会在下次启动时提示恢复系统设置。

清场数据与日志仅保存在本机，不会上传。

## 安全与限制

- **请先保存工作。** 清场会强制结束所选程序；浏览器标签、未保存文档、AI 任务或模拟器进度不会恢复。解除限制不会自动重开软件，也不会恢复未保存内容。
- 所有普通程序（包括模拟器、WorkBuddy、DeepSeek Harness、远程控制、游戏启动器等）默认不勾选；部分服务型/高风险程序只关闭一次，不会持续守卫。被关闭的软件需要你自己重新打开。
- 只有清场自身始终受保护；即使由 DeepSeek Harness 等父进程启动，它仍作为普通可选程序显示，跨 UAC 的上下文只用于识别真正的 `GameClear.exe` 实例，不再把宿主锁定。
- 默认模式下，程序不会关闭或修改 Defender、驱动、内核/系统服务、OEM 硬件辅助等系统必需项；它们保持锁定。高级模式只解锁其中默认禁用的 OEM/硬件辅助或可选组件，可能暂时影响对应硬件控制、音频增强、打印或系统组件功能；内核、桌面外壳、核心服务、Defender 与清场自身仍永久不可选。普通应用（包括反作弊、游戏本体与启动器）始终可由你手动选择。
- 释放显存需要真正结束占用显存的进程，不能仅靠冻结。强行清理可能使程序丢失未保存状态。
- 工具的作用是减少后台对内存、显存和 GPU 的竞争；若游戏画质设置本身超出显卡能力（例如显存较小的显卡开启高分辨率光追），仍需在游戏内调整画质。
- 目前已通过 94 项核心引擎、守卫熔断、仅自身保护、普通程序全可选、高级模式默认关闭/显式解禁/永久安全底线/独立持久化、手动选择、仅恢复系统设置、远端版本比较、下载摘要校验与篡改拒绝等自动化测试，并在本机验证界面、缩放、最大化、拖动及单实例行为。实际帧数收益取决于硬件、驱动与具体游戏。

## 数据目录

运行数据保存在 `%LOCALAPPDATA%\GameClear\`：

- `settings.json`：清场列表、确认记录、守卫开关
- `session.json`：活动会话日志（解除后归档到 `history/`）
- `updates\`：自动更新的临时下载与已校验待安装程序（更新后自动清理）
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
├─ GameClear.Core/          进程扫描、保护规则、会话引擎、守卫熔断、电源管理、指标读取、更新检查与摘要下载
├─ GameClear.App/SelfUpdater.cs  下载完成后的校验、替换与重启
├─ GameClear.SelfTest/      受控进程集成测试（94 项断言）
├─ GameClear.DummyGame/     测试专用休眠程序
├─ tools/make_icon.py       应用图标生成脚本
├─ README.md
└─ LICENSE
```

## 贡献

欢迎提交 Issue 反馈兼容性问题或功能建议，也欢迎提交 Pull Request。涉及进程清理规则的改动，请同时在 `GameClear.SelfTest` 中补充对应测试，并说明对系统关键进程、OEM 软件与自动重启服务的影响。

## 许可证

[MIT License](LICENSE) © 2026 zhang3121
