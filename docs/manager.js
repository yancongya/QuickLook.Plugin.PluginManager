let english = false;
const t = (zh, en) => (english ? en : zh);

// Hero interactive multi-layer dossier + real 4-tab WPF screenshot preview
const heroBox = document.querySelector('.manager-hero');
const folder = document.getElementById('folder-file');
const dossierBtns = [...document.querySelectorAll('[data-dossier]')];
const heroDossier = document.querySelector('.hero-dossier');
const windowPanel = document.getElementById('hero-window');
const space = document.getElementById('space-key');
const status = document.getElementById('hero-status');
const realShot = document.getElementById('hero-real-shot');
const shotTabs = [...document.querySelectorAll('.real-tab-hotspots [data-shot]')];
const marquee = document.getElementById('hero-marquee');
let selectedTarget = 'installed';
let selected = false;
let heroOpen = false;
let panelAnimating = false;
let held = null;
let drag = null;
let sourceSnapshot = null;
const prefersReducedMotion = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

function realShotAsset(key) {
  return `./assets/real-tab-${key}.${english ? 'en' : 'zh'}.png?v=20261231_1`;
}

function switchShot(key) {
  shotTabs.forEach(b => b.setAttribute('aria-selected', String(b.dataset.shot === key)));
  if (realShot) realShot.src = realShotAsset(key);
}

function heroStatus() {
  if (!status) return;
  if (held) {
    status.textContent = t(heroOpen ? '松开后面板收回' : '松开后展开管理面板', heroOpen ? 'Release to collapse the panel' : 'Release to open the panel');
    return;
  }
  if (heroOpen) {
    status.textContent = t('真实面板截图 · 点击上方页签切换 · 按住 Space 松开收起', 'Real panel screenshots · click tabs to switch · hold Space to collapse');
    return;
  }
  if (!selected) {
    status.textContent = t('点击或拖动框选目录层级，再按住空格预览', 'Click or drag a box around a folder layer, then hold Space.');
    return;
  }
  const names = {
    installed: ['已选中 QuickLook 数据目录，按住 Space 松开打开', 'QuickLook data folder selected. Hold and release Space to open.'],
    catalog: ['已选中 Plugins 子目录，按住 Space 松开打开', 'Plugins subfolder selected. Hold and release Space to open.'],
    logs: ['已选中 QuickLook.config，按住 Space 松开查看配置日志', 'QuickLook.config selected. Hold and release Space for logs.']
  };
  status.textContent = t(...(names[selectedTarget] || names.installed));
}

function selectDossier(target) {
  selected = true;
  selectedTarget = target || 'installed';
  dossierBtns.forEach(b => b.setAttribute('aria-pressed', String(b.dataset.dossier === selectedTarget)));
  heroStatus();
}

function deselectDossier() {
  selected = false;
  dossierBtns.forEach(b => b.setAttribute('aria-pressed', 'false'));
  if (status) status.textContent = t('点击或拖动框选目录层级，再按住空格预览', 'Click or drag a box around a folder layer, then hold Space.');
}

function overlapArea(a, b) {
  const w = Math.min(a.right, b.right) - Math.max(a.left, b.left);
  const h = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top);
  return w > 0 && h > 0 ? w * h : 0;
}

function marqueeTarget(box) {
  const entries = [
    { el: folder, target: 'installed' },
    { el: dossierBtns.find(b => b.dataset.dossier === 'catalog'), target: 'catalog' },
    { el: dossierBtns.find(b => b.dataset.dossier === 'logs'), target: 'logs' }
  ];
  let best = null, bestScore = 0;
  for (const entry of entries) {
    if (!entry.el) continue;
    const rect = entry.el.getBoundingClientRect();
    const area = overlapArea(box, rect);
    const score = area / Math.max(1, rect.width * rect.height);
    if (score > bestScore) { bestScore = score; best = entry.target; }
  }
  return best;
}

function nudge() {
  if (!heroBox) return;
  heroBox.classList.remove('nudge');
  void heroBox.offsetWidth;
  heroBox.classList.add('nudge');
  if (status) status.textContent = t('请先点击目录或层级，再按住 Space', 'Select a folder or layer first, then hold Space.');
}

function sourceElement() {
  if (selectedTarget === 'installed') return folder;
  return dossierBtns.find(b => b.dataset.dossier === selectedTarget) || folder;
}

function sourceRect() {
  const el = sourceElement();
  const r = el.getBoundingClientRect();
  return { left: r.left, top: r.top, width: r.width, height: r.height };
}

function toggleHero(force) {
  if (panelAnimating) return;
  const opening = typeof force === 'boolean' ? force : !heroOpen;
  if (opening === heroOpen) return;
  if (opening && !selected) {
    nudge();
    return;
  }
  const fromRect = opening ? sourceRect() : (sourceSnapshot || sourceRect());
  if (opening) sourceSnapshot = fromRect;
  heroOpen = opening;
  if (opening) {
    switchShot(selectedTarget);
    windowPanel.hidden = false;
    space.focus({ preventScroll: true });
  }
  folder.classList.add('is-hidden');
  heroDossier?.classList.add('is-hidden');
  space.setAttribute('aria-expanded', String(opening));
  heroStatus();

  const settleClosed = () => {
    windowPanel.hidden = true;
    folder.classList.remove('is-hidden');
    heroDossier?.classList.remove('is-hidden');
    const restore = sourceElement();
    (restore || space).focus({ preventScroll: true });
  };

  if (prefersReducedMotion() || !windowPanel.animate) {
    if (!opening) settleClosed();
    return;
  }

  panelAnimating = true;
  const finalRect = windowPanel.getBoundingClientRect();
  const dx = fromRect.left + fromRect.width / 2 - (finalRect.left + finalRect.width / 2);
  const dy = fromRect.top + fromRect.height / 2 - (finalRect.top + finalRect.height / 2);
  const sx = fromRect.width / finalRect.width;
  const sy = fromRect.height / finalRect.height;
  const collapsed = { transform: `translate(${dx}px, ${dy}px) scale(${sx}, ${sy})`, opacity: .15 };
  const expanded = { transform: 'translate(0, 0) scale(1)', opacity: 1 };
  const frames = opening ? [collapsed, expanded] : [expanded, collapsed];
  const animation = windowPanel.animate(frames, { duration: 510, easing: 'cubic-bezier(.18,.83,.2,1)' });
  animation.finished.catch(() => {}).then(() => {
    panelAnimating = false;
    if (!heroOpen) settleClosed();
  });
}

function pressKey(source, pointerId) {
  if (panelAnimating || held) return;
  if (!selected && !heroOpen) {
    nudge();
    return;
  }
  held = { source, pointerId };
  space.classList.remove('releasing');
  space.classList.add('down');
  heroBox?.classList.add('holding');
  heroStatus();
}

function releaseKey(source, pointerId) {
  if (!held || held.source !== source || (source === 'pointer' && pointerId !== held.pointerId)) return;
  held = null;
  heroBox?.classList.remove('holding');
  space.classList.remove('down');
  void space.offsetWidth;
  space.classList.add('releasing');
  toggleHero();
}

function cancelHold() {
  if (!held) return;
  held = null;
  heroBox?.classList.remove('holding');
  space.classList.remove('down');
  heroStatus();
}

dossierBtns.forEach(btn => {
  btn.addEventListener('click', () => selectDossier(btn.dataset.dossier));
});
space?.setAttribute('aria-controls', 'hero-window');
space?.setAttribute('aria-expanded', 'false');
space?.addEventListener('pointerdown', event => {
  if (event.button !== undefined && event.button !== 0) return;
  event.preventDefault();
  pressKey('pointer', event.pointerId);
  if (held?.source === 'pointer') {
    try { space.setPointerCapture(event.pointerId); } catch (_) {}
  }
});
window.addEventListener('pointerup', event => releaseKey('pointer', event.pointerId));
window.addEventListener('pointercancel', event => {
  if (held?.source === 'pointer' && (event.pointerId === undefined || event.pointerId === held.pointerId)) cancelHold();
});
space?.addEventListener('lostpointercapture', () => {
  if (held?.source === 'pointer') cancelHold();
});
space?.addEventListener('click', event => {
  if (event.detail === 0) {
    if (!selected && !heroOpen) { nudge(); return; }
    toggleHero();
  }
});
document.getElementById('hero-close')?.addEventListener('click', () => toggleHero(false));
shotTabs.forEach(tab => tab.addEventListener('click', () => switchShot(tab.dataset.shot)));

heroBox?.addEventListener('pointerdown', event => {
  if (heroOpen || panelAnimating) return;
  if (event.pointerType !== 'mouse' || event.button !== 0) return;
  if (event.target.closest('.folder-file, [data-dossier], .manager-hero-controls, #hero-window')) return;
  const r = heroBox.getBoundingClientRect();
  drag = { x0: event.clientX - r.left, y0: event.clientY - r.top, moved: false };
});
window.addEventListener('pointermove', event => {
  if (!drag || heroOpen) return;
  const r = heroBox.getBoundingClientRect();
  const x = event.clientX - r.left, y = event.clientY - r.top;
  const dx = x - drag.x0, dy = y - drag.y0;
  if (!drag.moved && Math.hypot(dx, dy) < 5) return;
  drag.moved = true;
  if (!marquee) return;
  marquee.style.display = 'block';
  marquee.style.left = Math.min(drag.x0, x) + 'px';
  marquee.style.top = Math.min(drag.y0, y) + 'px';
  marquee.style.width = Math.abs(dx) + 'px';
  marquee.style.height = Math.abs(dy) + 'px';
});
window.addEventListener('pointerup', () => {
  if (!drag) return;
  const moved = drag.moved;
  drag = null;
  const box = moved && marquee ? marquee.getBoundingClientRect() : null;
  if (marquee) marquee.style.display = 'none';
  if (!moved || !box) { deselectDossier(); return; }
  const target = marqueeTarget(box);
  if (target) selectDossier(target); else deselectDossier();
});

function heroInView() {
  if (!heroBox) return false;
  const bounds = heroBox.getBoundingClientRect();
  return !(bounds.bottom < 80 || bounds.top > innerHeight);
}

document.addEventListener('keydown', event => {
  if (event.key === 'Escape') {
    if (held) { cancelHold(); event.preventDefault(); return; }
    if (heroOpen) { toggleHero(false); event.preventDefault(); }
    return;
  }
  if (event.code !== 'Space' || event.repeat || event.altKey || event.ctrlKey || event.metaKey) return;
  const target = event.target instanceof Element ? event.target : null;
  if (target?.closest('input,textarea,select,a,[contenteditable="true"]')) return;
  const active = document.activeElement instanceof Element ? document.activeElement : null;
  if (active?.closest('input,textarea,select,a,[contenteditable="true"]')) return;

  if (heroOpen) {
    // Leave native Space activation to controls inside the preview panel.
    const control = target?.closest('button,[role="tab"]') || active?.closest('button,[role="tab"]');
    if (control && control !== space && !control.matches('[data-dossier]')) return;
    event.preventDefault();
    pressKey('keyboard');
    return;
  }

  const dossier = target?.matches?.('[data-dossier]')
    ? target
    : (active?.matches?.('[data-dossier]') ? active : null);
  if (dossier && !dossier.closest('#hero-window')) {
    event.preventDefault();
    if (!selected || selectedTarget !== dossier.dataset.dossier) selectDossier(dossier.dataset.dossier);
    if (!panelAnimating) pressKey('keyboard');
    return;
  }

  if (target && target.closest('button') && target !== space) return;
  if (active && active.closest('button') && active !== space) return;
  if (!heroInView()) return;
  event.preventDefault();
  pressKey('keyboard');
});

document.addEventListener('keyup', event => {
  if (event.code !== 'Space') return;
  if (held?.source === 'keyboard') {
    event.preventDefault();
    releaseKey('keyboard');
  }
});
window.addEventListener('blur', cancelHold);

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
  if (!storyVisible || storyManual || document.hidden) return;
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
          if (a.hash === '#' + entry.target.id) { a.setAttribute('aria-current', 'location'); a.classList.remove('active'); }
          else { a.removeAttribute('aria-current'); a.classList.remove('active'); }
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
  ['#docs .docs-copy', '#docs .docs-panel'],
  ['#about #quicklook', '#about .family'],
  ['#faq .faq-heading', '#faq .faq-list'],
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

// Documentation tabs
document.querySelectorAll('.documentation .docs-tabs').forEach(group => {
  const tabs = [...group.querySelectorAll('[role="tab"]')];
  const open = tab => {
    tabs.forEach(item => {
      const selected = item === tab;
      item.setAttribute('aria-selected', selected ? 'true' : 'false');
      item.tabIndex = selected ? 0 : -1;
      const panel = document.getElementById(item.getAttribute('aria-controls'));
      if (panel) panel.hidden = !selected;
    });
  };
  tabs.forEach((tab, index) => {
    tab.addEventListener('click', () => open(tab));
    tab.addEventListener('keydown', event => {
      if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
      event.preventDefault();
      const next = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1 : (index + (event.key === 'ArrowRight' ? 1 : tabs.length - 1)) % tabs.length;
      tabs[next].focus(); open(tabs[next]);
    });
  });
  open(tabs.find(tab => tab.getAttribute('aria-selected') === 'true') || tabs[0]);
});
