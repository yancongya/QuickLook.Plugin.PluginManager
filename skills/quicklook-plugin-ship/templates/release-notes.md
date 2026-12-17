<!-- 复制为 .github/release-notes/v<X.Y.Z>.md 再填写，{{TAG}} 由 CI 替换成 vX.Y.Z。
     参考实现：PluginManager 的 Scripts/release-notes-scope.js / Scripts/assemble-release-notes.js 与 .github/workflows/build.yml（release-notes job）。
     先确定 WebView2 播放器 / 原生 WPF 管理路线，只写源码已证明的能力与依赖。
     本 tag 的资产是精确程序集名的 .qlplugin；Manager 走数据目录，不产出播放器类资产。 -->
## 更新到 {{TAG}}

- 用用户能直接感知的结果概括最重要更新
- 概括第二项用户收益
- 概括修复或体验改进

<details>
<summary>详细说明</summary>

### 新增
- 写清新增行为及使用场景；没有新增时删除此节

### 修复
- 写清用户遇到的问题和现在的行为；没有修复时删除此节

### 体验优化
- 写清交互、性能或兼容性变化；没有优化时删除此节

### 安装
- 下载本版本 `QuickLook.Plugin.<FormatName>.qlplugin`，保持 QuickLook 运行，选中目标文件按空格后点「安装」，重启 QuickLook 生效
- 插件管理器路线把 .qlplugin 放进数据目录由管理器热更新，不承诺双击安装

<!-- RELEASE_SCOPE: 0 -->
<!-- 写文案前先列出上一版 tag..本版的全部用户可见提交，逐条确认后把 0 改成实际数字。
     chore(release)、Merge、版本 bump、preview/guard/mockup/mock 等内部提交不计入。
     CI 会独立复算，对不上即中止发版。 -->

<!-- RELEASE_INSTALLERS -->

<!-- RELEASE_CHANGELOG -->

</details>

<!-- RELEASE_EN_START -->
## Update to {{TAG}}

- Highlight 1 (English)
- Highlight 2 (English)
- Highlight 3 (English)
<!-- RELEASE_EN_END -->
