'use strict';
window.SpectraBeautiful=(()=>{
 let selectedJavaVersion=null;
 let selectedBedrockId=null;
 let selectedInstanceId=null;

 function active(){
  return document.body.dataset.layoutView==='showcase'&&document.body.dataset.theme!=='prism';
 }

 function lastPlayedKey(prefix){
  const items=(state.playtime?.items||[]).filter(e=>e&&typeof e.key==='string'&&e.key.startsWith(prefix)&&(e.seconds>0||e.lastPlayed));
  if(!items.length)return null;
  items.sort((a,b)=>{
   const ta=a.lastPlayed?Date.parse(a.lastPlayed)||0:0;
   const tb=b.lastPlayed?Date.parse(b.lastPlayed)||0:0;
   if(tb!==ta)return tb-ta;
   return (b.seconds||0)-(a.seconds||0);
  });
  return items[0].key.slice(prefix.length);
 }

 function pickJavaVersion(list,installedIds){
  if(selectedJavaVersion&&list.some(v=>v.id===selectedJavaVersion))return list.find(v=>v.id===selectedJavaVersion);
  const lp=lastPlayedKey('version:');
  if(lp&&installedIds.has(lp)&&list.some(v=>v.id===lp))return list.find(v=>v.id===lp);
  if(state.selection?.version&&installedIds.has(state.selection.version)&&list.some(v=>v.id===state.selection.version))return list.find(v=>v.id===state.selection.version);
  const latestInstalled=list.find(v=>installedIds.has(v.id));
  if(latestInstalled)return latestInstalled;
  return list.find(v=>v.type==='release')||list[0]||null;
 }

 function setJavaVersion(id){selectedJavaVersion=id;}
 function setBedrockId(id){selectedBedrockId=id;}
 function setInstanceId(id){selectedInstanceId=id;}

 function typeLabel(t){
  return t==='release'?'RELEASE':t==='snapshot'?'SNAPSHOT':t==='old_beta'?'BETA':'ALPHA';
 }

 function renderJavaBanner(host,list,installedIds,callbacks){
  if(!host)return;
  const v=pickJavaVersion(list,installedIds);
  if(!v){host.innerHTML='';return;}
  selectedJavaVersion=v.id;
  const isInstalled=installedIds.has(v.id);
  const autoPacks=(state.instances||[]).filter(i=>i.autoVanilla);
  const chosenPackId=(state.versionAutoVanilla||{})[v.id]||'';
  const art=versionArt[v.id]||'';
  const isRunning=state.running.includes('vanilla')&&state.runningVersions?.vanilla===v.id;
  const playLabel=isRunning?`${pixelIcon('stop')} Остановить`:isInstalled?`${pixelIcon('play')} Играть`:`${pixelIcon('download')} Скачать версию`;

  host.innerHTML=`<div class="beautiful-hero" id="beautifulVersionBanner">
   <div class="beautiful-hero-backdrop">${art?image(art):'<img src="assets/terrain.svg" alt="">'}</div>
   <div class="beautiful-hero-scrim"></div>
   <div class="beautiful-hero-top">
    ${typeof SpectraBedrock!=='undefined'?SpectraBedrock.switcher('java'):''}
    <div class="beautiful-hero-tools">
     ${isInstalled?'<span class="pill">Установлена</span>':'<span class="pill">Не установлена</span>'}
    </div>
   </div>
   <div class="beautiful-hero-body">
    <div class="beautiful-hero-title-row">
     <h2 data-no-i18n>Minecraft ${esc(v.id)}</h2>
     <span class="pill pill-${esc(v.type)}">${typeLabel(v.type)}</span>
    </div>
    <div class="beautiful-hero-meta">
     <span>${date(v.releaseTime)}</span>
     <span class="dot-sep">·</span>
     <span>Время игры: <strong data-playtime="version:${esc(v.id)}">${playtimeText(playtimeFor('version:'+v.id))}</strong></span>
    </div>
    <div class="beautiful-hero-selector">
     <div class="auto-vanilla-box" title="Автованилла сборка для этой версии">
      ${pixelIcon('sparkle')}
      <select id="bannerAutoVanilla" aria-label="Сборка автованиллы" ${isInstalled?'':'disabled'}>
       <option value="" ${!chosenPackId?'selected':''}>Автованилла: Обычная (Vanilla)</option>
       ${autoPacks.map(p=>`<option value="${esc(p.id)}" ${chosenPackId===p.id?'selected':''}>${esc(p.name)} (${esc(p.loader)})</option>`).join('')}
      </select>
     </div>
    </div>
    <div class="beautiful-hero-actions">
     <button type="button" class="primary beautiful-play-btn" id="bannerJavaPlay">${playLabel}</button>
     ${isInstalled?`<button type="button" class="beautiful-delete-btn" id="bannerJavaDelete" title="Удалить версию">${pixelIcon('trash')} Удалить</button>`:''}
    </div>
   </div>
  </div>`;

  if(typeof SpectraBedrock!=='undefined')SpectraBedrock.bindSwitcher();
  host.querySelector('#bannerAutoVanilla')?.addEventListener('change',e=>{
   const packId=e.target.value;
   run(async()=>{
    updateState(await api('setVersionAutoVanilla',{version:v.id,instanceId:packId}));
    toast(packId?'Автованилла сборка назначена на '+v.id:'Версия '+v.id+' переключена на обычную Vanilla');
    callbacks.onRefresh?.();
   });
  });
  host.querySelector('#bannerJavaPlay')?.addEventListener('click',()=>{
   callbacks.onPlay?.(v.id,isInstalled,host.querySelector('#bannerJavaPlay'));
  });
  host.querySelector('#bannerJavaDelete')?.addEventListener('click',()=>{
   callbacks.onDelete?.(v.id);
  });
 }

 function pickBedrockPackage(pkgs){
  if(selectedBedrockId&&pkgs.some(p=>p.id===selectedBedrockId))return pkgs.find(p=>p.id===selectedBedrockId);
  if(state.selection?.bedrockId&&pkgs.some(p=>p.id===state.selection.bedrockId))return pkgs.find(p=>p.id===state.selection.bedrockId);
  const installed=pkgs.find(p=>p.installed&&!p.latest);
  if(installed)return installed;
  return pkgs.find(p=>p.latest)||pkgs[0]||null;
 }

 function renderBedrockBanner(host,pkgs,callbacks){
  if(!host)return;
  const p=pickBedrockPackage(pkgs);
  if(!p){host.innerHTML='';return;}
  selectedBedrockId=p.id;
  const canDelete=(p.installed&&!p.latest)||p.id.startsWith('import:');
  const badge=p.preview?'PREVIEW':p.legacy?'WIN10':'RELEASE';
  const badgeClass=p.preview?'pill-snapshot':p.legacy?'pill-old_beta':'pill-release';
  const playText=state.bedrockRunning?`${pixelIcon('stop')} Остановить`:p.latest?(p.updateAvailable?`${pixelIcon('download')} Обновить`:p.installed?`${pixelIcon('play')} Играть`:`${pixelIcon('download')} Установить`):p.installed?`${pixelIcon('play')} Играть`:`${pixelIcon('download')} Скачать версию`;

  host.innerHTML=`<div class="beautiful-hero" id="beautifulVersionBanner">
   <div class="beautiful-hero-backdrop"><img src="assets/terrain.svg" alt=""></div>
   <div class="beautiful-hero-scrim"></div>
   <div class="beautiful-hero-top">
    ${typeof SpectraBedrock!=='undefined'?SpectraBedrock.switcher('bedrock'):''}
    <div class="beautiful-hero-tools">
     ${p.format?`<span class="pill">${esc(p.format)}</span>`:''}
     <span class="pill">${p.installed?'Установлена':'Не установлена'}</span>
    </div>
   </div>
   <div class="beautiful-hero-body">
    <div class="beautiful-hero-title-row">
     <h2 data-no-i18n>Minecraft ${esc(p.version)}</h2>
     <span class="pill ${badgeClass}">${badge}</span>
    </div>
    <div class="beautiful-hero-meta">
     <span>${esc(SpectraBedrock.editionName(p))}</span>
     <span class="dot-sep">·</span>
     <span>Время игры: <strong data-playtime="bedrock">${playtimeText(playtimeFor('bedrock'))}</strong></span>
    </div>
    <div class="beautiful-hero-actions">
     <button type="button" class="primary beautiful-play-btn" id="bannerBedrockPlay">${playText}</button>
     ${canDelete?`<button type="button" class="beautiful-delete-btn" id="bannerBedrockDelete" title="Удалить версию">${pixelIcon('trash')} Удалить</button>`:''}
    </div>
   </div>
  </div>`;

  if(typeof SpectraBedrock!=='undefined')SpectraBedrock.bindSwitcher();
  host.querySelector('#bannerBedrockPlay')?.addEventListener('click',()=>callbacks.onPlay?.(p));
  host.querySelector('#bannerBedrockDelete')?.addEventListener('click',()=>callbacks.onDelete?.(p));
 }

 function pickInstance(preferredId){
  const list=state.instances||[];
  if(!list.length)return null;
  if(preferredId&&list.some(i=>i.id===preferredId))return list.find(i=>i.id===preferredId);
  if(selectedInstanceId&&list.some(i=>i.id===selectedInstanceId))return list.find(i=>i.id===selectedInstanceId);
  if(state.selection?.instanceId&&list.some(i=>i.id===state.selection.instanceId))return list.find(i=>i.id===state.selection.instanceId);
  const lp=lastPlayedKey('instance:');
  if(lp&&list.some(i=>i.id===lp))return list.find(i=>i.id===lp);
  return list[0];
 }

 function renderInstancesPage(preferredId){
  const inst=pickInstance(preferredId);
  const actionsHtml=`<button id="manageGroups">${pixelIcon('folder')} Группы</button><button id="importPack">${pixelIcon('down')} Импорт модпака</button><button class="primary" id="createInstance">${pixelIcon('plus')} Создать сборку</button>`;
  if(!inst){
   $('#main').innerHTML=`<section class="instances-page">${heading('ТВОЯ КОЛЛЕКЦИЯ','Сборки',actionsHtml)}<div class="panel">${empty('Первое приключение ещё впереди','Создайте сборку или импортируйте готовый модпак.')}</div></section>`;
   $('#createInstance').onclick=()=>instanceModal();
   $('#manageGroups').onclick=()=>groupsModal();
   $('#importPack').onclick=()=>importPackModal();
   return;
  }
  selectedInstanceId=inst.id;
  editorId=inst.id;
  if(!editorTab||!tabs.some(t=>t[0]===editorTab))editorTab='mods';
  const loaderLabel=inst.loader==='vanilla'?'Vanilla':`${inst.loader} ${inst.loaderVersion||''}`.trim();
  if(!safeImage(inst.banner)&&!versionArt[inst.version]&&!Object.keys(versionArt).length){
   api('artwork').then(art=>{if(art&&Object.keys(art).length){versionArt=art;if(active()&&page==='instances'&&selectedInstanceId===inst.id)renderInstancesPage(inst.id);}}).catch(()=>{});
  }
  const backdrop=safeImage(inst.banner)?image(inst.banner):(versionArt[inst.version]?image(versionArt[inst.version]):'<img src="assets/terrain.svg" alt="">');
  const isRunning=state.running.includes(inst.id);
  const playLabel=isRunning?`${pixelIcon('stop')} Остановить`:busy.has(inst.id)?'Подготовка…':`${pixelIcon('play')} Играть`;

  const instStamp=JSON.stringify([inst.id,inst.name,inst.version,inst.loader,inst.loaderVersion,inst.banner,inst.icon,inst.group,inst.autoVanilla]);
  $('#main').innerHTML=`<section class="instances-page beautiful-instances-page">
   ${heading('ТВОЯ КОЛЛЕКЦИЯ','Сборки',actionsHtml)}
   <div class="beautiful-hero" id="beautifulInstanceBanner" data-inst-stamp="${esc(instStamp)}">
    <div class="beautiful-hero-backdrop">${backdrop}</div>
    <div class="beautiful-hero-scrim"></div>
    <div class="beautiful-hero-top">
     <div class="beautiful-hero-top-left">
      <div class="beautiful-hero-icon">${image(inst.icon)||pixelIcon('cube')}</div>
      ${inst.group?`<span class="pill" data-no-i18n>${pixelIcon('folder')} ${esc(inst.group)}</span>`:''}
      ${inst.autoVanilla?`<span class="pill auto-vanilla-badge">${pixelIcon('sparkle')} Автованилла</span>`:''}
     </div>
     <div class="beautiful-hero-tools">
      <button type="button" id="beautifulEditIdentity">${pixelIcon('edit')} Оформление</button>
      <button type="button" id="beautifulCopyInst">${pixelIcon('pack')} Копировать</button>
      <button type="button" id="beautifulShortcut">${pixelIcon('external')} Ярлык</button>
      <button type="button" id="beautifulExport">${pixelIcon('down')} Экспорт</button>
      <button type="button" id="beautifulOpenFolder" title="Открыть .minecraft">${pixelIcon('folder')}</button>
     </div>
    </div>
    <div class="beautiful-hero-body">
     <div class="beautiful-hero-title-row">
      <h2 data-no-i18n>${esc(inst.name)}</h2>
      <span class="pill pill-version">MC ${esc(inst.version)}</span>
      <span class="pill pill-loader">${esc(loaderLabel)}</span>
     </div>
     <div class="beautiful-hero-meta">
      <span>${inst.createdAt?date(inst.createdAt):'Сборка Spectra'}</span>
      <span class="dot-sep">·</span>
      <span>Время игры: <strong data-playtime="instance:${esc(inst.id)}">${playtimeText(playtimeFor('instance:'+inst.id))}</strong></span>
     </div>
     <div class="beautiful-hero-selector">
      <button type="button" class="beautiful-picker-btn" id="beautifulInstPickerBtn" aria-expanded="false">
       <span class="mini-inst-icon">${image(inst.icon)||pixelIcon('cube')}</span>
       <span data-no-i18n>Сборка: ${esc(inst.name)}</span>
       ${pixelIcon('chevron')}
      </button>
      <div class="beautiful-picker-popover" id="beautifulInstPopover" hidden>
       <input id="beautifulInstSearch" class="beautiful-picker-search" placeholder="Найти сборку…" aria-label="Поиск сборки">
       <div class="beautiful-picker-list" id="beautifulInstList"></div>
       <div class="beautiful-picker-footer">
        <button type="button" id="beautifulQuickCreate" class="primary">${pixelIcon('plus')} Новая сборка</button>
        <button type="button" id="beautifulQuickImport">${pixelIcon('down')} Импорт</button>
       </div>
      </div>
     </div>
     <div class="beautiful-hero-actions">
      <button type="button" class="primary beautiful-play-btn" id="beautifulInstPlay" ${busy.has(inst.id)?'disabled':''}>${playLabel}</button>
      <button type="button" class="icon-button beautiful-multi-btn" data-multi="${esc(inst.id)}" title="Запустить несколько клиентов">${pixelIcon('cube')}</button>
      <button type="button" class="beautiful-delete-btn" id="beautifulInstDelete" title="Удалить сборку">${pixelIcon('trash')} Удалить</button>
     </div>
    </div>
   </div>
   <div class="beautiful-embedded-editor" id="beautifulEditorHost">
    <div class="editor-layout">
     <div id="editorContent"></div>
     <aside class="editor-tabs" role="tablist" aria-label="Разделы сборки">${tabs.map(([id,t,icon])=>`<button data-tab="${id}" class="${editorTab===id?'active':''}">${pixelIcon(icon)}<span>${t}</span></button>`).join('')}</aside>
    </div>
   </div>
  </section>`;

  $('#createInstance').onclick=()=>instanceModal();
  $('#manageGroups').onclick=()=>groupsModal();
  $('#importPack').onclick=()=>importPackModal();
  $('#beautifulEditIdentity').onclick=()=>instanceModal(inst);
  $('#beautifulCopyInst').onclick=()=>SpectraInstanceTools.copyInstanceModal(inst);
  $('#beautifulShortcut').onclick=()=>SpectraInstanceTools.shortcutModal(inst);
  $('#beautifulExport').onclick=()=>exportModal(inst.id);
  $('#beautifulOpenFolder').onclick=()=>run(()=>api('openFolder',{instanceId:inst.id,kind:'minecraft'}));
  $('#beautifulInstPlay').onclick=()=>run(async()=>{if(state.running.includes(inst.id))await api('stop',{instanceId:inst.id});else{await choose('',inst.id);await playAction(inst.id);}});
  $('#beautifulInstDelete').onclick=()=>confirmAction('Удалить сборку?','Будут удалены сборка, её миры и файлы.',async()=>{
   updateState(await api('deleteInstance',{instanceId:inst.id}));
   selectedInstanceId=null;
   renderInstances();
  });

  // Quick Instance Switcher Popover
  const pickerBtn=$('#beautifulInstPickerBtn'),popover=$('#beautifulInstPopover'),listEl=$('#beautifulInstList'),searchEl=$('#beautifulInstSearch');
  const fillPicker=()=>{
   const q=(searchEl.value||'').trim().toLowerCase();
   const items=(state.instances||[]).filter(x=>!q||(x.name+' '+x.version+' '+x.loader+' '+(x.group||'')).toLowerCase().includes(q));
   const renderItem=x=>`<button type="button" class="beautiful-picker-item ${x.id===inst.id?'active':''}" data-pick-inst="${esc(x.id)}"><span class="picker-icon">${image(x.icon)||pixelIcon('cube')}</span><span class="picker-copy"><strong data-no-i18n>${esc(x.name)}</strong><small>MC ${esc(x.version)} · ${esc(x.loader==='vanilla'?'Vanilla':x.loader)} · <span data-playtime="instance:${esc(x.id)}">${playtimeText(playtimeFor('instance:'+x.id))}</span></small></span>${x.id===inst.id?'<b>✓</b>':''}</button>`;
   if(!items.length){
    listEl.innerHTML='<p class="muted" style="padding:8px;margin:0">Ничего не найдено</p>';
   }else{
    const allGroups=[...new Set([...(state.instanceGroups||[]),...items.map(i=>i.group).filter(Boolean)])];
    const hasGroups=allGroups.some(g=>items.some(i=>i.group===g));
    if(!hasGroups){
     listEl.innerHTML=items.map(renderItem).join('');
    }else{
     let html='';
     for(const g of allGroups){
      const groupItems=items.filter(i=>i.group===g);
      if(!groupItems.length)continue;
      html+=`<div class="beautiful-picker-group"><span data-no-i18n>${pixelIcon('folder')} ${esc(g)}</span><small>${groupItems.length}</small></div>`+groupItems.map(renderItem).join('');
     }
     const ungrouped=items.filter(i=>!i.group||!allGroups.includes(i.group));
     if(ungrouped.length)html+=`<div class="beautiful-picker-group"><span>Без группы</span><small>${ungrouped.length}</small></div>`+ungrouped.map(renderItem).join('');
     listEl.innerHTML=html;
    }
   }
   listEl.querySelectorAll('[data-pick-inst]').forEach(b=>b.onclick=async()=>{
    if(!await leaveSettings())return;
    const nextId=b.dataset.pickInst;
    popover.hidden=true;
    pickerBtn.setAttribute('aria-expanded','false');
    selectedInstanceId=nextId;
    choose('',nextId).catch(()=>{});
    renderInstancesPage(nextId);
   });
  };
  pickerBtn.onclick=e=>{
   e.stopPropagation();
   const open=popover.hidden;
   popover.hidden=!open;
   pickerBtn.setAttribute('aria-expanded',String(open));
   if(open){fillPicker();searchEl.focus();}
  };
  searchEl.oninput=fillPicker;
  $('#beautifulQuickCreate').onclick=()=>{popover.hidden=true;instanceModal();};
  $('#beautifulQuickImport').onclick=()=>{popover.hidden=true;importPackModal();};
  const closePopover=e=>{if(!popover.isConnected){document.removeEventListener('click',closePopover);return;}if(!popover.hidden&&!e.target.closest('#beautifulInstPopover,#beautifulInstPickerBtn')){popover.hidden=true;pickerBtn.setAttribute('aria-expanded','false');}};
  document.addEventListener('click',closePopover);

  // Embedded editor tabs + body
  $$('#beautifulEditorHost [data-tab]').forEach(b=>b.onclick=async()=>{
   if(!await leaveSettings())return;
   editorTab=b.dataset.tab;
   $$('#beautifulEditorHost [data-tab]').forEach(x=>x.classList.toggle('active',x.dataset.tab===editorTab));
   renderEditorBody(inst,++viewSeq);
  });
  syncPlayButtons();
  renderEditorBody(inst,++viewSeq);
 }

 function syncButtons(){
  const instBtn=$('#beautifulInstPlay');
  if(instBtn&&selectedInstanceId){
   const isRun=state.running.includes(selectedInstanceId);
   const isBusy=busy.has(selectedInstanceId);
   instBtn.innerHTML=isRun?`${pixelIcon('stop')} Остановить`:isBusy?'Подготовка…':`${pixelIcon('play')} Играть`;
   instBtn.disabled=isBusy;
   instBtn.classList.toggle('launching',isBusy);
  }
  const javaBtn=$('#bannerJavaPlay');
  if(javaBtn&&selectedJavaVersion){
   const isRun=state.running.includes('vanilla')&&state.runningVersions?.vanilla===selectedJavaVersion;
   const isBusy=busy.has('vanilla');
   if(isRun){javaBtn.dataset.idleLabel||=javaBtn.innerHTML;javaBtn.innerHTML=`${pixelIcon('stop')} Остановить`;javaBtn.disabled=false;}
   else if(isBusy){javaBtn.dataset.idleLabel||=javaBtn.innerHTML;javaBtn.innerHTML='Подготовка…';javaBtn.disabled=true;}
   else if(javaBtn.dataset.idleLabel){javaBtn.innerHTML=javaBtn.dataset.idleLabel;delete javaBtn.dataset.idleLabel;javaBtn.disabled=false;}
  }
  const bedrockBtn=$('#bannerBedrockPlay');
  if(bedrockBtn){
   if(state.bedrockRunning){bedrockBtn.dataset.idleLabel||=bedrockBtn.innerHTML;bedrockBtn.innerHTML=`${pixelIcon('stop')} Остановить`;bedrockBtn.disabled=false;}
   else if(bedrockBtn.dataset.idleLabel){bedrockBtn.innerHTML=bedrockBtn.dataset.idleLabel;delete bedrockBtn.dataset.idleLabel;bedrockBtn.disabled=false;}
  }
 }

 document.addEventListener('spectraViewModeChanged',()=>{
  if(typeof page==='undefined')return;
  if(page==='versions')renderVersions();
  else if(page==='instances')renderInstances();
 });

 return{active,setJavaVersion,setBedrockId,setInstanceId,renderJavaBanner,renderBedrockBanner,renderInstancesPage,syncButtons};
})();
