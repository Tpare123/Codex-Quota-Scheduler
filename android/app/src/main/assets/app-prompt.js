(()=>{
 if(window!==top||location.origin!=='https://chatgpt.com'||window.__quotaAppNotice)return;
 const allowed=()=>/^\/(?:scheduled|settings\/(?:usage|account)|codex\/settings\/usage)\/?$/.test(location.pathname);
 const seen=new WeakSet();
 const visible=e=>!!e.getClientRects().length&&!e.closest('[inert],[hidden]')&&getComputedStyle(e).visibility!=='hidden';
 const norm=s=>(s||'').replace(/[\s\u200b-\u200f]/g,'').toLowerCase();
 const promo=/随时掌握定时任务的进度|在chatgpt应用中创建和管理定时任务|(?:keeptrackof|manage|createandmanage)(?:your)?(?:scheduled)?tasks/;
 const launch=/在(?:chatgpt)?(?:应用|app)中打开|打开chatgpt应用|openin(?:the)?(?:chatgpt)?app/;
 function dismiss(){
   if(!allowed()||!document.body)return;
   const content=norm(document.body.innerText);
   if(!promo.test(content)||!launch.test(content))return;
   const candidates=new Set();
   for(const b of document.querySelectorAll('button,[role=button]')){
     if(!visible(b)||b.closest('a,form')||b.disabled||b.getAttribute('aria-disabled')==='true'||seen.has(b))continue;
     const label=norm(b.getAttribute('aria-label')||b.title||b.innerText);
     if(launch.test(label)||/删除|授权|登录|delete|login|allow/.test(label))continue;
     const close=/^(关闭|关闭弹窗|关闭提示|取消|close|dismiss|closedialog|closemodal|×)$/.test(label);
     const box=b.getBoundingClientRect();
     if(!close&&(!b.querySelector('svg')||box.width>64||box.height>64))continue;
     for(let el=b.parentElement;el&&el!==document.body;el=el.parentElement){
       const text=norm(el.innerText);
       if(text.length>240||el.matches('main,form,[role=main]')||el.querySelector('form,input,textarea,[contenteditable=true],[role=switch]'))break;
       if(!promo.test(text)||!launch.test(text))continue;
       if(/删除|授权|登录|delete|authorize|signin/.test(text))break;
       const others=[...el.querySelectorAll('button,[role=button],a')].filter(n=>visible(n)&&n!==b&&!n.contains(b)&&!b.contains(n));
       if(others.some(n=>!launch.test(norm(n.innerText))))break;
       const frame=el.getBoundingClientRect();
       if(close||(box.right>frame.right-64&&box.top<frame.top+64))candidates.add(b);
       break;
     }
   }
   if(candidates.size===1){
     const [x]=candidates;seen.add(x);x.click();
     window.__quotaNoticeDismissed=true;
   }
 }
 let timer;
 const watch=new MutationObserver(()=>{if(!timer)timer=setTimeout(()=>{timer=0;dismiss()},150)});
 watch.observe(document.documentElement,{childList:true,subtree:true,attributes:true,attributeFilter:['open','aria-hidden','data-state']});
 window.__quotaAppNotice=watch;
 window.addEventListener('pagehide',()=>{watch.disconnect();clearTimeout(timer);delete window.__quotaAppNotice},{once:true});
 dismiss();
})()
