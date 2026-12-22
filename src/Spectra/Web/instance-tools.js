'use strict';
const SpectraInstanceTools=(()=>{
 function copyInstanceModal(inst){
  if(!inst||inst.id==='vanilla')return;
  const groups=[...new Set([...(state.instanceGroups||[]),inst.group].filter(Boolean))];
  modal(`${closeButton()}<div class="eyebrow">КОПИРОВАНИЕ СБОРКИ</div><h2>Копировать сборку</h2><div class="copy-inst-head"><div class="instance-icon">${image(inst.icon)||pixelIcon('cube')}</div><div class="copy-inst-fields"><input id="copyInstName" value="${esc(inst.name+' (Копия)')}" maxlength="80" required placeholder="Название копии"><label>Группа<select id="copyInstGroup"><option value="">Без группы</option>${groups.map(g=>`<option value="${esc(g)}" ${inst.group===g?'selected':''}>${esc(g)}</option>`).join('')}</select></label></div></div><div class="copy-section"><h3>Параметры копирования экземпляра</h3><div class="copy-checks-grid"><label><input type="checkbox" id="cpPlaytime" checked> Перенести время игры</label><label><input type="checkbox" id="cpScreenshots" checked> Скопировать снимки экрана</label><label><input type="checkbox" id="cpSaves" checked> Копировать сохранения</label><label><input type="checkbox" id="cpShaders" checked> Копировать наборы шейдеров</label><label><input type="checkbox" id="cpOptions" checked> Копировать параметры игры</label><label><input type="checkbox" id="cpServers" checked> Копировать список серверов</label><label><input type="checkbox" id="cpResources" checked> Копировать наборы ресурсов</label><label><input type="checkbox" id="cpMods" checked> Копировать моды</label><label class="copy-select-all"><input type="checkbox" id="cpSelectAll" checked> <strong>Выбрать всё</strong></label></div></div><div class="copy-section"><h3>Расширенные настройки копирования</h3><p class="muted copy-hint">Ссылки поддерживаются в большинстве файловых систем, кроме FAT</p><div class="copy-checks-grid"><label><input type="checkbox" id="cpSymlinks"> Использовать символические ссылки</label><label><input type="checkbox" id="cpRecursive" disabled> Связать файлы рекурсивно</label><label><input type="checkbox" id="cpHardlinks"> Использовать жёсткие ссылки</label><label><input type="checkbox" id="cpDontLinkSaves" disabled> Не связывать сохранения</label></div><p class="muted copy-reflink-note">Reflinks не поддерживается на NTFS</p></div><div class="form-actions"><button type="button" id="cpCancel">Отмена</button><button type="button" id="cpOk" class="primary">OK</button></div>`);
  const itemIds=['cpPlaytime','cpScreenshots','cpSaves','cpShaders','cpOptions','cpServers','cpResources','cpMods'];
  const syncAll=()=>{$('#cpSelectAll').checked=itemIds.every(id=>$('#'+id).checked);};
  itemIds.forEach(id=>$('#'+id).onchange=syncAll);
  $('#cpSelectAll').onchange=e=>{itemIds.forEach(id=>$('#'+id).checked=e.target.checked);};
  const syncLinks=()=>{const on=$('#cpSymlinks').checked||$('#cpHardlinks').checked;$('#cpRecursive').disabled=!on;$('#cpDontLinkSaves').disabled=!on;if(!on){$('#cpRecursive').checked=false;$('#cpDontLinkSaves').checked=false;}};
  $('#cpSymlinks').onchange=()=>{if($('#cpSymlinks').checked)$('#cpHardlinks').checked=false;syncLinks();};
  $('#cpHardlinks').onchange=()=>{if($('#cpHardlinks').checked)$('#cpSymlinks').checked=false;syncLinks();};
  $('#cpCancel').onclick=()=>$('#modal').close();
  $('#cpOk').onclick=()=>run(async()=>{
   const btn=$('#cpOk');btn.disabled=true;
   try{
    updateState(await api('copyInstance',{instanceId:inst.id,name:$('#copyInstName').value.trim(),group:$('#copyInstGroup').value,copyPlaytime:$('#cpPlaytime').checked,copyScreenshots:$('#cpScreenshots').checked,copySaves:$('#cpSaves').checked,copyShaders:$('#cpShaders').checked,copyOptions:$('#cpOptions').checked,copyServers:$('#cpServers').checked,copyResources:$('#cpResources').checked,copyMods:$('#cpMods').checked,useSymlinks:$('#cpSymlinks').checked,useHardlinks:$('#cpHardlinks').checked,linkRecursive:$('#cpRecursive').checked,dontLinkSaves:$('#cpDontLinkSaves').checked}));
    $('#modal').close();renderInstances();toast('Сборка скопирована');
   }finally{if(btn.isConnected)btn.disabled=false;}
  });
 }

 function shortcutModal(inst){
  if(!inst||inst.id==='vanilla')return;
  const accounts=state.accounts||[];
  modal(`${closeButton()}<div class="eyebrow">ЯРЛЫК ЗАПУСКА</div><h2>Создать ярлык</h2><div class="shortcut-top"><div class="instance-icon">${image(inst.icon)||pixelIcon('cube')}</div><div class="shortcut-fields"><label>Сохранить в:<select id="scLocation"><option value="desktop">Рабочий стол</option><option value="startmenu">Меню «Пуск»</option><option value="custom">Выбрать папку…</option></select></label><label>Имя:<input id="scName" value="${esc(inst.name)}" maxlength="80" required></label></div></div><div class="shortcut-block"><label class="shortcut-check"><input type="checkbox" id="scOverrideAcc"> Переопределение учётной записи по умолчанию</label><select id="scAccount" disabled>${accounts.length?accounts.map(a=>`<option value="${esc(a.id)}" ${a.id===state.activeAccountId?'selected':''}>${esc(a.name)}${a.offline?' (офлайн)':''}</option>`).join(''):'<option value="">Нет аккаунтов</option>'}</select></div><div class="shortcut-block"><label class="shortcut-check"><input type="checkbox" id="scJoinServer"> Выберите цель, к которой вы присоединитесь при запуске</label><label>Адрес сервера:<input id="scServer" placeholder="play.example.com:25565" disabled></label></div><p class="muted shortcut-note">Примечание: Если ярлык перемещён после создания, он не будет удалён при удалении экземпляра. В этом случае вам придётся удалить его вручную.</p><div class="form-actions"><button type="button" id="scCancel">Отмена</button><button type="button" id="scOk" class="primary">OK</button></div>`);
  $('#scOverrideAcc').onchange=e=>{$('#scAccount').disabled=!e.target.checked;};
  $('#scJoinServer').onchange=e=>{$('#scServer').disabled=!e.target.checked;};
  $('#scCancel').onclick=()=>$('#modal').close();
  $('#scOk').onclick=()=>run(async()=>{
   const btn=$('#scOk');btn.disabled=true;
   try{
    const res=await api('createShortcut',{instanceId:inst.id,location:$('#scLocation').value,name:$('#scName').value.trim(),accountId:$('#scOverrideAcc').checked?$('#scAccount').value:'',server:$('#scJoinServer').checked?$('#scServer').value.trim():''});
    if(!res?.cancelled){$('#modal').close();toast('Ярлык создан');}
   }finally{if(btn.isConnected)btn.disabled=false;}
  });
 }

 async function checkUpdatesModal(inst,kind){
  const kindTitle=kind==='mods'?'модов':kind==='shaders'?'шейдеров':'ресурс паков';
  modal(`${closeButton()}<div class="eyebrow">ПРОВЕРКА ОБНОВЛЕНИЙ</div><h2>Обновления ${kindTitle}</h2><div id="updatesBody">${empty('Проверяем обновления…','Сравниваем файлы с Modrinth и CurseForge…')}</div>`);
  try{
   const updates=await api('checkContentUpdates',{instanceId:inst.id,kind});
   const body=$('#updatesBody');if(!body)return;
   if(!updates||!updates.length){
    body.innerHTML=`${empty('Всё актуально','Для установленных '+kindTitle+' на Minecraft '+esc(inst.version)+' обновлений не найдено.','✓')}<div class="form-actions"><button id="updClose" class="primary">Готово</button></div>`;
    $('#updClose').onclick=()=>$('#modal').close();return;
   }
   const doneSet=new Set();
   const renderList=()=>{
    const remaining=updates.filter((_,idx)=>!doneSet.has(idx));
    body.innerHTML=`<p class="muted">Найдено обновлений: <strong>${remaining.length}</strong> · Minecraft ${esc(inst.version)}</p><div class="updates-list">${updates.map((u,idx)=>`<div class="update-row ${doneSet.has(idx)?'is-done':''}" data-upd-row="${idx}"><input type="checkbox" data-upd-check="${idx}" ${doneSet.has(idx)?'disabled':'checked'}><div class="update-info"><strong data-no-i18n>${esc(u.displayName||u.fileName)}</strong><div class="update-versions"><span class="pill pill-loader" data-no-i18n>${esc(u.currentVersion)}</span><span class="update-arrow">→</span><span class="pill pill-accent" data-no-i18n>${esc(u.newVersion)}</span><span class="pill">${esc((u.source||'').toUpperCase())}</span></div>${u.changelog?`<p class="muted update-changelog" data-no-i18n>${esc(u.changelog)}</p>`:''}</div><button type="button" class="primary" data-upd-one="${idx}" ${doneSet.has(idx)?'disabled':''}>${doneSet.has(idx)?'✓ Обновлён':pixelIcon('download')+' Скачать'}</button></div>`).join('')}</div><div class="form-actions"><button type="button" id="updToggleAll">Выбрать все</button><button type="button" id="updSelected">Обновить выбранные</button><button type="button" id="updAll" class="primary">${pixelIcon('download')} Скачать все (${remaining.length})</button></div>`;
    const applyBatch=async(indices)=>{
     const batch=indices.filter(i=>!doneSet.has(i));if(!batch.length)return;
     body.querySelectorAll('button').forEach(b=>b.disabled=true);
     try{
      const res=await api('applyContentUpdates',{instanceId:inst.id,kind,items:batch.map(i=>updates[i])});
      batch.forEach(i=>doneSet.add(i));
      if(res?.state)updateState(res.state);
      toast(`Обновлено файлов: ${res?.updated??batch.length}`);
      renderList();
      if(typeof renderEditor==='function'&&editorId===inst.id)renderEditor();
     }finally{body.querySelectorAll('button').forEach(b=>{const idx=b.dataset.updOne;if(idx===undefined||!doneSet.has(Number(idx)))b.disabled=false;});}
    };
    body.querySelectorAll('[data-upd-one]').forEach(b=>b.onclick=()=>run(()=>applyBatch([Number(b.dataset.updOne)])));
    $('#updToggleAll').onclick=()=>{const boxes=[...body.querySelectorAll('[data-upd-check]:not(:disabled)')];const all=boxes.every(x=>x.checked);boxes.forEach(x=>x.checked=!all);};
    $('#updSelected').onclick=()=>run(()=>applyBatch([...body.querySelectorAll('[data-upd-check]:checked')].map(x=>Number(x.dataset.updCheck))));
    $('#updAll').onclick=()=>run(()=>applyBatch(updates.map((_,i)=>i).filter(i=>!doneSet.has(i))));
   };
   renderList();
  }catch(e){
   if($('#updatesBody'))$('#updatesBody').innerHTML=empty('Ошибка проверки',esc(e.message));
  }
 }

 function exportListModal(inst,kind,files){
  const kindName=kind==='mods'?'Моды':kind==='shaders'?'Шейдеры':'Ресурс паки';
  const formatContent=(fmt)=>{
   if(fmt==='html')return `<!doctype html><html><head><meta charset="utf-8"><title>${esc(inst.name)} — ${kindName}</title></head><body><h1>${esc(inst.name)} (${esc(inst.version)}) — ${kindName}</h1><ul>\n${files.map(f=>`  <li><strong>${esc(f.label||f.name)}</strong> ${f.version?`(${esc(f.version)})`:''} — ${f.enabled?'Включён':'Отключён'}</li>`).join('\n')}\n</ul></body></html>`;
   if(fmt==='md')return `# ${inst.name} (${inst.version}) — ${kindName}\n\n`+files.map(f=>`- **${f.label||f.name}**${f.version?` \`${f.version}\``:''} ${f.enabled?'':'*(отключён)*'}`).join('\n');
   if(fmt==='json')return JSON.stringify({instance:inst.name,version:inst.version,loader:inst.loader,kind,items:files.map(f=>({name:f.label||f.name,file:f.name,version:f.version||'',enabled:f.enabled}))},null,2);
   if(fmt==='csv')return 'Name,File,Version,Enabled\n'+files.map(f=>[f.label||f.name,f.name,f.version||'',f.enabled?'true':'false'].map(v=>`"${String(v).replaceAll('"','""')}"`).join(',')).join('\n');
   return `${inst.name} (${inst.version}) — ${kindName}\n`+files.map(f=>`${f.label||f.name}${f.version?' ('+f.version+')':''}${f.enabled?'':' [отключён]'}`).join('\n');
  };
  modal(`${closeButton()}<div class="eyebrow">ЭКСПОРТ СПИСКА</div><h2>Экспорт: ${kindName} (${files.length})</h2><div class="form-grid"><label class="wide">Формат экспорта<select id="exportListFmt"><option value="html">HTML</option><option value="md">Markdown</option><option value="txt">Обычный текст</option><option value="json">JSON</option><option value="csv">CSV</option></select></label><label class="wide">Предпросмотр<textarea id="exportListPreview" rows="11" readonly spellcheck="false"></textarea></label></div><div class="form-actions"><button type="button" id="expCopyBtn">Копировать</button><button type="button" id="expSaveBtn" class="primary">${pixelIcon('download')} Сохранить в файл…</button></div>`);
  const updatePreview=()=>{$('#exportListPreview').value=formatContent($('#exportListFmt').value);};
  $('#exportListFmt').onchange=updatePreview;updatePreview();
  $('#expCopyBtn').onclick=()=>run(async()=>{await navigator.clipboard.writeText($('#exportListPreview').value);toast('Список скопирован в буфер обмена');});
  $('#expSaveBtn').onclick=()=>run(async()=>{const fmt=$('#exportListFmt').value;const res=await api('saveTextFile',{ext:fmt,name:`${inst.name}-${kind}`,content:$('#exportListPreview').value});if(!res?.cancelled){$('#modal').close();toast('Список сохранён');}});
 }

 return{copyInstanceModal,shortcutModal,checkUpdatesModal,exportListModal};
})();
