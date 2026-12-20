# DewDock AI-DIY 魔改指南

> **哪怕一行代码都不会写，只要把这个文件夹丢给 AI 助手（Antigravity / Cursor / Codex / Claude Code / Windsurf 等），说出你想要的效果，AI 就能在几十秒内改完代码、2 秒重编译、立即生效！**

---

## 一、为什么 DewDock 特别适合 AI 自动 DIY？

1. **零工具链门槛**：不需要装 Visual Studio、Node.js 或 Rust，任何 Windows 10/11 电脑都自带 C# 编译器，AI 只需运行 `Build_and_Run.bat --no-run` 就能在 **2 秒内**验证语法与编译是否通过。
2. **极简模块化**：整个项目只有 9 个纯 C# 源码文件，每个文件职责清晰，AI 读取成本极低、几乎不会改坏无关逻辑。
3. **明文配置**：所有运行时偏好保存在 `data/config.ini`，人和 AI 都能一眼看懂。
4. **自带视觉验收 CLI**：AI 可以直接调用内置参数把修改后的桌面主图和控制中心渲染成 PNG 检查排版：
   ```bat
   dist\DewDock.exe --render-hero "<壁纸路径.jpg>" "docs\preview_check.png"
   dist\DewDock.exe --render-panel "docs\panel_check.png"
   ```

---

## 二、代码架构地图（给 AI 快速定位修改点）

| 文件路径 | 职责说明 | 常见魔改场景 |
| :--- | :--- | :--- |
| `src/Program.cs` | 程序入口、单实例互斥锁、CLI 预览参数 | 新增命令行启动参数（如 `--minimal`、`--monitor 2`） |
| `src/Core/Config.cs` | `AppConfig` 参数读写（`data/config.ini`） | 新增自定义开关、数值、配色或小组件配置项 |
| `src/Core/NativeWin32.cs` | Win32 API：桌面沉底、点击穿透、全局热键、任务栏隐藏、开机自启、首次备份 | 修改热键逻辑、支持副屏定位、定制开机自启行为 |
| `src/Core/ShellIconHelper.cs` | 256×256 高清图标提取、老图标去白边、矢量按钮图标 | 自定义图标角标样式、替换设置/启动台图标、自定义文件过滤规则 |
| `src/UI/AppleTheme.cs` | macOS Sequoia 深色 / 浅色玻璃主题颜色、iOS 开关、分段按钮 | 定制新配色皮肤（樱花粉、极光紫、赛博霓虹、全透明磨砂） |
| `src/UI/ClockWindow.cs` | 原生桌面大时钟与日期窗口 | 修改时钟字体/格式、在时钟下方加**每日一句 / 倒数日 / 天气 / CPU 内存条** |
| `src/UI/DockWindow.cs` | 悬空倒影 Dock 主窗口、水面倒影、滚轮动画、拖拽排序、新应用监听、托盘 | 调整倒影强弱/高度、添加悬停放大动画、修改左右固定按钮（如加回收站/截图/便签） |
| `src/UI/ControlCenterWindow.cs` | 苹果风控制中心面板 | 把新增的 DIY 开关或滑块暴露到可视化控制面板 |
| `src/UI/LaunchpadWindow.cs` | macOS 风格多分类应用启动台（自定义分组 / 收纳箱 / 桌面文件夹 / 搜索） | 修改启动台列数、新增自定义快捷分类标签或定制文件夹展示样式 |
| `src/UI/OrderManagerWindow.cs` | 图标拖拽排序与显示/隐藏管理器 | 增加分组标签、搜索过滤或一键重置排序 |

### 运行时数据文件（首次运行自动生成在 `data/`）
- `data/config.ini` — 主配置文件（键值对明文，可直接手改）
- `data/order.txt` — 自定义图标排序清单（每行一个应用名）
- `data/hidden.txt` — 隐藏的图标清单（每行一个应用名）
- `data/new_apps.txt` — 自动感应到的新安装软件标记清单
- `custom_apps/` — 放进这里的 `.lnk` / `.exe` / `.url` 会同时显示在 Dock 和应用启动台中
- `launchpad_apps/` — 放进这里的 `.lnk` / `.exe` / `.url` 仅在应用启动台显示，不占底部 Dock 栏（兼容 `archive_apps/`）

---

## 三、`data/config.ini` 完整参数表

直接编辑 `data/config.ini` 并重启 DewDock 即可生效（大部分常用项在控制中心里可直接点选）：

| 参数名 | 默认值 | 说明 |
| :--- | :--- | :--- |
| `IconSize` | `52` | 图标边长（推荐 `40`–`64`） |
| `BottomOffset` | `78` | Dock 距离屏幕底部的悬空高度（像素，`14` 为贴底，`78` 为标准悬空） |
| `HorizontalOffset` | `0` | Dock 相对屏幕中心的水平偏移（拖动后自动保存） |
| `AllowFreeDrag` | `false` | 是否允许直接按住 Dock 边缘自由拖动位置 |
| `VisibleCount` | `12` | Dock 单屏可视区域内显示的图标数量（如 `8`/`10`/`12`/`16`） |
| `FrequentOnly` | `false` | `true` 只显示首屏常用图标；`false` 滚轮滚动查看全部桌面应用 |
| `ShowBackdropPill` | `false` | `false` 无底框纯粹水面倒影；`true` 显示微磨砂玻璃底框 |
| `ReflectionOpacity` | `0.76` | 水面倒影透明度（`0.0` 关闭倒影 ~ `1.0` 最强倒影） |
| `ScrollBarSensitivity` | `0.70` | 底部白色滚动条手拖灵敏度倍率（`0.25` 精细 ~ `2.50` 疾速） |
| `LeftPinnedApp2` | 空（默认任务管理器） | 左侧第 2 固定位可自定义为任意应用名或 `.lnk`/`.exe` 路径 |
| `ShowClock` | `true` | 是否显示内置桌面居中大时钟 |
| `ClockCenterXPercent` | `0.500` | 时钟中心水平位置占比（`0.500` 为水平居中，拖动后自动记忆） |
| `ClockTopPercent` | `0.150` | 时钟距离屏幕顶部的高度占比（默认 `15%`，为顶部灵动岛留出安全区，拖动后自动记忆） |
| `ClockFontSize` | `92` | 时钟数字字号（推荐 `64`–`128`） |
| `ClockWeight` | `Bold` | 时钟字重：`Light`（极细） / `Regular`（常规） / `Bold`（加粗） |
| `ClockDateLocale` | `EN` | 日期语言：`EN`（英文）或 `ZH`（中文，如 `2026年12月10日 星期四`） |
| `ClockLocked` | `true` | `true` 锁定点击穿透防误拖；`false` 允许鼠标拖动微调时钟位置 |
| `Theme` | `MaterialYou` | 界面风格：`MaterialYou` / `LiquidGlass` / `MonoCoral` / `PastelBento` / `IrisMist` / `Dark` / `Light` |
| `FontPreset` | `Soft` | 字体风格：`Soft`（柔和无棱角）/ `Rounded`（圆润幼圆）/ `Classic`（雅黑） |
| `FocusRunningApp` | `true` | `true` 点击已运行图标优先切回/恢复已有窗口（`Shift+点击`强制多开）；`false` 每次点击均新开 |
| `AutoHideTaskbar` | `true` | 启动极简模式时是否自动隐藏 Windows 任务栏 |
| `HideDesktopIcons` | `true` | 启动极简模式时是否自动隐藏桌面原有杂乱图标 |
| `IncludePublicDesktop` | `true` | 是否同时扫描系统公共桌面（`Public\Desktop`）的应用 |
| `ExcludeFolderShortcuts` | `true` | 是否自动排除文件夹快捷方式，仅在 Dock 显示软件（桌面文件夹会自动收录进启动台） |
| `ArchiveAppsDir` | 空（默认 `archive_apps`） | 不常用软件收纳箱目录路径（供启动台「收纳箱」分类读取） |

---

## 四、开箱即用的 AI DIY 提示词模板（直接复制发给 AI）

打开本仓库文件夹，把下面任意一段提示词复制发给你的 AI 编程助手即可：

### 1. 在时钟下方加一句「个人签名 / 考研倒数日」
> 请阅读 `AI_DIY_GUIDE.md` 和 `src/UI/ClockWindow.cs`。帮我在桌面居中大时钟的日期下方加一行半透明发光小字，显示“距离目标还有 XX 天”（目标日期先设为 `2026-12-20`，可在 `data/config.ini` 中通过 `CountdownTitle` 和 `CountdownDate` 修改）。改完后运行 `Build_and_Run.bat --no-run` 验证编译无报错，并用 `--render-hero` 检查排版。

### 2. 加一个极简「CPU / 内存占用」胶囊小组件
> 请阅读 `AI_DIY_GUIDE.md`，在 `src/UI/ClockWindow.cs` 中新增一个可选的极简玻璃胶囊条，每 2 秒刷新一次本机 CPU 与内存占用百分比，放到时钟正下方（并在 `src/Core/Config.cs` 和 `src/UI/ControlCenterWindow.cs` 中增加一个 `ShowSystemStats` 开关控制显示/隐藏）。保持零第三方依赖，改完后执行 `Build_and_Run.bat --no-run` 确保编译通过。

### 3. 给 Dock 图标加 macOS 悬停波浪放大 + 点击轻弹动画
> 请查看 `src/UI/DockWindow.cs` 中构建单个图标卡片的逻辑。帮我把鼠标悬停效果升级成更丝滑的 macOS 风格：悬停图标平滑放大到 `1.18x` 并向上微浮 `6px`，倒影同步柔和变化，鼠标点击启动软件时加一个 220ms 的轻弹缩放反馈。改完运行 `Build_and_Run.bat --no-run` 验证。

### 4. 在 Dock 左侧固定栏新增「回收站 / 一键截屏 / 音乐」快捷按钮
> 请查看 `src/UI/DockWindow.cs` 中 `_leftPanel` 的固定功能按钮实现，以及 `src/Core/ShellIconHelper.cs` 中的矢量图标绘制方法。帮我在左侧固定区“任务管理器”旁边再加一个精致的「回收站」按钮（点击打开 `shell:RecycleBinFolder`）。改完运行 `Build_and_Run.bat --no-run` 验证。

### 5. 定制专属控制中心主题配色（例如：樱花粉 / 冰川蓝 / 赛博暗夜）
> 请阅读 `src/UI/AppleTheme.cs`。帮我把浅色/深色主题的强调色（目前是苹果蓝 `#0A84FF`）改成柔和的【樱花粉 / 薄荷绿 / 琥珀金】，并把控制中心背景透明度微调得更有磨砂玻璃通透感。改完后编译并用 `--render-panel` 生成截图给我看效果。

### 6. 把 Dock / 时钟切换到副显示器显示
> 请阅读 `src/UI/DockWindow.cs` 和 `src/UI/ClockWindow.cs` 的窗口定位逻辑。帮我在 `src/Core/Config.cs` 增加一个 `MonitorIndex`（默认 `0` 为主屏），读取 `System.Windows.Forms.Screen.AllScreens` 正确换算 DPI 坐标，让用户可以把 Dock 和大时钟一起放到指定显示器上。改完运行 `Build_and_Run.bat --no-run` 验证。

### 7. 把微软商店应用（如 Codex、微信 UWP）或常用网站放进 Dock
> 帮我在本项目的 `custom_apps/` 文件夹里创建一个指向【网站 URL 或应用名称】的快捷方式，并配一个清晰圆角图标，不要改动我的原桌面文件。

---

## 五、给 AI Agent 的标准开发规范

如果你正在作为 AI 编程助手协助用户魔改 DewDock，请遵守以下 4 条约定：

1. **保持零第三方依赖**：仅使用 Windows `.NET Framework 4.8` 内置程序集（`PresentationFramework`、`PresentationCore`、`WindowsBase`、`System.Xaml`、`System.Drawing`、`System.Windows.Forms`、`System.Core`、`Microsoft.CSharp`），不引入 NuGet 包或外部运行时。
2. **禁止硬编码个人路径**：所有读写路径必须基于 `appRoot` 相对路径或 `Environment.GetFolderPath(...)` 动态获取，保证分享给其他人时零报错运行。
3. **新增配置必带默认值**：在 `src/Core/Config.cs` 中新增任何字段时，必须提供合理默认值并在 `Load()` / `Save()` 双向兼容旧版 `config.ini`。
4. **改完必编译自检**：每次修改后必须运行 `Build_and_Run.bat --no-run` 确认 **0 Error / 0 Warning**；涉及界面修改时，建议使用 `--render-panel` 或 `--render-hero` 渲染静态预览图目视确认无文字截断或重叠。
