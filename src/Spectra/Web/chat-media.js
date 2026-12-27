'use strict';
window.SpectraChatMedia=(()=>{
 const embedCache=new Map();
 const gifHostPattern=/^https:\/\/(?:media\d*\.giphy\.com|i\.giphy\.com|media\.tenor\.com|c\.tenor\.com|media\.klipy\.com|static\.klipy\.com|cdn\.klipy\.com)\//i;
 const trustedGifHosts=['klipy.com','tenor.com','giphy.com'];
 const trustedEmbedHosts=['youtube.com','youtu.be','klipy.com','tenor.com','giphy.com','modrinth.com','curseforge.com','github.com','minecraft.net','steampowered.com','store.steampowered.com','twitch.tv','wikipedia.org'];
 const urlPattern=/https:\/\/[^\s<>"'`]+/gi;
 const klipyKeyStorage='spectra.klipy.key.v1';

 function hostMatches(host,list){
  const h=String(host||'').toLowerCase();
  return list.some(d=>h===d||h.endsWith('.'+d));
 }

 function isGifUrl(u){
  try{
   const parsed=new URL(u);
   if(parsed.protocol!=='https:')return false;
   if(!hostMatches(parsed.hostname,trustedGifHosts))return false;
   if(/\.(?:gif|webp)(?:$|\?)/i.test(parsed.pathname+parsed.search))return true;
   if(gifHostPattern.test(u)&&!/\.mp4(?:$|\?)/i.test(parsed.pathname))return true;
   return false;
  }catch{return false;}
 }

 function isTrustedEmbedUrl(u){
  try{
   const parsed=new URL(u);
   return parsed.protocol==='https:'&&hostMatches(parsed.hostname,trustedEmbedHosts);
  }catch{return false;}
 }

 async function openSafeLink(url){
  let parsed;
  try{parsed=new URL(url);}catch{return;}
  if(parsed.protocol!=='https:')return;
  if(hostMatches(parsed.hostname,trustedEmbedHosts)){
   await api('openLink',{url:parsed.href});
   return;
  }
  const confirmed=await new Promise(resolve=>{
   const prev=$('#externalLinkConfirm');
   prev?.remove();
   const box=document.createElement('dialog');
   box.id='externalLinkConfirm';
   box.className='glass';
   box.innerHTML=`<div style="padding:18px;max-width:440px"><h3 style="margin:0 0 8px">Внешняя ссылка</h3><p style="margin:0 0 8px">Открыть сайт <strong data-no-i18n>${esc(parsed.hostname)}</strong> в браузере?</p><p class="muted" style="word-break:break-all;font-size:12px;margin:0 0 10px" data-no-i18n>${esc(parsed.href)}</p><p class="muted" style="font-size:12px;margin:0 0 14px">Не открывайте и не скачивайте файлы с незнакомых сайтов.</p><div class="form-actions"><button type="button" id="extLinkNo">Отмена</button><button type="button" id="extLinkYes" class="primary">Открыть</button></div></div>`;
   document.body.append(box);
   let ok=false;
   box.querySelector('#extLinkNo').onclick=()=>box.close();
   box.querySelector('#extLinkYes').onclick=()=>{ok=true;box.close();};
   box.addEventListener('close',()=>{box.remove();resolve(ok);},{once:true});
   box.showModal();
  });
  if(confirmed)await api('openLink',{url:parsed.href});
 }

 function linkifyParagraph(p){
  const walker=document.createTreeWalker(p,NodeFilter.SHOW_TEXT);
  const nodes=[];
  let node;
  while((node=walker.nextNode())){
   if(node.parentElement?.closest('a,code'))continue;
   if(urlPattern.test(node.nodeValue||''))nodes.push(node);
   urlPattern.lastIndex=0;
  }
  for(const textNode of nodes){
   const value=textNode.nodeValue||'';
   const frag=document.createDocumentFragment();
   let last=0;
   urlPattern.lastIndex=0;
   let m;
   while((m=urlPattern.exec(value))){
    if(m.index>last)frag.append(document.createTextNode(value.slice(last,m.index)));
    const raw=m[0];
    const clean=raw.replace(/[.,!?;:)\]]+$/,'');
    const tail=raw.slice(clean.length);
    let valid=false;
    try{valid=new URL(clean).protocol==='https:';}catch{}
    if(valid){
     const a=document.createElement('a');
     a.href='#';
     a.className='chat-link';
     a.dataset.chatUrl=clean;
     a.textContent=clean;
     frag.append(a);
     if(tail)frag.append(document.createTextNode(tail));
    }else{
     frag.append(document.createTextNode(raw));
    }
    last=m.index+raw.length;
   }
   if(last<value.length)frag.append(document.createTextNode(value.slice(last)));
   textNode.replaceWith(frag);
  }
 }

 function extractUrls(text){
  const matches=String(text||'').match(urlPattern)||[];
  return [...new Set(matches.map(u=>u.replace(/[.,!?;:)\]]+$/,'')))].filter(u=>{try{return new URL(u).protocol==='https:';}catch{return false;}});
 }

 function decorate(host){
  if(!host)return;
  const articles=host.querySelectorAll('.chat-messages article');
  for(const article of articles){
   if(article.dataset.mediaDecorated)continue;
   const p=article.querySelector('p');
   if(!p)continue;
   const rawText=p.textContent||'';
   const urls=extractUrls(rawText);
   article.dataset.mediaDecorated='1';
   if(!urls.length)continue;

   // Make URLs clickable safely via text-node traversal (no innerHTML mutation)
   linkifyParagraph(p);

   const mediaWrap=document.createElement('div');
   mediaWrap.className='chat-media-attachments';
   let hasMedia=false;

   const gifUrls=urls.filter(isGifUrl);
   const embedUrls=urls.filter(u=>!isGifUrl(u)).slice(0,2);

   if(gifUrls.length&&rawText.trim()===gifUrls[0]){
    p.hidden=true;
   }

   for(const g of gifUrls.slice(0,3)){
    hasMedia=true;
    const card=document.createElement('div');
    card.className='chat-gif-card';
    card.innerHTML=`<img class="chat-gif-img" src="${esc(g)}" alt="GIF" loading="lazy" referrerpolicy="no-referrer"><span class="chat-gif-badge">GIF</span>`;
    card.onclick=()=>run(()=>openSafeLink(g));
    mediaWrap.append(card);
   }

   if(hasMedia)article.append(mediaWrap);

   for(const u of embedUrls){
    if(isTrustedEmbedUrl(u)){
     loadEmbed(u,article,mediaWrap);
    }else{
     let hostName='';
     try{hostName=new URL(u).hostname;}catch{}
     if(hostName){
      if(!mediaWrap.isConnected)article.append(mediaWrap);
      const stub=document.createElement('button');
      stub.type='button';
      stub.className='chat-embed-stub';
      stub.style.cssText='display:inline-flex;align-items:center;gap:6px;margin-top:4px;font-size:12px;padding:4px 9px;opacity:.85';
      stub.textContent='Показать предпросмотр · '+hostName;
      stub.onclick=()=>{stub.remove();loadEmbed(u,article,mediaWrap);};
      mediaWrap.append(stub);
     }
    }
   }
  }

  host.querySelectorAll('.chat-link').forEach(a=>{
   if(a.dataset.bound)return;
   a.dataset.bound='1';
   a.onclick=e=>{e.preventDefault();run(()=>openSafeLink(a.dataset.chatUrl));};
  });
 }

 async function loadEmbed(url,article,mediaWrap){
  try{
   let data;
   if(embedCache.has(url))data=embedCache.get(url);
   else{
    data=await api('fetchEmbed',{url});
    embedCache.set(url,data||null);
   }
   if(!data||!article.isConnected)return;
   if(!mediaWrap.isConnected)article.append(mediaWrap);
   if(mediaWrap.querySelector(`[data-embed-url="${CSS.escape(url)}"]`))return;

   if(data.kind==='gif'&&data.image){
    const p=article.querySelector('p');
    if(p&&(p.textContent||'').trim()===url)p.hidden=true;
    const card=document.createElement('div');
    card.className='chat-gif-card';
    card.dataset.embedUrl=url;
    card.innerHTML=`<img class="chat-gif-img" src="${esc(data.image)}" alt="GIF" loading="lazy" referrerpolicy="no-referrer"><span class="chat-gif-badge">GIF</span>`;
    card.onclick=()=>run(()=>openSafeLink(data.url||url));
    mediaWrap.append(card);
    const list=article.closest('.chat-messages');
    if(list&&list.scrollHeight-list.scrollTop-list.clientHeight<160)list.scrollTop=list.scrollHeight;
    return;
   }

   const card=document.createElement('a');
   card.href='#';
   card.className=`chat-embed ${data.kind==='youtube'?'chat-embed-yt':''}`;
   card.dataset.embedUrl=url;
   if(data.color)card.style.setProperty('--embed-accent',data.color);
   card.innerHTML=`<div class="chat-embed-body">
    <div class="chat-embed-site" data-no-i18n>${esc(data.site||'')}</div>
    <div class="chat-embed-title" data-no-i18n>${esc(data.title||url)}</div>
    ${data.author?`<div class="chat-embed-author" data-no-i18n>${esc(data.author)}</div>`:''}
    ${data.description?`<div class="chat-embed-desc" data-no-i18n>${esc(data.description)}</div>`:''}
    ${data.image?`<div class="chat-embed-thumb"><img src="${esc(data.image)}" alt="" loading="lazy" referrerpolicy="no-referrer">${data.kind==='youtube'?'<span class="chat-embed-play">▶</span>':''}</div>`:''}
   </div>`;
   card.onclick=e=>{e.preventDefault();run(()=>openSafeLink(data.url||url));};
   mediaWrap.append(card);
   const list=article.closest('.chat-messages');
   if(list&&list.scrollHeight-list.scrollTop-list.clientHeight<160)list.scrollTop=list.scrollHeight;
  }catch{}
 }

 function mount(host,onSelectGif){
  if(!host)return;
  const actions=host.querySelector('.chat-compose-actions');
  const composer=host.querySelector('.chat-composer');
  if(!actions||!composer||host.querySelector('#chatGifToggle'))return;

  const btn=document.createElement('button');
  btn.type='button';
  btn.id='chatGifToggle';
  btn.title='Отправить GIF (Klipy)';
  btn.setAttribute('aria-label','Отправить GIF');
  btn.setAttribute('aria-expanded','false');
  btn.textContent='GIF';
  actions.append(btn);

  const panel=document.createElement('div');
  panel.id='chatGifs';
  panel.className='chat-gifs';
  panel.hidden=true;
  panel.innerHTML=`<div class="gif-header">
   <input id="gifSearchInput" type="search" placeholder="Поиск GIF в Klipy…" aria-label="Поиск GIF">
   <button type="button" id="gifKeyBtn" class="icon-button" title="Ключ Klipy API (необязательно)">${pixelIcon('settings')}</button>
  </div>
  <div class="gif-key-bar" id="gifKeyBar" hidden>
   <input id="gifKeyInput" type="password" placeholder="Klipy API Key (опционально)…" value="${esc(localStorage.getItem(klipyKeyStorage)||'')}">
   <button type="button" id="gifKeySave" class="primary">OK</button>
  </div>
  <div class="gif-tags">
   ${['','minecraft','cat','laugh','gg','anime','meme'].map(t=>`<button type="button" data-gif-tag="${t}" class="${t===''?'active':''}">${t===''?'Тренды':t==='minecraft'?'Minecraft':t==='cat'?'Коты':t==='laugh'?'Смех':t==='gg'?'GG':t==='anime'?'Аниме':'Мемы'}</button>`).join('')}
  </div>
  <div class="gif-grid" id="gifGrid"><p class="muted gif-status">Загружаем GIF…</p></div>
  <div class="gif-footer"><span id="gifProviderBadge">KLIPY · GIF</span></div>`;
  composer.prepend(panel);

  const searchInput=panel.querySelector('#gifSearchInput');
  const grid=panel.querySelector('#gifGrid');
  const keyBar=panel.querySelector('#gifKeyBar');
  const keyInput=panel.querySelector('#gifKeyInput');
  const badge=panel.querySelector('#gifProviderBadge');
  let timer=0,reqId=0,loaded=false;

  async function loadGifs(query=''){
   const ticket=++reqId;
   grid.innerHTML='<p class="muted gif-status">Ищем GIF…</p>';
   try{
    const klipyKey=localStorage.getItem(klipyKeyStorage)||'';
    const res=await api('searchGifs',{query,klipyKey});
    if(ticket!==reqId||!panel.isConnected)return;
    const items=res?.items||[];
    badge.textContent=(res?.provider||'klipy').toUpperCase()+' · GIF';
    if(!items.length){grid.innerHTML='<p class="muted gif-status">Ничего не найдено</p>';return;}
    grid.innerHTML=items.map(g=>`<button type="button" class="gif-tile" data-gif-url="${esc(g.url)}" title="${esc(g.title||'GIF')}"><img src="${esc(g.preview||g.url)}" alt="${esc(g.title||'GIF')}" loading="lazy" referrerpolicy="no-referrer"></button>`).join('');
    grid.querySelectorAll('[data-gif-url]').forEach(tile=>tile.onclick=()=>{
     const url=tile.dataset.gifUrl;
     panel.hidden=true;
     btn.setAttribute('aria-expanded','false');
     onSelectGif(url);
    });
   }catch(e){
    if(ticket===reqId)grid.innerHTML=`<p class="muted gif-status">${esc(e.message||'Не удалось загрузить GIF')}</p>`;
   }
  }

  btn.onclick=e=>{
   e.stopPropagation();
   const emojiPanel=host.querySelector('#chatEmojis');
   if(emojiPanel&&!emojiPanel.hidden){emojiPanel.hidden=true;host.querySelector('#chatEmojiToggle')?.setAttribute('aria-expanded','false');}
   const open=panel.hidden;
   panel.hidden=!open;
   btn.setAttribute('aria-expanded',String(open));
   if(open){
    if(!loaded){loaded=true;loadGifs(searchInput.value.trim());}
    searchInput.focus();
   }
  };
  host.querySelector('#chatEmojiToggle')?.addEventListener('click',()=>{panel.hidden=true;btn.setAttribute('aria-expanded','false');});
  searchInput.oninput=()=>{
   clearTimeout(timer);
   panel.querySelectorAll('[data-gif-tag]').forEach(t=>t.classList.toggle('active',t.dataset.gifTag===searchInput.value.trim().toLowerCase()));
   timer=setTimeout(()=>loadGifs(searchInput.value.trim()),280);
  };
  panel.querySelectorAll('[data-gif-tag]').forEach(t=>t.onclick=()=>{
   panel.querySelectorAll('[data-gif-tag]').forEach(x=>x.classList.remove('active'));
   t.classList.add('active');
   searchInput.value=t.dataset.gifTag;
   loadGifs(t.dataset.gifTag);
  });
  panel.querySelector('#gifKeyBtn').onclick=()=>{keyBar.hidden=!keyBar.hidden;if(!keyBar.hidden)keyInput.focus();};
  panel.querySelector('#gifKeySave').onclick=()=>{
   localStorage.setItem(klipyKeyStorage,keyInput.value.trim());
   keyBar.hidden=true;
   toast('Ключ Klipy сохранён');
   loadGifs(searchInput.value.trim());
  };

  const closeOnOutside=e=>{
   if(!panel.isConnected){document.removeEventListener('pointerdown',closeOnOutside);return;}
   if(!panel.hidden&&!e.target.closest('#chatGifs,#chatGifToggle')){panel.hidden=true;btn.setAttribute('aria-expanded','false');}
  };
  document.addEventListener('pointerdown',closeOnOutside);
 }

 return{decorate,mount,isGifUrl,openSafeLink};
})();
