'use strict';
const SpectraSounds=(()=>{
 const files={notification:'../notification.mp3',toast:'toast.mp3',join:'join.mp3','join-low':'join-low.mp3',toggle:'toggle.ogg','toggle-low':'toggle-low.mp3',ring:'ring.mp3'};
 const active=new Set();
 function urlFor(key){
  const custom=typeof state!=='undefined'&&state.systemSounds?.[key];
  if(custom)return 'https://media.spectra.local/system-sounds/'+encodeURIComponent(custom);
  return new URL('assets/sounds/'+(files[key]||'toast.mp3'),location.href).href;
 }
 function play(name,lower=false){
  const key=lower&&['join','toggle'].includes(name)?name+'-low':name;
  if(!files[key])return;
  const a=new Audio(urlFor(key));a.volume=.55;active.add(a);
  const done=()=>{active.delete(a);a.remove();};a.onended=done;a.onerror=done;a.play().catch(done);
 }
 window.addEventListener('pagehide',()=>{for(const a of active)a.pause();active.clear();});
 return{play,urlFor};
})();
