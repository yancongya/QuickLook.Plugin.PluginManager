// Each site ships its own copy, so Pages does not depend on a sibling site.
(() => {
  const clip = document.querySelector('#demo video');
  const reduce = matchMedia('(prefers-reduced-motion: reduce)');
  let clipVisible = false;
  function syncVisibility() {
    const paused = document.hidden || document.body.dataset.motion === 'paused';
    if (!clip) return;
    if (!clipVisible || paused || reduce.matches) {
      clip.pause();
      return;
    }
    clip.muted = true;
    clip.loop = true;
    clip.playsInline = true;
    clip.play().catch(error => {
      if(error.name === 'NotAllowedError') document.querySelector('.demo-play').dataset.blocked = 'true';
    });
  }
  if (clip) {
    const watcher = new IntersectionObserver(entries => {
      for(const e of entries) {
        const showing = e.intersectionRatio >= .15;
        if(e.target === clip) clipVisible = showing;
      }
      syncVisibility();
    },{threshold:[0,.15]});
    if(clip) watcher.observe(clip);
    document.addEventListener('visibilitychange',syncVisibility);
    reduce.addEventListener('change',syncVisibility);
    new MutationObserver(syncVisibility).observe(document.body,{attributes:true,attributeFilter:['data-motion']});
  }
  function paint(input) {
    const min=Number(input.min||0),max=Number(input.max||100);
    input.style.setProperty('--played',100*(input.valueAsNumber-min)/(max-min||1)+'%');
  }
  function update(){document.querySelectorAll('input[type=range]').forEach(paint)}
  document.addEventListener('input',e=>{if(e.target.matches('input[type=range]'))paint(e.target)},true);
  document.addEventListener('timeupdate',()=>queueMicrotask(update),true);
  window.addEventListener('load',update);
  update();
})();

