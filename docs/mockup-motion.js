// Motion enhances already-rendered end states. Canceling any animation leaves usable UI.
const preference = matchMedia('(prefers-reduced-motion: reduce)');
const running = new Set();
const byRoot = new WeakMap();
export const reduceMotion = () => preference.matches;
export function tween(element, frames, options = {}) {
  if (!element || preference.matches || !element.animate) return null;
  const animation = element.animate(frames, { duration: 380, easing: 'cubic-bezier(.2,.8,.2,1)', ...options });
  running.add(animation);
  animation.finished.catch(() => {}).finally(() => running.delete(animation));
  return animation;
}
export function snapshot(root) {
  for (const animation of byRoot.get(root) || []) animation.cancel();
  return new Map([...root.querySelectorAll('[data-motion-key]')].map(element => [element.dataset.motionKey, element.getBoundingClientRect()]));
}
export function settle(root, before, kind = 'content') {
  if (preference.matches) return;
  const animations = [];
  const add = (element, frames, options) => { const animation = tween(element, frames, options); if (animation) animations.push(animation); };
  const targets = [...root.querySelectorAll('[data-motion-key]')];
  targets.forEach((element, index) => {
    const previous = before.get(element.dataset.motionKey), now = element.getBoundingClientRect();
    if (previous && Math.abs(previous.y - now.y) > 1) {
      add(element, [{ transform: 'translateY(' + (previous.y - now.y) + 'px)' }, { transform: 'translateY(0)' }], { duration: 440 });
    } else if (!previous) {
      add(element, [{ opacity: 0, transform: 'translateY(12px)' }, { opacity: 1, transform: 'translateY(0)' }], { delay: Math.min(index * 45, 180), duration: 400 });
    }
  });
  if (kind === 'tab') add(root.querySelector('.wb-content'), [{ opacity: .35, transform: 'translateX(14px)' }, { opacity: 1, transform: 'translateX(0)' }]);
  if (kind === 'confirm') add(root.querySelector('.wb-confirm-card'), [{ opacity: 0, transform: 'translateY(22px) scale(.97)' }, { opacity: 1, transform: 'none' }], { duration: 360 });
  if (kind === 'log') root.querySelectorAll('.code-line').forEach((line, index) => add(line, [{ opacity: .15, transform: 'translateY(5px)' }, { opacity: 1, transform: 'translateY(0)' }], { delay: index * 45, duration: 300 }));
  root.querySelectorAll('.validation-line').forEach((line,index)=>add(line,[{opacity:0,transform:'translateX(-8px)'},{opacity:1,transform:'none'}],{delay:150+index*180,duration:300}));
  const marker=root.querySelector('.is-marked');
  if(marker)add(marker,[{backgroundColor:'var(--raised)',color:'var(--ink)'},{backgroundColor:'var(--accent)',color:'var(--on-accent)'}],{duration:600});
  const progress = root.querySelector('[data-process-fill]');
  if (progress) add(progress, [{ transform: 'scaleX(' + (Number(progress.dataset.previous) || 0) + ')' }, { transform: 'scaleX(' + progress.dataset.progress + ')' }], { duration: 700 });
  byRoot.set(root, animations);
}
export function morphPanel(panel, folder, opening) {
  const a = folder.getBoundingClientRect(), b = panel.getBoundingClientRect();
  const x = a.left + a.width / 2 - b.left - b.width / 2;
  const y = a.top + a.height / 2 - b.top - b.height / 2;
  const folded = 'translate(' + x + 'px,' + y + 'px) scale(' + a.width / b.width + ',' + a.height / b.height + ')';
  return tween(panel, opening ? [{ opacity: .15, transform: folded }, { opacity: 1, transform: 'none' }] : [{ opacity: 1, transform: 'none' }, { opacity: 0, transform: folded }], { duration: opening ? 540 : 340 });
}
preference.addEventListener('change', () => { for (const animation of running) animation.cancel(); });
