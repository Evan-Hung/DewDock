# DewDock

> **极简、超轻量的 Windows 悬空倒影 Dock + 桌面大时钟 + 右上液态玻璃小组件 + 神奇吸入动画（零依赖、自动更新、可一键 AI 魔改）**
>
> *Ultra-lightweight (~306 KB) native Windows Floating Reflection Dock, Built-in Desktop Clock, Liquid-Glass Widgets, Genie Funnel Animation & Fast Launchpad — 7 themes featuring Google Material You, zero Electron, zero Rainmeter, 100% open-source & AI-DIY friendly.*

![Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-664AD4?style=flat-square)
![Version](https://img.shields.io/badge/Release-v1.3.2-664AD4?style=flat-square)
![Size](https://img.shields.io/badge/Single%20Binary-~306%20KB-34C759?style=flat-square)
![Dependencies](https://img.shields.io/badge/Dependencies-Zero%20(Built--in%20.NET%204.8)-5856D6?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-F5A623?style=flat-square)
![AI DIY](https://img.shields.io/badge/AI--DIY-Ready-FF6B3D?style=flat-square)

---

## 视觉预览 / Preview（默认 · 谷歌紫 Material You）

### v1.3.0 液态玻璃小组件 + 极简右上状态栏 + 两列零滚动控制中心
![DewDock v1.3.0 New Features Preview](docs/preview-v130.png)

### 悬空真倒影 Dock + 原生加粗大时钟（主题联动功能图标）
![DewDock Desktop Preview](docs/preview-v121.png)

### Google Material You 风格应用启动台（热缓存秒开 + 三分类拖拽分组）
![DewDock Launchpad Preview](docs/launchpad.png)

### 紧凑一屏控制中心（谷歌紫） & 7 套统一尺寸主题联动
<table>
  <tr>
    <td width="33%" align="center"><img src="docs/control-center-v121.png" alt="DewDock Material You Control Center" /></td>
    <td width="67%" align="center"><img src="docs/themes.png" alt="DewDock 7 Unified Themes & Linked Dock Icons" /></td>
  </tr>
  <tr>
    <td align="center"><b>默认 · 谷歌紫控制中心</b></td>
    <td align="center"><b>7 套统一尺寸面板 + 右侧功能图标随主题实时变色</b></td>
  </tr>
</table>

---

## 为什么做 DewDock？ / Why DewDock?

常见 Windows 桌面美化方案动辄打包整套 Electron / Chromium + Rainmeter + TranslucentTB，安装包上百兆、常驻多个后台进程。

**DewDock 用纯原生 C# / WPF 编写，把「悬空真倒影 Dock + 桌面大时钟 + 右上天气/表盘小组件 + 神奇吸入动画 + 秒开应用启动台 + 7 套主题控制中心」装进一个仅 ~306 KB 的单文件可执行程序中：**

| 特性对比 | **DewDock（本项目）** | 常见 Electron 桌面套件 | 传统多软件拼装 |
| :--- | :--- | :--- | :--- |
| **体积大小** | **~306 KB（单文件）** | 90 MB 安装包 / 350 MB+ 展开 | 50–150 MB（多个软件） |
| **常驻进程数** | **1 个进程**（Dock + 时钟 + 启动台） | 5–10+ Chromium 渲染进程 | 3–4 个独立常驻进程 |
| **运行依赖** | **零依赖**（调用系统自带 .NET 4.8） | 捆绑 Chromium / Node / mpv | 需分别安装并手动对齐 |
| **联网与隐私** | **100% 本地离线、无登录、无广告** | 部分需登录/云同步 | 视组件而定 |
| **还原安全性** | 首次运行自动备份 + **一键还原原桌面** | 卸载后常残留布局 | 需逐个卸载恢复 |
| **AI 魔改难度** | **极低**（10 个清晰源码文件，2 秒重编） | 需配前端/Rust 构建链 | 需学专有皮肤语法 |

---

## 核心特性 / Features

- **右上液态玻璃小组件 + 极简右上状态栏（v1.3.0 新增）**：
  - **实时天气卡片**：免 API Key（Open-Meteo + IP 自动定位，支持手动改城市），含昼夜矢量天气图标、实时气温、高低温与渐变温度条；
  - **苹果表盘模拟时钟**：1–12 刻度数字 + 60 分刻度 + 橙色秒针实时走动，支持解锁自由拖动与独立开关；
  - **右上紧凑状态栏**：贴右上角避开居中灵动岛、不重复显示时间，集成网络、音量（点击静音 / 滚轮调音量）、笔记本电量（台式机自动隐藏）、启动台、搜索与控制中心。
- **神奇吸入动画 + 运行状态圆点 + 自动检查更新（v1.3.0 新增）**：
  - **神奇吸入（Genie）**：点击 Dock 图标通过 24 切片贝塞尔漏斗动画（60fps）收起或弹出窗口，动画中途再点可即时反演；无全局 DLL Hook，不影响资源管理器稳定；
  - **运行状态指示圆点**：正在运行的应用图标下方自动显示主题色小药丸；
  - **自动检查更新**：启动后静默检查 GitHub 最新 Release，弹窗支持一键下载替换并重启（也可在控制中心/托盘手动检查）。
- **7 套统一尺寸主题 + 3 套无缺字柔化字体**：
  - 内置 **谷歌紫（Material You，默认）/ 琉璃暗（Liquid Glass）/ 黑白橙（Mono Coral）/ 奶油盒（Pastel Bento）/ 雾紫光（Iris Mist）/ 深色 / 浅色**；
  - 控制中心采用 Chrome 式 **三色圆饼主题色块 + 顶栏 3 格快捷卡片 + 内联 `− +` 步进器**，全部 7 套面板统一紧凑一屏免滚动；
  - Dock 右侧「应用启动台」与「控制中心」两枚功能图标随主题色块**实时变色联动**；
  - 提供 **柔和（Noto Sans SC / DengXian）/ 圆润（YouYuan）/ 雅黑** 3 套字体预设，消除生硬棱角。
- **悬空真底边水面倒影 Dock**：
  - 高清 256×256 图标提取（去快捷方式小箭头、自动裁切老软件 Win11 灰框、透明留白归一化对齐视觉大小），无预裁切 `Canvas` 渲染真实底边对称水面倒影；
  - 左侧第 2 固定位支持通过 `LeftPinnedApp2` 自定义为任意常用软件（默认留空为任务管理器，右键可一键恢复）。
- **秒开应用启动台 + 自定义分组（`Alt + Shift + L`）**：
  - 内存图标缓存 + COM 实例复用 + 热隐藏常驻 + 零瓦片模糊着色器，点开即出、滚动丝滑；
  - 按「新装待分类 / 常用软件 / 自定义分组 / 仅启动台 / 桌面文件夹」分区，支持模糊搜索、无损重命名、拖拽调序、**`Shift` 叠放建组**、右键安全 **删除图标（移入回收站，不卸载软件）**；
  - 支持 **「仅在启动台显示，不占 Dock 栏」**：放入 `launchpad_apps/` 或右键一键切换，且照样可归入自定义分组。
- **智能切回已运行窗口 & 新装实时刷新**：
  - 默认点击已打开或最小化的软件直接切回原窗口不重复多开；`Shift + 左键` 强制新开实例，`Ctrl + Shift + 左键` 以管理员身份运行；
  - `FileSystemWatcher` 监听 `Created` / `Changed` / `Deleted` / `Renamed` 并追加 `3.2s` 延迟二遍图标刷新，确保弹通知时图标实时更新。
- **原生内置桌面大时钟 & 一键清屏（`Alt + Shift + C`）**：
  - GPU 硬件加速大时钟（无需 Rainmeter），支持 **48–140 px 字号步进调节、黑白/精选/任意自定义调色盘颜色（明暗自适应阴影）**、极细/常规/加粗、英文/中文日期、**全屏横纵坐标持久记忆**与点击穿透防误拖；
  - 按 `Alt + Shift + C` 一键收起所有打开窗口（不关闭程序，保留 Dock、时钟与灵动岛），再按一次原序恢复。
- **安全可逆（自动备份 + 一键还原）**：
  - 首次运行自动备份原桌面布局至 `backup/OriginalDesktopLayout.reg`，`Alt + Shift + D` 随时切回原始桌面，或运行 `Restore_Original_Desktop.bat` 彻底还原。

---

## 快速上手 / Quick Start

> **系统要求**：Windows 10 / Windows 11（64 位），**无需安装 Visual Studio、.NET SDK、Python 或 Node.js**。

### 方式一：直接下载单文件（推荐）
前往 **[GitHub Releases](https://github.com/Evan-Hung/DewDock/releases)** 下载最新版 **`DewDock.exe`** 或完整便携包，双击即用。

### 方式二：源码一键编译（2 秒完成）
```bat
git clone https://github.com/Evan-Hung/DewDock.git
cd DewDock
Build_and_Run.bat
```
*(仅编译不启动：`Build_and_Run.bat --no-run`)*

> ⭐ **如果 DewDock 让你的桌面更清爽顺手，欢迎点亮右上角 `Star` 支持开源！**

### 添加软件：进 Dock vs 仅启动台
- **同时进 Dock + 启动台**：拖入 Dock，或放入根目录 **`custom_apps\`**；
- **仅在启动台显示（不占 Dock）**：放入根目录 **`launchpad_apps\`**（兼容 `archive_apps\` / `ArchiveAppsDir`），或在任意图标右键一键切换。

---

## 快捷键与操作 / Hotkeys & Controls

| 操作 / 快捷键 | 功能说明 |
| :--- | :--- |
| **`Alt + Shift + L`** | 打开 / 关闭应用启动台 |
| **`Alt + Shift + C`** | 一键清屏 / 原地恢复所有窗口 |
| **`Alt + Shift + D`** | 切换极简桌面 ⇄ 原始 Windows 桌面 |
| **`Alt + Shift + H`** | 隐藏 / 唤出 Dock |
| **`Alt + Shift + S`** | 打开 / 关闭控制中心 |
| **`Shift + 左键`** | 强制新开窗口 / 新实例 |
| **`Ctrl + Shift + 左键`** | 以管理员身份运行 |
| **滚轮 / 底部白色滚动条** | 横向浏览更多应用（可调拖动灵敏度） |
| **拖拽图标 / `Shift` 叠放** | 调序、跨区移动、叠放新建分组 |
| **`Alt + 拖动边缘`** | 临时自由拖动 Dock 位置 |
| **`Esc`** | 关闭当前浮窗 |

---

## 搭配顶部灵动岛 / Companion Dynamic Island

架构层已预留顶部居中安全区（时钟默认位于屏幕上方 `15%`），可与 **Fly Island** 等独立灵动岛软件零冲突共存。DewDock 不捆绑任何第三方闭源安装包。

---

## 让 AI 帮你无限 DIY / AI Auto-DIY

10 个清晰 C# 模块 + 明文 `data/config.ini` + 无头截图预览 CLI，改完 2 秒编译验证。  
现成魔改提示词见 **[AI_DIY_GUIDE.md](AI_DIY_GUIDE.md)**。

---

## 项目结构 / Project Structure

```text
DewDock/
├─ Build_and_Run.bat             # 一键零依赖编译并启动
├─ Restore_Original_Desktop.bat  # 一键彻底恢复原始 Windows 桌面
├─ README.md                     # 项目说明文档
├─ AI_DIY_GUIDE.md               # AI 自动 DIY 与二次开发指南
├─ LICENSE                       # MIT 开源协议
├─ custom_apps/                  # 同时显示在 Dock 与启动台
├─ launchpad_apps/               # 仅显示在启动台（不占 Dock）
├─ scripts/
│  └─ restore_desktop.ps1        # 桌面还原辅助脚本
├─ assets/
│  └─ DewDock.ico                # Titanium Pro 应用图标
├─ docs/
│  ├─ preview-v130.png           # v1.3.0 小组件、状态栏与两列零滚动控制中心预览
│  ├─ preview-v121.png           # 桌面主视觉预览（谷歌紫）
│  ├─ launchpad.png              # 应用启动台预览（谷歌紫）
│  ├─ control-center-v121.png    # 控制中心预览（谷歌紫）
│  └─ themes.png                 # 7 套统一尺寸主题与联动图标预览
└─ src/
   ├─ Program.cs                 # 程序入口、单实例锁与预览渲染 CLI
   ├─ Core/
   │  ├─ Config.cs               # config.ini、分组、别名与列表持久化
   │  ├─ NativeWin32.cs          # 桌面沉底、热键、窗口切回、一键清屏与备份
   │  ├─ ShellIconHelper.cs      # 高清图标提取、缓存、留白裁切与主题联动图标
   │  └─ UpdateService.cs        # 异步检查 GitHub Release 与一键原地升级
   └─ UI/
      ├─ AppleTheme.cs           # 7 套界面风格、三色圆饼色块、3 套字体与细滚动条
      ├─ ClockWindow.cs          # 原生内置桌面大时钟（横纵位置持久记忆）
      ├─ DesktopWidgetsWindow.cs # 右上液态玻璃天气卡片与表盘模拟时钟
      ├─ MiniStatusBarWindow.cs  # 右上极简状态栏（网络/音量/电量/快捷入口）
      ├─ GenieAnimator.cs        # 24 切片贝塞尔神奇吸入与中途反演动画
      ├─ DockWindow.cs           # 悬空真倒影 Dock、运行圆点与实时监听
      ├─ LaunchpadWindow.cs      # 秒开多风格应用启动台、分组与搜索
      ├─ ControlCenterWindow.cs  # 统一紧凑两列零滚动控制中心
      └─ OrderManagerWindow.cs   # 拖拽排序与显示控制窗口
```

*(运行时生成的 `data/`、`backup/`、`dist/` 均在 `.gitignore` 中排除。)*

---

## 开源协议 / License

本项目基于 [MIT License](LICENSE) 开源。
