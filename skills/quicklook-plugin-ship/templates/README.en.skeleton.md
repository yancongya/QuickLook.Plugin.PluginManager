<!-- Bilingual README template (English). Mirror README.skeleton.md section-for-section: same count, order and links. Only claim features proven by source/releases.
     Demo video: keep docs/assets/showcase.mp4 in the repo; before publishing, upload it as a GitHub attachment (drag into the README editor or use gh attach), then replace {video-asset-uuid} below with the user-attachments URL on its own line. Do not use a plain [▶ showcase.mp4](docs/assets/showcase.mp4) link. -->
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
  <img src="https://img.shields.io/badge/{route-feature}-{color}" alt="{route-feature}">
</p>

<p align="center"><a href="README.md">English</a> | <a href="README.zh-CN.md">简体中文</a></p>

One-line positioning ({FormatFullName} / data folder) + landing page URL: https://yancongya.github.io/QuickLook.Plugin.{ProductName}/

## Related repositories

| Repository | Description |
| --- | --- |
| [quicklook-plugin-ship](https://github.com/yancongya/quicklook-plugin-ship) | Development and release guidelines (Agent Skill) for the plugin family |
| [QuickLook.Plugin.SvgaViewer](https://github.com/yancongya/QuickLook.Plugin.SvgaViewer) | SVGA animation preview plugin |
| [QuickLook.Plugin.PagViewer](https://github.com/yancongya/QuickLook.Plugin.PagViewer) | PAG animation preview plugin |
| [QuickLook.Plugin.AlphaVideoViewer](https://github.com/yancongya/QuickLook.Plugin.AlphaVideoViewer) | Alpha-channel transparent video preview plugin |
| [QuickLook.Plugin.GalaceanEffectsViewer](https://github.com/yancongya/QuickLook.Plugin.GalaceanEffectsViewer) | Galacean Effects scene preview plugin |
| [QuickLook.Plugin.MotionViewer](https://github.com/yancongya/QuickLook.Plugin.MotionViewer) | Aggregate preview plugin for PAG, SVGA, Alpha Video and Galacean Effects |
| [QuickLook.Plugin.PluginManager](https://github.com/yancongya/QuickLook.Plugin.PluginManager) | Plugin manager for QuickLook's data folder |
| [QuickLook](https://github.com/QL-Win/QuickLook) | QuickLook host application |

## Features

- **{Group title}**: {real capability 1}
- **{Group title}**: {real capability 2}
- **{Group title}**: {real capability 3}

## Screenshots

These images share the `docs/assets/` files used by the landing page and are real screenshots of the panel (mark mockups as mockups if no real screenshots exist). There is also an {N}-second demo video ({what it shows}):

https://github.com/user-attachments/assets/{video-asset-uuid}

| {Tab/scene 1} | {Tab/scene 2} |
| --- | --- |
| ![Scene 1](docs/assets/real-{shot-1}.png) | ![Scene 2](docs/assets/real-{shot-2}.png) |
| **{Tab/scene 3}** | **{Tab/scene 4}** |
| ![Scene 3](docs/assets/real-{shot-3}.png) | ![Scene 4](docs/assets/real-{shot-4}.png) |

## Installation

1. Download `QuickLook.Plugin.{ProductName}.qlplugin` from [Releases](https://github.com/yancongya/QuickLook.Plugin.{ProductName}/releases)
2. Make sure QuickLook is running
3. Select the `.qlplugin` file and press Space to preview it
4. Click install to hand it to the official installer / click "Install"
5. Restart QuickLook

## Usage

1. {How to open the preview target}
2. {Key action}
3. {UI that opens and its tabs}

| Action | How |
| --- | --- |
| {Action 1} | {How 1} |
| {Action 2} | {How 2} |

## Notes and caveats

- **Routing boundaries**: {what it handles and what it explicitly does not}
- **Unverified environments**: {e.g. Store build, untested systems}
- **Unreleased fixes**: describe fixes merged to `master` (CHANGELOG `Unreleased`) that are not in a tagged release, with the affected version range and a temporary workaround
- **Write semantics**: {restart on hot-update / deferred cleanup on uninstall / log clear truncates the file; separate read-only from write actions}
- **{Other real limitations}**

## Requirements

- Windows 10/11
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.x
- {Real dependencies: WebView2 Runtime or no WebView2 dependency}

## Build from source

```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File Scripts/build.ps1
```

Automated tests:

```powershell
{unit test / CLI test command}
powershell -ExecutionPolicy Bypass -File Scripts/test-host.ps1
```

The package is `QuickLook.Plugin.{ProductName}.qlplugin`.

## Project structure

```
├── Plugin.cs                       # IViewer entry (Priority {N})
├── {ProductName}Panel.xaml(.cs)    # Panel / player
├── Services/ or Resources/Web/     # Services or web assets
├── Localization/ or Translations.config
├── Scripts/                        # build.ps1 / test-host.ps1 etc.
└── docs/                           # Landing page and docs/assets
```

### Shared core and maintenance

Player plugins must explain which format's detection/adapter business this repository owns, that the shared WPF/WebView2 shell and interactions live in `MotionViewer.Core/Shared`, and that this repository's `MotionCore/` is a synced snapshot verified by `manifest.json` and must not be edited by hand; MotionViewer reuses the shared core and four format modules, the aggregate workspace build syncs the core and uses the latest format modules automatically, while standalone Priority and packages are released separately. (Delete this section for non-player plugins.)

## Feedback

Please open an [issue](https://github.com/yancongya/QuickLook.Plugin.{ProductName}/issues) — Chinese or English is welcome.

## Changelog

See [CHANGELOG.md](CHANGELOG.md)

## Credits & License

- [QuickLook](https://github.com/QL-Win/QuickLook) by QL-Win
- License: [GPL-3.0](LICENSE)