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

A native WPF plugin for [QuickLook](https://github.com/QL-Win/QuickLook) that opens a plugin management panel when you preview QuickLook's own data folder — browse, update, back up, and repair plugins without leaving the preview window.

Landing page: https://yancongya.github.io/QuickLook.Plugin.PluginManager/

## Related repositories

| Repository | Description |
| --- | --- |
| [quicklook-workspace](https://github.com/yancongya/quicklook-workspace) | Workspace (meta) repository for the QuickLook plugin family: shared scripts and manifest |
| [quicklook-plugin-ship](https://github.com/yancongya/quicklook-plugin-ship) | Development and release guidelines (Agent Skill) for the plugin family |
| [QuickLook.Plugin.SvgaViewer](https://github.com/yancongya/QuickLook.Plugin.SvgaViewer) | SVGA animation preview plugin |
| [QuickLook.Plugin.PagViewer](https://github.com/yancongya/QuickLook.Plugin.PagViewer) | PAG animation preview plugin |
| [QuickLook.Plugin.AlphaVideoViewer](https://github.com/yancongya/QuickLook.Plugin.AlphaVideoViewer) | Alpha-channel transparent video preview plugin |
| [QuickLook](https://github.com/QL-Win/QuickLook) | QuickLook host application |

## Features

- **Installed plugin management**: segmented groups (`All` / `User plugins` / `Built-in`), live search, `Updates only` filter, one-click hot-update (backs up the old folder and swaps it in after QuickLook restarts), `Update all`, and safe uninstall
- **Catalog & update checks**: browse the QuickLook Wiki catalog (`Active` / `Legacy` switch + 15-minute local cache); gentle sequential update checks that prefer lightweight GitHub `/releases/latest` redirects to avoid exhausting the API quota, with `ghfast.top` / `gh-proxy.com` mirror fallback and `.qlplugin` drag-and-drop install
- **Config & logs**: resizable split pane with a draggable `GridSplitter`; quick-open cards for useful folders (`QuickLook.Plugin`, `QuickLook`, `PluginManager`), viewers for `QuickLook.config`, `QuickLook.Exception.log`, and `manager.log`, plus an `Only errors` filter
- **Backup, export & repair**: export configs and user plugins to a `.zip` with a `SHA-256` manifest; imports are verified per file and compared as `New` / `Conflict (overwrite)` / `Identical` with selective checkboxes; built-in network diagnostics (DNS / TCP 443 / HTTPS), copyable diagnostics, leftover cleanup, and unblock files
- **Data usage & shortcuts**: header usage bar showing the data root size with a plugin vs. config/cache breakdown, plus `F5`, `Ctrl+F`, `Ctrl+1..4`, and `Esc`

## Screenshots

These images share the `docs/assets/` files used by the landing page and are real screenshots of the WPF panel. There is also a 56-second demo video: [▶ showcase.mp4](docs/assets/showcase.mp4) (pressing Space to open the panel, switching tabs, and checking updates).

| Installed | Available |
| --- | --- |
| ![Installed plugins](docs/assets/real-tab-installed.png) | ![Available plugins](docs/assets/real-tab-catalog.png) |
| **Config & Logs** | **Repair** |
| ![Config & Logs](docs/assets/real-tab-logs.png) | ![Repair](docs/assets/real-tab-repair.png) |

## Installation

1. Download `QuickLook.Plugin.PluginManager.qlplugin` from [Releases](https://github.com/yancongya/QuickLook.Plugin.PluginManager/releases)
2. Make sure QuickLook is running
3. Select the downloaded `.qlplugin` file and press Space to preview it
4. Click "Click here to install this plugin" to hand it to the official installer
5. Restart QuickLook

## Usage

1. Open the QuickLook data folder: right-click the QuickLook tray icon → **Open Data Folder**, or type `%APPDATA%\pooi.moe\QuickLook` in the File Explorer address bar
2. Select the folder itself (or any file inside it) and press Space
3. The plugin manager panel opens; switch to the tab you need

The **Open data folder** button at the top-right of the panel opens the `QuickLook.Plugin` folder in Explorer. Drop a `.qlplugin` or a backup `.zip` directly onto the window to verify, back up, replace, and restart QuickLook automatically.

| Action | How |
| --- | --- |
| Refresh | Top-right refresh button or `F5` (acts on the active tab) |
| Switch tabs | `Ctrl+1` ~ `Ctrl+4` (`Installed` / `Available` / `Config & Logs` / `Repair`) |
| Search & filter | `Ctrl+F` focuses the active tab's search box (120ms debounce); `Esc` closes overlays or clears search |
| Drag & drop | Drop a `.qlplugin` or backup `.zip` onto the panel to install or restore |
| Resize split pane | Drag the `GridSplitter` between the list and preview on the `Config & Logs` tab |
| Theme switch | Top-right theme button (follows QuickLook) |

## Notes and caveats

- **Only paths inside the data folder are handled**: this plugin only accepts paths under QuickLook's data root and does not preview `.qlplugin` files — those are handled by the official PluginInstaller.
- **Microsoft Store build is not verified yet**: the default data folder for the standalone installer is `%APPDATA%\pooi.moe\QuickLook`; the Store (MSIX) build may use a different location and has not been tested. If the panel does not open, use the installer build or report an issue with diagnostics.
- **Junction / symlink / `subst` / 8.3 short path**: the path-resolution fix is merged into `master` (see `Unreleased` in CHANGELOG) and is not part of a tagged release yet. v1.2.0 and earlier may fail to open the panel via such paths; use the real path for now or wait for the next release.
- **Hot-update and install handoff**: the plugin only downloads and validates `.qlplugin` packages; replacement is done by its hot-update flow or the official installer. Hot-update exits and restarts QuickLook, so save your work first. Uninstall renames files to `*.to_be_deleted` and lets QuickLook clean them on next start; the manager never uninstalls itself and never touches the built-in plugin folder.
- **Config and log previews are read-only**: the separate "Clear" action for the exception log truncates `QuickLook.Exception.log` after confirmation — copy any evidence you need first.
- **Network and update checks**: checks run sequentially with 200ms pacing, prefer lightweight redirects, and cache results for 15 minutes; GitHub rate limits may still apply. Use the built-in network diagnostics and mirror fallback if a download fails.

## Requirements

- Windows 10/11
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.x
- No WebView2 dependency (native WPF panel)

## Build from source

```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File Scripts/build.ps1
```

Automated tests (resolver unit tests + real QuickLook host smoke test):

```powershell
dotnet run -c Release --project Tests/QuickLook.Plugin.PluginManager.Tests/QuickLook.Plugin.PluginManager.Tests.csproj
powershell -ExecutionPolicy Bypass -File Scripts/test-host.ps1
```

The package is `QuickLook.Plugin.PluginManager.qlplugin`.

## Project structure

```
├── Plugin.cs                       # IViewer entry (Priority 100, data-root paths only)
├── PluginManagerPanel.xaml(.cs)    # Four-tab management panel (single-row toolbars, GridSplitter, flicker-free refresh)
├── Models/                         # PluginInfo / CatalogEntry models
├── Services/                       # Scan, Wiki catalog, gentle GitHub checks/mirrors, hot-update, SHA-256 backup, config/log, repair
├── Localization/                   # Loc / LocExtension bilingual mechanism
├── Translations.config             # Chinese/English strings
├── Scripts/                        # build.ps1 / pack-zip.ps1 / update-version.ps1 / test-cli.ps1 / test-host.ps1
└── Tests/                          # DataRootResolver unit tests
```

## Feedback

Please open an [issue](https://github.com/yancongya/QuickLook.Plugin.PluginManager/issues) — Chinese or English is welcome.

## Changelog

See [CHANGELOG.md](CHANGELOG.md)

## Credits & License

- [QuickLook](https://github.com/QL-Win/QuickLook) by QL-Win
- License: [GPL-3.0](LICENSE)