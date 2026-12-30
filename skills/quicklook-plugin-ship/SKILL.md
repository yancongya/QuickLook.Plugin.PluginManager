---
name: quicklook-plugin-ship
description: 开发、维护、核对与交付 QuickLook 插件；覆盖 PAG、SVGA、AlphaVideo、Galacean Effects 播放器、MotionViewer 聚合预览插件、MotionCore 共享核心与原生 WPF 插件管理器的主程序、落地页、文档、README 双语模板与截图/GitHub 附件内嵌演示视频资源、打包流水线、仓库 About 区元数据与通知订阅、Release 双语文案与 CI 门禁、Windows 宿主自动冒烟测试、真实 WPF 面板自动截图与 README 资源校验、Skills 同步对齐。触发于复制插件模板、制作同系列落地页、重写或排版 README、说明共享核心与聚合版维护关系、打包 qlplugin、检查版本与发布差异、补齐仓库简介官网与 topics、写或核对 Release 说明、同步插件开发规范、自动验证真实 QuickLook 宿主预览。不把网页演示验收当成 Windows 宿主验收。
version: 2.6.0
---

# QuickLook 插件全链路对齐

覆盖四条独立实现路线；其中 PAG、SVGA、Alpha Video、Galacean Effects 是 MotionCore 共享核心下的四个格式模块，并可由聚合预览插件 MotionViewer 统一引用，PluginManager 保持独立。不强制统一渲染技术、品牌色、面板或功能。先核对证据，再改所需层；保留既有未提交文件。

## 1. 从事实开始

1. 明确本次范围：插件代码、网页、文档、CI、Skill 源/副本/工具链接，分别标记可修改与只读对象。
2. 记录 Git 分支、HEAD、远端、dirty 状态和 sparse-checkout。磁盘缺文件先用 git ls-tree / git show 判断是否仅未展开；不因此全量拉取 Examples、Samples、官方主程序或大素材。
3. 读 Plugin.cs、csproj、README、CHANGELOG、打包脚本、工作流、页面实际引用入口，以及本次涉及的最小服务代码。
4. 建立“主插件 → README → 落地页宣称/演示 → Release → Pages”的证据矩阵。HEAD、公开 Release 与在线页面是三个不同版本。
5. 用 scripts/audit_alignment.py 生成可复查报告；静态检查只作为线索。远端结论另查 GitHub API，记录 SHA、run ID、资产清单、Pages 配置及检查时间。

## 2. 选择正确路线

| 插件 | 实现 / 输入 | 核对重点 |
|---|---|---|
| PagViewer | WebView2 + libpag WASM；.pag；当前 Priority 0 | PAG 文件头、SDK 资源、逐帧/缩放/音量/PNG、透明信息性能一体面板、独立结构抽屉；`MotionCore/` 为共享核心快照 |
| SvgaViewer | WebView2 + SVGAPlayer；.svga 1.x/2.x；当前 Priority 10 | 1.x ZIP 与 2.x zlib，JSZip/JSZipUtils；不可把历史错名资产当正确包；`MotionCore/` 为共享核心快照 |
| AlphaVideoViewer | WebView2 + 自写 WebGL；.mp4/.mov/.m4v；当前 Priority 100 | vapc 优先，像素检测兜底；不承诺全部 YYEVA 动态替换能力；`MotionCore/` 为共享核心快照 |
| GalaceanEffectsViewer | WebView2 + `@galacean/effects`；.json/.zip；当前 Priority 20 | 顶层 `playerVersion`/`compositions` 与 ZIP 内场景检测；普通 JSON/ZIP 交回宿主；`MotionCore/` 为共享核心快照 |
| MotionViewer | WebView2 聚合四格式；当前 Priority 101；格式接管菜单 | 复用 MotionCore 与四个格式模块，不重复格式判定；总工作区构建自动同步核心并使用最新模块；独立版不显示接管菜单 |
| PluginManager | 原生 WPF，无 WebView2；QuickLook 数据根目录；当前 Priority 100 | 明确排除 .qlplugin；官方安装器交接；受保护插件；延迟删除 |

这些值是已核对的当前实现，不是未来所有插件的默认值。路由/限制与证据锚点见 references/product-contracts.md。仅 WebView2 路线需要 references/webview2-patterns.md；Manager 不需要浏览器播放器、音量、PNG 导出或自动隐藏播放栏。

## 3. 主插件和文档对齐

- 依实际 CanHandle 路由说明输入；Manager 接受数据目录路径，不能要求所有插件拒绝目录或读取魔数。
- 视频可采用安全的文件映射/流式加载；不把整文件 base64 注入定为所有插件要求。
- 区分“配置/日志预览只读”和“显式清空异常日志”：Manager 的清空动作会写文件，需单独确认，不得声称所有日志操作均不修改文件。
- Alpha 的不确定检测可能沿用几何初筛；不能承诺任何普通视频都绝不接管。相关项目链接不等于完整格式兼容承诺。
- README 中英对等，包含安装与重启、真实依赖、操作、构建入口、可用落地页或标明本地待发布。CHANGELOG 已编号版本必须与 tag/Release 对照，未发布内容不可冒充已发版。
- 页面是示意图时明确标注；不得伪造设备状态、下载进度实测或把演示动作描述成本地文件操作。
- 顶部栏枚举型按钮（背景切换、预览/拼接模式、倍速等）交互统一：短按循环切换常用状态，长按约 450ms（及右键）才展开完整菜单或色板；长按松手不得触发额外轮询，菜单打开时再次点击只关闭不切换；键盘快捷键保持循环语义，相关 `BTN_*` 翻译、README 与 CHANGELOG 同步更新。

### 3.1 README 双语模板（基准：PluginManager，2026-12 起）

- **拆分为两份对等文档**：`README.md`（English，GitHub 默认）+ `README.zh-CN.md`（简体中文）。两份章节数、顺序、表格与链接一一对应，语义对等不增减条目。骨架见 `templates/README.en.skeleton.md` / `templates/README.skeleton.md`。
- **顶部居中三件套**：用 `<p align="center">` 依次居中放 ① Logo（`<img src="docs/assets/<product>-logo.*" width="96" height="96">`，SVG 源文件也应有固有 `width`/`height`，不要只写 `viewBox`）② 一行 shields.io 勋章（release、CI build、license 三个带链接的真实状态徽章 + QuickLook 4.x、platform、产品路线特性如 `WPF native · no WebView2`；链接指向真实 Releases / Actions / LICENSE，新增前先确认 URL 返回图片）③ 语言切换 `English | 简体中文`。图片内容更新后给 URL 加 `?v=N` 绕过 GitHub camo 缓存（同 URL 会继续返回旧图）。
- **开头再放「相关仓库」表**：固定列规范仓库 `quicklook-plugin-ship`、同系列公开插件仓（播放器独立仓、MotionViewer 聚合预览仓、PluginManager，按实际产品列出其余仓）与 QuickLook 官方宿主，并各带一句定位；不要把私有工作仓库写进公开 README。
- **固定章节顺序**：简介（含落地页地址）→ 功能特性 → 界面预览 → 安装（下载精确 `.qlplugin`、空格预览、官方安装器、重启）→ 使用方法（入口步骤 + 操作/快捷键表）→ 注意事项 → 系统要求 → 从源码构建（含自动测试入口）→ 项目结构 → 反馈 → 更新日志 → 版权与许可。
- **注意事项必须写真实边界**：路由限制（如 Manager 不接管 `.qlplugin`）、未实测环境（如 Store 版数据目录）、已合入 `master` 但未发版的修复要注明 `Unreleased`、只读操作与显式写操作分开写（清空日志会截断文件）、热更新/卸载的重启语义；不得空泛或夸大。
- **资源只用落地页同源 `docs/assets/`**：界面预览放真实面板截图（`real-tab-*.en.png` / `real-tab-*.zh.png` 等，2×2 表格即可），由仓库内 `Scripts/capture-screenshots.ps1` 按 §9.1 生成；`README.md` 用英文版、`README.zh-CN.md` 用中文版。与网页 mockup 区分并如实标注，没有真实截图就不拿示意图冒充实拍。演示视频源文件统一命名 `docs/assets/showcase.mp4`（供落地页与本地预览，不删除）。
- **截图用标准 Markdown**：`![alt](docs/assets/...)`；不要用原始 HTML `<img>`（部分本地 Markdown 渲染视图会过滤原始 HTML，导致图片空白）。顶部居中 Logo/勋章/语言切换的 `<p align="center">` 是唯一例外，本地扩展可能隐藏该块，验收以 GitHub 为准。
- **演示视频必须用 GitHub 附件 URL 才能内嵌播放**：GitHub README 不支持 repo 相对路径 `.mp4` 内嵌，`[▶ showcase.mp4](docs/assets/showcase.mp4)` 只会渲染成普通链接。把 `docs/assets/showcase.mp4` 上传为 GitHub 附件（README 网页编辑器拖入，或 `gh attach .\docs\assets\showcase.mp4 -R <owner>/<repo>` 取得 URL 并提交 README），将 `https://github.com/user-attachments/assets/<uuid>` **单独成行**（前后留空行）放在界面预览说明下面；不要包成 Markdown 链接，也不要手写 `<video>`。提交后验收 GitHub README 页面 HTML 出现 `<video ... controls>` 且其签名视频源返回 200；不要用匿名 `curl` 直连 `user-attachments` URL 判断失效（可能返回 404，页面渲染时才生成可访问的签名源）。
- **演示视频入库前处理**：`ffmpeg -i in.mp4 -c copy -an -movflags +faststart docs/assets/showcase.mp4`（无损重封装、去掉实测静音的 AAC 轨、索引前置），跑一次 `ffmpeg -v error -i out.mp4 -f null -` 校验可解码，再删源文件。

### 3.2 共享核心与聚合预览说明（2026-12 起）

- 播放器插件族的公共层只在 `MotionViewer.Core/Shared` 维护；PAG / SVGA / Alpha Video / Galacean Effects 各独立仓只维护自己的格式判定（`Format.CanHandle` / `Priority` / 检测器）、播放适配器、格式专属界面和引擎运行库。`MotionModule.targets` 是独立版与聚合版共用的模块声明。
- 各独立仓的 `MotionCore/` 是 `sync-motion-core.py` 生成的共享核心快照（带 `manifest.json`），README 必须说明它不要手改；公共修复回到共享核心，验证独立版与聚合版后同步。
- 总预览插件 `QuickLook.Plugin.MotionViewer` 复用共享核心与四个格式模块（Priority 101，带接管菜单）。总工作区 `scripts/build-motion.ps1` 先自动同步核心快照，再直接用四个格式模块的最新源码构建 MotionViewer；README 必须说明共享核心修复和格式业务更新会在下一次聚合版构建时自动进入总预览插件，但独立插件的 Priority 与安装包仍分别维护和发布。
- 五个播放器插件（PagViewer、SvgaViewer、AlphaVideoViewer、GalaceanEffectsViewer、MotionViewer）的 `README.md` / `README.zh-CN.md` 必须成对说明：本仓库业务边界、`MotionCore` 共享快照不要手改、聚合版复用与自动构建关系、独立版 Priority/发布边界。相关仓库表用公开仓链接，项目结构后放 `### 共用核心与维护方式` / `### Shared core and maintenance` 对等段落。

## 4. 同系列落地页

用户要求复制时，实际复制既有 HTML/CSS/JS 框架再改造；保留结构和交互基础，重写产品专属文案、Logo、favicon、文件包装、插图与动态内容。具体规则见 references/landing-contract.md。

- 先列页面模块和产品证据，再按真实痛点/原理组织内容；不机械复制 PAG/SVGA 的论述。
- Logo 是独立标识；favicon、下载包装和页面引用保持同源。用户只要改颜色/Logo 时，保持包装透视、裁切、留白和比例。
- Space 的“选中 → 弹窗 → 关闭”骨架与内容分离；重做播放内容不应擅改已有交互。
- 桌面/中屏/窄屏、中文/英文、reduced-motion、手动接管、离屏暂停均需真实浏览器测试。
- 不用固定宽高把 mockup 拉伸；查初始、运动中间、终态、关闭以及重复触发后的布局。
- canonical/社交元数据/结构化信息和索引文件按实际发布地址设置；未部署页不能伪装成已上线。系列导航只链接已验证的网页，待发布项可链接仓库。

## 5. 构建、Release 与 Pages 分开验收

1. 命名源为 Scripts/build.ps1 的 project/pluginFile；CI 调用 -SkipBuild -SkipVersion，不另写打包实现。
2. .ps1 保持 UTF-8 BOM / PowerShell 5.1 兼容。无 tag 时 update-version 不能将 commit hash 写成版本。
3. 校验包里的主 DLL、Metadata、依赖与资源；安装包不是源码 ZIP。若发布名混入其他插件，先报告，不自动删除历史资产。
4. 下载选精确程序集名 .qlplugin；不能取列表第一项或只按扩展名任取。第三方不标准命名需检查元数据/明确用户选择，不能盲目套系列命名。
5. master push / PR 只构建，v* tag 才发布；记录实际工作流条件。轻量 `git tag vX.Y.Z` 不会被 `--follow-tags` 自动推送，需显式 `git push origin vX.Y.Z`（或改用 `git tag -a`）。CI 绿灯不是 Windows 上已安装可用。
6. Pages 先读 build_type / source，保留 legacy master:/docs 或既有 workflow，不为“统一”迁移模式。插件构建成功不代表 Pages 成功。
7. 部署失败先读失败 job 日志；in-progress deployment 冲突与页面构建错误分开处理。只有当前任务明确授权部署时才取消/重试部署，且最终检查在线页面与提交对应关系。
8. 提交、push、tag、公开发布和官方 Issue 分别遵循用户授权；研究/同步 Skill 不自动授权发布插件或页面。

## 6. Skill 源和副本同步

规范源是独立 quicklook-plugin-ship 仓库。各插件仓的 `skills/quicklook-plugin-ship` 是随仓库携带的副本（含四个独立播放器仓、PluginManager 与总工作区聚合版），不能各改各的。

- 改源前保存基线；同步用 scripts/sync_replicas.py，默认 dry-run。只覆盖仍等于基线的文件；目标本地改动/额外文件报冲突，不强行清理。
- 部分拉取的仓库只增加 skills/quicklook-plugin-ship，保留原 sparse 列表；不展开样例和官方主程序。
- 更新来源标记和内容哈希；未提交状态写明 working-tree digest，不能用旧 commit 冒充更新来源。
- 通过 skilldo-cli 管理中心和已有工具链接。需要使用本地未发布修改时，明确记录 track-local 来源，随后 update 和 sync；不要把全局工具目录当独立源码仓库。
- 检查中心文件哈希、目标真实软链接及 SkillDo 注册状态。不得以数据库 status=ok 代替磁盘检查。
- 项目仓库内副本保持真实文件，不替换为指向本机的软链接。同步报告区分本地副本、SkillDo 中心/链接、Git 远端；未 push 就不说远端已同步。

## 7. 仓库 About 区与通知订阅

About 区（description / website / topics）是插件被发现的第一层。各公开插件仓同批核对，不留空项，也不各写各的句式。

- description 统一 `QuickLook plugin for <做什么>`：一句英文、无句号、不带版本号，只写已实现的主能力，不写未发布计划。同系列并排看要能直接横向对比。
- website 填该仓自己的 Pages 地址 `https://yancongya.github.io/<Repo>/`。填之前先确认 `GET /repos/{owner}/{repo}/pages` 的 `status` 为 `built`；未部署或构建失败就留空并说明，不填占位域名、不把"插件构建成功"当 Pages 已发布。
- topics 基线为 `quicklook,quicklook-plugin,qlplugin,windows`，再补 1–2 个本品类词：`svga` / `pag`+`libpag` / `alpha-video`+`vap` / `plugin-manager`。全小写、连字符分词，不堆无关热词。
- 校验以 API 回读为准，不看网页猜：`gh api repos/<owner>/<repo> --jq '[.name,.description,.homepage,(.topics|join(","))]|@tsv'`，各插件仓并排过一遍；批量可用 `gh repo list <owner> --limit 300` 循环。
- 国内网络直连 `github.io` 常超时，本地 HTTP 探测失败不能判定页面失效。以 Pages 构建状态加仓库内落地页源码为证据，并在报告里注明"未做浏览器层验证"。
- 新建或接管仓库后立即订阅通知，否则 issue / PR / Discussion 全部静默：`gh api -X PUT repos/<owner>/<repo>/subscription -F subscribed=true -F ignored=false`。档位必须是 All Activity；默认的 Participating and @mentions 不推他人新开的 issue，owner 身份本身不产生任何通知。

## 8. Release 说明与 CI 门禁

PluginManager v1.3.0 已落地完整基准实现（2026-12），其余插件仓按同一结构迁移；结构源自 iSparta 的 `.github/release-notes` + `release.yml`。不要用 `softprops/action-gh-release@v2` 的 `generate_release_notes: true` 省事——正文只剩一行 Full Changelog，这就是"发布说明简陋"的根因。改为「文案入库 + CI 校验 + body_path 发布」，模板见 templates/release-notes.md。

- **参考实现（PluginManager）**：文案 `.github/release-notes/<tag>.md`；`Scripts/release-notes-scope.js` 复算用户可见提交数；`Scripts/assemble-release-notes.js` 校验双语结构、注入安装表与 compare 链接并自检；`.github/workflows/build.yml` 在 tag 的 build job 先跑 `node Scripts/release-notes-scope.js $tag --check`（在 update-version/打包之前），独立 `release-notes` job 再跑 scope + assemble 并上传 `release-notes.md` 产物，`publish` 必须 `needs: [build, test, release-notes]`，使用 `body_path: release-notes.md` + `generate_release_notes: false`。
- **本地验证**：`node Scripts/release-notes-scope.js vX.Y.Z --check` 与 `node Scripts/assemble-release-notes.js --tag vX.Y.Z --repo <owner>/<repo>`（也支持环境变量 `TAG` / `REPO`）；脚本生成的 `release-notes.md` 是临时产物，验证完删除，不提交。

- 文案独立于 commit：每条 `.github/release-notes/<tag>.md`，由模板复制改名，与代码一起提交。文件缺失必须在版本号写入、commit、tag 之前失败，不允许先发版后补文案。
- 双语结构固定，缺一段即失败：中文 `## 更新到 {{TAG}}` + 3–6 条用户可感知的概要 → `<details><summary>详细说明</summary>` 内分「新增 / 修复 / 体验优化」（无内容删节）→ `<!-- RELEASE_SCOPE: N -->` → `<!-- RELEASE_INSTALLERS -->` → `<!-- RELEASE_CHANGELOG -->` → `</details>` → `<!-- RELEASE_EN_START -->` `## Update to {{TAG}}` + 英文概要 `<!-- RELEASE_EN_END -->`。
- 中英概要条数必须相等，中文 3–6 条。英文写同一批收益，不增不减；不做逐字机翻腔，也不在英文段另起产品承诺。
- 覆盖度门禁：写文案前先列出上一版 tag..本版的用户可见提交，逐条确认已体现在文案后，把 `<!-- RELEASE_SCOPE: N -->` 写成真实数字。`chore(release)`、Merge、版本 bump 与 preview/guard/mockup/mock 这类内部提交不计入；CI 独立复算，对不上即中止发版。实现见 PluginManager 的 `Scripts/release-notes-scope.js`（`--check`，早期参考 iSparta）。
- 安装表与变更链接由 CI 注入，不手写死：`RELEASE_INSTALLERS` 替换为「Platform / 平台 | File / 文件 | Notes / 说明」表，指向本 tag 的 `.qlplugin` 资产（精确程序集名）并写明安装与重启要求；`RELEASE_CHANGELOG` 替换为 `compare/<prev>...<tag>` 链接。拼装后仍残留占位符即失败。
- 发布用 `body_path` 传拼装后的正文，并显式 `generate_release_notes: false`，避免自动 What's Changed 与编辑文案混排。
- 拼装后再自检一遍：中英标题、详细说明块、安装表至少 1 行资产、changelog 链接，缺一即失败。dry-run 也要跑这一步，日志里的 PASS 才是"真实正文可用"的证据。
- 历史 Release 不追改：旧 tag 正文空缺就留空，从新 tag 起执行；README 与 CHANGELOG 的已编号条目仍需与 tag、Release 三处对照。确有需要回填某个旧 tag 时，正文写成已拼装完成的样子——直接给安装表与 compare 链接，不写 CI 占位符，也不写 `RELEASE_SCOPE` 声明；条目按该版本 CHANGELOG 的版本节取，不把后续版本的改动混进去。

## 9. Windows 宿主自动冒烟测试（命名管道）

涉及 PAG、SVGA、Alpha Video、Galacean Effects 或 MotionViewer 时，先读 [共用播放器与回归流程](references/motion-core.md)。修改公共框架只编辑工作区的 MotionViewer.Core/Shared，格式模块由各仓 MotionModule.targets 声明。独立仓没有总工作区时可直接使用已同步的 MotionCore 快照构建。保留原有格式判定和独立版安装方式。第三轮起，公共控件由 motion-layout.js 创建，通用交互在 motion-ui.js 和 motion-interactions.js 绑定。改动后需验证独立版和合并版的同一组交互，另行记录真实宿主结果；README/Skill 架构说明按 §3.2 同步。

真实 QuickLook 宿主验收不要默认交给人工。QuickLook 自带单实例命名管道 `QuickLook.App.Pipe.<当前用户SID>`（SID 取 `WindowsIdentity.GetCurrent().User.Value`），与全局热键走同一个入口，可直接驱动已安装的宿主与真实插件 DLL：

- `Toggle|<绝对路径>|` → `ViewWindowManager.TogglePreview(path)`，等价于在资源管理器里选中该项按空格；`Close` 关闭预览；`Invoke|<路径>|` 只开不切。
- 连接方式：.NET `NamedPipeClientStream(".", pipeName, PipeDirection.Out)` → 写一行 `消息|路径|选项`。**必须 UTF-8 无 BOM**：带 BOM 时首条消息的 message 匹配不上，会被宿主静默忽略。
- 模板见 templates/host-smoke-test.ps1；参考实现见 PluginManager 仓 `Scripts/test-host.ps1`（net462 测试项目只覆盖解析逻辑，宿主脚本覆盖真实加载与路由，两者都要跑）。
- `.ps1` 保持 UTF-8 BOM，兼容 PowerShell 5.1；进程用 `Get-Process QuickLook` 取 PID，枚举其可见顶层窗口的标题做断言。
- 用例至少覆盖：正常文件 / 正常目录 / junction 目录 / junction 下文件 / subst 虚拟盘 / 数据根外的负对照（不得弹出本插件面板）。junction 用 `cmd /c mklink /J` 建、用 `cmd /c rmdir` 删（不要对 junction 递归删除，会删到目标内容）；subst 取空闲盘符，结束 `subst X: /D`。
- 断言看窗口标题：期望插件接管时标题含插件名关键词（中英文标题都写进匹配）；每个用例结束发 `Close` 并确认可见窗口归零，截窗口区域 PNG 作证据。
- 一次只覆盖本机装了的发行版（如普通安装版）。Store 版没有安装包就标待验，并给脚本留 `-DataRoot` 参数，装好后同脚本复用。
- 不要把"模拟选中 + 模拟空格"当主方案：全局键盘钩子对非白名单按键有 1 秒抑制，`AutoCloseHolding` 与焦点时序都不可控，且会抢占用户正在用的输入焦点。真需要退回时才先重启 QuickLook、确认前景窗口是目标资源管理器窗口后再发键。
- 脚本退出码 0/1，一条命令跑完，不需要人盯；不能自动化的真机项（如未安装的 Store 版、真实键盘热键手感）在报告里逐条写待验。

### 9.1 真实面板自动截图与 README 资产

宿主冒烟截图只作“真实宿主加载成功”的验收证据；README 与落地页展示图必须由仓库内 `Scripts/capture-screenshots.ps1` 生成，不再手工截图或把临时脚本放在 `%TEMP%`。

- **真实面板 + 受控夹具**：加载 Release 插件 DLL 与真实面板类，离屏挂载到隐藏 Window，固定逻辑尺寸（基准 1000×700）、2× DPI（输出 2000×1400）、主题、语言、页签和选中项。夹具数据根放在 `%PUBLIC%\QuickLookScreenshots\<Product>`，通过 `DataRootResolver.SetForTests` 或插件等价的测试注入指向它；禁止在 README 截图里出现用户 `%APPDATA%`、用户名、个人插件列表或真实凭据。夹具 DLL 可用系统 `csc.exe` 编译带 `AssemblyFileVersion` 的空程序集，脚本结束自动清理。
- **等待真实状态**：先给当前线程设置 `DispatcherSynchronizationContext`，再用 `DispatcherFrame` 泵消息并轮询真实列表/控件/文本；不要用固定 `Start-Sleep` 猜异步扫描或目录加载已完成。点击/选择走真实控件事件或既有选择方法，截图前重置滚动与悬停态。
- **语言分套与固定命名**：输出 `docs/assets/real-tab-{installed,catalog,logs,repair}.{en,zh}.png`；`README.md` 引用 `.en.png`，`README.zh-CN.md` 引用 `.zh.png`。落地页初始 `src` 用默认语言资产，JS 按当前语言拼 `real-tab-<key>.<en|zh>.png` 并在切换语言时刷新；图片 `width`/`height`、CSS `aspect-ratio` 与生成尺寸一致，内容更新后递增 `?v=` 缓存版本。
- **一条命令与只读校验**：无参数运行生成全部资产；`-Check` 只读校验文件存在、像素尺寸、非空白以及 README/落地页引用，禁止残留旧的无语言后缀 `real-tab-<tab>.png`，退出码 0/1。支持 `-Only`、`-Locale`、`-Theme`、`-OutDir`、`-KeepFixture`。`.ps1` 保持 UTF-8 BOM 与 PowerShell 5.1 兼容。
- **验收边界**：字体/DPI 会带来像素噪声，不把截图 diff 作为 CI 硬门禁；`-Check` 与人工查看 contact sheet 即可。截图生成可放本机或 Windows CI artifact，不自动 commit 或部署 Pages；交付前确认无 PII、无裁切、无错位、无遗留旧图。
- 模板见 `templates/ui-capture.ps1`；参考实现见 PluginManager 仓 `Scripts/capture-screenshots.ps1`（2026-12 起）。

## 10. 完成定义

按 checklist.md 分层报告：源码/静态、浏览器、Windows QuickLook 宿主（自动冒烟 + 待验真机项）、CI/Release、在线 Pages、Skill 分发。不能验证的层明确待验；允许带着与本次修改无关的公开问题交付审计，但不能声称全链路已通过。

工作流见 workflow.md；回归情景见 references/scenarios.md。不在 Skill 中写入凭据、机器绝对路径或某次运行的临时状态。
