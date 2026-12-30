# 分层验收清单

每项填通过、失败、待验或不适用，附证据。不同产品不适用项不要硬凑功能。

## 来源与路由
- [ ] 已记录 HEAD、dirty、sparse、工作树与公开版本差异
- [ ] Plugin.cs / csproj / 服务源码证明格式或数据根路由、依赖和 Priority
- [ ] Manager 排除 .qlplugin，保护内置与自身，延迟清理而非立即删除
- [ ] Alpha 元数据/像素/不确定回退边界准确
- [ ] 日志只读预览与显式清空操作分别说明

## 文档与网页
- [ ] 中英文 README、开发文档、落地页能力与依赖一致
- [ ] README 已拆成 `README.md`（English）+ `README.zh-CN.md`（简中），顶部有语言切换，两份章节/链接一一对等（模板：SKILL.md §3.1、templates/README*.skeleton.md）
- [ ] README 顶部居中放 Logo（96px）、一行真实 shields.io 勋章（release/CI/license/QuickLook/platform/路线特性）与语言切换；随后是相关仓库表（quicklook-plugin-ship、同系列公开插件仓、QuickLook，不列私有工作仓库）
- [ ] 界面预览使用落地页同源 `docs/assets/` 真实截图或已标注的示意图；`README.md` 用 `real-tab-*.en.png`、`README.zh-CN.md` 用 `real-tab-*.zh.png`，由仓库内 `Scripts/capture-screenshots.ps1` 生成（固定尺寸、2× 像素、清洗夹具数据根、无本机用户名）；`-Check` 全部 PASS，无旧的无语言后缀截图引用；演示视频源文件统一 `docs/assets/showcase.mp4` 且经 faststart 与解码校验
- [ ] README 内嵌演示视频使用 GitHub 附件 URL 单独成行（不是 `[▶ showcase.mp4](docs/assets/showcase.mp4)` 普通链接，也不手写 `<video>`）；GitHub 页面 HTML 已渲染 `<video controls>` 且签名视频源返回 200
- [ ] README 截图用标准 Markdown 语法（仅顶部居中块用 `<p align="center">`），无原始 HTML `<img>`；使用方法含入口步骤与操作表，注意事项如实写明路由边界、未验证环境、Unreleased 修复与只读/写操作区分
- [ ] 播放器 README（中英对等）说明共享核心/独立格式模块边界、`MotionCore/` 为不可手改快照、MotionViewer 聚合版复用与下一次构建自动更新、独立版 Priority/发布边界；相关仓库表覆盖 GalaceanEffectsViewer、MotionViewer 等公开同系列仓（SKILL.md §3.2）
- [ ] 标注网页模拟数据；保留批准的主题和模板结构
- [ ] Logo/favicon/包装/插图与产品一致，保持约定比例
- [ ] 模块初始、动画中间、终态、重播、手动接管、离屏与 reduced-motion 验证
- [ ] 桌面/中屏/手机、键盘、无 JS、失败态、资源与控制台检查
- [ ] 下载精确包名；系列链接有效；SEO 和公开 URL 与真实部署状态一致

## 主插件与包
- [ ] 宿主自动冒烟（命名管道，SKILL.md §9 / templates/host-smoke-test.ps1）跑过：正常文件、正常目录、junction 目录与文件、subst、负对照全 PASS，留退出码与窗口截图；预览已关、临时 junction/subst 已清；宿主冒烟截图仅作验收证据，不直接当 README 展示图
- [ ] 自动冒烟覆盖不到的真机项逐条列待验（如未安装的 Store 版、真实空格热键手感），不混写成"已验收"
- [ ] 合法/损坏/大文件/快速切换与资源释放；Manager 改用目录和操作确认场景
- [ ] Scripts/build.ps1 命名与 CI/Metadata/程序集一致，PS 5.1 BOM 保持
- [ ] 无 tag 版本回退正确；CHANGELOG/tag/Release 对齐
- [ ] 包内主 DLL、Metadata 和运行资源已验证
- [ ] 公开 Release 资产名、额外错名资产和客户端选择策略已核对

## 仓库元数据
- [ ] 各公开插件仓 description 同句式（`QuickLook plugin for …`）、无版本号与未发布承诺
- [ ] website 指向 `status=built` 的自身 Pages；未部署项留空并说明
- [ ] topics 含基线词 quicklook/quicklook-plugin/qlplugin/windows 与本品类词
- [ ] About 结论来自 API 回读；降级为"未做浏览器验证"时已标注
- [ ] 新建或接管的仓库已订阅通知（All Activity），issue/PR/Discussion 不再静默

## Release 文案
- [ ] `.github/release-notes/<tag>.md` 与代码同批提交，缺文案时 CI 在 bump/commit/tag 前失败
- [ ] 中文概要 3–6 条，英文概要条数相同；英文写同一批收益，不增不减
- [ ] `<details>` 内分新增/修复/体验优化，空节已删除；安装步骤写清重启与数据目录两种路线
- [ ] `RELEASE_SCOPE: N` 与上一版 tag 起的用户可见提交数一致，内部提交已排除且经脚本复算
- [ ] `RELEASE_INSTALLERS` / `RELEASE_CHANGELOG` 由 CI 注入且无残留占位符，资产名为精确程序集名
- [ ] 发布使用 `body_path` 且 `generate_release_notes: false`；拼装后自检 PASS 已记录

## 发布与同步
- [ ] build/release 与 Pages 分别记录实际 run ID / SHA / 结果
- [ ] Pages 模式及 source 未被擅自迁移；线上内容对应预期提交
- [ ] Skill 源/各仓副本/SkillDo 中心内容哈希一致，副本无本地改动被覆盖
- [ ] 工具路径真实软链接与数据库记录一致
- [ ] 本地同步和 Git 远端发布状态分别报告；凭据只经 bwvault
