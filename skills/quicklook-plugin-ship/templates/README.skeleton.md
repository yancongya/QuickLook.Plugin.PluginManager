<!-- README 双语模板（简体中文）。与 README.en.skeleton.md 同节数、同顺序、同链接；所有功能只写源码/发布已证明的项。
     演示视频：源文件保留在 docs/assets/showcase.mp4；发布前上传为 GitHub 附件（README 编辑器拖入或 gh attach），
     把 user-attachments URL 单独成行替换下方 {video-asset-uuid}，不要用 [▶ showcase.mp4](docs/assets/showcase.mp4) 普通链接。 -->
# QuickLook.Plugin.{ProductName}

<p align="center">
  <img src="docs/assets/{product}-logo.png" width="96" height="96" alt="{ProductName} logo">
</p>

<p align="center">
  <a href="https://github.com/yancongya/QuickLook.Plugin.{ProductName}/releases"><img src="https://img.shields.io/github/v/release/yancongya/QuickLook.Plugin.{ProductName}?label=release" alt="Release"></a>
  <a href="https://github.com/yancongya/QuickLook.Plugin.{ProductName}/actions/workflows/build.yml"><img src="https://github.com/yancongya/QuickLook.Plugin.{ProductName}/actions/workflows/build.yml/badge.svg?branch=master" alt="Build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/yancongya/QuickLook.Plugin.{ProductName}?label=license" alt="License"></a>
  <img src="https://img.shields.io/badge/QuickLook-4.x-4a6fa5" alt="QuickLook 4.x">
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078d4" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/{路线特性}-{颜色}" alt="{路线特性}">
</p>

<p align="center"><a href="README.md">English</a> | <a href="README.zh-CN.md">简体中文</a></p>

一句话定位（{FormatFullName} / 数据目录）+ 在线介绍页地址：https://yancongya.github.io/QuickLook.Plugin.{ProductName}/

## 相关仓库

| 仓库 | 说明 |
| --- | --- |
| [quicklook-plugin-ship](https://github.com/yancongya/quicklook-plugin-ship) | 插件族开发与发布规范（Agent Skill）：打包、Release 说明、CI、宿主冒烟测试 |
| [QuickLook.Plugin.SvgaViewer](https://github.com/yancongya/QuickLook.Plugin.SvgaViewer) | SVGA 动画预览插件 |
| [QuickLook.Plugin.PagViewer](https://github.com/yancongya/QuickLook.Plugin.PagViewer) | PAG 动画预览插件 |
| [QuickLook.Plugin.AlphaVideoViewer](https://github.com/yancongya/QuickLook.Plugin.AlphaVideoViewer) | Alpha 透明视频预览插件 |
| [QuickLook.Plugin.GalaceanEffectsViewer](https://github.com/yancongya/QuickLook.Plugin.GalaceanEffectsViewer) | Galacean Effects 场景预览插件 |
| [QuickLook.Plugin.MotionViewer](https://github.com/yancongya/QuickLook.Plugin.MotionViewer) | PAG / SVGA / Alpha Video / Galacean Effects 四格式聚合预览插件 |
| [QuickLook.Plugin.PluginManager](https://github.com/yancongya/QuickLook.Plugin.PluginManager) | QuickLook 数据目录插件管理器 |
| [QuickLook](https://github.com/QL-Win/QuickLook) | QuickLook 官方宿主 |

## 功能特性

- **{分组标题}**：{真实能力 1}
- **{分组标题}**：{真实能力 2}
- **{分组标题}**：{真实能力 3}

## 界面预览

以下图片与在线介绍页共用 `docs/assets/` 资源，均为真实面板截图（没有就写示意图并标注）。另有约 {N} 秒的实机演示视频（{演示内容}）：

https://github.com/user-attachments/assets/{video-asset-uuid}

| {页签/场景 1} | {页签/场景 2} |
| --- | --- |
| ![场景 1](docs/assets/real-{shot-1}.png) | ![场景 2](docs/assets/real-{shot-2}.png) |
| **{页签/场景 3}** | **{页签/场景 4}** |
| ![场景 3](docs/assets/real-{shot-3}.png) | ![场景 4](docs/assets/real-{shot-4}.png) |

## 安装

1. 从 [Releases](https://github.com/yancongya/QuickLook.Plugin.{ProductName}/releases) 下载 `QuickLook.Plugin.{ProductName}.qlplugin`
2. 确保 QuickLook 正在运行
3. 选中 `.qlplugin` 文件，按空格键预览
4. 点击安装交给官方安装器 / 点击「安装」
5. 重启 QuickLook

## 使用方法

1. {如何打开预览目标}
2. {关键操作}
3. {打开的界面与可用页签}

| 操作 | 方式 |
| --- | --- |
| {操作 1} | {方式 1} |
| {操作 2} | {方式 2} |

## 注意事项

- **路由边界**：{只接管什么、明确不接管什么}
- **未验证环境**：{如 Store 版、未实测系统}
- **未发布修复**：已合入 `master`（见 CHANGELOG 的 `Unreleased`）、尚未随正式版发布的修复要写明版本范围与临时绕法
- **写操作语义**：{热更新重启/卸载延迟清理/清空日志会截断等；只读与写操作分开说明}
- **{其他真实限制}**

## 系统要求

- Windows 10/11
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.x
- {真实依赖：WebView2 Runtime 或 无 WebView2 依赖}

## 从源码构建

```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File Scripts/build.ps1
```

自动化测试：

```powershell
{单测 / CLI 测试命令}
powershell -ExecutionPolicy Bypass -File Scripts/test-host.ps1
```

产出 `QuickLook.Plugin.{ProductName}.qlplugin`。

## 项目结构

```
├── Plugin.cs                       # IViewer 入口（Priority {N}）
├── {ProductName}Panel.xaml(.cs)    # 面板 / 播放器
├── Services/ 或 Resources/Web/     # 服务或 Web 资源
├── Localization/ 或 Translations.config
├── Scripts/                        # build.ps1 / test-host.ps1 等
└── docs/                           # 落地页与 docs/assets 资源
```

### 共用核心与维护方式

播放器插件需说明本仓库只维护哪种格式的识别/适配业务，公共 WPF/WebView2 壳层与交互由 `MotionViewer.Core/Shared` 维护、本仓库 `MotionCore/` 是带 `manifest.json` 的同步快照且不可手改；聚合版 MotionViewer 复用共享核心与四个格式模块，总工作区构建自动同步核心并使用最新模块，独立版 Priority 与安装包分别发布。（非播放器插件可删除本节。）

## 反馈

有问题或建议请直接开 [Issue](https://github.com/yancongya/QuickLook.Plugin.{ProductName}/issues)，中文或 English 均可。

## 更新日志

见 [CHANGELOG.md](CHANGELOG.md)

## 版权与许可

- [QuickLook](https://github.com/QL-Win/QuickLook) by QL-Win
- License: [GPL-3.0](LICENSE)