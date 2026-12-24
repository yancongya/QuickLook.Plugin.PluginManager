# Changelog

## [1.4.0] - 2026-12-24

### Added
- Structured configuration viewer: XML `Settings` rendered as field cards, JSON formatting, directory drill-down, field descriptions, encoding/type labels, and clear empty/invalid config states.
- Log viewer filters by line level and exception lines; config booleans can all be toggled directly and saved, and known enum values cycle on click with validation.
- Each directory entry in the right-hand navigation pane now includes a purpose description.
- `Scripts/capture-screenshots.ps1` generates eight localized real-panel screenshots (1000×700 logical viewport at 2×) with an 18-check `-Check` validation; READMEs display them in Markdown tables and the landing page switches images with language.
- Regression coverage expanded to 23 resolver/config/log/directory tests.

### Changed
- README showcase video now embeds through a GitHub attachment URL.
- Synced `quicklook-plugin-ship` v2.5.0 real-panel screenshot workflow and replicas.
- English and Chinese copy for configuration field descriptions, type badges, encoding labels, and empty states are now aligned.

### Fixed
- Split status-bar translation keys (`StatusBar_Ready` / `StatusBar_Error`) from plugin status keys (`Status_Ready` / `Status_Error`) to remove duplicate-key conflicts and fill missing English strings.
- Corrections to config-page button corner radii, label heights, and right-pane directory descriptions.

## [1.3.0] - 2026-12-17

### Fixed
- Data root resolution failed when QuickLook's data directory was reached through a junction, symlink, `subst` drive, or 8.3 short path (e.g. Microsoft Store packaging): `CanHandle` rejected the path, so the manager panel never opened. Path matching now resolves the real path and compares again.
- Data root resolution now falls back to deriving the root from the plugin's own assembly location (`{root}\QuickLook.Plugin\{Namespace}`) when reflecting `App.UserPluginPath` / `SettingHelper.LocalDataPath` fails, instead of jumping straight to `%APPDATA%\pooi.moe\QuickLook`.

### Added
- `Tests/QuickLook.Plugin.PluginManager.Tests` — automated resolver tests (16 cases: tier order, layout rejection, boundaries, junction / subst / 8.3 short-name resolution, cache lifecycle). Wired into CI as a `test` job in `.github/workflows/build.yml`; tag releases now depend on it.
- `Scripts/test-host.ps1` — named-pipe smoke-test script driving a real QuickLook host, plus `Scripts/release-notes-scope.js` / `Scripts/assemble-release-notes.js` release-notes coverage gate and assembler.
- Resolution result is logged to `PluginManager\manager.log`, and the panel's diagnostics summary includes `DataRoot source` / `DataRoot canonical`.

### Changed
- README split into bilingual `README.md` (English) and `README.zh-CN.md` (Simplified Chinese), with four real WPF panel screenshots, a 56-second demo video (`docs/assets/showcase.mp4`), and a centered logo/badge header; the landing page now uses the real panel screenshots.

## [1.2.0] - 2026-11-30

### Added
- Batch hot-update: "Update all" downloads and verifies every updatable plugin first, then replaces all of them in one pass and restarts QuickLook only once. Each plugin is backed up and rolled back independently on failure; errors are written to `%TEMP%\QuickLook.PluginManager\hot-update-report-*.txt`.
- Batch handoff dialog lists every queued package with its version and SHA-256 prefix, with matching Chinese/English strings.

### Changed
- Accent buttons now use a dedicated hover brush, so they brighten on hover instead of turning dark grey.
- Update checks compare against the effective installed version for a namespace (the user override wins), so an up-to-date plugin is not reported twice.

### Fixed
- "Update all" previously prepared only the first plugin, leaving the rest for another restart cycle.
- A built-in plugin sharing its namespace with an already updated user plugin kept showing "Update available"; update badges for every row of that namespace are now cleared as soon as the update is queued.

## [1.1.0] - 2026-11-26

### Added
- One-click hot-update & auto-restart (`HotUpdateService`): extracts validated `.qlplugin`, computes SHA-256, waits for `QuickLook.exe` exit, replaces plugin directory atomically, unblocks files, and relaunches QuickLook (supports self-updates and `.qlplugin` drag-and-drop)
- Verified backup export & selective conflict-aware restore (`BackupService` + `BackupImportOverlay`): exports user plugins and `QuickLook*.config` to `.zip` with per-file `backup-manifest.json` SHA-256 verification and package SHA-256 copy; rejects tampered/corrupted archives, compares against local files (`New` / `Conflict (overwrite)` / `Identical`), allows selective checkboxing, and supports `.zip` drag-and-drop
- Sub-tab switching (`SubTabRadio`) in both Installed (`All` / `User plugins` / `Built-in`) and Available (`Active` / `Legacy`) tabs instead of long grouped lists
- Installed tab single-row toolbar with search bar (120ms debounce), updates-only filter (auto-checks on first toggle + clear empty state), Check All Updates, Update All button, and folder size pills
- DataRoot usage bar (`DataUsagePanel`) in the header showing total DataRoot size and plugin vs. config/cache breakdown
- `Config & Logs` tab resizable split pane (`GridSplitter`), quick-open cards for useful directories (`QuickLook.Plugin`, `QuickLook`, `PluginManager`), `manager.log` viewer, error/exception line filter, and one-click diagnostics summary copy
- `Repair` tab built-in network diagnostics (DNS, TCP 443, HTTPS checks)
- Keyboard shortcuts (`F5`, `Ctrl+F`, `Ctrl+1..4`, `Esc`) and CLI E2E test script (`Scripts/test-cli.ps1`)

### Changed
- Panel header title simplified to `QuickLook` (host version alongside), keeping plugin name & version in the preview window title bar
- Gentle sequential update checks (200ms pacing) preferring lightweight `github.com/{slug}/releases/latest` redirects to avoid consuming `api.github.com` 60/hr quota, backed by 15-minute disk cache (`release-cache.json`) and `ghfast.top` / `gh-proxy.com` mirror download fallback
- Asynchronous startup scanning (`LoadInstalledAsync`) and removed `Tabs.IsEnabled = !busy` toggling to eliminate white-panel flashing during refresh/check
- Native monochrome gray/white accent styling (`#E0E0E0` / `#2B2B2B`) for inputs, checkboxes, scrollbars, and unified spinning loading indicator (`BusySpinner`)
- Full bilingual `Translations.config` coverage for all new controls, conflict badges, and backup/hot-update statuses

## [1.0.0] - 2026-10-29

### Added
- Installed plugin list with user/built-in/loose DLL classification
- Safe uninstall via `*.to_be_deleted` rename, completed by QuickLook on restart
- QuickLook Wiki catalog with active/legacy groups and local cache
- Latest GitHub release resolution, `.qlplugin` selection, download and validation
- Official installer handoff instructions
- Read-only config and exception log viewer
- Repair actions: open plugin folder, restart QuickLook, clean leftovers, unblock files
- Chinese/English UI strings
- GitHub Actions build/release workflow
- Frontend redesign (Services/Models untouched): two-line width-proof installed rows grouped by 用户插件 / 内置插件; config & logs page as adaptive file cards with purpose hints and per-card preview/copy/reveal/clear; repair page as one card with divided rows; fixed per-tab toolbar rows with a single top-right refresh; catalog search by name/description with empty groups hidden; pure 2px-lift row hover; header shows the host QuickLook version while the plugin version moved to the window title bar

### Fixed
- Plugin version display read the Metadata.config schema version (`1`) instead of the assembly file version; assemblies without a file version (0.0.0.0) fall back to InformationalVersion or show 未知版本
- Group headers and list rows had no explicit foregrounds and rendered black on the dark theme; hover scale animation removed (it shifted row action buttons horizontally)
- Network-diagnosis report deduplicated and shown in a single-button monospace dialog
