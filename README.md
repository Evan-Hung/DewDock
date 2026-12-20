# DewDock

> **极简、超轻量的 Windows 悬空倒影 Dock + 原生桌面大时钟（零依赖、可一键 AI 魔改）**
>
> *An ultra-lightweight (~85 KB) native Windows Floating Reflection Dock & Built-in Desktop Clock — zero Electron, zero Rainmeter, zero telemetry, 100% local & AI-DIY friendly.*

![Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square)
![Size](https://img.shields.io/badge/Single%20Binary-~85%20KB-34C759?style=flat-square)
![Dependencies](https://img.shields.io/badge/Dependencies-Zero%20(Built--in%20.NET%204.8)-5856D6?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-F5A623?style=flat-square)
![AI DIY](https://img.shields.io/badge/AI--DIY-Ready-FF2D55?style=flat-square)

---

## 视觉预览 / Preview

### 悬空倒影 Dock + 原生加粗大时钟（无底框沉浸模式）
![DewDock Desktop Preview](docs/preview.png)

### Apple Sequoia 风格磨砂玻璃控制中心（深色 / 浅色双主题）
![DewDock Control Center](docs/control-center.png)

---

## 为什么做 DewDock？ / Why DewDock?

很多热门 Windows 桌面美化方案动辄打包整套 Electron / Chromium + Rainmeter + TranslucentTB，安装包接近百兆、解压后数百兆、常驻四五个后台进程，还夹带账号登录或开机拖慢。

**DewDock 用纯原生 C# / WPF 从零编写，把“悬空倒影 Dock + 桌面居中大时钟 + 苹果风控制中心”浓缩进一个仅 ~85 KB 的原生可执行文件中：**

| 特性对比 | **DewDock（本项目）** | 常见 Electron 桌面套件 | 传统多软件拼装（Rainmeter + Dock + 透明栏） |
| :--- | :--- | :--- | :--- |
| **体积大小** | **~85 KB（单文件）** | 90 MB 安装包 / 350 MB+ 展开 | 50–150 MB（多个软件） |
| **常驻进程数** | **1 个进程**（Dock + 时钟二合一） | 5–10+ Chromium 渲染进程 | 3–4 个独立常驻进程 |
| **运行依赖** | **零依赖**（调用 Windows 自带 .NET 4.8） | 捆绑整套 Chromium / Node / mpv | 需分别安装配置并手动对齐 |
| **联网与隐私** | **100% 本地离线、无登录、无广告** | 部分需登录/云同步 | 视组件而定 |
| **还原安全性** | 首次运行自动备份 + **一键瞬间还原原桌面** | 卸载后常残留注册表/布局 | 需逐个卸载恢复 |
| **DIY / AI 魔改难度** | **极低**（9 个清晰源码文件，2 秒本地重编） | 需配 Node/Rust/Electron 构建链 | 需学专有皮肤脚本语法 |

---

## 核心特性 / Features

- **悬空水面倒影 Dock**：自动读取桌面与自定义快捷方式的高清 256×256 图标（智能去快捷方式小箭头、自动裁切老软件 Win11 灰框小图标），实时渲染玻璃质感水面倒影。
- **macOS 风格应用启动台 + iPhone 式自定义分组（`Alt + Shift + L`）**：
  - 图标内存缓存 + 热隐藏复用 + 零瓦片模糊着色器，点开秒出、滚动丝滑；
  - 按「新装待分类 / 常用软件 / 自定义分组 / 仅启动台 / 桌面文件夹」清晰分区，支持即时模糊搜索、无损重命名与左侧固定位自定义替换（`LeftPinnedApp2`）；
  - 支持 **「仅在启动台显示、不占 Dock 栏」**：放入 `launchpad_apps/` 或右键一键切换；支持拖拽调序、跨区拖拽与 **按住 `Shift` 图标叠放建组**。
- **一键清屏 / 原地恢复所有窗口（`Alt + Shift + C`）**：窗口叠太乱时按一下瞬间收起所有打开的软件露出纯净桌面（绝不关闭任何程序与标签页，保留 Dock / 大时钟 / 灵动岛），再按一次按原顺序原样恢复。
- **智能切回已运行窗口 + 管理员运行 + 可调灵敏度滚动条**：
  - 点击已打开/最小化的软件默认直接切回并恢复原窗口，不重复多开（可在控制中心一键切换为「每次新开」，按住 `Shift + 左键` 或右键「新开窗口 / 新实例」随时多开）；
  - 右键任意图标或按住 `Ctrl + Shift + 点击` 直接以管理员身份运行；底部白色滚动条支持鼠标相对跟手拖动，并可在控制中心自由调节拖动灵敏度（`0.25x` ~ `2.50x`）。
- **丝滑滚轮横滑 + 任意拖拽排序**：
  - 鼠标悬停 Dock 滚动滚轮即可顺滑翻页浏览全部应用；
  - 直接按住图标左右拖拽调换顺序，也可在排序管理器中拖拽整理、勾选显示/隐藏；
  - 支持直接从外部把 `.exe` / `.lnk` / `.url` 拖入 Dock（自动保存到 `custom_apps/`）。
- **新装软件实时感应（`NEW` 角标）**：内置 `FileSystemWatcher` 监听桌面与 `custom_apps/`，新安装软件自动收录并标亮蓝色 `NEW` 徽标，方便决定放入首屏或收纳。
- **原生内置桌面大时钟（无需 Rainmeter）**：
  - GPU 硬件加速渲染，无托盘小水滴、零多余进程；
  - 支持 **极细 / 常规 / 加粗** 字重、**英文 / 中文** 日期格式、**任意拖动自由摆放并持久记忆横纵坐标**（支持一键居中复位），以及 **防误拖锁定（点击穿透）**。
- **Apple Sequoia & Google Material You 多风格控制中心（7 套主题 + 3 套字体）**：
  - 内置 **谷歌紫（Material You）/ 琉璃暗（Liquid Glass）/ 黑白橙（Mono Coral）/ 奶油盒（Pastel Bento）/ 雾紫光（Iris Mist）/ 深色 / 浅色** 7 套风格与 Chrome 式三色圆饼切换器，以及 **柔和 / 圆润 / 雅黑** 3 套字体预设；
  - 悬空高度、图标大小、首屏数量、滚动灵敏度实时调节，极细圆角滚动条，支持自由拖动、开机自启与一键直达启动台/清屏/原桌面。
- **贴在桌面最底层不抢焦点**：采用 Win32 `HWND_BOTTOM` 沉底定位，工作时不会遮挡浏览器、IDE 或全屏视频；按下 `Win + D` 返回桌面后自动保持清晰呈现。
- **安全可逆（自动备份 + 一键还原）**：首次运行自动备份你的原始桌面图标布局到 `backup/OriginalDesktopLayout.reg`，随时可一键无损恢复原状。

---

## 快速上手 / Quick Start

> **系统要求**：Windows 10 / Windows 11（64 位）。**不需要安装 Visual Studio、.NET SDK、Python 或 Node.js！**

### 方式一：源码一键编译并运行（推荐，2 秒完成）
1. 下载或克隆本仓库：
   ```bash
   git clone https://github.com/Evan-Hung/DewDock.git
   ```
2. 进入文件夹，双击运行 **`Build_and_Run.bat`**。
   - 脚本会直接调用 Windows 系统自带的 `.NET Framework 4.8` 编译器（`csc.exe`），在 ~2 秒内编译生成 `dist\DewDock.exe` 并立即启动。
3. （可选）如果你只想编译不启动，运行：
   ```bat
   Build_and_Run.bat --no-run
   ```

### 方式二：直接运行预编译单文件（零配置，双击即用）
- 前往 **[GitHub Releases](https://github.com/Evan-Hung/DewDock/releases)** 下载最新版的 `DewDock.exe`（仅 ~85 KB 单文件）或完整压缩包，双击即可直接运行（无需管理员权限、无需安装任何环境）。

> ⭐ **如果 DewDock 让你的 Windows 桌面瞬间变高级了，欢迎点一下右上角的小星星 `Star` 支持开源开发！**

### 添加微软商店应用 / 网页快捷方式 / 自定义软件（区分进 Dock vs 仅启动台）
- **同时显示在 Dock + 启动台（常用软件）**：直接把 `.exe` / `.lnk` / `.url` 拖进 Dock，或放入根目录的 **`custom_apps\`** 文件夹；
- **仅在启动台显示、不占 Dock 栏（低频/专业软件）**：直接把快捷方式放入根目录的 **`launchpad_apps\`** 文件夹（或拖进启动台的「仅启动台显示」卡片，同样兼容原有的 `archive_apps\` / `ArchiveAppsDir`）；
- **随时一键切换**：在 Dock 或启动台任意图标上右键，随时可点 **「仅在启动台显示（从 Dock 隐藏）」** 或 **「显示到 Dock 栏」**，且仅在启动台显示的软件照样可以自由归入自定义分组。

---

## 快捷键与操作指南 / Hotkeys & Controls

| 操作 / 快捷键 | 功能说明 |
| :--- | :--- |
| **`Alt + Shift + C`** | **一键清屏 / 原地恢复所有窗口**（不关闭任何程序，瞬间露出纯净桌面） |
| **`Alt + Shift + L`** | 呼出 / 关闭 **macOS 风格应用启动台**（含自定义分组、收纳箱与桌面文件夹） |
| **`Alt + Shift + D`** | 一键在 **极简倒影桌面 ↔ 原始 Windows 桌面** 之间瞬间切换 |
| **`Alt + Shift + H`** | 仅隐藏 / 重新唤出悬浮 Dock（时钟与桌面状态不变） |
| **`Alt + Shift + S`** | 随时呼出 / 关闭 **苹果风控制中心** |
| **`Shift + 左键`** | 强制 **新开窗口 / 新实例**（即使已开启“点击切回已运行窗口”） |
| **`Ctrl + Shift + 左键`** | 直接以 **管理员身份** 启动任意 Dock 或启动台内的应用 |
| **底部白色滚动条** | 鼠标直接按住左右拖动跟手浏览全部应用（控制中心可自由调灵敏度） |
| **鼠标滚轮（悬停 Dock）** | 平滑横向滚动浏览更多桌面应用 |
| **拖拽 Dock 图标** | 直接左右调整首屏与后续图标顺序 |
| **拖入 `.exe` / `.lnk` / `.url`** | 自动添加到 `custom_apps\` 并即时出现在 Dock |
| **`Alt + 按住边缘拖动`** | 临时自由拖动 Dock 到屏幕任意位置（也可在控制中心开启“自由拖动”） |
| **右键 Dock 或右下角托盘图标** | 快捷菜单：打开控制中心、排序管理、唤出 Dock、一键还原原桌面、彻底退出 |
| **`Esc`** | 关闭当前打开的控制中心窗口 |

---

## 安全还原 / 1-Click Restore

不想用了？或者想随时回到原来的 Windows 桌面？你有 **3 种** 零风险还原方式：

1. **快捷键临时切换**：按 **`Alt + Shift + D`**，瞬间恢复原生桌面图标与常驻任务栏，再按一次切回极简桌面。
2. **控制中心还原**：点击 Dock 最右侧设置图标 → 点击 **「一键恢复到原桌面」**。
3. **独立批处理彻底还原**：即使已退出程序，随时双击根目录的 **`Restore_Original_Desktop.bat`**，即可自动关闭 DewDock、移除开机自启、取消任务栏自动隐藏、重新显示所有桌面图标，并恢复首次运行前备份的桌面布局。

---

## 搭配顶部灵动岛（Fly Island 等） / Companion Dynamic Island

很多用户喜欢 **“顶部灵动岛 + 居中加粗大时钟 + 底部悬空倒影 Dock”** 的三件套视觉效果：

- 为尊重第三方软件版权与许可证，**DewDock 不捆绑任何第三方闭源灵动岛安装包**；
- DewDock 已在架构层专门预留了 **顶部居中安全区**（默认大时钟位于屏幕上方 `15%` 高度），可与 **Fly Island** 等任意独立顶部灵动岛软件 **零冲突无缝共存**；
- 你只需自行安装喜欢的灵动岛软件，与 DewDock 同时开启开机自启，即可组成干净、独立、可分别升级的极简三件套。

---

## 让 AI 帮你无限 DIY / AI Auto-DIY

DewDock 从第一行代码开始就是为 **“不会写代码也能让 AI 帮你按想法随便改”** 而设计的：

- 全部源码拆分为 9 个职责单一的模块文件，总计不到 2,000 行；
- 所有外观参数明文保存在 `data/config.ini`；
- 无需配置开发环境，AI 改完代码只需执行一行 `Build_and_Run.bat --no-run` 即可 2 秒验证编译并自动截图验收。

想加 **桌面天气 / CPU 内存监控 / 番茄钟 / 每日一句 / 樱花粉主题 / 鱼眼缩放动画 / 副屏显示**？  
直接打开 **[AI_DIY_GUIDE.md](AI_DIY_GUIDE.md)**，复制里面的现成提示词发给 Antigravity、Cursor、Codex、Claude Code 或豆包即可！

---

## 项目结构 / Project Structure

```text
DewDock/
├─ Build_and_Run.bat             # 一键零依赖编译并启动（2秒出单文件 .exe）
├─ Restore_Original_Desktop.bat  # 一键彻底恢复原始 Windows 桌面
├─ README.md                     # 项目说明文档
├─ AI_DIY_GUIDE.md               # AI 自动 DIY 与二次开发指南（含现成提示词）
├─ LICENSE                       # MIT 开源协议
├─ custom_apps/                  # 放这里的快捷方式会同时出现在 Dock 与启动台
├─ launchpad_apps/               # 放这里的快捷方式仅出现在应用启动台（不上 Dock）
├─ scripts/
│  └─ restore_desktop.ps1        # 桌面还原 PowerShell 辅助脚本
├─ docs/
│  ├─ preview.png                # 桌面主视觉预览图
│  └─ control-center.png         # 控制中心界面预览图
└─ src/
   ├─ Program.cs                 # 程序入口、单实例锁与无头预览渲染命令
   ├─ Core/
   │  ├─ Config.cs               # 明文 config.ini、分组、别名与图标列表持久化
   │  ├─ NativeWin32.cs          # 桌面沉底、点击穿透、全局快捷键、一键清屏与首次备份
   │  └─ ShellIconHelper.cs      # 高清 256px 图标提取、老图标裁边与矢量功能图标绘制
   └─ UI/
      ├─ AppleTheme.cs           # macOS Sequoia 深浅色磨砂玻璃主题与开关控件
      ├─ ClockWindow.cs          # 原生内置桌面大时钟（零 Rainmeter 依赖）
      ├─ DockWindow.cs           # 悬空倒影 Dock 主窗口、滚轮横滑、拖拽排序、新应用监听与托盘
      ├─ LaunchpadWindow.cs      # macOS 风格应用启动台、自定义分组、仅启动台/收纳箱与搜索
      ├─ ControlCenterWindow.cs  # 苹果风控制中心面板
      └─ OrderManagerWindow.cs   # 图标拖拽排序与显示/隐藏管理窗口
```

*(运行时自动生成的 `data/`、`backup/`、`dist/` 均已写入 `.gitignore`，不会污染你的仓库或泄露个人桌面信息。)*

---

## 开源协议 / License

本项目基于 [MIT License](LICENSE) 开源——欢迎自由使用、二次创作、魔改分享与提交 PR。
