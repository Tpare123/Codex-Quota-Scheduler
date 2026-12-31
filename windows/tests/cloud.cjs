const { chromium }=require('playwright');
const assert=require('node:assert/strict');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
 const page=await browser.newPage();
 const date=new Date(Date.now()+86400000);
 date.setHours(16,19,27,0);
 const stamp=Math.floor(date.getTime()/1000);
 const display=date.toLocaleDateString("en-US",{month:"short",day:"numeric",year:"numeric"});
 const errors=[];page.on('pageerror',e=>errors.push(String(e)));
 await page.route('**/*',route=>route.fulfill({contentType:'text/html; charset=utf-8',body:'<main><button onclick="document.querySelector(\'dialog\').show()">添加</button></main>'+
 '<dialog role="dialog"><div contenteditable="true" style="min-height:30px"></div>'+
 '<button role="switch" aria-checked="true" onclick="this.setAttribute(\'aria-checked\',\'false\')">重复执行任务</button><button>'+display+'</button>'+
 '<input role="combobox" aria-label="时间"><button aria-expanded="false" onclick="document.querySelector(\'section\').hidden=false">高级</button>'+
 '<section hidden><button aria-label="模型" onclick="document.querySelector(\'#models\').hidden=false">GPT-6.1 Terra</button>'+
 '<div hidden id="models"><button role="menuitem" onclick="document.querySelector(\'[aria-label=模型]\').innerText=this.innerText;this.parentNode.hidden=true">GPT-6 Luna</button></div>'+
 '<button aria-label="推理" onclick="document.querySelector(\'#efforts\').hidden=false">中</button>'+
 '<div hidden id="efforts"><button role="menuitem" onclick="document.querySelector(\'[aria-label=推理]\').innerText=this.innerText;this.parentNode.hidden=true">轻度</button></div>'+
 '</section><button onclick="window.submitted=true">创建</button></dialog>'}));
 await page.goto('https://chatgpt.com/scheduled#shiqi='+stamp);
 const source=require('node:fs').readFileSync('extension/scheduled.js','utf8').replace('mode:"closed"','mode:"open"');
 await page.addScriptTag({content:source});
 await page.getByText("辅助填写",{exact:true}).click({timeout:3000});
 await page.getByText(/尚未提交。请确认账号/).waitFor({timeout:10000}).catch(async ex=>{console.log(errors,await page.locator('body').innerText(),await page.locator('article').innerText());throw ex;});
 assert.equal(await page.locator('input').inputValue(),'16:20');
 assert.equal(await page.locator('[role=switch]').getAttribute("aria-checked"),"false");
 assert.equal(await page.locator('[aria-label=模型]').innerText(),'GPT-6 Luna');
 assert.equal(await page.locator('[aria-label=推理]').innerText(),'轻度');
 assert.equal(await page.locator('[contenteditable]').innerText(),'只回复数字 1。不要调用工具。');
 assert.equal(await page.evaluate(()=>window.submitted),undefined);
 // Exercise the built-in assistant against an offline page, never the live website.
 for(const ok of [false,true]){
   await page.reload();
   await page.addScriptTag({content:"(()=>{const SHIQI_DESKTOP_TASK="+stamp+";"+source+"})();"});
   await page.waitForFunction(()=>document.getElementById("sq-active")?.dataset.message?.includes("尚未提交。请确认账号"),null,{timeout:6500});
   assert.equal(await page.evaluate(()=>window.submitted),undefined);
   await page.evaluate(ok=>{
     document.querySelector("dialog > button:last-child").onclick=()=>{
       document.querySelector("dialog").close();
       const status=document.createElement("div");status.setAttribute("role","status");
       status.textContent=ok?"任务已创建":"创建失败";document.body.append(status);
     };
   },ok);
   await page.getByText("创建",{exact:true}).click();
   if(ok)await page.waitForFunction(()=>document.getElementById("sq-active").dataset.ack==="yes",null,{timeout:2500});
   else await page.waitForTimeout(550);
   assert.equal(await page.evaluate(()=>document.getElementById("sq-active").dataset.ack),ok?"yes":undefined);
 }
 console.log("PASS web receipt only after user confirmation and positive page response");
 // Exercise the actual gated one-click path on an intercepted, offline page.
 const tag='SQ-A0B1C2D3E4';
 for(const bad of [false,true]){
   await page.reload();
   await page.evaluate(bad=>{
     const zone=document.createElement('button');
     zone.setAttribute('aria-label','时区');zone.innerText=bad?'Mars':Intl.DateTimeFormat().resolvedOptions().timeZone;
     document.querySelector('dialog').append(zone);
     window.sentCount=0;
     document.querySelector('dialog > button:nth-last-child(2)').onclick=()=>window.sentCount++;
   },bad);
   await page.addScriptTag({content:"(()=>{const SHIQI_DESKTOP_TASK="+stamp+",SHIQI_TAG='"+tag+"',SHIQI_COMMIT=true;"+source+"})();"});
   await page.waitForFunction(()=>{const n=document.getElementById('sq-active');return n?.sqCommit || n?.dataset.message?.startsWith('未提交 · ')},null,{timeout:6500});
   const actual=await page.evaluate(()=>{
     const n=document.getElementById('sq-active');
     n.sqCommit?.(); n.sqCommit?.();
     return window.sentCount;
   });
   assert.equal(actual,bad?0:1);
 }
 // A role=button opener requires a pointer press. A read-only clock unlocks on the first digit.
 await page.reload();
 const exact=new Date(date);exact.setHours(18,38,0,0);
 await page.evaluate(({display,ms})=>{
   const target=new Date(ms), dialog=document.querySelector('dialog');
   const opener=document.createElement('span');
   opener.setAttribute('role','button');opener.tabIndex=0;
   opener.setAttribute('aria-haspopup','dialog');opener.setAttribute('aria-controls','calendar');
   opener.innerText='Jan 1, 2020';
   dialog.querySelector('[role=switch]').nextElementSibling.replaceWith(opener);
   const popup=document.createElement('div');popup.id='calendar';popup.hidden=true;
   popup.innerHTML='<p>'+target.getFullYear()+'年'+(target.getMonth()+1)+'月</p><button>'+target.getDate()+'</button>';
   dialog.append(popup);opener.onpointerdown=()=>popup.hidden=false;
   popup.querySelector('button').onclick=()=>{opener.innerText=display;popup.hidden=true;};
   const clock=dialog.querySelector('input');clock.readOnly=true;clock.value='09:00';
   clock.onkeydown=e=>{
     if(clock.readOnly && /^\d$/.test(e.key)){clock.readOnly=false;clock.value=e.key;}
     if(e.key==='Enter'){clock.readOnly=true;window.entered=clock.value;}
   };
   clock.onblur=()=>{if(!clock.readOnly)clock.value='09:00';};
   const zone=document.createElement('button');zone.setAttribute('aria-label','时区');
   zone.innerText=Intl.DateTimeFormat().resolvedOptions().timeZone;dialog.append(zone);
 },{display,ms:exact.getTime()});
 await page.addScriptTag({content:"(()=>{const SHIQI_DESKTOP_TASK="+exact.getTime()/1000+",SHIQI_TAG='"+tag+"',SHIQI_COMMIT=true;"+source+"})();"});
 await page.waitForFunction(()=>!!document.getElementById('sq-active')?.sqCommit,null,{timeout:9000});
 assert.equal(await page.evaluate(()=>window.entered),'18:38');
 assert.equal(await page.evaluate(()=>document.getElementById('sq-active').sqCommit()),true);
 assert.equal(await page.evaluate(()=>window.submitted),true);
 console.log('PASS calendar change, read-only combobox and exact 18:38');
 // The website keeps the old month mounted during a slide. A second click
 // would either skip the desired month or hit a disabled Previous button.
 for(const direction of [-1,1]){
   await page.reload();
   const end=new Date(new Date().getFullYear()+1,direction<0?11:0,31,18,44);
   await page.evaluate(({ms,direction})=>{
     const target=new Date(ms),d=document.querySelector("dialog");
     const first=new Date(target.getFullYear(),target.getMonth()-direction,1);
     const fmt=t=>t.toLocaleDateString("en-US",{month:"short",day:"numeric",year:"numeric"});
     const date=d.querySelector("[role=switch]").nextElementSibling;
     date.innerText=fmt(first);date.setAttribute("aria-controls","picker");
     const picker=document.createElement("div");picker.id="picker";picker.hidden=true;d.append(picker);
     date.onclick=()=>picker.hidden=false;
     const nav=document.createElement("button");nav.setAttribute("aria-label",direction<0?"Previous month":"Next month");
     picker.append(nav);window.moves=0;
     function draw(t){
       const month=document.createElement("div");month.dataset.calendar="true";
       month.innerHTML="<p>"+t.getFullYear()+"年"+(t.getMonth()+1)+"月</p><button>31</button>";
       picker.append(month);
       month.querySelector("button").onclick=()=>{date.innerText=fmt(t);picker.hidden=true;};
       return month;
     }
     const old=draw(first);
     nav.onclick=()=>{
       window.moves++;nav.disabled=true;
       setTimeout(()=>{old.dataset.exiting="";draw(target);},direction<0?80:430);
     };
     const zone=document.createElement("button");zone.setAttribute("aria-label","时区");
     zone.innerText=Intl.DateTimeFormat().resolvedOptions().timeZone;d.append(zone);
   },{ms:+end,direction});
   await page.addScriptTag({content:"(()=>{const SHIQI_DESKTOP_TASK="+end.getTime()/1000+",SHIQI_TAG='"+tag+"',SHIQI_COMMIT=true;"+source+"})();"});
   await page.waitForFunction(()=>{const s=document.getElementById("sq-active");return s?.sqCommit||s?.dataset.message?.startsWith("未提交 ·");},null,{timeout:9000});
   assert.deepEqual(await page.evaluate(()=>[window.moves,!!document.getElementById("sq-active").sqCommit,!!window.submitted]),[1,true,false]);
 }
 console.log('PASS December/January in both directions with overlapping slides, delayed render and disabled navigation');
 const verify=require('node:fs').readFileSync('extension/verify.js','utf8');
 const due=Math.ceil(stamp/60)*60;
 const moment=new Date(due*1000);
 const fmt=moment.getFullYear()+'年'+(moment.getMonth()+1)+'月'+moment.getDate()+'日 16:20';
 const prompt='只回复数字 1。不要调用工具。';
 const row=(info,code=tag)=>'<div role="row"><div role="cell">'+prompt+' ['+code+']</div><div role="cell">'+info+'</div></div>';
 const check=async(html,tagRequired=true)=>{
   await page.setContent('<main>'+html+'</main>');
   return await page.evaluate(verify+'('+JSON.stringify({due,tag,tagRequired,action:'check'})+')');
 };
 assert.equal(await check(row(fmt)),'found');
 assert.equal(await check(row(fmt)+row(fmt)),'ambiguous');
 assert.equal(await check(row(fmt+' 已暂停')),'paused');
 assert.equal(await check(row(fmt+' 已完成')),'past');
 assert.equal(await check(row(fmt+' 每天')),'repeat');
 assert.equal(await check(row('明天 17:19')),'time');
 assert.equal(await check(row('明天 17:19','SQ-ABCDEF0987')),'unknown');
 assert.equal(await check(row('已安排')),'tag');
 assert.equal(await check('<button>登录</button>'+row(fmt)),'login');
 assert.equal(await check('<li>'+prompt+' '+fmt+'</li>',false),'found');
 assert.equal(await check('<li>'+prompt+'</li><li>'+fmt+'</li>',false),'time');
 assert.equal(await check('<li>'+prompt+' 16:20</li>',false),'time');
 assert.equal(await check('<li hidden>'+prompt+' '+fmt+'</li>',false),'unknown');
 // Same activation and time without the requested ID must never count as verified.
 assert.equal(await check('<li>'+prompt+' '+fmt+'</li>'),'collision');
 assert.equal(await check('<li>'+prompt+' '+fmt.replace('16:20','16:21')+'</li>'),'unknown');
 assert.equal(await check('<li>'+prompt+' <time datetime="'+moment.toISOString()+'">计划</time></li>',false),'found');
 console.log('PASS guarded one-click submit, wrong timezone, no duplicate, verification cases');
 assert.deepEqual(errors,[]);
 console.log("PASS offline Edge fixture: one-shot time, prompt, Luna low, no submit");
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
