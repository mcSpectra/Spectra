'use strict';
window.SpectraP2pPack=(()=>{
 const incoming=new Map();
 const active=new Map();

 function ensureHost(){
  let host=$('#p2pPackBannerHost');
  if(!host){
   host=document.createElement('div');
   host.id='p2pPackBannerHost';
   host.className='p2p-pack-banner-host';
   document.body.append(host);
  }
  return host;
 }

 function formatBytes(n){
  const v=Math.max(0,Number(n)||0);
  if(v>=1048576)return (v/1048576).toFixed(1)+' МБ';
  if(v>=1024)return (v/1024).toFixed(0)+' КБ';
  return v+' Б';
 }

 function renderBanners(){
  const host=ensureHost();
  const cards=[];
  for(const [reqId,req] of incoming){
   cards.push(`<div class="p2p-pack-card" data-req="${esc(reqId)}">
    <div class="p2p-pack-head"><strong>${pixelIcon('pack')} Запрос сборки</strong></div>
    <p><b data-no-i18n>${esc(req.senderName)}</b> хочет запросить у вас сборку${req.packName?` «<span data-no-i18n>${esc(req.packName)}</span>»`:''}</p>
    <div class="p2p-pack-actions">
     <button type="button" class="primary" data-p2p-allow="${esc(reqId)}">Разрешить</button>
     <button type="button" data-p2p-decline="${esc(reqId)}">Отклонить</button>
    </div>
   </div>`);
  }
  for(const [reqId,tx] of active){
   const pct=Math.max(0,Math.min(100,Math.round(tx.percent||0)));
   cards.push(`<div class="p2p-pack-card p2p-pack-progress" data-tx="${esc(reqId)}">
    <div class="p2p-pack-head">
     <strong>${pixelIcon('pack')} ${tx.role==='host'?'Отправка сборки':'Загрузка сборки'} · <span data-no-i18n>${esc(tx.peerName)}</span></strong>
     <button type="button" class="icon-button p2p-pack-close" data-p2p-cancel="${esc(reqId)}" title="Отменить">${pixelIcon('close')}</button>
    </div>
    <small class="p2p-pack-status">${esc(tx.status)}</small>
    <div class="p2p-pack-bar"><i style="width:${pct}%"></i></div>
    <div class="p2p-pack-meta"><span>${pct}%</span><span>${tx.totalBytes?formatBytes(tx.doneBytes)+' / '+formatBytes(tx.totalBytes):''}</span></div>
   </div>`);
  }
  host.innerHTML=cards.join('');
  host.querySelectorAll('[data-p2p-allow]').forEach(b=>b.onclick=()=>run(()=>approve(b.dataset.p2pAllow)));
  host.querySelectorAll('[data-p2p-decline]').forEach(b=>b.onclick=()=>run(()=>decline(b.dataset.p2pDecline)));
  host.querySelectorAll('[data-p2p-cancel]').forEach(b=>b.onclick=()=>cancelTransfer(b.dataset.p2pCancel,true));
 }

 async function getIceServers(){
  const fallback=[{urls:'stun:stun.cloudflare.com:3478'},{urls:'stun:stun.l.google.com:19302'},{urls:'stun:stun1.l.google.com:19302'}];
  try{const res=await SpectraSocial.voiceIce?.();if(Array.isArray(res?.iceServers)&&res.iceServers.length)return [...res.iceServers,...fallback];}catch{}
  return fallback;
 }

 function sendP2p(peerId,packet){
  return SpectraSocial.packSend(peerId,{...packet,type:'pack-p2p'});
 }

 async function request(friend){
  if(!friend?.id)return;
  const confirmed=await new Promise(resolve=>{
   const box=document.createElement('dialog');
   box.className='glass';
   box.innerHTML=`<div style="padding:18px;max-width:440px"><h3 style="margin:0 0 8px">Запросить сборку у ${esc(friend.name||'друга')}?</h3><p style="margin:0 0 10px">Моды Minecraft — это исполняемый код. Запрашивайте и запускайте сборки только от друзей, которым полностью доверяете.</p><p class="muted" style="font-size:12px;margin:0 0 14px">При передаче по P2P участник также сможет увидеть ваш IP-адрес.</p><div class="form-actions"><button type="button" id="p2pReqNo">Отмена</button><button type="button" id="p2pReqYes" class="primary">Запросить</button></div></div>`;
   document.body.append(box);
   let ok=false;
   box.querySelector('#p2pReqNo').onclick=()=>box.close();
   box.querySelector('#p2pReqYes').onclick=()=>{ok=true;box.close();};
   box.addEventListener('close',()=>{box.remove();resolve(ok);},{once:true});
   box.showModal();
  });
  if(!confirmed)return;
  const reqId=crypto.randomUUID().replaceAll('-','');
  const packName=friend.presence?.pack||friend.presence?.version||'';
  active.set(reqId,{
   reqId,role:'client',peerId:friend.id,peerName:friend.name,packName,
   status:'Ожидаем подтверждения от '+friend.name+'…',percent:4,doneBytes:0,totalBytes:0,
   pc:null,dc:null,transferId:'',remoteIce:[],poll:0
  });
  renderBanners();
  const tx=active.get(reqId);
  tx.poll=setInterval(()=>SpectraSocial.voicePoll?.(),900);
  await sendP2p(friend.id,{op:'request',reqId,packName});
  toast('Запрос сборки отправлен '+friend.name);
 }

 async function decline(reqId){
  const req=incoming.get(reqId);
  if(!req)return;
  incoming.delete(reqId);
  renderBanners();
  await sendP2p(req.senderId,{op:'decline',reqId}).catch(()=>{});
 }

 async function approve(reqId){
  const req=incoming.get(reqId);
  if(!req)return;
  incoming.delete(reqId);
  const tx={
   reqId,role:'host',peerId:req.senderId,peerName:req.senderName,
   status:'Экспортируем сборку в .zip…',percent:8,doneBytes:0,totalBytes:0,
   pc:null,dc:null,transferId:'',remoteIce:[],poll:0,attempt:0,connectTimer:0,retryTimer:0,exp:null
  };
  active.set(reqId,tx);
  renderBanners();
  tx.poll=setInterval(()=>SpectraSocial.voicePoll?.(),900);
  try{
   await sendP2p(req.senderId,{op:'accepted',reqId});
   const exp=await api('p2pPack',{operation:'prepareExport',instanceId:''});
   if(!active.has(reqId))return;
   tx.exp=exp;
   tx.transferId=exp.transferId;
   tx.totalBytes=exp.totalBytes;
   await connectHostPeer(tx);
  }catch(err){
   toast('Не удалось экспортировать сборку: '+(err.message||err));
   await sendP2p(req.senderId,{op:'decline',reqId,reason:err.message||'Ошибка экспорта'}).catch(()=>{});
   cancelTransfer(reqId,false);
  }
 }

 function scheduleHostRetry(tx,reason=''){
  if(!active.has(tx.reqId)||tx.percent>=100||tx.retryTimer)return;
  clearTimeout(tx.connectTimer);tx.connectTimer=0;
  try{tx.dc?.close();}catch{}
  try{tx.pc?.close();}catch{}
  tx.dc=null;tx.pc=null;tx.remoteIce=[];
  const nextAttempt=(tx.attempt||1)+1;
  tx.status=(reason?reason+' · ':'')+'Повторная попытка подключения (#'+nextAttempt+')…';
  tx.percent=14;
  renderBanners();
  tx.retryTimer=setTimeout(()=>{
   tx.retryTimer=0;
   if(active.has(tx.reqId)&&tx.percent<100)connectHostPeer(tx).catch(()=>scheduleHostRetry(tx,'Ошибка сети'));
  },2500);
 }

 async function connectHostPeer(tx){
  const reqId=tx.reqId,exp=tx.exp;
  if(!active.has(reqId)||!exp||tx.percent>=100)return;
  clearTimeout(tx.connectTimer);clearTimeout(tx.retryTimer);tx.retryTimer=0;
  try{tx.dc?.close();}catch{}
  try{tx.pc?.close();}catch{}
  tx.attempt=(tx.attempt||0)+1;
  tx.remoteIce=[];
  tx.status=tx.attempt>1?`Подключаемся по P2P к ${tx.peerName} (попытка #${tx.attempt})…`:`Подключаемся по P2P к ${tx.peerName}…`;
  tx.percent=16;
  renderBanners();

  const iceServers=await getIceServers();
  if(!active.has(reqId))return;
  const pc=new RTCPeerConnection({iceServers,iceTransportPolicy:'all'});
  tx.pc=pc;
  const dc=pc.createDataChannel('spectra-pack',{ordered:true});
  tx.dc=dc;
  dc.bufferedAmountLowThreshold=65536;
  pc.onicecandidate=e=>{if(e.candidate&&active.has(reqId)&&tx.pc===pc)sendP2p(tx.peerId,{op:'ice',reqId,attempt:tx.attempt,candidate:e.candidate.toJSON()}).catch(()=>{});};
  const onFail=()=>{if(active.has(reqId)&&tx.pc===pc&&tx.percent<100)scheduleHostRetry(tx,'Не удалось подключиться по P2P');};
  pc.oniceconnectionstatechange=()=>{if(['failed','disconnected'].includes(pc.iceConnectionState))onFail();};
  pc.onconnectionstatechange=()=>{if(['failed','closed','disconnected'].includes(pc.connectionState))onFail();};
  tx.connectTimer=setTimeout(()=>{if(active.has(reqId)&&tx.pc===pc&&dc.readyState!=='open'&&tx.percent<100)scheduleHostRetry(tx,'Таймаут подключения');},18000);

  dc.onopen=async()=>{
   clearTimeout(tx.connectTimer);tx.connectTimer=0;
   try{
    dc.send(JSON.stringify({op:'meta',transferId:exp.transferId,instanceName:exp.instanceName,totalBytes:exp.totalBytes,sha256:exp.sha256}));
    let offset=0;
    const chunkSize=16384;
    while(offset<exp.totalBytes&&active.has(reqId)&&tx.dc===dc&&dc.readyState==='open'){
     if(dc.bufferedAmount>262144){
      await new Promise(r=>setTimeout(r,20));
      continue;
     }
     const chunk=await api('p2pPack',{operation:'readChunk',transferId:exp.transferId,offset,length:chunkSize});
     if(!active.has(reqId)||tx.dc!==dc||dc.readyState!=='open')break;
     if(chunk.data)dc.send(JSON.stringify({op:'chunk',data:chunk.data}));
     offset+=chunk.read;
     tx.doneBytes=offset;
     tx.percent=18+Math.round((offset/Math.max(1,exp.totalBytes))*80);
     tx.status='Передача по P2P…';
     renderBanners();
     if(chunk.eof)break;
    }
    if(active.has(reqId)&&tx.dc===dc&&dc.readyState==='open'){
     dc.send(JSON.stringify({op:'done'}));
     tx.percent=100;
     tx.status='Сборка передана!';
     renderBanners();
     toast('Сборка успешно передана '+tx.peerName);
     setTimeout(()=>cancelTransfer(reqId,false),3000);
    }else if(active.has(reqId)&&tx.percent<100){
     scheduleHostRetry(tx,'Соединение прервано');
    }
   }catch(err){
    if(active.has(reqId)&&tx.percent<100)scheduleHostRetry(tx,'Сбой передачи');
   }
  };

  const offer=await pc.createOffer();
  await pc.setLocalDescription(offer);
  await sendP2p(tx.peerId,{op:'offer',reqId,attempt:tx.attempt,description:pc.localDescription.toJSON(),instanceName:exp.instanceName,totalBytes:exp.totalBytes});
 }

 function cancelTransfer(reqId,notifyPeer){
  const tx=active.get(reqId);
  if(!tx)return;
  active.delete(reqId);
  clearInterval(tx.poll);
  clearTimeout(tx.connectTimer);
  clearTimeout(tx.retryTimer);
  try{tx.dc?.close();}catch{}
  try{tx.pc?.close();}catch{}
  if(tx.transferId){
   api('p2pPack',{operation:tx.role==='host'?'closeExport':'cancelReceive',transferId:tx.transferId}).catch(()=>{});
  }
  if(notifyPeer)sendP2p(tx.peerId,{op:'cancel',reqId}).catch(()=>{});
  renderBanners();
 }

 async function receive(senderId,p,senderName='Друг'){
  const reqId=p.reqId||'';
  if(!reqId)return;

  if(p.op==='request'){
   if(state.preferences?.allowFriendPackRequests===false){
    sendP2p(senderId,{op:'decline',reqId,reason:'Игрок отключил запросы сборок в настройках'}).catch(()=>{});
    return;
   }
   if(!/^[a-f0-9]{16,64}$/i.test(reqId))return;
   if(incoming.has(reqId)||incoming.size>=10||[...incoming.values()].some(r=>r.senderId===senderId))return;
   const runningId=(state.running||[]).find(k=>k!=='vanilla');
   const inst=runningId?state.instances?.find(i=>i.id===runningId):null;
   incoming.set(reqId,{senderId,senderName,packName:String(inst?.name||p.packName||'').slice(0,80)});
   renderBanners();
   return {notify:true,title:'Запрос сборки · '+senderName,text:senderName+' хочет запросить вашу сборку'+(inst?.name?' «'+inst.name+'»':'')};
  }

  const tx=active.get(reqId);
  if(!tx||tx.peerId!==senderId)return;

  if(p.op==='decline'||p.op==='cancel'){
   toast(p.reason||(senderName+' отклонил запрос сборки'));
   cancelTransfer(reqId,false);
   return;
  }

  if(p.op==='accepted'){
   tx.status=senderName+' разрешил! Идёт экспорт сборки…';
   tx.percent=12;
   renderBanners();
   return;
  }

  if(p.op==='retry'&&tx.role==='host'){
   scheduleHostRetry(tx,'Переподключение по запросу друга');
   return;
  }

  if(p.op==='ice'&&p.candidate){
   if(p.attempt&&tx.attempt&&p.attempt!==tx.attempt)return;
   if(typeof p.candidate.candidate!=='string'||p.candidate.candidate.length>4096)return;
   if(tx.pc?.remoteDescription)await tx.pc.addIceCandidate(p.candidate).catch(()=>{});
   else if(tx.remoteIce.length<128)tx.remoteIce.push(p.candidate);
   return;
  }

  if(p.op==='answer'&&tx.role==='host'&&tx.pc){
   if(p.attempt&&tx.attempt&&p.attempt!==tx.attempt)return;
   if(!p.description||p.description.type!=='answer'||typeof p.description.sdp!=='string'||p.description.sdp.length>48000)return;
   await tx.pc.setRemoteDescription(p.description).catch(()=>{});
   for(const c of tx.remoteIce.splice(0))await tx.pc.addIceCandidate(c).catch(()=>{});
   return;
  }

  if(p.op==='offer'&&tx.role==='client'){
   if(!p.description||p.description.type!=='offer'||typeof p.description.sdp!=='string'||p.description.sdp.length>48000)return;
   clearTimeout(tx.connectTimer);clearTimeout(tx.retryTimer);
   try{tx.dc?.close();}catch{}
   try{tx.pc?.close();}catch{}
   if(tx.transferId){api('p2pPack',{operation:'cancelReceive',transferId:tx.transferId}).catch(()=>{});tx.transferId='';}
   tx.attempt=p.attempt||((tx.attempt||0)+1);
   tx.remoteIce=[];
   tx.doneBytes=0;
   tx.status=tx.attempt>1?`Повторное подключение по P2P (попытка #${tx.attempt})…`:'Подключаемся по P2P…';
   tx.percent=16;
   tx.totalBytes=p.totalBytes||0;
   renderBanners();
   const iceServers=await getIceServers();
   if(!active.has(reqId))return;
   const pc=new RTCPeerConnection({iceServers,iceTransportPolicy:'all'});
   tx.pc=pc;
   const clientFail=()=>{
    if(!active.has(reqId)||tx.pc!==pc||tx.percent>=100)return;
    tx.status='Не удалось подключиться — повторяем попытку…';
    renderBanners();
    sendP2p(senderId,{op:'retry',reqId}).catch(()=>{});
   };
   pc.onicecandidate=e=>{if(e.candidate&&active.has(reqId)&&tx.pc===pc)sendP2p(senderId,{op:'ice',reqId,attempt:tx.attempt,candidate:e.candidate.toJSON()}).catch(()=>{});};
   pc.oniceconnectionstatechange=()=>{if(['failed','disconnected'].includes(pc.iceConnectionState))clientFail();};
   pc.onconnectionstatechange=()=>{if(['failed','closed','disconnected'].includes(pc.connectionState))clientFail();};
   pc.ondatachannel=ev=>{
    const dc=ev.channel;
    tx.dc=dc;
    let chain=Promise.resolve();
    dc.onmessage=msg=>{
     chain=chain.then(async()=>{
      if(!active.has(reqId)||tx.dc!==dc)return;
      const d=JSON.parse(msg.data);
      if(d.op==='meta'){
       if(!/^[a-f0-9]{16,64}$/i.test(d.transferId||'')||!/^[a-f0-9]{64}$/i.test(d.sha256||''))throw Error('Неверные метаданные передачи');
       tx.transferId=d.transferId;
       tx.totalBytes=Math.max(0,Number(d.totalBytes)||0);
       tx.status='Скачивание сборки «'+String(d.instanceName||'').slice(0,80)+'»…';
       await api('p2pPack',{operation:'beginReceive',transferId:d.transferId,sha256:d.sha256});
       renderBanners();
      }else if(d.op==='chunk'&&tx.transferId){
       const r=await api('p2pPack',{operation:'writeChunk',transferId:tx.transferId,data:d.data});
       tx.doneBytes=r.receivedBytes||0;
       tx.percent=18+Math.round((tx.doneBytes/Math.max(1,tx.totalBytes))*74);
       tx.status='Скачивание по P2P…';
       renderBanners();
      }else if(d.op==='done'&&tx.transferId){
       tx.percent=95;
       tx.status='Распаковка и добавление сборки…';
       renderBanners();
       const res=await api('p2pPack',{operation:'commitReceive',transferId:tx.transferId});
       tx.transferId='';
       if(res?.state)updateState(res.state);
       tx.percent=100;
       tx.status='Сборка установлена!';
       renderBanners();
       toast('Сборка добавлена в список сборок!');
       if(page==='instances')renderInstances();
       setTimeout(()=>cancelTransfer(reqId,false),3000);
      }
     }).catch(err=>{
      if(active.has(reqId)&&tx.percent<100)clientFail();
     });
    };
   };
   await pc.setRemoteDescription(p.description);
   for(const c of tx.remoteIce.splice(0))await pc.addIceCandidate(c).catch(()=>{});
   const answer=await pc.createAnswer();
   await pc.setLocalDescription(answer);
   await sendP2p(senderId,{op:'answer',reqId,attempt:tx.attempt,description:pc.localDescription.toJSON()});
  }
 }

 return{request,receive};
})();
