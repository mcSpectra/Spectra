'use strict';
const SpectraPrism=(()=>{
 let selectedId='',prismView='instances',selectedJavaVer='',selectedBedrockId='';
 let verQuery='',verSnapshots=false,verBeta=false,verAlpha=false,brPreview=false,brLegacy=false,verLimit=32;
 const params=new URLSearchParams(location.search);
 const childMode=params.get('prismWindow')||'';
 const childInstanceId=params.get('instanceId')||'';
 const childInitialTab=params.get('tab')||'logs';
 const childPlayer=params.get('player')||'';
 const bgKey='spectra.prismBg.v1';

 const active=()=>document.body.dataset.theme==='prism'&&!document.body.dataset.customTheme;
 const grassSvg='<svg viewBox="0 0 64 64" width="56" height="56" aria-hidden="true"><rect width="64" height="64" rx="8" fill="#7a5538"/><rect x="10" y="36" width="8" height="8" fill="#5e4028"/><rect x="38" y="44" width="10" height="8" fill="#5e4028"/><rect x="22" y="50" width="8" height="8" fill="#5e4028"/><path d="M0 8a8 8 0 0 1 8-8h48a8 8 0 0 1 8 8v16H52v8H40V22H28v12H16V24H0z" fill="#93cf56"/></svg>';
 const prismIcon=inst=>image(inst?.icon)||grassSvg;

 const prismTabs=[
  ['logs','Журнал Minecraft','logs'],
  ['version','Версия','versions'],
  ['mods','Моды','mods'],
  ['resources','Наборы ресурсов','pack'],
  ['shaders','Наборы шейдеров','sun'],
  ['worlds','Миры','world'],
  ['servers','Серверы','server'],
  ['screenshots','Снимки экрана','shots'],
  ['settings','Параметры','settings'],
  ['instance-server','Сервер сборки','cube']
 ];

 // Custom Prism Background / Gradient persistence + chrome tinting
 function readBg(){
  try{
   const v=JSON.parse(localStorage.getItem(bgKey)||'{}');
   return {
    mode:['default','solid','gradient'].includes(v.mode)?v.mode:'default',
    color1:/^#[0-9a-f]{6}$/i.test(v.color1||'')?v.color1:'#1e2530',
    color2:/^#[0-9a-f]{6}$/i.test(v.color2||'')?v.color2:'#182b24',
    angle:Number.isFinite(Number(v.angle))?Math.max(0,Math.min(360,Number(v.angle))):135
   };
  }catch{return {mode:'default',color1:'#1e2530',color2:'#182b24',angle:135};}
 }
 function saveBg(bg){
  try{localStorage.setItem(bgKey,JSON.stringify(bg));}catch{}
  applyBg();
 }
 function applyBg(){
  const bg=readBg();
  if(!active()||bg.mode==='default'){
   document.body.style.removeProperty('--prism-custom-bg');
   document.body.style.removeProperty('--prism-tint-color');
   delete document.body.dataset.prismCustomBg;
  }else if(bg.mode==='solid'){
   document.body.style.setProperty('--prism-custom-bg',bg.color1);
   document.body.style.setProperty('--prism-tint-color',bg.color1);
   document.body.dataset.prismCustomBg='1';
  }else{
   document.body.style.setProperty('--prism-custom-bg',`linear-gradient(${bg.angle}deg, ${bg.color1}, ${bg.color2})`);
   document.body.style.setProperty('--prism-tint-color',bg.color1);
   document.body.dataset.prismCustomBg='1';
  }
 }
 window.addEventListener('storage',e=>{if(e.key===bgKey)applyBg();});

 // Mount Prism BG & Gradient settings inside Settings -> Appearance
 const origMount=SpectraAppearance.mount;
 SpectraAppearance.mount=host=>{
  origMount(host);
  const attachPrismBg=()=>{
   const editor=host.querySelector('#appearanceEditor');
   if(!editor)return;
   let box=editor.querySelector('#prismBgEditor');
   if(!box){
    box=document.createElement('div');
    box.id='prismBgEditor';
    box.className='prism-bg-editor';
    const anchor=editor.querySelector('.appearance-choices')||editor.querySelector('.form-grid');
    anchor?.after(box);
   }
   box.hidden=!active();
   if(box.hidden)return;
   const bg=readBg();
   box.innerHTML=`<h3>Фон и оттенки в режиме Prism</h3>
    <div class="prism-bg-row">
     <label>Тип фона
      <select id="prismBgMode">
       <option value="default" ${bg.mode==='default'?'selected':''}>Стандартный Windows</option>
       <option value="solid" ${bg.mode==='solid'?'selected':''}>Свой цвет</option>
       <option value="gradient" ${bg.mode==='gradient'?'selected':''}>Градиент</option>
      </select>
     </label>
     <label id="prismBgC1Wrap" ${bg.mode==='default'?'hidden':''}>Цвет 1 <input id="prismBgC1" type="color" value="${bg.color1}"></label>
     <label id="prismBgC2Wrap" ${bg.mode!=='gradient'?'hidden':''}>Цвет 2 <input id="prismBgC2" type="color" value="${bg.color2}"></label>
     <label id="prismBgAngleWrap" ${bg.mode!=='gradient'?'hidden':''}>Угол <input id="prismBgAngle" type="range" min="0" max="360" value="${bg.angle}"><output id="prismBgAngleOut">${bg.angle}°</output></label>
     <button type="button" id="prismBgReset">Сбросить</button>
    </div>`;
   const sync=()=>{
    const next={
     mode:box.querySelector('#prismBgMode').value,
     color1:box.querySelector('#prismBgC1').value,
     color2:box.querySelector('#prismBgC2').value,
     angle:Number(box.querySelector('#prismBgAngle').value)
    };
    box.querySelector('#prismBgC1Wrap').hidden=next.mode==='default';
    box.querySelector('#prismBgC2Wrap').hidden=next.mode!=='gradient';
    box.querySelector('#prismBgAngleWrap').hidden=next.mode!=='gradient';
    box.querySelector('#prismBgAngleOut').textContent=next.angle+'°';
    saveBg(next);
   };
   box.querySelector('#prismBgMode').onchange=sync;
   box.querySelector('#prismBgC1').oninput=sync;
   box.querySelector('#prismBgC2').oninput=sync;
   box.querySelector('#prismBgAngle').oninput=sync;
   box.querySelector('#prismBgReset').onclick=()=>{saveBg({mode:'default',color1:'#1e2530',color2:'#182b24',angle:135});attachPrismBg();};
  };
  attachPrismBg();
  new MutationObserver(attachPrismBg).observe(document.body,{attributes:true,attributeFilter:['data-theme']});
 };

 function selectedInstance(){
  const list=state.instances||[];
  if(!list.length)return null;
  return list.find(i=>i.id===selectedId)||list[0];
 }

 function openRealWindow(mode,instanceId='',tab='logs',title='Spectra',player=''){
  return run(()=>api('openPrismWindow',{mode,instanceId,tab,title,player}));
 }

 function toolbarMarkup(){
  const notifCount=$('#notificationCount');
  const countText=notifCount&&!notifCount.hidden?notifCount.textContent:'';
  const accName=state.profile?.name||'Войти';
  return `<header class="prism12-toolbar">
   <div class="prism-seg" role="tablist" aria-label="Разделы">
    <button type="button" class="prism-seg-btn ${prismView==='instances'?'active':''}" id="prismTabInstances">${pixelIcon('cube')}<span>Сборки</span></button>
    <button type="button" class="prism-seg-btn ${prismView==='versions'?'active':''}" id="prismTabVersions">${pixelIcon('versions')}<span>Версии</span></button>
   </div>
   <span class="prism-tool-sep"></span>
   <button type="button" class="prism-tool-btn" id="prismAdd">${pixelIcon('plus')}<span>Добавить экземпляр</span></button>
   <button type="button" class="prism-tool-btn" id="prismImport">${pixelIcon('down')}<span>Импорт</span></button>
   <button type="button" class="prism-tool-btn" id="prismGroups">${pixelIcon('folder')}<span>Группы</span></button>
   <span class="prism-tool-sep"></span>
   <button type="button" class="prism-tool-btn" id="prismDiscover">${pixelIcon('discover')}<span>Обзор</span></button>
   <button type="button" class="prism-tool-btn" id="prismSettings">${pixelIcon('settings')}<span>Параметры</span></button>
   <span class="prism-tool-spacer"></span>
   <button type="button" class="prism-tool-btn" id="prismNotifBtn" title="Уведомления">${pixelIcon('bell')}${countText?`<span class="prism-tool-badge">${esc(countText)}</span>`:''}</button>
   <button type="button" class="prism-tool-btn" id="prismFriendsBtn" title="Друзья и Чат">${pixelIcon('friends')}<span>Друзья</span></button>
   <button type="button" class="prism-tool-btn" id="prismAccountBtn" title="Аккаунт и профиль"><span class="prism-tool-face" id="prismAccountFace">${esc(accName[0]||'S')}</span><span data-no-i18n>${esc(accName)}</span></button>
  </header>`;
 }

 function bindToolbar(){
  $('#prismTabInstances').onclick=()=>{prismView='instances';page='instances';renderPrismMain();};
  $('#prismTabVersions').onclick=()=>{prismView='versions';page='versions';renderPrismVersions();};
  $('#prismAdd').onclick=()=>instanceModal();
  $('#prismImport').onclick=()=>importPackModal();
  $('#prismGroups').onclick=()=>groupsModal();
  $('#prismDiscover').onclick=()=>openRealWindow('discover','','','Обзор — Spectra');
  $('#prismSettings').onclick=()=>openRealWindow('settings','','','Настройки — Spectra');
  $('#prismMoreNews')?.addEventListener('click',()=>openRealWindow('discover','','','Обзор — Spectra'));
  $('#prismNotifBtn').onclick=e=>{e.stopPropagation();$('#notificationsButton')?.click();};
  $('#prismFriendsBtn').onclick=e=>{e.stopPropagation();$('#friendsButton')?.click();};
  $('#prismAccountBtn').onclick=e=>{e.stopPropagation();const m=$('#accountMenu');if(m)m.hidden=!m.hidden;};
  if(state.profile&&$('#prismAccountFace')&&typeof paintFace==='function')paintFace($('#prismAccountFace'),skinUrl(state.profile));
 }

 function renderPrismMain(){
  if(childMode)return true;
  if(!active())return false;
  if(prismView==='versions'){renderPrismVersions();return true;}
  if(page!=='instances')return false;
  applyBg();

  const list=state.instances||[];
  const current=selectedInstance();
  if(current)selectedId=current.id;
  const running=id=>state.running.includes(id);
  const collapsed=getCollapsedGroups();

  const allGroups=[...new Set([...(state.instanceGroups||[]),...list.map(i=>i.group).filter(Boolean)])];
  const groupsHtml=[];
  const tileHtml=i=>`<button type="button" class="prism-tile ${current?.id===i.id?'selected':''}" data-prism-id="${esc(i.id)}"><span class="prism-tile-icon">${prismIcon(i)}${running(i.id)?'<i class="prism-tile-running" title="Запущена"></i>':''}</span><span class="prism-tile-name" data-no-i18n>${esc(i.name)}</span></button>`;

  for(const g of allGroups){
   const items=list.filter(i=>i.group===g);
   if(!items.length)continue;
   groupsHtml.push(`<section class="prism-group-section ${collapsed.has(g)?'collapsed':''}" data-prism-group="${esc(g)}"><button type="button" class="prism-group-head" data-prism-toggle="${esc(g)}"><span class="prism-chevron">⌄</span><span data-no-i18n>${esc(g)}</span></button><div class="prism12-grid">${items.map(tileHtml).join('')}</div></section>`);
  }
  const ungrouped=list.filter(i=>!i.group||!allGroups.includes(i.group));
  if(ungrouped.length||!groupsHtml.length){
   groupsHtml.push(`<section class="prism-group-section ${collapsed.has('__ungrouped__')?'collapsed':''}" data-prism-group="__ungrouped__"><button type="button" class="prism-group-head" data-prism-toggle="__ungrouped__"><span class="prism-chevron">⌄</span><span>Без группы</span></button>${ungrouped.length?`<div class="prism12-grid">${ungrouped.map(tileHtml).join('')}</div>`:'<p class="muted" style="padding:12px 4px">Экземпляров пока нет. Нажмите «Добавить экземпляр» на верхней панели.</p>'}</section>`);
  }

  const selTime=current?playtimeText(playtimeFor('instance:'+current.id)):'';
  const totalTime=playtimeText(state.playtime?.totalSeconds);

  $('#main').innerHTML=`<div class="prism12-root">
   ${toolbarMarkup()}
   <div class="prism12-body">
    <div class="prism12-instances">${groupsHtml.join('')}</div>
    <aside class="prism12-widebar" aria-label="Действия экземпляра">
     ${current?`<div class="prism12-selected-card">
       <div class="prism12-selected-icon">${prismIcon(current)}</div>
       <div class="prism12-selected-name" data-no-i18n>${esc(current.name)}</div>
       <div class="prism12-selected-sub">MC ${esc(current.version)} · ${esc(current.loader==='vanilla'?'Vanilla':current.loader)}</div>
      </div>
      <button type="button" class="prism-wide-btn" id="prismLaunch" ${running(current.id)||busy.has(current.id)?'disabled':''}>${pixelIcon('play')}<span>${busy.has(current.id)?'Подготовка…':'Запустить'}</span></button>
      <button type="button" class="prism-wide-btn" id="prismStop" ${running(current.id)?'':'disabled'}>${pixelIcon('stop')}<span>Остановить</span></button>
      <button type="button" class="prism-wide-btn" id="prismMulti" data-multi="${esc(current.id)}">${pixelIcon('cube')}<span>Мультиклиент</span></button>
      <div class="prism-wide-sep"></div>
      <button type="button" class="prism-wide-btn" id="prismEdit">${pixelIcon('edit')}<span>Изменить</span></button>
      <button type="button" class="prism-wide-btn" id="prismChangeGroup">${pixelIcon('folder')}<span>Оформление и группа</span></button>
      <button type="button" class="prism-wide-btn" id="prismAutoVanilla">${pixelIcon('sparkle')}<span>${current.autoVanilla?'Автованилла (вкл)':'Сделать автованиллой'}</span></button>
      <button type="button" class="prism-wide-btn" id="prismFolder">${pixelIcon('home')}<span>Папка</span></button>
      <button type="button" class="prism-wide-btn" id="prismExport">${pixelIcon('down')}<span>Экспортировать</span></button>
      <button type="button" class="prism-wide-btn" id="prismCopy">${pixelIcon('pack')}<span>Копировать</span></button>
      <button type="button" class="prism-wide-btn" id="prismDelete">${pixelIcon('trash')}<span>Удалить</span></button>
      <button type="button" class="prism-wide-btn" id="prismShortcut">${pixelIcon('external')}<span>Создать ярлык</span></button>`
      :'<p class="muted" style="text-align:center;padding:24px 8px;font-size:12px">Выберите экземпляр</p>'}
    </aside>
   </div>
   <div class="prism12-newsbar">
    <span class="prism12-news-pill">Spectra · ${esc($('#installedVersion')?.textContent||'0.31.0')}</span>
    <button type="button" class="prism-tool-btn" id="prismMoreNews" style="height:24px!important;min-height:24px!important;font-size:11.5px!important">Обзор модпаков</button>
   </div>
   <footer class="prism12-statusbar">
    <span>${current?`Minecraft ${esc(current.version)} (${esc(current.loader)}), время игры ${esc(selTime)}`:'Готово'}</span>
    <div class="prism12-progress" id="prismProgress" ${prismProg.active?'':'hidden'}><span id="prismProgressText">${esc(prismProg.text)}</span><div class="prism12-progress-track ${prismProg.indeterminate?'indeterminate':''}"><div class="prism12-progress-fill" id="prismProgressFill" style="width:${prismProg.percent}%"></div></div></div>
    <span>Общее время игры: ${esc(totalTime)}</span>
   </footer>
  </div>`;

  bindToolbar();
  $$('[data-prism-toggle]').forEach(b=>b.onclick=()=>{
   const g=b.dataset.prismToggle,set=getCollapsedGroups();
   if(set.has(g))set.delete(g);else set.add(g);
   setCollapsedGroups(set);
   b.closest('.prism-group-section').classList.toggle('collapsed',set.has(g));
  });
  $$('.prism-tile').forEach(tile=>{
   tile.onclick=()=>{selectedId=tile.dataset.prismId;renderPrismMain();};
   tile.ondblclick=()=>{selectedId=tile.dataset.prismId;run(async()=>{await choose('',selectedId);await playAction(selectedId);});};
  });
  if(current){
   $('#prismLaunch').onclick=()=>run(async()=>{await choose('',current.id);await playAction(current.id);});
   $('#prismStop').onclick=()=>run(()=>api('stop',{instanceId:current.id}));
   $('#prismEdit').onclick=()=>openRealWindow('editor',current.id,'logs',`Окно консоли для ${current.name} — Spectra`);
   $('#prismChangeGroup').onclick=()=>instanceModal(current);
   $('#prismAutoVanilla').onclick=()=>run(async()=>{updateState(await api('toggleAutoVanilla',{instanceId:current.id,enabled:!current.autoVanilla}));renderPrismMain();toast(!current.autoVanilla?'Сборка добавлена в автованиллу':'Сборка убрана из автованиллы');});
   $('#prismFolder').onclick=()=>run(()=>api('openFolder',{instanceId:current.id,kind:'minecraft'}));
   $('#prismExport').onclick=()=>exportModal(current.id);
   $('#prismCopy').onclick=()=>SpectraInstanceTools.copyInstanceModal(current);
   $('#prismDelete').onclick=()=>confirmAction('Удалить сборку?','Будут удалены сборка, её миры и файлы.',async()=>{updateState(await api('deleteInstance',{instanceId:current.id}));selectedId='';renderPrismMain();});
   $('#prismShortcut').onclick=()=>SpectraInstanceTools.shortcutModal(current);
  }
  return true;
 }

 // Prism-native Versions tab (Grid + Right WideBar, supporting BOTH Java & Bedrock!)
 async function renderPrismVersions(){
  applyBg();
  const token=++viewSeq;
  const edition=localStorage.getItem('spectra.versionEdition')==='bedrock'?'bedrock':'java';
  const totalTime=playtimeText(state.playtime?.totalSeconds);
  $('#main').innerHTML=`<div class="prism12-root">${toolbarMarkup()}<div class="prism12-body"><div class="prism12-instances" id="prismVerGrid">${empty('Загрузка версий','Получаем список…')}</div><aside class="prism12-widebar" id="prismVerWide"></aside></div><footer class="prism12-statusbar"><span id="prismVerStatus">Версии Minecraft</span><div class="prism12-progress" id="prismProgress" ${prismProg.active?'':'hidden'}><span id="prismProgressText">${esc(prismProg.text)}</span><div class="prism12-progress-track ${prismProg.indeterminate?'indeterminate':''}"><div class="prism12-progress-fill" id="prismProgressFill" style="width:${prismProg.percent}%"></div></div></div><span>Общее время игры: ${esc(totalTime)}</span></footer></div>`;
  bindToolbar();

  if(edition==='bedrock'&&typeof SpectraBedrock!=='undefined'){
   await run(async()=>{
    await SpectraBedrock.load();
    if(token!==viewSeq)return;
    const pkgs=SpectraBedrock.visiblePackages(SpectraBedrock.quickOptions(''),'',brPreview,brLegacy);
    const allPkgs=SpectraBedrock.visiblePackages(
     (await SpectraBedrock.load()).available?[{...SpectraBedrock.latestPackage()},...((await SpectraBedrock.load()).installed||[]).map(p=>({...p,installed:true})),...((await SpectraBedrock.load()).available||[])]:[SpectraBedrock.latestPackage()],
     verQuery,brPreview,brLegacy
    );
    const installed=allPkgs.filter(p=>p.installed||p.latest);
    const catalogList=allPkgs.filter(p=>!p.installed&&!p.latest);
    if(!selectedBedrockId||!allPkgs.some(p=>p.id===selectedBedrockId))selectedBedrockId=installed[0]?.id||allPkgs[0]?.id||'latest';
    const cur=allPkgs.find(p=>p.id===selectedBedrockId)||allPkgs[0];

    const tile=p=>`<button type="button" class="prism-tile ${cur?.id===p.id?'selected':''}" data-pbr-id="${esc(p.id)}"><span class="prism-tile-icon"><img src="assets/edition-bedrock.svg" alt=""></span><span class="prism-tile-name" data-no-i18n>${esc(p.version)}</span></button>`;
    $('#prismVerGrid').innerHTML=`<div class="prism-ver-filters">
      <div class="prism-seg"><button type="button" class="prism-seg-btn" data-pver-ed="java">Java Edition</button><button type="button" class="prism-seg-btn active" data-pver-ed="bedrock">Bedrock Edition</button></div>
      <input id="pverSearch" type="search" value="${esc(verQuery)}" placeholder="Поиск Bedrock…">
      <label class="prism-ver-chip"><input type="checkbox" id="pbrPreview" ${brPreview?'checked':''}> Preview</label>
      <label class="prism-ver-chip"><input type="checkbox" id="pbrLegacy" ${brLegacy?'checked':''}> Win10</label>
     </div>
     <section class="prism-group-section"><div class="prism-group-head"><span>Установленные / Последняя (${installed.length})</span></div><div class="prism12-grid">${installed.slice(0,verLimit).map(tile).join('')}</div></section>
     <section class="prism-group-section"><div class="prism-group-head"><span>Каталог Bedrock (${catalogList.length})</span></div><div class="prism12-grid">${catalogList.slice(0,verLimit).map(tile).join('')||'<p class="muted">Нет версий</p>'}</div>${catalogList.length>verLimit?'<button type="button" id="pbrMore" style="margin-top:12px">Показать ещё</button>':''}</section>`;

    $('#prismVerWide').innerHTML=cur?`<div class="prism12-selected-card">
      <div class="prism12-selected-icon"><img src="assets/edition-bedrock.svg" alt=""></div>
      <div class="prism12-selected-name" data-no-i18n>Minecraft ${esc(cur.version)}</div>
      <div class="prism12-selected-sub">${esc(SpectraBedrock.editionName(cur))}${cur.format?' · '+esc(cur.format):''}</div>
     </div>
     <button type="button" class="prism-wide-btn" id="pbrPlay">${pixelIcon(state.bedrockRunning?'stop':cur.installed||cur.latest?'play':'download')}<span>${state.bedrockRunning?'Остановить':cur.installed||cur.latest?'Запустить':'Скачать версию'}</span></button>
     ${(cur.installed&&!cur.latest)||cur.id?.startsWith('import:')?`<button type="button" class="prism-wide-btn" id="pbrDel">${pixelIcon('trash')}<span>Удалить</span></button>`:''}
     <div class="prism-wide-sep"></div>
     <button type="button" class="prism-wide-btn" id="pbrAddons">${pixelIcon('mods')}<span>Дополнения Bedrock</span></button>
     <button type="button" class="prism-wide-btn" id="pbrImport">${pixelIcon('down')}<span>Импорт APPX</span></button>
     <button type="button" class="prism-wide-btn" id="pbrStore">${pixelIcon('external')}<span>Microsoft Store</span></button>
     <button type="button" class="prism-wide-btn" id="pbrRefresh">${pixelIcon('refresh')}<span>Обновить список</span></button>`
     :'<p class="muted" style="text-align:center;padding:24px">Выберите версию</p>';

    $$('[data-pver-ed]').forEach(b=>b.onclick=()=>{localStorage.setItem('spectra.versionEdition',b.dataset.pverEd);renderPrismVersions();});
    $('#pverSearch').oninput=e=>{verQuery=e.target.value;renderPrismVersions();};
    $('#pbrPreview').onchange=e=>{brPreview=e.target.checked;renderPrismVersions();};
    $('#pbrLegacy').onchange=e=>{brLegacy=e.target.checked;renderPrismVersions();};
    $('#pbrMore')?.addEventListener('click',()=>{verLimit+=32;renderPrismVersions();});
    $$('[data-pbr-id]').forEach(t=>{t.onclick=()=>{selectedBedrockId=t.dataset.pbrId;renderPrismVersions();};t.ondblclick=()=>{selectedBedrockId=t.dataset.pbrId;run(async()=>{await SpectraBedrock.select(cur);await SpectraBedrock.launch(cur.id);});};});
    $('#pbrPlay')?.addEventListener('click',()=>run(async()=>{await SpectraBedrock.select(cur);await SpectraBedrock.launch(cur.id);}));
    $('#pbrDel')?.addEventListener('click',()=>confirmAction('Удалить версию Bedrock?','Клиент будет удалён из Windows.',async()=>{updateState(await api('bedrockDeleteVersion',{id:cur.id}));renderPrismVersions();}));
    $('#pbrAddons')?.addEventListener('click',()=>openRealWindow('discover','','','Дополнения — Spectra'));
    $('#pbrImport')?.addEventListener('click',()=>run(async()=>{const p=await api('bedrockImport');if(p){toast('Пакет добавлен: '+p.version);renderPrismVersions();}}));
    $('#pbrStore')?.addEventListener('click',()=>run(()=>api('bedrockStore')));
    $('#pbrRefresh')?.addEventListener('click',()=>run(async()=>{await SpectraBedrock.load(true);renderPrismVersions();}));
    if($('#prismVerStatus'))$('#prismVerStatus').textContent=`Bedrock Edition · ${cur?.version||''}`;
   });
   return;
  }

  // Java Edition in Prism Grid + WideBar style!
  await run(async()=>{
   const [,installedJava]=await Promise.all([getVersions(),api('installedJava').catch(()=>[])]);
   if(token!==viewSeq)return;
   const installedIds=new Set(Array.isArray(installedJava)?installedJava:[]);
   const q=verQuery.trim().toLowerCase();
   const filtered=versions.filter(v=>v.id.toLowerCase().includes(q)&&(v.type==='release'||v.type==='snapshot'&&verSnapshots||v.type==='old_beta'&&verBeta||v.type==='old_alpha'&&verAlpha));
   const installed=versions.filter(v=>installedIds.has(v.id)&&v.id.toLowerCase().includes(q));
   const available=filtered.filter(v=>!installedIds.has(v.id));
   if(!selectedJavaVer||!versions.some(v=>v.id===selectedJavaVer))selectedJavaVer=installed[0]?.id||available[0]?.id||'';
   const cur=versions.find(v=>v.id===selectedJavaVer)||installed[0]||available[0];
   const isInst=cur&&installedIds.has(cur.id);
   const isRun=cur&&state.running.includes('vanilla')&&state.runningVersions?.vanilla===cur.id;
   const autoPacks=(state.instances||[]).filter(i=>i.autoVanilla);
   const chosenPack=cur?(state.versionAutoVanilla||{})[cur.id]||'':'';
   const typeLabel=t=>t==='release'?'RELEASE':t==='snapshot'?'SNAPSHOT':t==='old_beta'?'BETA':'ALPHA';

   const tile=v=>`<button type="button" class="prism-tile ${cur?.id===v.id?'selected':''}" data-pjava-id="${esc(v.id)}"><span class="prism-tile-icon">${versionArt[v.id]?image(versionArt[v.id]):grassSvg}${state.running.includes('vanilla')&&state.runningVersions?.vanilla===v.id?'<i class="prism-tile-running"></i>':''}</span><span class="prism-tile-name" data-no-i18n>${esc(v.id)}</span></button>`;

   $('#prismVerGrid').innerHTML=`<div class="prism-ver-filters">
     <div class="prism-seg"><button type="button" class="prism-seg-btn active" data-pver-ed="java">Java Edition</button><button type="button" class="prism-seg-btn" data-pver-ed="bedrock">Bedrock Edition</button></div>
     <input id="pverSearch" type="search" value="${esc(verQuery)}" placeholder="Поиск версии Java…">
     <label class="prism-ver-chip"><input type="checkbox" id="pjSnap" ${verSnapshots?'checked':''}> Снапшоты</label>
     <label class="prism-ver-chip"><input type="checkbox" id="pjBeta" ${verBeta?'checked':''}> Бета</label>
     <label class="prism-ver-chip"><input type="checkbox" id="pjAlpha" ${verAlpha?'checked':''}> Альфа</label>
    </div>
    <section class="prism-group-section"><div class="prism-group-head"><span>Установленные (${installed.length})</span></div><div class="prism12-grid">${installed.slice(0,verLimit).map(tile).join('')||'<p class="muted" style="grid-column:1/-1">Установленных версий пока нет</p>'}</div></section>
    <section class="prism-group-section"><div class="prism-group-head"><span>Каталог Java (${available.length})</span></div><div class="prism12-grid">${available.slice(0,verLimit).map(tile).join('')||'<p class="muted">Не найдено</p>'}</div>${available.length>verLimit?'<button type="button" id="pjMore" style="margin-top:12px">Показать ещё</button>':''}</section>`;

   $('#prismVerWide').innerHTML=cur?`<div class="prism12-selected-card">
     <div class="prism12-selected-icon">${versionArt[cur.id]?image(versionArt[cur.id]):grassSvg}</div>
     <div class="prism12-selected-name" data-no-i18n>Minecraft ${esc(cur.id)}</div>
     <div class="prism12-selected-sub">${typeLabel(cur.type)} · ${date(cur.releaseTime)}</div>
     ${isInst?`<div class="prism12-selected-sub">Время игры: ${playtimeText(playtimeFor('version:'+cur.id))}</div>`:''}
    </div>
    <button type="button" class="prism-wide-btn" id="pjPlay">${pixelIcon(isRun?'stop':isInst?'play':'download')}<span>${isRun?'Остановить':isInst?'Запустить':'Скачать версию'}</span></button>
    ${isInst?`<div class="prism-ver-auto-box"><label for="pjAutoVanilla">Автованилла сборка</label><select id="pjAutoVanilla"><option value="" ${!chosenPack?'selected':''}>Обычная (Vanilla)</option>${autoPacks.map(p=>`<option value="${esc(p.id)}" ${chosenPack===p.id?'selected':''}>${esc(p.name)} (${esc(p.loader)})</option>`).join('')}</select></div>
    <button type="button" class="prism-wide-btn" id="pjDel">${pixelIcon('trash')}<span>Удалить версию</span></button>`:''}`
    :'<p class="muted" style="text-align:center;padding:24px">Выберите версию</p>';

   $$('[data-pver-ed]').forEach(b=>b.onclick=()=>{localStorage.setItem('spectra.versionEdition',b.dataset.pverEd);renderPrismVersions();});
   $('#pverSearch').oninput=e=>{verQuery=e.target.value;renderPrismVersions();};
   $('#pjSnap').onchange=e=>{verSnapshots=e.target.checked;renderPrismVersions();};
   $('#pjBeta').onchange=e=>{verBeta=e.target.checked;renderPrismVersions();};
   $('#pjAlpha').onchange=e=>{verAlpha=e.target.checked;renderPrismVersions();};
   $('#pjMore')?.addEventListener('click',()=>{verLimit+=32;renderPrismVersions();});
   $$('[data-pjava-id]').forEach(t=>{
    t.onclick=()=>{selectedJavaVer=t.dataset.pjavaId;renderPrismVersions();};
    t.ondblclick=()=>{selectedJavaVer=t.dataset.pjavaId;if(installedIds.has(selectedJavaVer))run(async()=>{await choose(selectedJavaVer,'');await launch('vanilla');});};
   });
   $('#pjAutoVanilla')?.addEventListener('change',e=>run(async()=>{
    updateState(await api('setVersionAutoVanilla',{version:cur.id,instanceId:e.target.value}));
    toast(e.target.value?'Автованилла назначена на '+cur.id:'Версия '+cur.id+' переключена на Vanilla');
   }));
   $('#pjPlay')?.addEventListener('click',()=>run(async()=>{
    if(isInst){await choose(cur.id,'');await launch('vanilla');}
    else{const b=$('#pjPlay');b.disabled=true;try{updateState(await api('installVersion',{version:cur.id}));toast('Версия установлена');renderPrismVersions();}finally{if(b.isConnected)b.disabled=false;}}
   }));
   $('#pjDel')?.addEventListener('click',()=>confirmAction('Удалить Minecraft '+cur.id+'?','Миры и сборки сохранятся.',async()=>{updateState(await api('deleteVersion',{version:cur.id}));renderPrismVersions();}));
   if($('#prismVerStatus'))$('#prismVerStatus').textContent=cur?`Minecraft ${cur.id} (${typeLabel(cur.type)})`:'Java Edition';
   if(!Object.keys(versionArt).length)api('artwork').then(art=>{if(art&&Object.keys(art).length){versionArt=art;if(token===viewSeq&&prismView==='versions')renderPrismVersions();}}).catch(()=>{});
  });
 }

 // REAL OS CHILD WINDOW BOOTSTRAP
 async function bootChildWindow(){
  document.body.classList.add('prism-child-window');
  document.body.classList.remove('entry-mode');
  document.body.dataset.theme='prism';
  applyBg();
  $('#updateScreen').hidden=true;
  $('#boot').hidden=true;
  $('#shell').hidden=false;

  const s=await api('state');
  updateState(s);

  if(childMode==='settings'){page='settings';await renderSettings();return;}
  if(childMode==='versions'){page='versions';await origRenderVersions();return;}
  if(childMode==='discover'){page='discover';await renderDiscover();return;}
  if(childMode==='profile'){
   page='profile';
   if(childPlayer){
    try{const found=await api('player',{name:childPlayer});renderProfile(found);return;}catch{}
   }
   await renderProfile();
   return;
  }

  page='instances';
  editorId=childInstanceId;
  editorTab=childInitialTab||'logs';
  renderChildEditor();
 }

 function renderChildEditor(){
  const inst=findInstance(editorId);
  if(!inst){$('#main').innerHTML='<p style="padding:24px">Экземпляр не найден.</p>';return;}
  const isRunning=state.running.includes(inst.id);
  $('#main').innerHTML=`<div class="prism-child-shell">
   <div class="prism-child-body">
    <aside class="prism-child-sidebar" role="tablist">
     ${prismTabs.map(([id,label,ic])=>`<button type="button" class="prism-sidebar-btn ${editorTab===id?'active':''}" data-child-tab="${id}">${pixelIcon(ic)}<span>${label}</span></button>`).join('')}
    </aside>
    <div class="prism-child-content" id="editorContent"></div>
   </div>
   <footer class="prism-child-footer">
    <button type="button" id="prismChildIdentity">${pixelIcon('edit')} Оформление</button>
    <span class="prism-tool-spacer"></span>
    <button type="button" id="prismChildLaunch" class="primary" ${isRunning?'disabled':''}>${pixelIcon('play')} Запустить</button>
    <button type="button" id="prismChildStop" ${isRunning?'':'disabled'}>${pixelIcon('stop')} Остановить</button>
    <button type="button" id="prismChildClose">Закрыть</button>
   </footer>
  </div>`;

  $$('[data-child-tab]').forEach(b=>b.onclick=async()=>{
   if(!await leaveSettings())return;
   editorTab=b.dataset.childTab;
   $$('[data-child-tab]').forEach(x=>x.classList.toggle('active',x.dataset.childTab===editorTab));
   renderEditorBody(inst,++viewSeq);
  });
  $('#prismChildIdentity').onclick=()=>instanceModal(inst);
  $('#prismChildLaunch').onclick=()=>launch(inst.id);
  $('#prismChildStop').onclick=()=>run(()=>api('stop',{instanceId:inst.id}));
  $('#prismChildClose').onclick=()=>api('window',{command:'close'});
  renderEditorBody(inst,++viewSeq);
 }

 // Hook main app functions
 const origRenderInstances=renderInstances;
 renderInstances=()=>{if(!renderPrismMain())origRenderInstances();};

 const origRenderVersions=renderVersions;
 renderVersions=async()=>{
  if(active()&&!childMode){
   prismView='versions';
   await renderPrismVersions();
   return;
  }
  return origRenderVersions();
 };

 const origOpenEditor=openEditor;
 openEditor=async(id,tab)=>{
  if(childMode==='editor'){editorId=id;editorTab=tab;renderChildEditor();return;}
  if(active()&&id!=='vanilla'){
   const inst=findInstance(id);
   await openRealWindow('editor',id,tab||'logs',`Окно консоли для ${inst?.name||id} — Spectra`);
   return;
  }
  return origOpenEditor(id,tab);
 };

 const origRenderEditor=renderEditor;
 renderEditor=async()=>{
  if(childMode==='editor'){renderChildEditor();return;}
  return origRenderEditor();
 };

 const origNavigate=navigate;
 navigate=async target=>{
  if(active()&&!childMode){
   if(target==='versions'){prismView='versions';page='versions';await renderPrismVersions();return;}
   if(target==='instances'){prismView='instances';page='instances';renderPrismMain();return;}
   const titles={discover:'Обзор — Spectra',settings:'Настройки — Spectra',profile:'Профиль — Spectra'};
   await openRealWindow(target,'','',titles[target]||'Spectra');
   return;
  }
  return origNavigate(target);
 };

 const prismProg={active:false,text:'',percent:0,indeterminate:false};
 function paintPrismProgress(){
  const host=$('#prismProgress'),txt=$('#prismProgressText'),fill=$('#prismProgressFill');
  if(!host)return;
  host.hidden=!prismProg.active;
  if(txt)txt.textContent=prismProg.text;
  const track=host.querySelector('.prism12-progress-track');
  track?.classList.toggle('indeterminate',prismProg.indeterminate);
  if(fill)fill.style.width=prismProg.percent+'%';
 }

 // Sync state from child windows & progress events back to main window
 window.chrome?.webview?.addEventListener('message',e=>{
  const m=e.data;
  if(m?.type==='progress'){
   const pct=Math.max(0,Math.min(100,Number(m.percent)||0));
   const sizePart=m.downloadedBytes!=null?' · '+bytes(m.downloadedBytes)+(m.totalBytes>0?' / '+bytes(m.totalBytes):''):'';
   prismProg.active=true;
   prismProg.text=(m.message||'Загрузка…')+sizePart;
   prismProg.percent=pct;
   prismProg.indeterminate=m.indeterminate===true||!(pct>0);
   paintPrismProgress();
   return;
  }
  if(m?.type==='transferComplete'||m?.type==='started'||m?.type==='exited'){
   prismProg.active=false;prismProg.text='';prismProg.percent=0;prismProg.indeterminate=false;
   paintPrismProgress();
   return;
  }
  if(m?.type==='prismExitToSettings'&&m.state){
   const appObj=typeof m.state.appearance==='string'?JSON.parse(m.state.appearance):m.state.appearance;
   if(appObj)SpectraAppearance.apply(appObj);
   wasPrismActive=false;
   prismView='instances';
   updateState(m.state);
   applyBg();
   origNavigate('settings');
   return;
  }
  if(m?.type==='prismSyncState'&&m.state){
   const appObj=typeof m.state.appearance==='string'?JSON.parse(m.state.appearance):m.state.appearance;
   if(appObj)SpectraAppearance.apply(appObj);
   updateState(m.state);
   applyBg();
   if(page==='instances'&&prismView==='instances')renderInstances();
  }
 });

 let wasPrismActive=active();
 new MutationObserver(()=>{
  // Custom Spectra themes do not run inside Prism mode — return to Spectra mode automatically
  if(document.body.dataset.customTheme&&document.body.dataset.theme==='prism'){
   const cfg=SpectraAppearance.themeConfig?.();
   if(cfg){cfg.theme='dark';SpectraAppearance.apply(cfg);SpectraAppearance.save?.();}
   return;
  }
  const nowActive=active();
  applyBg();
  if(nowActive&&!childMode){
   if(!wasPrismActive&&page!=='instances'){
    prismView='instances';
    page='instances';
    editorId=null;
    renderPrismMain();
   }else if(page==='instances'&&prismView==='instances'&&!$('.prism12-root')){
    renderPrismMain();
   }
  }else if(!nowActive&&wasPrismActive&&!childMode){
   prismView='instances';
   if(page==='instances')origRenderInstances();
  }
  wasPrismActive=nowActive;
 }).observe(document.body,{attributes:true,attributeFilter:['data-theme','data-custom-theme']});

 applyBg();
 if(childMode){
  setTimeout(()=>run(bootChildWindow),0);
 }

 return{render:renderPrismMain,openWindow:openRealWindow,isChild:()=>!!childMode,isActive:()=>active()&&!childMode,applyBg};
})();
