let english = false;
const t = (zh, en) => (english ? en : zh);

// Hero interactive multi-layer dossier + real 4-tab WPF screenshot preview
const folder = document.getElementById('folder-file');
const dossierBtns = [...document.querySelectorAll('[data-dossier]')];
const heroDossier = document.querySelector('.hero-dossier');
const windowPanel = document.getElementById('hero-window');
const space = document.getElementById('space-key');
const status = document.getElementById('hero-status');
const realShot = document.getElementById('hero-real-shot');
const shotTabs = [...document.querySelectorAll('.real-tab-hotspots [data-shot]')];
let selectedTarget = 'installed';
let selected = false;
let heroOpen = false;

function realShotAsset(key) {
  return `./assets/real-tab-${key}.${english ? 'en' : 'zh'}.png?v=20261224_1`;
}

function switchShot(key) {
  shotTabs.forEach(b => b.setAttribute('aria-selected', String(b.dataset.shot === key)));
  if (realShot) realShot.src = realShotAsset(key);
}

function heroStatus() {
  if (!status) return;
  if (heroOpen) {
    status.textContent = t('真实面板截图 · 点击上方页签切换 · Space 收起', 'Real panel screenshots · click tabs to switch · Space to close');
    return;
  }
  if (!selected) {
    status.textContent = t('点击文件夹或后方层级，再按空格预览', 'Click folder or a layer behind it, then press Space.');
    return;
  }
  const names = {
    installed: ['已选中 QuickLook 数据目录，按 Space 打开', 'QuickLook data folder selected. Press Space to open.'],
    catalog: ['已选中 Plugins 子目录，按 Space 打开', 'Plugins subfolder selected. Press Space to open.'],
    logs: ['已选中 QuickLook.config，按 Space 查看配置日志', 'QuickLook.config selected. Press Space for logs.']
  };
  status.textContent = t(...(names[selectedTarget] || names.installed));
}

function selectDossier(target) {
  selected = true;
  selectedTarget = target || 'installed';
  dossierBtns.forEach(b => b.setAttribute('aria-pressed', String(b.dataset.dossier === selectedTarget)));
  heroStatus();
}

function toggleHero(force) {
  if (!selected && !heroOpen) selectDossier('installed');
  const opening = typeof force === 'boolean' ? force : !heroOpen;
  if (opening === heroOpen) return;
  heroOpen = opening;
  windowPanel.hidden = !opening;
  folder.classList.toggle('is-hidden', opening);
  heroDossier?.classList.toggle('is-hidden', opening);
  space.setAttribute('aria-expanded', String(opening));
  if (opening) switchShot(selectedTarget);
  heroStatus();
  if (!opening) folder.focus();
}

dossierBtns.forEach(btn => {
  btn.addEventListener('click', () => selectDossier(btn.dataset.dossier));
});
space?.setAttribute('aria-controls', 'hero-window');
space?.setAttribute('aria-expanded', 'false');
space?.addEventListener('click', () => toggleHero());
document.getElementById('hero-close')?.addEventListener('click', () => toggleHero(false));
shotTabs.forEach(tab => tab.addEventListener('click', () => switchShot(tab.dataset.shot)));

document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && heroOpen) {
    toggleHero(false);
    return;
  }
  if (event.code !== 'Space' || event.repeat || event.altKey || event.ctrlKey || event.metaKey) return;
  if (event.target.matches('[data-dossier]')) {
    event.preventDefault();
    selectDossier(event.target.dataset.dossier);
    toggleHero(true);
    return;
  }
  if (event.target.closest('input,button,a,select,textarea')) return;
  const heroBox = document.querySelector('.manager-hero');
  if (!heroBox) return;
  const bounds = heroBox.getBoundingClientRect();
  if (bounds.bottom < 80 || bounds.top > innerHeight) return;
  event.preventDefault();
  toggleHero();
});

// Centered showcase in #features (auto-cycles when visible, click pills to jump)
const storySection = document.getElementById('features');
const storyImg = document.getElementById('story-shot-img');
const storyBadge = document.getElementById('story-step-badge');
const storyTitle = document.getElementById('story-title');
const storyDesc = document.getElementById('story-desc');
const storyDots = [...document.querySelectorAll('[data-story-step]')];
const storyTabs = [...document.querySelectorAll('[data-story-tab]')];
const storyAssist = document.getElementById('story-assist');
const storyHotspot = document.getElementById('story-action-hotspot');
const storyOverlay = document.getElementById('story-overlay');

const storySteps = [
  {
    shot: 'installed',
    title: ['装了什么一目了然，点一下就热更新。', 'See everything installed. Update in one click.'],
    desc: [
      '不用再翻找文件夹。发现新版点一下就自动备份旧版，重启 QuickLook 自动换好新版；系统内置插件受保护不误删。',
      'No more digging through AppData folders. Click Update to back up the old version and swap cleanly on restart; built-ins stay protected.'
    ],
    assist: () =>
      `<aside class="sa-float sa-float-left">
        <span class="sa-kicker">${t('自动替换流程', 'HOT UPDATE')}</span>
        <div class="sa-mini-flow"><span>v1.3.1</span><i class="sa-arrow">→</i><span class="is-mid">%TEMP%</span><i class="sa-arrow">→</i><span class="is-done">v1.3.2 ✓</span></div>
        <div class="sa-bar"><i></i></div>
      </aside>
      <aside class="sa-float sa-float-right">
        <b>${t('省心不误删', 'Safe & effortless')}</b>
        <span>• ${t('更新前自动备份旧版', 'Auto-backups before swap')}</span>
        <span>• ${t('系统内置受保护不误删', 'Built-ins stay protected')}</span>
      </aside>`,
    modal: () =>
      `<h4>${t('一键热更新演示 · AlphaVideoViewer', 'Hot Update Demo · AlphaVideoViewer')}</h4><p>${t('1. 校验安装包完整性 ✓<br>2. 已备份旧目录至临时文件夹 ✓<br>3. 重启 QuickLook 即自动换成新版。', '1. Package integrity verified ✓<br>2. Old folder backed up to %TEMP% ✓<br>3. Relaunches QuickLook with the new version.')}</p>`
  },
  {
    shot: 'catalog',
    title: ['目录直接装新插件，国内也能下得动。', 'Discover new plugins with mirror fallback.'],
    desc: [
      '浏览现行与历史插件目录，优先走网页跳转避开接口限流，支持国内镜像加速下载并校验安装包。',
      'Browse Active/Legacy Wiki entries with lightweight redirect checks and mirror fallback.'
    ],
    assist: () =>
      `<aside class="sa-float sa-float-left">
        <span class="sa-kicker">${t('镜像加速', 'MIRRORS')}</span>
        <div class="sa-probes"><span><i class="sa-dot p1"></i>GitHub</span><span><i class="sa-dot p2"></i>ghfast</span><span><i class="sa-dot p3"></i>proxy</span></div>
      </aside>
      <aside class="sa-float sa-float-right">
        <b>${t('下载更稳当', 'Reliable downloads')}</b>
        <span>• ${t('网页跳转避开 API 限流', 'Avoids GitHub API quota')}</span>
        <span>• ${t('支持拖入 .qlplugin 安装', 'Drop .qlplugin directly')}</span>
      </aside>`,
    modal: () =>
      `<h4>${t('目录下载演示 · PdfViewer-Native', 'Catalog Install Demo · PdfViewer-Native')}</h4><p>${t('网页跳转检查最新版 → 镜像加速下载 .qlplugin → 校验通过，准备就绪 ✓', 'Redirect check latest release → Mirror download .qlplugin → Verified & ready ✓')}</p>`
  },
  {
    shot: 'logs',
    title: ['出问题先看只读日志，再决定怎么修。', 'Read-only logs first, before touching files.'],
    desc: [
      '左右分栏可拖拽调宽，支持只看报错日志、快捷打开常用目录，集中保留排查现场。',
      'Resize the split pane freely, filter errors only, and jump straight to QuickLook folders.'
    ],
    assist: () =>
      `<aside class="sa-float sa-float-left">
        <span class="sa-kicker">${t('分栏只读', 'SPLIT & READ-ONLY')}</span>
        <div class="sa-mini-split"><span>${t('目录', 'Dirs')}</span><i class="sa-split-bar"></i><span class="is-err">[ERROR]</span></div>
      </aside>
      <aside class="sa-float sa-float-right">
        <b>${t('排查不瞎猜', 'Clear diagnostics')}</b>
        <span>• ${t('只读预览不改原文件', 'Read-only preserves evidence')}</span>
        <span>• ${t('一键过滤并复制报错', 'Filter & copy errors fast')}</span>
      </aside>`,
    modal: () =>
      `<h4>${t('只读日志过滤演示 · manager.log', 'Read-only Log Filter · manager.log')}</h4><p>${t('[ERROR] SocketError 10013 (已高亮定位)<br>原文件保持只读，支持一键复制诊断信息。', '[ERROR] SocketError 10013 (highlighted)<br>Original files stay read-only; copy diagnostics in one click.')}</p>`
  },
  {
    shot: 'repair',
    title: ['一键修复排障，整包备份恢复标出差异。', 'Quick repair tools and diff-checked backups.'],
    desc: [
      '支持网络诊断、清理残留与整包导出备份；拖回恢复时自动标出「新增 / 覆盖 / 一样」（逐文件 SHA-256 校验），勾选再合并。',
      'Run network checks, clean leftovers, or export/restore ZIP backups with New / Overwrite / Identical diffs (SHA-256 verified).'
    ],
    assist: () =>
      `<aside class="sa-float sa-float-left">
        <span class="sa-kicker">${t('SHA-256 差异对比', 'DIFF CHECK')}</span>
        <div class="sa-diff-badges"><span class="is-new">${t('+1 新增', '+1 New')}</span><span class="is-warn">${t('!1 覆盖', '!1 Overwrite')}</span></div>
      </aside>
      <aside class="sa-float sa-float-right">
        <b>${t('换机备份不覆盖错', 'Safe backup & merge')}</b>
        <span>• ${t('整包导出导入不盲覆盖', 'Never overwrites blindly')}</span>
        <span>• ${t('内置 DNS/TCP 网络诊断', 'Built-in network probes')}</span>
      </aside>`,
    modal: () =>
      `<h4>${t('整包备份对比演示 · backup.zip', 'Backup Diff Demo · backup.zip')}</h4><p>${t('SHA-256 校验通过 ✓<br>☑ SvgaViewer (+新增) · ☑ QuickLook.config (!覆盖) · ☐ PagViewer (相同)', 'SHA-256 Verified ✓<br>☑ SvgaViewer (+New) · ☑ QuickLook.config (!Overwrite) · ☐ PagViewer (Same)')}</p>`
  }
];
let activeStory = 0;
let storyTimer = null;
let storyVisible = false;
let storyManual = false;

function setStoryStep(idx) {
  const s = storySteps[idx];
  if (!s) return;
  activeStory = idx;
  if (storyBadge) storyBadge.textContent = `0${idx + 1} / 04`;
  if (storyTitle) storyTitle.textContent = t(...s.title);
  if (storyDesc) storyDesc.textContent = t(...s.desc);
  if (storyImg) storyImg.src = realShotAsset(s.shot);
  if (storyAssist && s.assist) storyAssist.innerHTML = s.assist();
  if (storyHotspot) storyHotspot.dataset.actionPos = String(idx);
  if (storyOverlay) storyOverlay.hidden = true;
  storyDots.forEach((b, i) => b.setAttribute('aria-selected', String(i === idx)));
  storyTabs.forEach((b, i) => b.setAttribute('aria-selected', String(i === idx)));
}

storyHotspot?.addEventListener('click', () => {
  storyManual = true;
  clearTimeout(storyTimer);
  const s = storySteps[activeStory];
  if (!storyOverlay || !s?.modal) return;
  storyOverlay.innerHTML = `<div class="so-card">${s.modal()}<button type="button" class="so-close">${t('关闭演示', 'Close')}</button></div>`;
  storyOverlay.hidden = false;
  storyOverlay.querySelector('.so-close')?.addEventListener('click', () => {
    storyOverlay.hidden = true;
    storyManual = false;
    scheduleStory();
  });
});

function scheduleStory() {
  clearTimeout(storyTimer);
  if (!storyVisible || storyManual || document.hidden || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  storyTimer = setTimeout(() => {
    setStoryStep((activeStory + 1) % storySteps.length);
    scheduleStory();
  }, 3500);
}

storyDots.forEach(btn =>
  btn.addEventListener('click', () => {
    storyManual = true;
    clearTimeout(storyTimer);
    setStoryStep(Number(btn.dataset.storyStep));
    storyManual = false;
    scheduleStory();
  })
);
storyTabs.forEach(btn =>
  btn.addEventListener('click', () => {
    storyManual = true;
    clearTimeout(storyTimer);
    setStoryStep(Number(btn.dataset.storyTab));
    storyManual = false;
    scheduleStory();
  })
);
setStoryStep(0);

if ('IntersectionObserver' in window && storySection) {
  new IntersectionObserver(
    entries => {
      storyVisible = entries.some(e => e.isIntersecting);
      if (storyVisible) scheduleStory();
      else clearTimeout(storyTimer);
    },
    { threshold: 0.2 }
  ).observe(storySection);
}
document.addEventListener('visibilitychange', () => {
  if (document.hidden) clearTimeout(storyTimer);
  else scheduleStory();
});

// Mobile menu
const nav = document.querySelector('.desktop-nav');
const menu = document.getElementById('menu');
menu?.addEventListener('click', () => {
  menu.setAttribute('aria-expanded', String(nav.classList.toggle('open')));
});
nav?.querySelectorAll('a').forEach(a =>
  a.addEventListener('click', () => {
    nav.classList.remove('open');
    menu?.setAttribute('aria-expanded', 'false');
  })
);
document.addEventListener('keydown', e => {
  if (e.key === 'Escape' && nav?.classList.contains('open')) {
    nav.classList.remove('open');
    menu?.setAttribute('aria-expanded', 'false');
    menu?.focus();
  }
});

// Bilingual toggle
document.querySelectorAll('[data-en]').forEach(e => {
  e.dataset.zh = e.innerHTML;
});
document.getElementById('language')?.addEventListener('click', e => {
  english = !english;
  document.documentElement.lang = english ? 'en' : 'zh-CN';
  document.querySelectorAll('[data-en]').forEach(el => {
    el.innerHTML = english ? el.dataset.en : el.dataset.zh;
  });
  e.currentTarget.textContent = english ? 'EN' : 'CN';
  e.currentTarget.setAttribute('aria-label', english ? '切换到中文' : 'Switch to English');
  if (heroOpen) switchShot(selectedTarget);
  heroStatus();
  setStoryStep(activeStory);
});

// Active nav indicator
const sectionLinks = [...document.querySelectorAll('.desktop-nav a[href^="#"]')];
const anchors = sectionLinks.map(a => document.querySelector(a.getAttribute('href'))).filter(Boolean);
if ('IntersectionObserver' in window) {
  const observer = new IntersectionObserver(
    entries => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        sectionLinks.forEach(a => {
          if (a.hash === '#' + entry.target.id) a.setAttribute('aria-current', 'location');
          else a.removeAttribute('aria-current');
        });
      }
    },
    { rootMargin: '-15% 0px -65% 0px' }
  );
  anchors.forEach(a => observer.observe(a));
}

// Scroll entrance animations
const revealGroups = [
  ['#top .main-content', '#top .manager-hero'],
  ['#why .why-copy', '#why .manager-journey'],
  ['#features .story-container'],
  ['#dev .source-map', '#dev .developer-copy'],
  ['#faq .faq-layout > div:first-child', '#faq .faq-list'],
  ['#related .section-heading', '#related .family-list'],
  ['#download .package-art', '#download h2', '#download > .wrap > p', '#download .download-buttons']
];

if ('IntersectionObserver' in window) {
  const revealObserver = new IntersectionObserver(
    entries => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        entry.target.dataset.reveal = 'visible';
        revealObserver.unobserve(entry.target);
      }
    },
    { rootMargin: '0px 0px -6% 0px', threshold: 0.04 }
  );
  for (const group of revealGroups) {
    group.forEach((selector, index) => {
      const el = document.querySelector(selector);
      if (!el) return;
      el.dataset.reveal = 'hidden';
      el.dataset.revealSide = index % 2 ? 'right' : 'left';
      el.style.setProperty('--reveal-delay', `${index * 80}ms`);
      revealObserver.observe(el);
    });
  }
  document.documentElement.classList.add('has-reveals');
  document.addEventListener('focusin', event => {
    event.target.closest('[data-reveal]')?.setAttribute('data-reveal', 'visible');
  });
}
