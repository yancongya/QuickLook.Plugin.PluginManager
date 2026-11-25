# QuickLook.Plugin.PluginManager

> 落地页源码 / Landing source: [docs/index.html](docs/index.html)。官网 / Website: https://yancongya.github.io/QuickLook.Plugin.PluginManager/ 。插件 Release 与 Pages 部署独立验收。 Plugin releases and website deployments are verified separately.


> 同系列插件 / More plugins: [SvgaViewer](https://github.com/yancongya/QuickLook.Plugin.SvgaViewer) · [PagViewer](https://github.com/yancongya/QuickLook.Plugin.PagViewer) · [AlphaVideoViewer](https://github.com/yancongya/QuickLook.Plugin.AlphaVideoViewer)

预览 QuickLook 自身数据文件夹时打开的插件管理面板。

## 中文

### 简介

一个用来管理 QuickLook 插件的预览插件：在资源管理器里选中 QuickLook 的数据文件夹并按空格，即可打开管理面板。

### 功能特性

- **已安装插件管理**：分组切换（全部 / 用户插件 / 内置插件）、搜索过滤、仅看可更新、一键热更新（自动备份旧版并在退出重启后替换）、批量全部更新、安全卸载
- **目录与版本检测**：浏览 QuickLook Wiki 插件目录（现行 / 历史分段切换 + 15 分钟本地缓存）；温和串行检查更新（优先走 GitHub `/releases/latest` 跳转避免消耗 API 60 次/小时配额，支持 `ghfast.top` / `gh-proxy.com` 镜像回退与 `.qlplugin` 拖入窗口安装）
- **配置与日志**：左侧列表与右侧预览之间支持拖拽 `GridSplitter` 调节宽度；快速定位常用目录（`QuickLook.Plugin`、`QuickLook`、`PluginManager`）与日志文件（含 `QuickLook.Exception.log` 与 `manager.log`），支持仅看错误过滤
- **备份、导出与修复**：导出全量配置与插件为 `.zip`（附 `SHA-256` 清单）；导入时逐文件校验并对比 `新增` / `冲突覆盖` / `相同`，支持按项勾选恢复；内置网络诊断（DNS / TCP 443 / HTTPS）、复制诊断信息、清理残留与解除文件锁定
- **数据目录概览与快捷键**：顶部显示数据根目录占用条（插件 vs 配置缓存占比），支持 `F5`、`Ctrl+F`、`Ctrl+1..4`、`Esc`

### 使用方法

1. 在资源管理器中进入 `%APPDATA%\pooi.moe\QuickLook`
2. 选中该文件夹（或其中任意文件），按空格
3. 插件管理面板打开

点击「一键更新」或将 `.qlplugin` / `.zip` 备份包直接拖入窗口，即可在预览与校验后自动完成备份、替换并重启 QuickLook。

### 安装

1. 从 [Releases](https://github.com/yancongya/QuickLook.Plugin.PluginManager/releases) 下载 `.qlplugin` 文件
2. 确保 QuickLook 正在运行
3. 选中 `.qlplugin` 文件，按空格键预览
4. 点击"安装"按钮
5. 重启 QuickLook

### 系统要求

- Windows 10/11
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.x
- 无 WebView2 依赖（原生 WPF 面板）

### 操作

配置和日志预览是只读；异常日志另有“清空”操作，确认后会截断日志文件，应先保存需要的排查证据。

| 操作 | 方式 |
|------|------|
| 刷新 | 右上角刷新按钮或 `F5`（按当前页签执行对应刷新） |
| 切换页签 | `Ctrl+1` ~ `Ctrl+4`（已安装 / 可安装 / 配置与日志 / 修复） |
| 搜索过滤 | `Ctrl+F` 聚焦当前页搜索框（120ms 防抖）；`Esc` 关闭弹窗或清空搜索 |
| 拖拽安装 / 恢复 | 将 `.qlplugin` 或备份 `.zip` 直接拖入管理面板 |
| 调节分栏 | 在「配置与日志」页签拖拽左右分栏之间的 `GridSplitter` |
| 主题切换 | 右上角主题按钮（跟随 QuickLook） |

### 从源码构建

```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File Scripts/build.ps1
powershell -STA -ExecutionPolicy Bypass -File Scripts/test-cli.ps1 -VerifyFeatures
```

产出 `QuickLook.Plugin.PluginManager.qlplugin`。

### 项目结构

```
├── Plugin.cs                       # IViewer 入口（Priority 100，只接管数据根目录路径）
├── PluginManagerPanel.xaml(.cs)    # 四页签管理面板（单行工具栏、GridSplitter 分栏、无闪烁刷新）
├── Models/                         # PluginInfo / CatalogEntry 等数据模型
├── Services/                       # 扫描、Wiki 目录、GitHub 温和检测/镜像下载、热更新、SHA-256 备份、配置日志、修复
├── Localization/                   # Loc / LocExtension 双语机制
├── Translations.config             # 中英文文案
├── Samples/（无）                   # 管理插件不带素材
└── Scripts/                        # build.ps1 / pack-zip.ps1 / update-version.ps1 / test-cli.ps1
```

## English

### Introduction

A QuickLook plugin that opens a management panel when you preview QuickLook's
own data folder.

### Features

- **Installed plugin management**: segmented sub-tabs (`All` / `User plugins` / `Built-in`), live search, `Updates only` filter, one-click hot-update (backs up the old folder and swaps on QuickLook restart), `Update all`, and safe uninstall
- **Catalog & gentle update checks**: browse the QuickLook Wiki catalog (`Active` / `Legacy` segmented switch + 15-minute local cache); sequential update checks with 200ms pacing, preferring lightweight `github.com/{slug}/releases/latest` redirects to avoid exhausting the 60/hr API limit, with `ghfast.top` / `gh-proxy.com` mirror fallback and `.qlplugin` drag-and-drop install
- **Config & Logs**: resizable split pane with a draggable `GridSplitter`, quick-open cards for useful folders (`QuickLook.Plugin`, `QuickLook`, `PluginManager`), `QuickLook.config` / `QuickLook.Exception.log` / `manager.log` viewer, and `Only errors` filter
- **Backup, restore & repair**: export configs and user plugins to a `.zip` with a `SHA-256` manifest; verify imports per file and review `New` / `Conflict` / `Identical` diffs with selective checkboxes; built-in network diagnostics (DNS / TCP 443 / HTTPS), copy diagnostics, leftover cleanup, and unblock files
- **Data usage bar & shortcuts**: header usage bar showing DataRoot size and plugin vs. config/cache breakdown, plus `F5`, `Ctrl+F`, `Ctrl+1..4`, and `Esc`

### Usage

1. In Explorer, navigate to `%APPDATA%\pooi.moe\QuickLook`.
2. Select the folder (or any file inside it) and press Space.
3. The plugin manager opens.

Use one-click hot-update or drag a `.qlplugin` / backup `.zip` directly onto the window to verify, back up, replace, and restart QuickLook automatically.

### Installation

1. Download the `.qlplugin` file from [Releases](https://github.com/yancongya/QuickLook.Plugin.PluginManager/releases)
2. Make sure QuickLook is running
3. Select the `.qlplugin` file and press Space to preview
4. Click the "Install" button
5. Restart QuickLook

### System requirements

- Windows 10/11
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.x
- No WebView2 dependency (native WPF panel)

### Operations

Configuration and log previews are read-only. The separate Clear Log action truncates the exception log after confirmation; preserve evidence first.

| Action | How |
|--------|-----|
| Refresh | Top-right refresh button or `F5` (acts on the active tab) |
| Switch tabs | `Ctrl+1` ~ `Ctrl+4` (`Installed` / `Available` / `Config & Logs` / `Repair`) |
| Search & filter | `Ctrl+F` focuses the active tab's search box (120ms debounce); `Esc` closes overlays or clears search |
| Drag & drop | Drop a `.qlplugin` or backup `.zip` onto the panel to install or restore |
| Resize split pane | Drag the `GridSplitter` between the file list and preview on `Config & Logs` |
| Theme switch | Top-right theme button (follows QuickLook) |

### Build from source

```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File Scripts/build.ps1
powershell -STA -ExecutionPolicy Bypass -File Scripts/test-cli.ps1 -VerifyFeatures
```

The package is `QuickLook.Plugin.PluginManager.qlplugin`.

### Project structure

```
├── Plugin.cs                       # IViewer entry (Priority 100, data-root paths only)
├── PluginManagerPanel.xaml(.cs)    # Four-tab management panel (single-row toolbars, GridSplitter, flicker-free refresh)
├── Models/                         # PluginInfo / CatalogEntry models
├── Services/                       # Scan, Wiki catalog, gentle GitHub checks/mirrors, hot-update, SHA-256 backup, config/log, repair
├── Localization/                   # Loc / LocExtension bilingual mechanism
├── Translations.config             # Chinese/English strings
└── Scripts/                        # build.ps1 / pack-zip.ps1 / update-version.ps1 / test-cli.ps1
```

## Changelog

See [CHANGELOG.md](CHANGELOG.md)

## Credits

- [QuickLook](https://github.com/QL-Win/QuickLook) by QL-Win

## License

[GPL-3.0](LICENSE)
