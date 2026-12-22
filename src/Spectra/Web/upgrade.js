'use strict';
// Preferences are stored natively; the preview uses the same shape.
const SpectraUpgrade=(()=>{
 const defaults={openEditorOnLaunch:true,hideQuickLaunch:false,notifications:true,systemNotifications:true,friendGameNotifications:true,chatNotifications:true,groupNotifications:true,allowFriendPackRequests:true};
 function allows(action={},system=false){const p={...defaults,...state.preferences};if(!p.notifications||system&&!p.systemNotifications)return false;if(action.type==='friend')return p.friendGameNotifications;if(action.type==='chat')return action.chat?.startsWith('party:')?p.groupNotifications:p.chatNotifications;if(action.type==='party')return p.groupNotifications;return true;}
 function settings(){const host=$('#main');if(!$('#settingsForm')||$('#launcherPreferences'))return;const panel=document.createElement('div');panel.id='launcherPreferences';panel.className='panel settings-section';const p={...defaults,...state.preferences};panel.innerHTML=`<h2>Поведение и уведомления</h2><p class="muted">Настройте Spectra под свой ритм. Изменения сохраняются сразу.</p>${[['openEditorOnLaunch','Открывать страницу сборки при запуске','Показывать подготовку и журнал запуска.'],['hideQuickLaunch','Полностью скрыть быстрый запуск','Освободить место для библиотеки и каталога.'],['notifications','Все уведомления','Общий переключатель уведомлений Spectra.'],['systemNotifications','Системные уведомления','Всплывающие окна и звук на рабочем столе.'],['friendGameNotifications','Друзья запускают игру','Сообщать, когда друг начинает играть.'],['chatNotifications','Личные сообщения','Уведомления о сообщениях игроков.'],['groupNotifications','Группы','Сообщения и приглашения в группы.'],['allowFriendPackRequests','Запросы сборок от друзей (P2P)','Разрешить друзьям запрашивать вашу активную сборку.']].map(([id,title,description])=>`<label class="preference-row"><span><strong>${title}</strong><small>${description}</small></span><input role="switch" type="checkbox" data-preference="${id}" ${p[id]?'checked':''}></label>`).join('')}`;
 // Insert before the categories are assembled, preserving all existing settings handlers.
 panel.insertAdjacentHTML('beforeend',`<div class="form-actions" style="margin-top:16px;display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap"><span class="muted" id="manualUpdateStatus">Версия Spectra: <strong data-no-i18n>${esc($('#installedVersion')?.textContent||'0.31.0')}</strong></span><button type="button" id="forceCheckUpdates" class="primary">${pixelIcon('refresh')} Проверить обновления</button></div>`);
 panel.querySelector('#forceCheckUpdates')?.addEventListener('click',()=>run(async()=>{
  const btn=panel.querySelector('#forceCheckUpdates'),st=panel.querySelector('#manualUpdateStatus');
  btn.disabled=true;st.textContent='Проверяем обновления…';
  try{
   const b=await api('bootstrap');
   if(typeof registerSourceUpdate==='function')registerSourceUpdate(b);
   if(b?.available&&/^[a-f0-9]{40}$/.test(b.commit||'')){
    st.textContent='Доступно обновление: '+(b.version||'новая версия');
    if(typeof offerSourceUpdate==='function'&&await offerSourceUpdate(b.version))await updateFromCommit(b.commit,b.channel);
   }else{
    st.textContent=b?.update||'Установлена актуальная версия';
    toast('Обновлений не найдено');
   }
  }finally{if(btn.isConnected)btn.disabled=false;}
 }));
 host.append(panel);let chain=Promise.resolve();panel.querySelectorAll('[data-preference]').forEach(input=>input.onchange=()=>{const key=input.dataset.preference;p[key]=input.checked;state.preferences={...p};renderQuick();chain=chain.catch(()=>{}).then(()=>api('preferences',{...p})).then(updateState).catch(error=>toast(error.message));});
 }
 // renderSettings calls Redesign.settings last; extend that entry point before layout.
 const arrange=SpectraRedesign.settings;SpectraRedesign.settings=()=>{settings();arrange();};
 let requestedScale=null,scaleTimer,scaleChain=Promise.resolve();
 function showScale(scale){let hud=$('#scaleHud');if(!hud){hud=document.createElement('div');hud.id='scaleHud';hud.setAttribute('role','status');hud.setAttribute('aria-live','polite');document.body.append(hud);}hud.innerHTML=`<span class="pixel-icon" style="--icon-mask:url('assets/discover.svg')"></span><span>Масштаб <strong>${Math.round(scale*100)}%</strong></span><small>65–150%</small>`;hud.hidden=false;hud.classList.remove('leaving');clearTimeout(showScale.timer);showScale.timer=setTimeout(()=>{hud.classList.add('leaving');setTimeout(()=>{if(hud.classList.contains('leaving'))hud.hidden=true;},180);},1400);}
 document.addEventListener('wheel',e=>{if(!e.ctrlKey||!e.deltaY)return;e.preventDefault();requestedScale=Math.max(.65,Math.min(1.5,Math.round(((requestedScale??state.interfaceScale??1)+(e.deltaY<0?.05:-.05))*100)/100));showScale(requestedScale);clearTimeout(scaleTimer);scaleTimer=setTimeout(()=>{const target=requestedScale;scaleChain=scaleChain.catch(()=>{}).then(()=>api('uiScale',{scale:target})).then(next=>{updateState(next);if(requestedScale===target)requestedScale=null;}).catch(error=>toast(error.message));},100);},{passive:false});
 document.addEventListener('change',e=>{if(e.target.id==='interfaceScale')showScale(Number(e.target.value)/100);});
 // Only close on a completed click in the actual backdrop, never when dragging out of a dialog.
 let backdrop=null;document.addEventListener('pointerdown',e=>{backdrop=e.target instanceof HTMLDialogElement&&outside(e.target,e)?e.target:null;});
 function outside(dialog,e){const r=dialog.getBoundingClientRect();return e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom;}
 document.addEventListener('click',e=>{if(backdrop===e.target&&outside(backdrop,e))backdrop.close();backdrop=null;});
 document.addEventListener('error',e=>{const img=e.target;if(img instanceof HTMLImageElement&&img.src.includes('mc-heads.net/avatar/')){img.src='assets/default-face.svg';img.loading='eager';}},true);
 return{allows,showScale};
})();
