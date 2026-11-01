import { snapshot, settle, tween, morphPanel, reduceMotion } from './mockup-motion.js';
let english=false;
const t=(zh,en)=>english?en:zh;
const roots=[...document.querySelectorAll('[data-workbench]')];
const states=new Map(roots.map(root=>[root,{tab:root.dataset.workbench==='hero'?'installed':root.dataset.workbench,query:'',hide:false,pending:false,log:'config',notice:'',confirm:null,step:0}]));
const names={installed:['已安装','Installed'],catalog:['可安装','Available'],logs:['配置日志','Config & logs'],repair:['修复','Repair']};
const escape=s=>s.replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const button=(action,zh,en,extra='')=>'<button type="button" data-action="'+action+'" '+extra+'>'+t(zh,en)+'</button>';
const row=(symbol,name,detail,control)=>'<div class="wb-row"><span class="wb-symbol">'+symbol+'</span><div><b>'+name+'</b><small>'+detail+'</small></div>'+control+'</div>';
function content(s){
 if(s.tab==='installed')return '<div class="wb-list">'+
 row('P','PagViewer',s.pending?t('待重启删除 · .to_be_deleted','Pending restart · .to_be_deleted'):t('用户插件 · 可以卸载','User plugin · removable'),button('uninstall',s.pending?'撤销演示':'卸载',s.pending?'Reset demo':'Uninstall'))+
 row('Q','VideoViewer',t('内置插件 · 受保护','Built-in plugin · protected'),button('none','内置','Built-in','disabled'))+
 row('M','PluginManager',t('当前管理器 · 受保护','This manager · protected'),button('none','自身','Self','disabled'))+'</div><p class="wb-note">'+t('卸载标记后，下次启动 QuickLook 才完成删除。','Marked files are removed on the next QuickLook start.')+'</p>';
 if(s.tab==='catalog'){
 const entries=[{name:'PagViewer',desc:t('PAG 动画预览 · 已安装','PAG preview · installed'),installed:true},{name:'SvgaViewer',desc:t('SVGA 动画预览 · 现行','SVGA preview · active'),installed:false},{name:'AlphaVideoViewer',desc:t('透明视频预览 · 现行','Transparent video preview · active'),installed:false}];
 const visible=entries.filter(e=>(!s.hide||!e.installed)&&(e.name+' '+e.desc).toLowerCase().includes(s.query.toLowerCase()));
 return '<label class="wb-search-label">'+t('搜索 Wiki 目录','Search the Wiki catalog')+'<input class="wb-search" data-search type="search" value="'+escape(s.query)+'" placeholder="'+t('名称或描述','Name or description')+'"></label><label class="wb-filter"><input data-hide type="checkbox" '+(s.hide?'checked':'')+'>'+t('隐藏已安装','Hide installed')+'</label><div class="wb-list">'+(visible.length?visible.map(e=>row(e.name[0],e.name,e.desc,button('download','查看安装流程','Install flow','data-name="'+e.name+'"'))).join(''):'<p>'+t('没有匹配的插件，试试其他关键词。','No matching plugins. Try another search.')+'</p>')+'</div><p class="wb-note">'+t('目录来自 Wiki；包来自项目 GitHub Releases。这里只演示流程。','Catalog: Wiki. Packages: GitHub releases. This is a workflow demonstration.')+'</p>';
 }
 if(s.tab==='logs')return '<div class="wb-log-tabs">'+button('config','配置','Config','aria-pressed="'+(s.log==='config')+'"')+button('log','异常日志','Exception log','aria-pressed="'+(s.log==='log')+'"')+'</div><pre class="wb-log">'+(s.log==='config'?'QuickLook.config\n\n'+t('只读配置预览\n原文件保持不变\n\n此处为界面示意，不读取本机配置。','Read-only configuration preview\nOriginal file unchanged\n\nUI illustration; no local files are read.'):'QuickLook.Exception.log\n\n'+t('[示例] 打开日志 → 定位异常信息\n记录仅用于界面演示\n不代表设备实际状态。','[Example] Open log → inspect an exception\nIllustrative text only.\nNot a report of this device.'))+'</pre>';
 return '<div class="wb-list">'+row('↗',t('插件目录','Plugin folder'),t('找到用户插件所在位置','Locate the user plugin folder'),button('folder','查看路径','Show path'))+
 row('↻','QuickLook',t('安装或卸载后重新加载','Reload after install or removal'),button('restart','重启','Restart'))+
 row('⌫',t('残留文件','Leftovers'),t('只清理识别出的待删除残留','Clean identified pending-delete leftovers'),button('cleanup','清理','Clean up'))+
 row('◇',t('下载文件锁定','Downloaded file block'),t('解除 Windows 下载标记','Remove Windows download blocking'),button('unblock','解除锁定','Unblock'))+'</div>';
}
function confirmView(s){
 if(!s.confirm)return '';
 const titles={uninstall:['确认卸载 PagViewer？','Uninstall PagViewer?'],download:['官方安装器接手','The official installer takes over'],restart:['重启 QuickLook？','Restart QuickLook?'],cleanup:['清理残留文件？','Clean leftover files?'],unblock:['解除下载文件锁定？','Unblock downloaded files?']};
 let desc=t('这是页面演示。真实操作会改变 QuickLook 状态，请先确认影响。','This is a page demonstration. The real action changes QuickLook state and asks for confirmation.');
 if(s.confirm==='uninstall')desc=t('仅标记用户插件。文件变为 .to_be_deleted，等下次启动再清理；不操作内置插件。','Only user plugin files are marked .to_be_deleted. QuickLook removes them on the next start; built-ins are untouched.');
 if(s.confirm==='download')desc=[t('01 / 从 GitHub Release 选择 .qlplugin，下载到临时目录。','01 / Select a release .qlplugin and download it to a temporary folder.'),t('02 / 检查归档路径与 Metadata.config，校验通过才交接。','02 / Validate archive paths and Metadata.config before handoff.'),t('03 / 在资源管理器选中包，按 Space，点击官方安装按钮，然后重启。','03 / Select the package in Explorer, press Space, use the official installer, then restart.')][s.step];
 return '<div class="wb-confirm" role="group" aria-label="'+t('操作确认演示','Action confirmation demo')+'"><h3>'+(s.confirm==='download'?t(...[['下载到临时目录','Download to a temporary folder'],['检查安全边界','Check the safety boundaries'],['交给官方安装器','Hand off to the official installer']][s.step]):t(...titles[s.confirm]))+'</h3><p>'+desc+'</p><div class="confirm-actions">'+button('cancel','取消','Cancel')+button('confirm',s.confirm==='download'?(s.step<2?'下一步':'完成演示'):'确认演示',s.confirm==='download'?(s.step<2?'Next':'Finish demo'):'Confirm demo')+'</div></div>';
}
function render(root,focus=false,kind='content'){
 const before=snapshot(root);
 const s=states.get(root);root.className='workbench';
 const hero=root.dataset.workbench==='hero';
 root.innerHTML=(hero?'<div class="wb-tabs" role="tablist" aria-label="'+t('管理分类','Management tabs')+'">'+Object.entries(names).map(([key,n])=>'<button type="button" role="tab" id="manager-tab-'+key+'" aria-controls="manager-tabpanel" data-tab="'+key+'" aria-selected="'+(s.tab===key)+'" tabindex="'+(s.tab===key?0:-1)+'">'+t(...n)+'</button>').join('')+'</div>':'<div class="wb-heading"><b>'+t(...names[s.tab])+'</b><small>'+t('交互示意','INTERACTIVE DEMO')+'</small></div>')+'<div class="wb-content"'+(hero?' id="manager-tabpanel" role="tabpanel" aria-labelledby="manager-tab-'+s.tab+'"':'')+'>'+content(s)+(s.notice?'<p class="wb-note" role="status">'+s.notice+'</p>':'')+'</div>'+confirmView(s);
 decorate(root);root.querySelector('.wb-content').inert=Boolean(s.confirm);if(root.querySelector('.wb-tabs'))root.querySelector('.wb-tabs').inert=Boolean(s.confirm);settle(root,before,kind);
 if(focus)root.querySelector(s.confirm?'.wb-confirm button':'.wb-content button')?.focus();
}
const stories=new Map();
function stopStory(root){const c=stories.get(root);if(c){c.manual=true;c.takenOver=true;c.playing=false;clearTimeout(c.timer);c.timer=null;root.getAnimations({subtree:true}).forEach(a=>a.finish());c.update();}}
function decorate(root){
 const s=states.get(root),body=root.querySelector('.wb-content');
 if(s.tab==='installed'){
  const strip=document.createElement('div');strip.className='lifecycle';
  strip.innerHTML='<span class="state-tag">USER PLUGIN</span><div class="file-track"><span class="file-chip" data-motion-key="file">PagViewer.dll</span><span aria-hidden="true">→</span><span class="file-chip '+(s.pending?'is-marked':'is-waiting')+'" data-motion-key="marker">'+(s.pending?'{GUID}.to_be_deleted':t('等待确认','Await confirmation'))+'</span></div><small>'+t(s.pending?'已标记 · 下一次启动才清理':'先确认，再标记；内置插件保持保护',s.pending?'Marked · cleaned on next launch':'Confirm, then mark. Built-ins stay protected.')+'</small>';
  body.prepend(strip);
 }
 if(s.tab==='logs'){
  const pre=body.querySelector('pre'),lines=pre.textContent.split('\n');
  pre.innerHTML=lines.map((line,i)=>'<span class="code-line '+(i===2?'code-focus':'')+'"><i aria-hidden="true">'+String(i+1).padStart(2,'0')+'</i><span>'+escape(line||' ')+'</span></span>').join('');
  const bar=document.createElement('div');bar.className='file-meta';bar.innerHTML='<span>'+t('文件预览','FILE PREVIEW')+'</span><span>↗ '+t('只读 · 示例','READ ONLY · SAMPLE')+'</span>';body.insertBefore(bar,pre);
 }
 if(s.tab==='repair'){
  const scope=document.createElement('div');scope.className='repair-scope';scope.innerHTML='<span class="scope-icon">⌁</span><div><b>'+t('操作前，先确认范围','Scope before action')+'</b><small>QuickLook / User plugins</small></div><span class="scope-tag">'+t('示例','DEMO')+'</span>';body.prepend(scope);
  const resultSlot=document.createElement('div');resultSlot.className='repair-result';body.append(resultSlot);
  if(s.result){const receipt=document.createElement('div');receipt.className='repair-receipt';receipt.dataset.motionKey='receipt';
   const results={cleanup:['已演示清理已识别的待删除残留','Illustrated cleanup of identified leftovers'],restart:['已演示重新加载 QuickLook','Illustrated QuickLook reload'],unblock:['已演示移除下载锁定标记','Illustrated removal of download blocking']};
   receipt.innerHTML='<span class="receipt-check">✓</span><div><b>'+t(...(results[s.result]||results.cleanup))+'</b><small>'+t('模拟结果 · 没有操作本机文件','Simulated result · no local files changed')+'</small></div>';resultSlot.append(receipt);
  }
 }
 const confirm=root.querySelector('.wb-confirm');
 if(confirm){
  const card=document.createElement('div');card.className='wb-confirm-card';while(confirm.firstChild)card.append(confirm.firstChild);confirm.append(card);
  const visual=document.createElement('div');visual.className='operation-visual';
  if(s.confirm==='download'){
   const steps=[['临时目录','Temp folder'],['安全校验','Validation'],['官方安装器','Official installer']];
   visual.innerHTML='<div class="package-ticket"><span class="package-mini">M</span><div><strong>.qlplugin</strong><small>'+t('安装交接示意','Installation handoff demo')+'</small></div></div><div class="process-rail"><i data-process-fill data-previous="'+(s.step/3)+'" data-progress="'+((s.step+1)/3)+'" style="transform:scaleX('+((s.step+1)/3)+')"></i></div><ol class="process-steps">'+steps.map((x,i)=>'<li class="'+(i<=s.step?'complete':'')+'"><b>'+(i<s.step?'✓':'0'+(i+1))+'</b>'+t(...x)+'</li>').join('')+'</ol>';
  }else{
   const target=s.confirm==='uninstall'?'PagViewer.dll → {GUID}.to_be_deleted':s.confirm==='cleanup'?'*.to_be_deleted':s.confirm==='unblock'?'Zone.Identifier':'QuickLook';
   visual.innerHTML='<div class="operation-scope"><span>'+t('操作范围','ACTION SCOPE')+'</span><strong>'+target+'</strong><small>'+t('确认步骤示意 · 不操作本机','Confirmation illustration · no local changes')+'</small></div>';
  }
  if(s.confirm==='download'){
   const details=document.createElement('div');details.className='validation-detail';
   details.innerHTML=s.step===1?'<span class="validation-line">✓ '+t('归档路径','Archive paths')+'</span><span class="validation-line">✓ Metadata.config</span>':s.step===2?'<span>'+t('资源管理器','Explorer')+'</span><kbd>Space</kbd><span>PluginInstaller →</span>':'<span>GitHub Releases</span><span aria-hidden="true">↓</span><span>%TEMP%</span>';
   visual.append(details);
  }
  card.prepend(visual);
 }
}
for(const root of roots){
 render(root);
 root.addEventListener('click',event=>{
  stopStory(root);const s=states.get(root),tab=event.target.closest('[data-tab]'),b=event.target.closest('[data-action]');
  if(tab){s.tab=tab.dataset.tab;s.confirm=null;s.notice='';render(root,false,'tab');root.querySelector('[data-tab="'+s.tab+'"]').focus();return;}
  if(!b)return;const action=b.dataset.action;
  if(action==='cancel'){s.confirm=null;render(root,true);return;}
  if(action==='config'||action==='log'){s.log=action;render(root,true,'log');return;}
  if(action==='folder'){s.notice='%APPDATA%\\pooi.moe\\QuickLook\\QuickLook.Plugin';render(root);return;}
  if(action==='confirm'){
   if(s.confirm==='download'&&s.step<2){s.step++;render(root,true,'confirm');return;}
   if(s.confirm==='uninstall')s.pending=true;
   s.result=s.confirm;s.notice=t('演示完成；没有操作本机文件。','Demo complete. No local files were changed.');s.confirm=null;render(root,true);return;
  }
  if(action==='uninstall'&&s.pending){s.pending=false;s.notice='';render(root,true);return;}
  if(['uninstall','download','restart','cleanup','unblock'].includes(action)){s.result=null;s.confirm=action;s.step=0;render(root,true,'confirm');}
 });
 root.addEventListener('input',event=>{if(!event.target.matches('[data-search]'))return;stopStory(root);const s=states.get(root),pos=event.target.selectionStart;s.query=event.target.value;render(root);const input=root.querySelector('[data-search]');input.focus();try{input.setSelectionRange(pos,pos)}catch{}});
 root.addEventListener('change',event=>{if(event.target.matches('[data-hide]')){stopStory(root);states.get(root).hide=event.target.checked;render(root);root.querySelector('[data-hide]').focus();}});
 root.addEventListener('keydown',event=>{
  stopStory(root);const s=states.get(root);
  if(event.key==='Escape'&&s.confirm){event.stopPropagation();s.confirm=null;render(root,true);}
  const tab=event.target.closest('[data-tab]');if(!tab)return;
  const keys=Object.keys(names);let index=keys.indexOf(s.tab);
  if(event.key==='ArrowRight')index=(index+1)%keys.length;else if(event.key==='ArrowLeft')index=(index+3)%keys.length;else if(event.key==='Home')index=0;else if(event.key==='End')index=3;else return;
  event.preventDefault();s.tab=keys[index];render(root,false,'tab');root.querySelector('[data-tab="'+s.tab+'"]').focus();
 });
}
const folder=document.getElementById('folder-file'),windowPanel=document.getElementById('hero-window'),space=document.getElementById('space-key'),status=document.getElementById('hero-status');
let selected=false;
function heroStatus(){status.textContent=windowPanel.hidden?(selected?t('文件夹已选中，按 Space 打开','Folder selected. Press Space to open.'):t('先选中文件夹，再按空格预览','Select the folder, then press Space.')):t('交互示意 · 示例数据 · Space 收起','Sample-data demo · Space to close');}
let heroAnimation=null,heroOpen=false,heroRevision=0;
function toggleHero(force){
 if(!selected){heroStatus();folder.focus();return;}
 const opening=typeof force==='boolean'?force:!heroOpen;
 if(opening===heroOpen)return;
 heroOpen=opening;const revision=++heroRevision;
 heroAnimation?.cancel();
 windowPanel.hidden=false;folder.hidden=false;folder.style.visibility='hidden';
 heroAnimation=morphPanel(windowPanel,folder,opening);
 space.setAttribute('aria-expanded',String(opening));
 const finish=()=>{
  if(revision!==heroRevision)return;
  windowPanel.hidden=!opening;folder.hidden=opening;folder.style.visibility='';heroStatus();
  if(!opening)folder.focus();
 };
 if(opening){folder.hidden=true;folder.style.visibility='';heroStatus();}
 if(heroAnimation)heroAnimation.finished.then(finish).catch(finish);else finish();
}
folder.addEventListener('click',()=>{selected=true;folder.setAttribute('aria-pressed','true');heroStatus()});
folder.addEventListener('focus',()=>{selected=true;folder.setAttribute('aria-pressed','true');heroStatus()});
space.setAttribute('aria-controls','hero-window');space.setAttribute('aria-expanded','false');
space.addEventListener('click',()=>toggleHero());
document.getElementById('hero-close').addEventListener('click',()=>toggleHero(false));
document.addEventListener('keydown',event=>{
 if(event.key==='Escape'&&!windowPanel.hidden){toggleHero(false);return;}
 if(event.code!=='Space'||event.repeat||event.altKey||event.ctrlKey||event.metaKey)return;
 if(event.target===folder){event.preventDefault();toggleHero();return;}
 if(event.target.closest('input,button,a,select,textarea'))return;
 const bounds=document.querySelector('.manager-hero').getBoundingClientRect();if(bounds.bottom<80||bounds.top>innerHeight)return;
 event.preventDefault();toggleHero();
});
const nav=document.querySelector('.desktop-nav'),menu=document.getElementById('menu');
menu.addEventListener('click',()=>{menu.setAttribute('aria-expanded',String(nav.classList.toggle('open')))});
nav.querySelectorAll('a').forEach(a=>a.addEventListener('click',()=>{nav.classList.remove('open');menu.setAttribute('aria-expanded','false')}));
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&nav.classList.contains('open')){nav.classList.remove('open');menu.setAttribute('aria-expanded','false');menu.focus()}});
const tabs=[...document.querySelectorAll('.docs-tabs button')];
function showTab(tab){tabs.forEach(b=>{const active=b===tab;b.setAttribute('aria-selected',String(active));b.tabIndex=active?0:-1;document.getElementById(b.getAttribute('aria-controls')).hidden=!active;});}
tabs.forEach((tab,i)=>{tab.addEventListener('click',()=>showTab(tab));tab.addEventListener('keydown',e=>{let n=i;if(e.key==='ArrowRight')n=(i+1)%3;else if(e.key==='ArrowLeft')n=(i+2)%3;else if(e.key==='Home')n=0;else if(e.key==='End')n=2;else return;e.preventDefault();showTab(tabs[n]);tabs[n].focus();});});
document.querySelectorAll('[data-en]').forEach(e=>e.dataset.zh=e.innerHTML);
document.getElementById('language').addEventListener('click',e=>{english=!english;document.documentElement.lang=english?'en':'zh-CN';document.querySelectorAll('[data-en]').forEach(el=>el.innerHTML=english?el.dataset.en:el.dataset.zh);e.currentTarget.textContent=english?'EN':'CN';e.currentTarget.setAttribute('aria-label',english?'切换到中文':'Switch to English');for(const root of roots){states.get(root).notice='';render(root);}heroStatus();});

// A user-driven walkthrough of the real manager → official installer boundary.
const handoff=document.querySelector('[data-handoff]');
let handoffStep=0;
const handoffSteps=[
 {owner:'PluginManager / Wiki',title:['从 Wiki 找到插件','Discover through the Wiki'],copy:['现行与历史项目分组浏览。下载来源指向项目自己的 GitHub Releases。','Browse active and legacy projects. Downloads point to the project’s own GitHub Releases.']},
 {owner:'PluginManager / SafeArchive',title:['先下载，再校验','Download, then validate'],copy:['把 .qlplugin 保存到临时目录，检查归档路径与 Metadata.config，校验通过再交接。','Save the .qlplugin to a temporary folder. Check archive paths and Metadata.config before handing it off.']},
 {owner:'QuickLook / PluginInstaller',title:['由官方安装器接手','Let the official installer take over'],copy:['在资源管理器选中下载的包，按空格，再点击官方安装按钮。管理器不会自行解压安装。','Select the downloaded package in Explorer, press Space and click the official Install button. The manager does not extract it itself.']},
 {owner:'QuickLook / Restart',title:['重启后加载新插件','Load the plugin after restart'],copy:['安装或卸载后，重启 QuickLook 重新加载插件。卸载标记也会在下次启动时清理。','Restart QuickLook after installation or removal. Pending removal markers are also cleaned on the next start.']}
];
function renderHandoff(){
 if(!handoff)return;
 const step=handoffSteps[handoffStep];handoff.dataset.step=String(handoffStep);
 handoff.querySelectorAll('[data-handoff-step]').forEach(b=>b.setAttribute('aria-pressed',String(Number(b.dataset.handoffStep)===handoffStep)));
 handoff.querySelector('[data-handoff-owner]').textContent=step.owner;
 handoff.querySelector('[data-handoff-title]').textContent=t(...step.title);
 handoff.querySelector('[data-handoff-description]').textContent=t(...step.copy);
 animateHandoff();
 handoff.querySelector('[data-handoff-next]').textContent=handoffStep===3?t('重新查看 ↺','Start again ↺'):t('下一步 →','Next step →');
}
if(handoff){
 handoff.addEventListener('click',e=>{const b=e.target.closest('[data-handoff-step],[data-handoff-next]');if(!b)return;handoffStep=b.hasAttribute('data-handoff-next')?(handoffStep+1)%4:Number(b.dataset.handoffStep);renderHandoff();});
 renderHandoff();
 document.getElementById('language').addEventListener('click',renderHandoff);
}
// Make the current section legible in the shared family navigation.
const sectionLinks=[...document.querySelectorAll('.desktop-nav a[href^="#"]')];
const anchors=sectionLinks.map(a=>document.querySelector(a.getAttribute('href'))).filter(Boolean);
if('IntersectionObserver' in window){
 const observer=new IntersectionObserver(entries=>{for(const entry of entries){if(!entry.isIntersecting)continue;sectionLinks.forEach(a=>{if(a.hash==='#'+entry.target.id)a.setAttribute('aria-current','location');else a.removeAttribute('aria-current')})}},{rootMargin:'-15% 0px -65% 0px'});
 anchors.forEach(a=>observer.observe(a));
}

// One-shot storyboards. Manual input cancels playback; hidden scenes suspend their clocks.
const storyFrames={
 installed:[{pending:false,confirm:null},{confirm:'uninstall'},{confirm:null,pending:true}],
 catalog:[{hide:false,query:'',confirm:null},{hide:true},{confirm:'download',step:0},{step:1},{step:2},{confirm:null,notice:'✓ .qlplugin → QuickLook PluginInstaller'}],
 logs:[{log:'config'},{log:'log'},{log:'config'}],
 repair:[{confirm:null,notice:'',result:null},{confirm:'cleanup'},{confirm:null,result:'cleanup'}]
};
function addStory(root,frames,apply){
 const bar=document.createElement('div');bar.className='demo-transport';
 bar.innerHTML='<div class="story-caption"><span class="story-dot"></span><span data-caption></span></div><div class="story-buttons"><button type="button" data-play></button><button type="button" data-replay></button></div>';
 root.after(bar);
 const c={index:0,playing:false,visible:false,manual:false,started:false,timer:null,remaining:2000,deadline:0};
 c.update=()=>{bar.querySelector('[data-caption]').textContent=c.takenOver?t('手动操作','Manual control'):t('操作演示','Walkthrough')+' · '+(c.index+1)+' / '+frames.length;bar.querySelector('[data-play]').textContent=c.playing?t('暂停','Pause'):reduceMotion()?t('下一帧','Next frame'):t('播放','Play');bar.querySelector('[data-play]').setAttribute('aria-pressed',String(c.playing));bar.querySelector('[data-replay]').textContent=t('重播 ↺','Replay ↺');bar.dataset.playing=String(c.playing);};
 const show=()=>{apply(frames[c.index]);c.update();};
 const schedule=()=>{
  clearTimeout(c.timer);if(!c.playing||!c.visible||document.hidden||reduceMotion())return;
  c.deadline=performance.now()+c.remaining;
  c.timer=setTimeout(()=>{c.remaining=2100;if(c.index===frames.length-1){c.playing=false;c.update();return;}c.index++;show();schedule();},c.remaining);
 };
 c.suspend=()=>{if(c.timer){c.remaining=Math.max(0,c.deadline-performance.now());clearTimeout(c.timer);c.timer=null;} root.getAnimations({subtree:true}).forEach(a=>a.pause());};
 c.resume=()=>{if(c.playing){root.getAnimations({subtree:true}).forEach(a=>a.play());schedule();}};
 bar.querySelector('[data-play]').addEventListener('click',()=>{c.manual=true;c.started=true;const takeover=c.takenOver;c.takenOver=false;if(reduceMotion()){c.index=takeover?0:(c.index+1)%frames.length;show();return;}if(takeover){c.index=0;c.remaining=2100;show();}if(c.playing){c.suspend();c.playing=false;}else{c.playing=true;if(c.index===frames.length-1){c.index=0;c.remaining=2100;show();}c.resume();}c.update();});
 bar.querySelector('[data-replay]').addEventListener('click',()=>{c.manual=true;c.started=true;c.takenOver=false;c.index=0;c.remaining=2100;c.playing=!reduceMotion();show();schedule();});
 root.addEventListener('pointerdown',()=>stopStory(root),true);root.addEventListener('keydown',()=>stopStory(root),true);
 const observer=new IntersectionObserver(([entry])=>{c.visible=entry.isIntersecting;if(c.visible){if(!c.started&&!c.manual&&!reduceMotion()){c.started=true;c.playing=true;show();}c.resume();}else c.suspend();c.update();},{threshold:.25});observer.observe(root);
 document.addEventListener('visibilitychange',()=>{if(document.hidden)c.suspend();else if(c.visible)c.resume();});
 matchMedia('(prefers-reduced-motion: reduce)').addEventListener('change',()=>{c.suspend();c.playing=false;c.update();});
 stories.set(root,c);c.update();return c;
}
for(const root of roots.filter(r=>r.dataset.workbench!=='hero')){
 addStory(root,storyFrames[root.dataset.workbench],frame=>{Object.assign(states.get(root),frame);render(root,false,frame.confirm?'confirm':frame.log?'log':'content');});
}
function animateHandoff(){
 const art=handoff.querySelector('.handoff-art');
 if(!art.querySelector('.handoff-route')){const route=document.createElement('div');route.className='handoff-route';route.innerHTML='<span>Wiki</span><span>Validate</span><span>Installer</span><span>Restart</span>';art.append(route);}
 art.querySelectorAll('.handoff-route span').forEach((el,i)=>el.classList.toggle('active',i===handoffStep));
 const file=art.querySelector('.handoff-file');file.style.setProperty('--station',handoffStep);
 tween(file,[{opacity:.4,translate:'-18px 8px'},{opacity:1,translate:'0 0'}],{duration:500});
 tween(art.querySelector('.handoff-check'),[{scale:.5},{scale:1}],{duration:350,delay:250});
}
if(handoff)addStory(handoff,[0,1,2,3],step=>{handoffStep=step;renderHandoff();});
document.getElementById('language').addEventListener('click',()=>{for(const c of stories.values())c.update();renderHandoff();});
