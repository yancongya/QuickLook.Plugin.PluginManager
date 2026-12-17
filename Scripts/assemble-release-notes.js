/**
 * 校验并拼装 .github/release-notes/<tag>.md → release-notes.md
 *
 * 用法：
 *   TAG=v1.3.0 REPO=yancongya/QuickLook.Plugin.PluginManager node Scripts/assemble-release-notes.js
 *   （省略 TAG 时读取 GITHUB_REF_NAME 或参数；省略 REPO 时从 git remote 解析）
 *
 * 规则（与 Skill §8 / templates/release-notes.md 一致）：
 *   - 双语结构缺一段即失败：中文标题 + 3–6 条概要 → details 内「新增/修复/体验优化」
 *     → RELEASE_SCOPE → RELEASE_INSTALLERS → RELEASE_CHANGELOG → </details>
 *     → RELEASE_EN_START + 英文标题与等同条数概要 + RELEASE_EN_END；
 *   - 安装表与 compare 链接由本脚本注入，不手写死；拼装后仍残留占位符即失败；
 *   - 拼装后再自检：中英标题、详细说明块、安装表至少 1 行资产、changelog 链接。
 */
const fs = require('fs')
const path = require('path')
const { execFileSync } = require('child_process')

const ROOT = path.join(__dirname, '..')

function argOrEnv (name, envName) {
  const i = process.argv.indexOf(name)
  if (i >= 0 && process.argv[i + 1]) return process.argv[i + 1].trim()
  return (process.env[envName] || '').trim()
}

function normalizeTag (t) {
  if (!t) return ''
  return t.startsWith('v') ? t : 'v' + t
}

function git (args) {
  return execFileSync('git', args, { cwd: ROOT, stdio: ['ignore', 'pipe', 'ignore'] }).toString()
}

function resolveRepo () {
  const given = argOrEnv('--repo', 'REPO') || process.env.GITHUB_REPOSITORY || ''
  if (given) return given
  const remote = git(['remote', 'get-url', 'origin']).trim()
  const m = remote.match(/github\.com[:/]([^/]+\/[^/]+?)(?:\.git)?$/)
  if (!m) throw new Error('无法从 git remote 解析仓库：' + remote)
  return m[1]
}

function resolvePrev (tag) {
  const given = argOrEnv('--prev', 'PREV_TAG')
  if (given) return normalizeTag(given)
  try {
    return git(['describe', '--tags', '--abbrev=0', '--exclude=' + tag]).trim() || ''
  } catch (e) {
    return ''
  }
}

const tag = normalizeTag(argOrEnv('--tag', 'TAG') || process.env.GITHUB_REF_NAME || '')
if (!tag) {
  console.error('FAIL  缺少 tag：请设置 TAG 或 GITHUB_REF_NAME')
  process.exit(1)
}
const repo = resolveRepo()
const prevTag = resolvePrev(tag)
const version = tag.replace(/^v/, '')
const sourcePath = path.join(ROOT, '.github', 'release-notes', tag + '.md')
if (!fs.existsSync(sourcePath)) {
  console.error('FAIL  缺少文案文件：' + path.relative(ROOT, sourcePath))
  process.exit(1)
}
let notes = fs.readFileSync(sourcePath, 'utf8')

const required = [
  '## 更新到 {{TAG}}', '<details>', '<summary>详细说明</summary>',
  '<!-- RELEASE_SCOPE:', '<!-- RELEASE_INSTALLERS -->', '<!-- RELEASE_CHANGELOG -->',
  '</details>', '<!-- RELEASE_EN_START -->', '## Update to {{TAG}}', '<!-- RELEASE_EN_END -->'
]
const missing = required.filter(function (marker) { return !notes.includes(marker) })
if (missing.length) {
  console.error('FAIL  Release notes 缺少必要结构：' + missing.join(', '))
  process.exit(1)
}

const zhHead = notes.split('<details>')[0]
const zhHighlights = zhHead.split('\n').filter(function (line) { return /^-\s+\S/.test(line) })
if (zhHighlights.length < 3 || zhHighlights.length > 6) {
  console.error('FAIL  Release notes 中文概要需要 3–6 条（实际 ' + zhHighlights.length + ' 条）')
  process.exit(1)
}
const enBlock = notes.match(/<!--\s*RELEASE_EN_START\s*-->([\s\S]*?)<!--\s*RELEASE_EN_END\s*-->/)
const enHighlights = enBlock
  ? enBlock[1].split('\n').filter(function (line) { return /^-\s+\S/.test(line) })
  : []
if (enHighlights.length !== zhHighlights.length) {
  console.error('FAIL  Release notes 英文概要条数（' + enHighlights.length + '）必须等于中文概要（' + zhHighlights.length + '）')
  process.exit(1)
}

const asset = 'QuickLook.Plugin.PluginManager.qlplugin'
const dl = function (file) {
  return '[' + '`' + file + '`' + '](https://github.com/' + repo + '/releases/download/' + tag + '/' + file + ')'
}
const installers = [
  '### 安装 / Installation', '',
  '| Platform / 平台 | File / 文件 | Notes / 说明 |',
  '| --- | --- | --- |',
  '| Windows 10 / 11 | ' + dl(asset) + ' | 保持 QuickLook 运行，选中安装包按空格预览并点击「安装」，重启 QuickLook 生效；已装旧版可在管理面板内一键热更新 / Keep QuickLook running, select the package, press Space, click install, then restart QuickLook; existing installs can hot-update inside the manager |'
].join('\n')
const changelog = prevTag
  ? '**完整变更记录**：https://github.com/' + repo + '/compare/' + prevTag + '...' + tag
  : '**提交记录**：https://github.com/' + repo + '/commits/' + tag

notes = notes.replaceAll('{{TAG}}', tag)
  .replace('<!-- RELEASE_INSTALLERS -->', installers)
  .replace('<!-- RELEASE_CHANGELOG -->', changelog)
if (/<!-- RELEASE_(INSTALLERS|CHANGELOG) -->/.test(notes) || /\{\{TAG\}\}/.test(notes)) {
  console.error('FAIL  Release notes 占位符未完全替换')
  process.exit(1)
}

const afterEn = notes.match(/<!--\s*RELEASE_EN_START\s*-->([\s\S]*?)<!--\s*RELEASE_EN_END\s*-->/)
const countBullets = function (s) { return s.split('\n').filter(function (l) { return /^-\s+\S/.test(l) }).length }
const checks = {
  chineseHeadline: notes.includes('## 更新到 ' + tag),
  englishHeadline: notes.includes('## Update to ' + tag),
  detailBody: /<details>[\s\S]*?<summary>详细说明<\/summary>[\s\S]*?<\/details>/.test(notes),
  installTable: (notes.match(/^\| Windows/m) || []).length >= 1,
  changelogLink: notes.includes(prevTag ? 'compare/' + prevTag + '...' + tag : '/commits/' + tag)
}
const failed = Object.keys(checks).filter(function (k) { return !checks[k] })
if (failed.length) {
  console.error('FAIL  拼装后的 Release notes 自检失败：' + failed.join(', '))
  process.exit(1)
}

fs.writeFileSync(path.join(ROOT, 'release-notes.md'), notes, 'utf8')
console.log('PASS  bilingual release body: zh=' + zhHighlights.length + ' en=' + countBullets(afterEn ? afterEn[1] : '') +
  ' table=1 detail=1 changelog=1' + (prevTag ? ' prev=' + prevTag : ''))