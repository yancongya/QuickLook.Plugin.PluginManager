# 工作流：核对 → 改造 → 分层验证 → 同步

1. 记录仓库/分支/dirty/sparse 与改动权限，先运行 scripts/audit_alignment.py。
2. 从主插件源码建立证据矩阵，选择 PAG / SVGA / Alpha / Galacean Effects / MotionViewer 共享核心路线或原生 WPF；播放器改动先核对 `MotionViewer.Core/Shared`、格式模块 `MotionModule.targets` 与独立版 Priority，再按 SKILL.md §3.2 同步 README 架构说明。
3. 改用户授权的层；模板复制后改造，不重写无关逻辑或删除未追踪资产。重写或新建 README 按 SKILL.md §3.1 双语模板（`README.md` + `README.zh-CN.md`，资源取 `docs/assets/`，截图用标准 Markdown，演示视频用 GitHub 附件 URL 单独成行）。
4. 根据 checklist.md 分别做静态、浏览器、Windows 宿主、CI/Release 与 Pages 验证。Windows 宿主先跑命名管道自动冒烟（SKILL.md §9、templates/host-smoke-test.ps1）；未具备环境的层写待验。README / 落地页截图先运行 `Scripts/capture-screenshots.ps1`（SKILL.md §9.1、templates/ui-capture.ps1），更新资产后递增 `?v=` 并用 `-Check` 校验；宿主冒烟截图只留作验收证据，不直接充当 README 展示图。
5. 复用经验先更新独立 Skill 源，保留旧基线；同步器 dry-run → 冲突检查 → --apply → 哈希比对。
6. 按 skilldo-cli 的本地来源/远端来源契约同步中心与工具链接，报告真实路径和内容哈希。
7. 用户授权发布时才 commit/push/tag/部署；之后检查目标远端 SHA、对应 workflow、资产内容及线上页面。没有线上验证就不称发布完成。

## 审计报告字段
对象 | 层 | 本地证据 | 远端证据/检查时间 | 差异 | 影响 | 已修复/待处理 | 验证层级

## 已知陷阱
- sparse-checkout 隐藏文件不是缺失；git show 读取少量 blob 比全量展开可靠。
- 历史 Release 错名资产可能仍存在，即使当前 CI 已修复；客户端必须按预期名称选择。
- README 的版本/CHANGELOG 高于 latest Release 时，先核对 tag，不能默认公开包含全部 HEAD 功能。
- Pages in-progress 冲突不能靠反复新建部署解决；查看失败日志和目标部署状态，再按授权处理。
- 网页实测不能证明 Windows Media Foundation、WPF、WebView2 宿主和官方安装/卸载行为。
- 驱动真实 QuickLook 预览走命名管道（SKILL.md §9）；消息必须 UTF-8 无 BOM，否则首条消息被静默忽略。模拟空格会受 1 秒非法按键抑制与焦点时序影响，不可靠。
- README 不支持 repo 相对路径 `.mp4` 内嵌，`[▶ showcase.mp4](docs/assets/showcase.mp4)` 只会是普通链接；演示视频要上传为 GitHub 附件 URL 并单独成行（提交后 GitHub 渲染 `<video controls>`），不要手写 `<video>`。匿名 `curl` 直连 user-attachments URL 可能 404，验收看 README 页面 HTML 中的签名视频源返回 200。原始 HTML `<img>` 在部分 Markdown 渲染视图会被过滤成空白；截图统一用标准 Markdown 图片（仅顶部居中块用 `<p align="center">`）。截视频静音轨时先 `volumedetect` 确认，演示视频重封装用 `-c copy -an -movflags +faststart` 并校验可解码。
- README 截图脚本不能用固定 `Start-Sleep` 猜异步扫描/加载完成；先设置 `DispatcherSynchronizationContext`，再用泵消息的 `DispatcherFrame` 轮询真实控件状态。含中文的 `.ps1` 必须 UTF-8 BOM，否则 PowerShell 5.1 会把引号读坏。截图必须用清洗后的夹具数据根，不能把 `%APPDATA%`、用户名或真实插件列表截进去；宿主冒烟截图与 README 展示图职责分开。
