# PluginManager 落地页设计
## 来源与范围
从 AlphaVideoViewer 已适配的 PAG/SVGA 家族模板复制；保持原生 HTML/CSS/JS、导航、交错章节、文档页签和下载区。按用户授权自主改造，先本地预览，不发布管理页。
## 产品定位
面向 Windows QuickLook 用户，把散落的插件目录、Wiki、配置与日志集中在一个原生 WPF 管理面板。主动作：下载管理插件。
## 文案与证据
README、AGENTS.md、Plugin.cs、PluginManagerPanel.xaml.cs。
- 选中 QuickLook 数据文件夹或内部文件按 Space 打开；拒绝接管 .qlplugin。
- 已安装：区分用户/内置；保护内置插件及管理器自身；卸载标记等待重启。
- 可安装：Wiki 现行/历史目录及缓存；GitHub 下载、包校验、官方安装器交接。
- 配置日志：只读查看。
- 修复：显式确认后重启/清理/解锁。
不声称一键静默安装、不声称实时卸载、不依赖 WebView2。
## 视觉
沿用家族框架，按用户最新要求统一为浅白/浅灰主题与石墨色文字。独立四模块托盘 Logo；配套文件包装、文件夹图形和四个管理场景。图形为本地可编辑 SVG；不冒充 AI 生图。
## 交互
Hero：选中数据文件夹 → Space 弹出四页签管理器。功能：搜索目录、隐藏已安装、官方安装三步交接、待重启卸载、只读日志切换、修复确认与取消。
所有示例数据明确标示，浏览器演示不会读写用户电脑或安装插件。
## 响应式
桌面保留交错图文；平板堆叠章节；手机使用可切换的四页签，防溢出。支持键盘、焦点、Escape 和 reduced-motion。
## 验收
390 / 768 / 1440，中英切换，Space 开关，四页签、搜索、筛选、确认取消、日志，资源无缺失和控制台无错误。

## 2026-11-01 亮色重设计（finesse-ui）
- 沿用已复制的 HTML / 原生 JS 框架与 Space 演示，替换相互覆盖的暗色 CSS，集中颜色令牌。
- 章节：Hero、缘起、四项功能、安装交接演示、使用指南、QuickLook 介绍、安装步骤、开发说明、FAQ、同系列、下载、页脚。
- 与 PAG/SVGA 对照补回 demo 与 quicklook；保留完整安装、使用、下载内容，补充开发和 FAQ。
- 交互四段：Space 展开（状态切换）；功能面板操作（即时反馈）；交接文件位移与校验标识（流程）；FAQ 展开（信息按需展示）。均不自动循环。
- 资源：沿用四模块 Logo 几何，重绘亮色 SVG；下载包装保留文件比例和折角。无需摄影，无新增外部图片请求，无 AI 生图声明。
- 方向已由用户明确为亮色、保留家族模板并补全结构，按该授权执行，未另行增加审批轮次。
- 此次为本地设计迭代，不推送或部署 PluginManager。


## Mockup motion refinement — 2026-11-01

- Preserve the light visual system, copied family page structure and native module architecture.
- Hero: Space expands the folder into the manager using its actual bounds; closing returns to the folder. Rapid toggles use a revision guard.
- Installed: show confirmation and the pending deletion lifecycle, never immediate removal. The actual marker is {GUID}.to_be_deleted.
- Catalog: keyed filtering, temporary-package step, archive/metadata checks, explicit handoff to the official installer.
- Logs: numbered file preview, read-only framing and staggered line reveal.
- Repair: explicit operation scope and a simulated result receipt.
- Handoff: move the package across four named stations. All displayed operations use sample data.
- Feature and handoff demos play once when visible; controls support pause and replay. Direct interaction stops automation. Offscreen scenes and hidden tabs suspend their timers. Reduced-motion uses manual frame stepping.
- Implementation: manager.js, mockup-motion.js, manager.css.
- Local verification: Chrome interaction suite, motion-specific suite, responsive widths and axe WCAG checks. No deployment performed in this refinement.
