# 共用播放器与回归流程

## 架构与仓库边界

- **共享核心**：总工作区的 `MotionViewer.Core/Shared` 是唯一维护源，负责 WPF 外壳、WebView2 生命周期、消息桥接、导出、界面语言、公共按钮与背景交互、性能采样和通用 Web 布局/交互（`motion-layout.js`、`motion-ui.js`、`motion-interactions.js`、`motion-ui.css`、`perf-profiler.js`）。
- **独立格式插件**：`pagviewer`、`SvgaViewer`、`alphavideoviewer`、`galaceaneffectsviewer` 各自维护 `Plugin.cs` 中的 `Format.SupportsPath` / `CanHandle` 与独立版 `Priority`（PAG 0、SVGA 10、Galacean 20、Alpha 100）、面板适配器、`Resources/Web` 格式脚本与引擎运行库。`MotionModule.targets` 声明模块 C# 文件，独立版和聚合版同时引用。
- **共享快照**：四个独立仓的 `MotionCore/` 是 `scripts/sync-motion-core.py` 从 `MotionViewer.Core/Shared` 生成的快照，附 `manifest.json` 哈希校验。禁止手改 `MotionCore/`；先改共享核心，再同步并验证独立版与聚合版。
- **聚合预览插件 MotionViewer**：`Plugin.cs` 只负责 Priority 101、四格式路由和逐项接管菜单/`MotionViewer.formats`，复用共享核心和四个格式模块，不重复格式判定或播放实现。总工作区构建时，`scripts/build-motion.ps1` 先执行 `sync-motion-core.py --apply` 同步快照，再直接读取四个格式模块最新源码构建 MotionViewer；共享核心修复或格式模块业务更新会在总预览插件下一次构建时自动进入聚合版。`-All` 同时构建四个独立插件和聚合版，每个安装包仍由各自 `Scripts/build.ps1` 生成。
- **发布边界**：公开聚合版仓库 `QuickLook.Plugin.MotionViewer` 内的 `MotionViewer.Core/Shared` 与四个格式目录是从总工作区同步的发布快照，独立插件仍各自保留 Priority、安装包和 Release；公开发布走各仓自己的版本与 CI 流程，不把本地构建当成远端自动更新。
- **README 说明要求**：五个播放器仓的中英文 README 都要说明上述业务边界、`MotionCore` 快照不可手改、聚合版复用与下一次构建自动更新、独立版 Priority/发布边界，并在项目结构后给出对等的“共用核心与维护方式 / Shared core and maintenance”段落。

## 共用层内容

总工作区的 MotionViewer.Core/Shared 维护 WPF、WebView2 生命周期、消息、导出、语言、基础按钮、背景交互和性能采样。具体格式的文件识别、播放引擎、参数、资源访问和特有界面留在四个独立仓。新增 C# 文件写入对应 MotionModule.targets，独立版和合并版同时引用。新增外部依赖还需核对两个 csproj。MOTION_BUNDLE 条件下禁用独立版入口。

## 播放器接入

四个 Resources/Web 播放页先声明 topBar、controls、volumeLayer、perfOverlay 等容器，再依次同步加载 motion-layout.js、motion-ui.js、motion-interactions.js，最后执行格式脚本。禁止异步加载导致控件尚未挂载。data-features 选择标记、原生拖动条、双图标、初始静音、紧凑头部等能力，data-metrics 指定性能行。专属按钮放入相应容器。各适配器负责翻译、播放引擎和数据更新。

通过 bindTimeline 提交帧或时间，通过 bindAudio 读写引擎音量。固定画布使用 bindViewport，动态重建的 Galacean 画布使用自己的生命周期。结构面板用 bindStructure，性能面板用 bindPerfPanel。bindShortcuts 在输入框和接管菜单中让出按键。公共控件改动后运行 scripts/audit_alignment.py --workspace 工作区路径，检查 motionCore 各项的 sharedPlayerOrder、sharedBindings 和 staleFiles。旧 UI 对齐脚本不得重新注入已抽离的 HTML 或监听器。

## 本地开发

在 meta 根目录使用 Windows PowerShell 5.1。脚本保存 UTF-8 BOM。各插件在预期分支构建，避免 tag 和版本变化。

```powershell
python scripts/sync-motion-core.py
powershell -ExecutionPolicy Bypass -File scripts/build-motion.ps1 -Test
powershell -ExecutionPolicy Bypass -File scripts/test-motion-offline.ps1
```

第一条只检查，快照过期时在确认源改动后执行同步脚本加 --apply。构建也会自动同步，有手改冲突时停止。开发期间加 -Watch 可监听源文件并重建 MotionViewer。每个安装包仍由自己的 Scripts/build.ps1 生成。单独克隆时在插件根运行 Scripts/build.ps1 -SkipVersion，快照及其 manifest.json 必须一起纳入版本控制。

## 分层验证

共存性能检查用 powershell -STA -ExecutionPolicy Bypass -File scripts/measure-motion.ps1 -BothFirst -Output scratch/routing.csv。该脚本只测 CanHandle 链路。首次耗时与预热后的中位数分开记录，改变首测顺序需重新启动测试进程。合并版优先级 101，先按扩展名选模块，再查缓存开关。菜单内修改即时更新，外部修改最多缓存五秒。匹配失败时宿主继续遍历，普通 JSON、ZIP 的确定未命中结果允许独立版复用一次。同线程、路径、长度和 UTC 修改时间一致且间隔小于一秒才有效。检测规则改变时更新 GalaceanSceneDetector.MissSlot 的版本。损坏 ZIP、读取异常及命中结果不得复用。Alpha 只跨程序集复用同线程、同文件、短时间内明确判定的 NotAlpha，改变像素规则要更新 FrameProbe.NegativeSlot 版本。不可缓存 Unknown。

- -Test 构建五包，再调用 scripts/test-motion.ps1。已有安装包可单独执行后者。完整测试先用 scripts/test-motion-packages.py 比对五个实际压缩包中的共享脚本、样式、各格式页面和唯一插件 DLL 名称。源码更新后需先重建五包。各仓 capture-screenshots.ps1 用真实面板并提供 -BundleBin，截图输出到 scratch，-Check 单独检查 README 的已有素材。不要在测试里代替插件发送 ready 或 loadFile。
- MotionViewer/Scripts/test-menu.ps1 由测试入口启动独立 STA 进程，使用临时设置。合并版检查唯一入口和四种接管开关，-Standalone 从四个 bin/Release 加载独立入口，检查没有接管菜单。两组都检查 Alpha 暂停后打开面板的时长、背景长按和右键、面板拖动和缩放、时间轴、音量、输入框快捷键隔离及适用的画布缩放。完整 test-motion.ps1 还执行 test-motion-detection.ps1，覆盖普通 JSON/ZIP 复用和文件更新。-BundleOnly 跳过独立版和跨程序集检测。隔离构建测试复制源码至临时目录，使用空包源和已有 NuGet 缓存。
- 获得重启授权后在 meta 根执行 powershell -STA -ExecutionPolicy Bypass -File scripts/test-motion-host.ps1 -RestartForTest。要求有一个运行中的 QuickLook。脚本使用隔离便携副本，依次测共存、仅合并、仅独立，核对窗口标题、实际入口、加载事件、普通文件扫描次数和关闭接管后的回退。最后核对 Restored 及原进程路径。QL_MOTION_TRACE_DIR 只用于诊断。宿主窗口出现和加载耗时分别记录，不能当作首帧或 CanHandle 耗时。排查回退延迟时单独加 -FallbackOnly，只运行共存切换并重复检查 SVGA 回退。results.csv 中 matchMs 是命中模块内部的 CanHandle 耗时，未含扩展名和开关筛选，hitToViewMs 是命中后到进入 View 标记的间隔。
- 真实宿主验收使用已装待测包的 QuickLook，执行 MotionViewer/Scripts/test-host.ps1 -ScreenshotDir 指定目录。需确认窗口标题及画面。共存时关闭一项再开同一文件，确认独立版接手。宿主测试会切换预览窗口，重启正在使用的实例前先取得授权，隔离便携副本退出后恢复原进程。
- Alpha 的 Scripts/test-cli.ps1 可独立运行，-VerifyFeatures 涉及导出与剪贴板。发布时分别记录源码、构建、面板、宿主及安装器结果。监听构建只在本地生效，不能推断远端 CI 状态。

