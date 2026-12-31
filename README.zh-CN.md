# QuickLook.Plugin.PluginManager

<p align="center">
  <img src="docs/assets/manager-logo.svg?v=2" width="96" height="96" alt="PluginManager logo">
</p>

<p align="center">
  <a href="https://github.com/yancongya/QuickLook.Plugin.PluginManager/releases"><img src="https://img.shields.io/github/v/release/yancongya/QuickLook.Plugin.PluginManager?label=release" alt="Release"></a>
  <a href="https://github.com/yancongya/QuickLook.Plugin.PluginManager/actions/workflows/build.yml"><img src="https://github.com/yancongya/QuickLook.Plugin.PluginManager/actions/workflows/build.yml/badge.svg?branch=master" alt="Build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/yancongya/QuickLook.Plugin.PluginManager?label=license" alt="License"></a>
  <img src="https://img.shields.io/badge/QuickLook-4.x-4a6fa5" alt="QuickLook 4.x">
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078d4" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/WPF-native%20%C2%B7%20no%20WebView2-6f42c1" alt="WPF native, no WebView2">
</p>

<p align="center"><a href="README.md">English</a> | <a href="README.zh-CN.md">简体中文</a></p>

一个原生 WPF 的 [QuickLook](https://github.com/QL-Win/QuickLook) 插件：预览 QuickLook 自身的数据目录时，直接打开插件管理面板，查插件、查更新、做备份、修配置，不用离开预览窗口。它针对 QuickLook 数据目录而非文件格式预览，`.qlplugin` 文件由官方 PluginInstaller 处理。

在线介绍页：https://yancongya.github.io/QuickLook.Plugin.PluginManager/

## 相关仓库

| 仓库 | 说明 |
| --- | --- |
| [quicklook-plugin-ship](https://github.com/yancongya/quicklook-plugin-ship) | 插件族开发与发布规范（Agent Skill）：打包、Release 说明、CI、宿主冒烟测试 |
| [QuickLook.Plugin.SvgaViewer](https://github.com/yancongya/QuickLook.Plugin.SvgaViewer) | SVGA 动画预览插件 |
| [QuickLook.Plugin.PagViewer](https://github.com/yancongya/QuickLook.Plugin.PagViewer) | PAG 动画预览插件 |
| [QuickLook.Plugin.AlphaVideoViewer](https://github.com/yancongya/QuickLook.Plugin.AlphaVideoViewer) | Alpha 透明视频预览插件 |
| [QuickLook.Plugin.GalaceanEffectsViewer](https://github.com/yancongya/QuickLook.Plugin.GalaceanEffectsViewer) | Galacean Effects 场景预览插件 |
| [QuickLook.Plugin.MotionViewer](https://github.com/yancongya/QuickLook.Plugin.MotionViewer) | 聚合预览 PAG、SVGA、透明视频与 Galacean Effects 的插件 |
| [QuickLook](https://github.com/QL-Win/QuickLook) | QuickLook 官方宿主 |

> 开发与发版请配合全局 [quicklook-plugin-ship](https://github.com/yancongya/quicklook-plugin-ship) Agent Skill 使用：通过 `skilldo install --url https://github.com/yancongya/quicklook-plugin-ship` 安装，本地开发可用 `skilldo track-local` 指向本地仓库；本仓库不内嵌 Skill 副本。

## 功能特性

- **已安装插件管理**：分组切换（全部 / 用户插件 / 内置插件）、搜索过滤、仅看可更新、一键热更新（自动备份旧版并在退出重启后替换）、批量全部更新、安全卸载
- **目录与版本检测**：浏览 QuickLook Wiki 插件目录（现行 / 历史分段切换 + 15 分钟本地缓存）；温和串行检查更新（优先走 GitHub `/releases/latest` 跳转，避免消耗 API 配额，支持 `ghfast.top` / `gh-proxy.com` 镜像回退与 `.qlplugin` 拖入窗口安装）
- **配置与日志**：左侧列表与右侧预览之间可拖拽 `GridSplitter` 调节宽度；快速定位常用目录（`QuickLook.Plugin`、`QuickLook`、`PluginManager`）与日志文件（含 `QuickLook.Exception.log` 与 `manager.log`），支持仅看错误过滤
- **备份、导出与修复**：导出全量配置与插件为 `.zip`（附 `SHA-256` 清单）；导入时逐文件校验并对比 `新增` / `冲突覆盖` / `相同`，支持按项勾选恢复；内置网络诊断（DNS / TCP 443 / HTTPS）、复制诊断信息、清理残留与解除文件锁定
- **数据目录概览与快捷键**：顶部显示数据根目录占用条（插件 vs 配置缓存占比），支持 `F5`、`Ctrl+F`、`Ctrl+1..4`、`Esc`

## 界面预览

以下图片与在线介绍页共用 `docs/assets/` 资源，均为真实 WPF 面板截图（简体中文版；`README.md` 使用对应的英文版），由 `Scripts/capture-screenshots.ps1` 自动生成。另有约 56 秒的实机演示视频（按空格打开面板、切换页签、检查更新）：

https://github.com/user-attachments/assets/fd56bcaf-253e-4b20-a13e-651f16e6e69e

| 已安装 | 可安装 |
| --- | --- |
| ![已安装插件](docs/assets/real-tab-installed.zh.png?v=20261224_1) | ![可安装插件](docs/assets/real-tab-catalog.zh.png?v=20261224_1) |
| **配置与日志** | **修复** |
| ![配置与日志](docs/assets/real-tab-logs.zh.png?v=20261224_1) | ![修复](docs/assets/real-tab-repair.zh.png?v=20261224_1) |

## 安装

1. 从 [Releases](https://github.com/yancongya/QuickLook.Plugin.PluginManager/releases) 下载 `QuickLook.Plugin.PluginManager.qlplugin`
2. 确保 QuickLook 正在运行
3. 选中下载的 `.qlplugin` 文件，按空格键预览
4. 点击「安装 / Click here to install this plugin」交给官方安装器
5. 重启 QuickLook

## 使用方法

1. 打开 QuickLook 数据目录：右键 QuickLook 托盘图标 → **打开数据文件夹**；也可以在资源管理器地址栏输入 `%APPDATA%\pooi.moe\QuickLook`
2. 选中该文件夹（或其中任意文件），按空格键
3. 插件管理面板打开，切换到需要的页签操作

面板右上角的「打开数据目录」按钮会定位到 `QuickLook.Plugin` 文件夹；将 `.qlplugin` 或备份 `.zip` 直接拖入窗口，即可在预览与校验后自动完成备份、替换并重启 QuickLook。

| 操作 | 方式 |
| --- | --- |
| 刷新 | 右上角刷新按钮或 `F5`（按当前页签执行对应刷新） |
| 切换页签 | `Ctrl+1` ~ `Ctrl+4`（已安装 / 可安装 / 配置与日志 / 修复） |
| 搜索过滤 | `Ctrl+F` 聚焦当前页搜索框（120ms 防抖）；`Esc` 关闭弹窗或清空搜索 |
| 拖拽安装 / 恢复 | 将 `.qlplugin` 或备份 `.zip` 直接拖入管理面板 |
| 调节分栏 | 在「配置与日志」页签拖拽左右分栏之间的 `GridSplitter` |
| 主题切换 | 右上角主题按钮（跟随 QuickLook） |

## 注意事项

- **只响应数据目录内的路径**：本插件只接管 QuickLook 数据根目录下的路径，不接管 `.qlplugin` 文件的预览（由官方 PluginInstaller 处理）。
- **微软商店（Store）版暂未验证**：普通安装版默认数据目录为 `%APPDATA%\pooi.moe\QuickLook`；Store 版的数据目录位置可能不同，当前未实测。如果面板打不开，请改用官方安装版，或附诊断信息反馈 issue。
- **junction / 符号链接 / `subst` / 8.3 短路径**：自 v1.3.0 起支持；v1.2.0 及更早版本在这些路径下可能无法弹出面板，请升级到 v1.3.0，或先改用真实路径访问。
- **热更新与安装交接**：插件只负责下载、校验 `.qlplugin`，替换由自身热更新或官方安装器完成；热更新会退出并重启 QuickLook，操作前请保存正在编辑的内容。卸载通过重命名 `*.to_be_deleted` 交由 QuickLook 下次启动清理；本插件不会卸载自身，也不会触碰内置插件目录。
- **配置与日志预览是只读的**：异常日志另有「清空」操作，确认后会截断 `QuickLook.Exception.log`，应先把需要的排查证据复制保存出来。
- **网络与更新检查**：更新检查按 200ms 间隔串行进行，优先走轻量跳转并带 15 分钟本地缓存，仍可能受 GitHub 访问频率限制；下载失败时可使用面板内的网络诊断与镜像回退。

## 系统要求

- Windows 10/11
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.x
- 无 WebView2 依赖（原生 WPF 面板）

## 从源码构建

```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File Scripts/build.ps1
```

自动化测试（解析逻辑单测 + 真实 QuickLook 宿主冒烟）：

```powershell
dotnet run -c Release --project Tests/QuickLook.Plugin.PluginManager.Tests/QuickLook.Plugin.PluginManager.Tests.csproj
powershell -ExecutionPolicy Bypass -File Scripts/test-host.ps1
```

README / 落地页截图（真实 WPF 面板、受控夹具数据、zh-CN + en-US）：

```powershell
powershell -ExecutionPolicy Bypass -File Scripts/capture-screenshots.ps1
powershell -ExecutionPolicy Bypass -File Scripts/capture-screenshots.ps1 -Check
```

产出 `QuickLook.Plugin.PluginManager.qlplugin`。

## 项目结构

```
├── Plugin.cs                       # IViewer 入口（Priority 100，只接管数据根目录路径）
├── PluginManagerPanel.xaml(.cs)    # 四页签管理面板（单行工具栏、GridSplitter 分栏、无闪烁刷新）
├── Models/                         # PluginInfo / CatalogEntry 等数据模型
├── Services/                       # 扫描、Wiki 目录、GitHub 温和检测/镜像下载、热更新、SHA-256 备份、配置日志、修复
├── Localization/                   # Loc / LocExtension 双语机制
├── Translations.config             # 中英文文案
├── Scripts/                        # build.ps1 / pack-zip.ps1 / update-version.ps1 / test-cli.ps1 / test-host.ps1 / capture-screenshots.ps1
└── Tests/                          # DataRootResolver 单元测试
```

## 反馈

有问题或建议请直接开 [Issue](https://github.com/yancongya/QuickLook.Plugin.PluginManager/issues)，中文或 English 均可。

## 更新日志

见 [CHANGELOG.md](CHANGELOG.md)

## 版权与许可

- [QuickLook](https://github.com/QL-Win/QuickLook) by QL-Win
- License: [GPL-3.0](LICENSE)