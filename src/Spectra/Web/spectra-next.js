'use strict';
(()=>{
 const icons={versions:'versions',instances:'cube',discover:'discover',profile:'profile',settings:'settings',themeStudio:'edit'};
 function navigation(){
  const pos=document.body.dataset.navigation||'top';
  const savedMode=localStorage.getItem('spectra.navigation.labels')||'both';
  const effectiveMode=(pos==='left'||pos==='right')?'icons':savedMode;
  document.body.dataset.navigationLabels=effectiveMode;
  for(const button of document.querySelectorAll('#navigation>button[data-page]')){
   const key=button.dataset.page;if(!icons[key]||key==='settings'||key==='themeStudio')continue;
   if(!button.dataset.originalLabel)button.dataset.originalLabel=button.textContent.trim();
   const title=SpectraAppearance.text(button.dataset.originalLabel);
   const stamp=effectiveMode+':'+title;
   if(button.dataset.labelStamp===stamp&&button.querySelector('.pixel-icon,span'))continue;
   button.dataset.labelStamp=stamp;button.title=title;button.setAttribute('aria-label',title);
   const html=(effectiveMode!=='text'?pixelIcon(icons[key]):'')+(effectiveMode!=='icons'?'<span class="nav-label">'+esc(title)+'</span>':'');
   if(button.innerHTML!==html)button.innerHTML=html;
  }
 }
 function size(value){
  const n=Math.max(75,Math.min(140,Number(value)||100));
  document.body.style.setProperty('--navigation-scale',String(n/100));
  document.body.style.setProperty('--navigation-font-size',(13*n/100)+'px');
  document.body.style.setProperty('--navigation-button-height',(42*n/100)+'px');
  document.body.style.setProperty('--navigation-padding',(10*n/100)+'px');
  document.body.style.setProperty('--navigation-icon-size',(16*n/100)+'px');
  return n;
 }
 size(localStorage.getItem('spectra.navigation.size'));

 const buttonStyleKey='spectra.buttonStyle.v1';
 const layoutViewKey='spectra.layoutView.v1';
 function applyButtonStyle(){
  const v=localStorage.getItem(buttonStyleKey)==='2d'?'2d':'3d';
  document.body.dataset.buttonStyle=v;
  return v;
 }
 function applyLayoutView(){
  const saved=localStorage.getItem(layoutViewKey);
  const v=saved==='showcase'?'showcase':'classic';
  document.body.dataset.layoutView=v;
  return v;
 }
 applyButtonStyle();
 applyLayoutView();
 window.addEventListener('storage',e=>{if(e.key===buttonStyleKey)applyButtonStyle();if(e.key===layoutViewKey){applyLayoutView();document.dispatchEvent(new CustomEvent('spectraViewModeChanged'));}});

 const systemSoundDefs=[
  ['notification','Уведомление чата и системы'],
  ['toast','Входящий звонок / важное уведомление'],
  ['ring','Гудок голосового звонка'],
  ['join','Подключение к звонку'],
  ['join-low','Выход из звонка'],
  ['toggle','Включение микрофона / звука'],
  ['toggle-low','Отключение микрофона / звука']
 ];

 const mount=SpectraAppearance.mount;
 SpectraAppearance.mount=host=>{
  mount(host);
  const attachNavControls=()=>{
   const target=host.querySelector('.navigation-previews');
   if(!target||host.querySelector('#navigationLabels'))return;
   const box=document.createElement('div');
   box.className='nav-custom-controls';
   box.innerHTML=`<label class="field"><span>Вид «Версий» и «Сборок»</span><select id="uiLayoutView" aria-label="Вид Версий и Сборок"><option value="classic">Классический</option><option value="showcase">Витринный (красивый)</option></select></label><label class="field"><span>Стиль кнопок</span><select id="uiButtonStyle" aria-label="Стиль кнопок"><option value="3d">3D (объёмные)</option><option value="2d">2D (плоские)</option></select></label><label class="field"><span>Вид кнопок хотбара (сверху/снизу)</span><select id="navigationLabels" aria-label="Вид хотбара"><option value="both">Иконки и текст</option><option value="text">Только текст</option><option value="icons">Только иконки</option></select></label><label class="field"><span>Масштаб хотбара <output id="navigationSizeOut"></output></span><input id="navigationButtonSize" type="range" min="75" max="140" step="5"></label>`;
   target.after(box);
   const layoutSel=box.querySelector('#uiLayoutView');
   layoutSel.value=applyLayoutView();
   layoutSel.onchange=()=>{localStorage.setItem(layoutViewKey,layoutSel.value);applyLayoutView();document.dispatchEvent(new CustomEvent('spectraViewModeChanged'));};
   const btnStyle=box.querySelector('#uiButtonStyle');
   btnStyle.value=applyButtonStyle();
   btnStyle.onchange=()=>{localStorage.setItem(buttonStyleKey,btnStyle.value);applyButtonStyle();};
   const slider=box.querySelector('#navigationButtonSize'),output=box.querySelector('#navigationSizeOut'),select=box.querySelector('#navigationLabels');
   slider.value=size(localStorage.getItem('spectra.navigation.size'));
   output.textContent=slider.value+'%';
   slider.oninput=()=>{output.textContent=size(slider.value)+'%';localStorage.setItem('spectra.navigation.size',slider.value);};
   select.value=localStorage.getItem('spectra.navigation.labels')||'both';
   select.onchange=()=>{localStorage.setItem('spectra.navigation.labels',select.value);navigation();};
  };
  const attachSystemSounds=()=>{
   const editor=host.querySelector('#appearanceEditor');
   if(!editor||editor.querySelector('#systemSoundsBox'))return;
   const wrap=document.createElement('div');
   wrap.id='systemSoundsBox';
   wrap.className='system-sounds-box';
   const drawSounds=()=>{
    const custom=state.systemSounds||{};
    wrap.innerHTML=`<h3>Системные звуки лаунчера</h3><p class="muted">Замените любой стандартный звук Spectra своим файлом (MP3, WAV или OGG).</p><div class="system-sounds-list">${systemSoundDefs.map(([key,label])=>`<div class="system-sound-row"><div class="system-sound-meta"><strong>${esc(label)}</strong><small>${custom[key]?'Свой звук ('+esc(custom[key])+')':'Стандартный звук Spectra'}</small></div><div class="system-sound-actions"><button type="button" data-sound-play="${key}" title="Прослушать">${pixelIcon('play')}</button><button type="button" data-sound-pick="${key}">Заменить…</button>${custom[key]?`<button type="button" data-sound-reset="${key}">Сбросить</button>`:''}</div></div>`).join('')}</div>`;
    wrap.querySelectorAll('[data-sound-play]').forEach(b=>b.onclick=()=>{
     const k=b.dataset.soundPlay;
     if(typeof SpectraSounds!=='undefined'){
      const a=new Audio(SpectraSounds.urlFor(k));a.volume=.6;a.play().catch(()=>{});
     }
    });
    wrap.querySelectorAll('[data-sound-pick]').forEach(b=>b.onclick=()=>run(async()=>{
     const next=await api('systemSound',{key:b.dataset.soundPick,operation:'pick'});
     if(next){updateState(next);drawSounds();toast('Системный звук заменён');}
    }));
    wrap.querySelectorAll('[data-sound-reset]').forEach(b=>b.onclick=()=>run(async()=>{
     const next=await api('systemSound',{key:b.dataset.soundReset,operation:'reset'});
     if(next){updateState(next);drawSounds();toast('Восстановлен стандартный звук');}
    }));
   };
   drawSounds();
   editor.append(wrap);
  };
  attachNavControls();
  attachSystemSounds();
  const choices=host.querySelector('.appearance-choices');
  if(choices)new MutationObserver(()=>{attachNavControls();attachSystemSounds();}).observe(choices,{childList:true});
 };

 new MutationObserver(navigation).observe(document.querySelector('#navigation'),{childList:true,subtree:true});
 new MutationObserver(navigation).observe(document.body,{attributes:true,attributeFilter:['data-language','data-navigation']});
 navigation();

 function depths(){
  const buttons=[...document.querySelectorAll('button')].filter(b=>!b.closest('#liveThemeEditor'));
  for(const b of buttons){
   const next=b.matches('.edition-switch>button.active,.editor-tabs button.active')?'pressed':b.closest('#navigation,.window-controls')||b.matches('.text-button,.modal-close,.banner-dismiss,#friendsClose,.emoji-grid button,.emoji-categories button,.gif-grid button,.chat-compose-actions>button,.friend-icon-btn,.beautiful-picker-item')?'flat':'raised';
   if(b.dataset.depth!==next)b.dataset.depth=next;
  }
 }
 let depthFrame=0;
 function queueDepths(){depths();if(!depthFrame)depthFrame=requestAnimationFrame(()=>{depthFrame=0;depths();});}
 new MutationObserver(queueDepths).observe(document.querySelector('#shell'),{childList:true,subtree:true});
 new MutationObserver(queueDepths).observe(document.body,{attributes:true,attributeFilter:['data-theme','data-interface-view','data-color-mode']});
 depths();

 document.addEventListener('keydown',event=>{if(event.ctrlKey&&event.shiftKey&&event.code==='KeyO'){event.preventDefault();if(typeof showWelcome==='function')showWelcome();return;}if(event.ctrlKey&&event.shiftKey&&event.code==='KeyW'){event.preventDefault();if(!state.profile||document.querySelector('.account-welcome'))return;const screen=document.createElement('div');screen.className='account-welcome account-connected';screen.innerHTML='<div class="welcome-card"><div class="boot-logo"><span class="spectra-logo"></span></div><div class="eyebrow">ДОБРО ПОЖАЛОВАТЬ</div><h1 data-no-i18n>'+esc(state.profile.name)+'</h1><button type="button" class="primary">Продолжить</button></div>';document.body.append(screen);screen.querySelector('button').onclick=()=>screen.remove();}});

 function syncSliderFill(el){
  if(!el||el.tagName!=='INPUT'||el.type!=='range')return;
  const min=Number(el.min===''?0:el.min),max=Number(el.max===''?100:el.max),val=Number(el.value);
  const pct=max>min?Math.max(0,Math.min(100,((val-min)/(max-min))*100)):0;
  el.style.setProperty('--slider-pct',pct.toFixed(2)+'%');
 }
 function syncAllSliders(){document.querySelectorAll('input[type="range"]').forEach(syncSliderFill);}
 document.addEventListener('input',e=>{if(e.target?.matches?.('input[type="range"]'))syncSliderFill(e.target);},true);
 document.addEventListener('change',e=>{if(e.target?.matches?.('input[type="range"]'))syncSliderFill(e.target);},true);
 new MutationObserver(syncAllSliders).observe(document.body,{childList:true,subtree:true});
 syncAllSliders();
})();
