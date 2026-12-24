const {chromium}=require('playwright'),fs=require('fs');
(async()=>{
const browser=await chromium.launch({channel:'msedge',headless:true});
try{
const script=fs.readFileSync('extension/scheduled.js','utf8');
const verify=fs.readFileSync('extension/verify.js','utf8');
const zones=['Asia/Shanghai','America/New_York','Europe/Berlin','Asia/Kathmandu','Australia/Adelaide','Pacific/Auckland','UTC','America/Los_Angeles'];
const cases=[...zones.map(z=>[z,'zh-CN']),...zones.map(z=>[z,'en-US']),['Europe/Berlin','de-DE'],['Asia/Tokyo','ja-JP'],['Europe/Paris','fr-FR']];
async function run([timezoneId,locale]){
 const p=await browser.newPage({timezoneId,locale,serviceWorkers:'block'});
 try{
 await p.route('**/*',r=>r.fulfill({contentType:'text/html; charset=utf-8',body:'<main><button id="open" onclick="document.querySelector(\'dialog\').show()">Add</button></main><dialog role="dialog"><textarea></textarea><button role="switch" aria-checked="false">Repeat</button><button id="date"></button><input type="time"><button aria-label="Model">GPT-6 Luna</button><button aria-label="Effort">Low</button><button aria-label="Time zone" id="zone"></button><button onclick="window.sends++">Create</button></dialog>'}));
 await p.goto('https://chatgpt.com/scheduled');
 const due=await p.evaluate(l=>{
 const d=new Date(2028,2,12,5,30);
 const zh=l==='zh-CN';
 document.getElementById('date').innerText=zh?'2028年3月12日':d.toLocaleDateString(l,{month:'short',day:'numeric',year:'numeric'});
 if(zh){document.getElementById('open').innerText='添加'; for(const [old,n] of [['Model','模型'],['Effort','强度'],['Time zone','时区']])document.querySelector('[aria-label="'+old+'"]').setAttribute('aria-label',n);document.querySelector('[aria-label=强度]').innerText='轻度';document.querySelector('dialog button:last-child').innerText='创建'}
 document.getElementById('zone').innerText=Intl.DateTimeFormat().resolvedOptions().timeZone;
 window.sends=0;return d.getTime()/1000;
 },locale);
 if((locale==='zh-CN'||locale==='en-US') && timezoneId==='Asia/Shanghai'){
   await p.evaluate(zh=>{
     const main=document.querySelector('main');
     main.insertAdjacentHTML('afterbegin','<h1>'+(zh?'定时任务':'Scheduled tasks')+'</h1>');
     main.insertAdjacentHTML('beforeend','<h1>'+(zh?'安排任务':'Schedule a task')+'</h1><ul>'+
       '<li><button onclick="window.templateChosen=true">Example</button></li>'.repeat(6)+'</ul>');
   },locale==='zh-CN');
   const before=await p.evaluate(verify+'('+JSON.stringify({due,tag:'SQ-1122334455',tagRequired:true,action:'preflight'})+')');
   require('node:assert/strict').equal(before,'empty');
 }
 await p.addScriptTag({content:'(()=>{const SHIQI_DESKTOP_TASK='+due+',SHIQI_TAG="SQ-1122334455",SHIQI_COMMIT=true;'+script+'})();'});
 await p.waitForFunction(()=>document.getElementById('sq-active')?.sqCommit || document.getElementById('sq-active')?.dataset.message?.startsWith('未提交'),null,{timeout:15000});
 const out=await p.evaluate(()=>{const s=document.getElementById('sq-active');return {clock:document.querySelector('input').value,day:document.getElementById('date').innerText,ready:!!s.sqCommit,sent:window.sends,msg:s.dataset.message.split('。')[0]}});
 if(await p.evaluate(()=>!!window.templateChosen))throw Error('Unexpected template selected');
 const label=locale==='zh-CN'?'2028年3月12日':out.day;
 await p.evaluate(text=>document.querySelector('main').innerHTML='<article><div role=cell>只回复数字 1。不要调用工具。 [SQ-1122334455]</div><div role=cell>'+text+'</div></article>',label+' 05:30');
 out.verdict=await p.evaluate(verify+'('+JSON.stringify({due,tag:'SQ-1122334455',tagRequired:true})+')');
 console.log(locale,timezoneId,JSON.stringify(out));
 if(!out.ready||out.sent!==0||out.clock!=='05:30'||out.verdict!=='found')throw Error(locale+' '+timezoneId);
 if(locale==='en-US' && ['UTC','Asia/Shanghai','Europe/Berlin'].includes(timezoneId)){
   const attempts=await p.evaluate(zone=>{
     const trigger=document.querySelector('dialog button:last-child');
     const send=document.getElementById('sq-active').sqCommit;
     if(zone!=='UTC')document.querySelector('main').innerHTML='';
     trigger.click();trigger.click();
     const before=window.sends;
     if(zone==='Europe/Berlin')document.querySelector('textarea').value+=' PLUS';
     const first=send(),second=send();trigger.click();
     return [before,first,second,window.sends];
   },timezoneId);
   require('node:assert/strict').deepEqual(attempts,timezoneId==='Asia/Shanghai'?[0,true,false,1]:[0,false,false,0]);
 }
 }finally{await p.close()}
}
for(let x=0;x<cases.length;x+=4)await Promise.all(cases.slice(x,x+4).map(run))
console.log("PASS 19 locales/zones and late duplicate, repeated click, stale prompt");
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
