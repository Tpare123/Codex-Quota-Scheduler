const assert=require('node:assert/strict'), fs=require('node:fs');
const Q=require('../app/src/main/assets/core');
const {chromium}=require('playwright');
const fixed=new Date(2027,0,4,5,0).getTime();
assert.equal(Q.activationRange(fixed),'04:55 – 05:05');
assert.equal(Q.activationRange(+new Date(2026,11,31,23,59,1)),'12/31 23:55 – 01/01 00:05');
const forecast={at:fixed,week:{left:5,reset:fixed+6*86400000}};
assert.match(Q.resetPreview(fixed+600000,forecast,fixed),/^预计 5h 重置.*10:10.*\n周额度重置.*预计先耗尽/);
assert.match(Q.resetPreview(fixed+7*86400000,forecast,fixed),/预计 5h/);
forecast.week.left=95;
assert.match(Q.resetPreview(fixed+600000,forecast,fixed),/10:10/);
forecast.five={reset:fixed+3600000,left:30};
assert.match(Q.resetPreview(fixed+600000,forecast,fixed),/06:00/);
forecast.week.left=0;
assert.match(Q.resetPreview(fixed+600000,forecast,fixed),/^当前 5h 重置.*06:00.*\n周额度重置.*已用完/);
const activation={tag:'SQ-123456ABCD',owned:'owner',confirmed:true,archived:true,submittedDue:1,due:1,completed:2,verdict:'completed',source:'cloud'};
const eligible=tasks=>Q.chats({id:'owner',tasks},3).length;
assert.equal(eligible([activation]),1);
assert.equal(eligible([activation,activation]),0);
for(const change of [{changed:true},{owned:'other'},{due:2},{days:1},{pending:true},{archived:false},{confirmed:false},{verdict:'duplicate'},{tag:'invalid'}])
 assert.equal(eligible([{...activation,...change}]),0);
const stale={logs:[{activation:true,due:fixed-300000,checked:fixed}],tasks:[],delays:{five:8,week:0}};
const inferred=Q.planning(stale,fixed);
assert.equal(inferred.five.reset,fixed+17700000);
assert.equal(inferred.week.reset,fixed+604500000);
assert.equal(Q.suggest(inferred,fixed).delay,8);
assert.equal(stale.five,undefined);
assert.equal(Q.planning(stale,fixed+18000000).five,undefined);
assert.equal(Q.planning({...stale,five:{reset:fixed+1}},fixed).five.reset,fixed+1);
assert.equal(Q.planning({...stale,logs:[{activation:false,due:fixed}]},fixed).five,undefined);
let cases=0;
for(let mask=1;mask<128;mask++)for(let i=0;i<7;i++)for(const delta of [-1,0,1]){
 const t=fixed+i*86400000;
 let shift=delta<0?0:1;
 while(!(mask&(1<<((i+shift)%7))))shift++;
 assert.equal(Q.future(mask,'05:00',t+delta),t+shift*86400000);cases++;
}
for(const wrong of [-1,1441,'',NaN,5.2,'3e1'])assert.throws(()=>Q.delay(wrong));
const multi={kind:'custom',days:31,clock:'01:00',times:'01:00,13:30',source:'pc',due:fixed+510*60000};
assert.equal(Q.next(multi,fixed),fixed+510*60000);
assert(Q.overlap(multi,{days:1,due:fixed-240*60000}));
assert(!Q.overlap(multi,{days:64,due:fixed-240*60000}));
let a={id:'A',delays:{five:0,week:1440},five:{reset:fixed+65000},week:{reset:fixed+373000,left:2},tasks:[],logs:[]};
assert.equal(Q.suggest(a,fixed).due,fixed+120000);
a.week.left=0;assert.equal(Q.suggest(a,fixed).due,fixed+86400000+420000);
assert.equal(Q.prepare(a,{kind:'week',delay:0},fixed).due,fixed+420000);
const d={days:1,due:fixed};
assert(Q.overlap(d,{days:31,due:fixed+86400000}));
assert(Q.overlap(d,{days:0,due:fixed+604800000}));
assert(!Q.overlap(d,{days:2,due:fixed+86400000}));
assert(!Q.overlap(d,{days:0,due:fixed+60000}));
assert(!Q.overlap(d,{days:0,due:fixed,archived:true}));
for(let i=0;i<6;i++){
 const t={id:String(i),days:0,due:fixed-300000,completed:fixed-i*86400000,tag:'SQ-AB0123456'+i,source:'cloud',owned:i===4?'B':'A',verdict:i===5?'duplicate':'completed'};
 Q.archive(a,t,'done');Q.archive(a,t,'done');a.tasks.push(t);
}
assert.equal(a.logs.length,6);assert.deepEqual(Q.cleanup(a,fixed).map(t=>t.id),['3']);
a.clean={mode:'keep',count:2};assert.deepEqual(Q.cleanup(a,fixed).map(t=>t.id),['2','3']);
a.clean.mode='off';assert.deepEqual(Q.cleanup(a,fixed),[]);
console.log('PASS',cases,'weekday cases, delay bounds, deduplication, reset, history and cleanup policies');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
 const page=await browser.newPage({locale:'zh-CN',timezoneId:'Asia/Shanghai',hasTouch:true,isMobile:true});
 const errors=[];page.on('pageerror',err=>errors.push(err.message));page.setDefaultTimeout(4500);
 const usage=fs.readFileSync('app/src/main/assets/usage.js','utf8');
 await page.route('**/*',async r=>{
    let u=new URL(r.request().url());
    if(u.hostname==='chatgpt.com')return r.fulfill({body:'<main></main>',contentType:'text/html'});
    if(u.hostname!=='appassets.androidplatform.net')return r.abort();
    let f=u.pathname.slice(1);
    if(!['index.html','style.css','core.js','app.js'].includes(f))return r.abort();
    await r.fulfill({path:'app/src/main/assets/'+f});
 });
 await page.goto('https://chatgpt.com/scheduled');
 await page.evaluate(fs.readFileSync('app/src/main/assets/app-prompt.js','utf8'));
 for(const [title,extra,expect] of [['随时掌握定时任务的进度','',1],['Create and manage tasks in the ChatGPT app','',1],['删除任务','',0],['随时掌握定时任务的进度','<input>',0],['随时掌握定时任务的进度','<button>授权</button>',0],['请登录','',0]]){
  await page.evaluate(([title,extra])=>{
   window.dismissals=window.opens=0;
   document.body.innerHTML='<div role="dialog"><button aria-label="关闭" id="dismiss">×</button><h3>'+title+'</h3><button id="download">在应用中打开</button>'+extra+'</div>';
   document.querySelector('#dismiss').onclick=()=>window.dismissals++;
   document.querySelector('#download').onclick=()=>window.opens++;
  },[title,extra]);
  await page.waitForTimeout(260);
  assert.deepEqual(await page.evaluate(()=>[window.dismissals,window.opens]),[expect,0]);
 }
 console.log('PASS delayed app prompts, ambiguous dialogs, login, delete, form and authorization guards');
 await page.goto('https://chatgpt.com/codex/settings/usage');
 for(const [str,x,y] of [['5 小时限额\n剩余 77%\n重置时间 20:40\n每周限额\n剩余 32%\n重置时间 12月26日 09:00',77,32],['5-hour usage limit\n67% left\nResets 8:30 PM\nWeekly usage limit\n51% left',67,51],['5-hour usage limit\nNo data\nWeekly usage limit\n42% left',undefined,42],['5 小时限额\n还剩 0%\n每周限额\n代码审查\n68% 剩余',0,undefined]]){
  await page.locator('main').evaluate((e,v)=>e.innerText=v,str);
  let result=await page.evaluate(usage);assert.equal(result?.five?.left,x);assert.equal(result?.week?.left,y);
 }
 await page.goto('https://chatgpt.com/settings/usage');
 for(const [sample,left,other,dx,dy] of [
  ['套餐限额\n5 小时限额\n5小时1分钟后重置\n剩余 100%\n每周限额\n2天19小时后重置\n剩余 28%',100,28,301,4020],
  ['5 小时限额\n3小时后重置 剩余 0%\n每周限额\n15 分钟后重置 剩余 42%',0,42,180,15],
  ['5-hour limit\nResets in 1h 3m\n22% left\nWeekly limit\nResets in 5 days 4 hours\n3% remaining',22,3,63,7440],
  ['每周限额\n5小时1分钟后重置\n剩余 30%',undefined,30,0,301],
  ['5 小时限额\n重置中\n每周限额\n1天后重置\n剩余 20%',undefined,20,0,1440]
 ]){
   await page.locator('main').evaluate((el,s)=>el.innerText=s,sample);
   const now=await page.evaluate(()=>Date.now()),value=await page.evaluate(usage);
   assert.equal(value?.five?.left,left);assert.equal(value?.week?.left,other);
   for(const [key,min] of [['five',dx],['week',dy]])if(min){
     assert.equal(value[key].approx,true);
     assert(Math.abs(value[key].reset-now-min*60000)<2000);
   }
 }
 console.log('PASS relative reset times, Chinese and English, 5h heading ambiguity, weekly-only plan');
 await page.goto('https://appassets.androidplatform.net/index.html');
 const tap=async name=>page.getByRole('button',{name,exact:true}).first().click();
 await page.setViewportSize({width:390,height:844});
 await tap('GitHub · 关于与检查更新');
 if(process.env.QUOTA_PREVIEW)await page.screenshot({path:process.env.QUOTA_PREVIEW,animations:'disabled'});
 for(const [r,status,update] of [[{version:'1.20.0'},'发现 Android 新版',true],[{version:'1.19.4'},'当前已是最新版本',false],[{version:'1.19.4-beta'},'检查失败',false],[{error:'asset'},'未找到',false],[{error:'rate'},'限制',false],[{},'检查失败',false]]){
    await page.evaluate(r=>window.projectResult(r),r);
    assert.ok((await page.innerText('#releaseState')).includes(status));
    assert.equal(await page.locator('#download button').count(),Number(update));
 }
 await tap('关闭');
 await tap('连接 ChatGPT');await page.fill('#email','demo@example.org');await tap('保存');
 await page.evaluate(()=>{a.five={reset:Date.now()+4850000,left:68};a.week={reset:Date.now()+38600000,left:93};a.at=Date.now();save();render()});
 await tap('新建计划');await page.selectOption('#kind','five');await page.fill('#minutes','9');await tap('保存草稿');
 assert.equal(await page.evaluate(()=>a.tasks.length),1);
 await page.evaluate(()=>{
   const at=Date.now(),account={...a,at,five:null,week:{left:5,reset:at+6*86400000}};
   for(const confirmed of [false,true])for(const left of [5,95]){
     account.week.left=left;
     const el=document.createElement('div');
     el.innerHTML=task(account,{...a.tasks[0],confirmed,due:at+3600000});
     document.body.append(el);
     const preview=el.querySelector('.resetPreview');
     const range=getComputedStyle(el.querySelector('.rangeTime'));
     if(range.fontSize!=='13px'||getComputedStyle(preview).color===range.color||getComputedStyle(preview).fontWeight!=='400'||preview.textContent.includes('预计先耗尽')!==(left===5))throw Error('range size or weekly warning');
     if(!preview||!/^预计 5h 重置.*\n周额度重置/.test(preview.innerText)||getComputedStyle(preview).whiteSpace!=='pre-line')throw Error('missing reset preview');
     el.remove();
   }
 });
 await page.reload();await tap('新建计划');await page.selectOption('#kind','five');assert.equal(await page.inputValue('#minutes'),'9');
 await page.selectOption('#kind','week');assert.equal(await page.inputValue('#minutes'),'5');
 await page.fill('#minutes','0');await tap('保存草稿');
 assert.deepEqual(await page.evaluate(()=>a.delays),{five:9,week:0});
 await tap('新建计划');await page.selectOption('#kind','week');await tap('保存草稿');assert.equal(await page.evaluate(()=>a.tasks.length),2);
 await tap('关闭');await tap('新建计划');await tap('每周');await tap('三');await page.fill('#clock','10:00');
 assert.match(await page.innerText('#expected'),/重置/);
 assert.match(await page.innerText('#expected'),/09:55 – 10:05/);
 await tap('保存草稿');
 assert.match(await page.innerText('#app'),/09:55 – 10:05/);
 assert.match(await page.locator('.task').filter({hasText:'09:55 – 10:05'}).first().innerText(),/重置/);
 assert.equal(await page.evaluate(()=>a.tasks.at(-1).days),5);
 await tap('新建计划');await tap('每天');await page.fill('#clock','10:00');await tap('保存草稿');assert.equal(await page.evaluate(()=>a.tasks.length),3);await tap('关闭');
 await tap('编辑');await page.fill('#name','<test> & "计划"');await tap('保存修改');assert.equal(await page.locator('test').count(),0);
 await tap('删除');await tap('取消');assert.equal(await page.evaluate(()=>a.tasks.length),3);
 await tap('删除');await tap('确认删除');assert.equal(await page.evaluate(()=>a.tasks.length),2);
 await tap('设置');await tap('管理');await tap('添加 ChatGPT 账号');await page.fill('#email','another.account.with.long.address@example.org');await tap('保存');
 assert.deepEqual(await page.evaluate(()=>a.delays),{five:5,week:5});
 await page.evaluate(()=>{a.five={left:100,reset:Date.now()+800000};a.week={left:0,reset:Date.now()+900000};a.queue=[{title:'测试任务',model:'demo',key:'a',updated:Date.now()}];a.pc='a';a.logs=[{title:'任务',source:'pc',checked:Date.now(),result:'完成'}];save();render()});
 await page.evaluate(()=>go('home'));
 await tap('新建计划');await tap('电脑本地');assert.equal(await page.locator('#expected .activationRange').count(),0);await tap('优先续跑');await tap('工作日');await page.fill('#clock','11:00');await tap('添加时间');await page.fill('#time0','01:00');
 assert.deepEqual(await page.evaluate(()=>{const t=formTask();return [t.days,t.times,t.job]}),[31,'01:00,11:00','smart']);
 await tap('不重复');await page.selectOption('#kind','week');await tap('每次重置');await tap('日');await page.fill('#minutes','7');
 assert.deepEqual(await page.evaluate(()=>{const t=formTask();return [t.kind,t.repeat,t.delay,t.weekMask]}),['week',true,7,63]);
 await tap('关闭');
 assert.deepEqual(await page.evaluate(()=>{
    const x=a, t={id:'s',source:'cloud',title:'case',due:Date.now()+600000,days:0,sent:true,pending:true}; t.requested=t.due;x.tasks.push(t);
    portalResult({account:x.id,id:t.id,code:'found',mode:'check'});const noReceipt=!t.owned;
    portalResult({account:x.id,id:t.id,code:'found',mode:'create',submitted:true});const owned=t.owned===x.id;
    portalResult({account:x.id,id:t.id,code:'time',mode:'check'});const changed=t.changed;
    x.tasks.pop();return [noReceipt,owned,changed]
 }),[true,true,true]);
 console.log('PASS PC masks, multiple clocks, smart mode, positive receipt required, changed time detection');
 await page.addInitScript(()=>{
   window.calls=[];
   const db=JSON.parse(localStorage.quota);db.syncOnOpen=false;localStorage.quota=JSON.stringify(db);
   window.Device={cancelCreate:(account,id,due)=>window.stopped={account,id,due},pc:s=>window.request=JSON.parse(s),load:()=>localStorage.quota,save:s=>{localStorage.quota=s;return true},portal:s=>calls.push(JSON.parse(s)),exact:()=>false};
 });
 await page.reload();
 await page.evaluate(()=>{
   for(const x of state.accounts)x.tasks=[];
   a.tasks=[{id:'fixture',title:'Example',source:'cloud',tag:'SQ-ABCDEF1234',confirmed:true,sent:true,
     due:new Date(new Date(Date.now()+86400000).setHours(12,30,0,0)).getTime(),days:0,kind:'custom'}];go('tasks');
 });
 for(const dark of [false,true]){
   await page.evaluate(d=>document.body.classList.toggle('dark',d),dark);
   const borders=await page.locator('[data-op=del]').first().evaluate(el=>{
     const style=getComputedStyle(el);
     return [style.borderWidth,style.borderStyle,style.borderColor!==style.backgroundColor,el.closest('.task').scrollWidth<=el.closest('.task').clientWidth];
   });
   assert.deepEqual(borders,['1px','solid',true,true]);
 }
 await tap('编辑');await page.fill('#clock','07:23');await tap('保存并自动检验');
 assert.deepEqual(await page.evaluate(()=>{
   const r=calls[0],t=a.tasks[0];portalResult({...r,code:'wrong'});
   return [calls.length,r.background,r.mode,r.tag,r.priorDue*1000===t.priorDue,r.due*1000===t.due,t.changed];
 }),[1,true,'edit','SQ-ABCDEF1234',true,true,true]);
 await tap('编辑');await tap('保存并自动检验');
 assert.equal(await page.evaluate(()=>{
   portalResult({...calls[1],code:'found'});return !a.tasks[0].priorDue&&!a.tasks[0].changed;
 }),true);
 await page.waitForFunction(()=>calls.length===3);
 assert.equal(await page.evaluate(()=>{const r=calls.pop();portalResult({...r,code:'scanned',matches:''});return r.mode}),'scanChats');
 await tap('删除');
 for(const dark of [false,true]){
   await page.evaluate(d=>document.body.classList.toggle('dark',d),dark);
   const appearance=await page.locator('[data-op=deleteCloud]').evaluate(b=>{
     const style=getComputedStyle(b);
     return [style.backgroundColor,style.color,b.offsetWidth===b.parentNode.clientWidth,!!b.querySelector('svg')];
   });
   assert.deepEqual(appearance,['rgb(197, 49, 57)','rgb(255, 255, 255)',true,true]);
 }
 await tap('取消');
 assert.equal(await page.evaluate(()=>calls.length),2);
 for(const code of ['deleteUnknown','deleted']){
   await tap('删除');await tap('删除云端及本机');
   assert.deepEqual(await page.evaluate(code=>{
     const r=calls[calls.length-1];portalResult({...r,code});return [r.mode,r.background,a.tasks.length];
   },code),['delete',true,code==='deleted'?0:1]);
 }
 console.log('PASS Android background edit, wrong login, retry, cancel, deletion only on verified receipt');
 await tap('续跑');
 assert.equal(await page.evaluate(()=>window.request.op),'discover');
 await page.evaluate(()=>pcResult({op:'discover',hosts:['192.168.1.8']}));
 await tap('连接 192.168.1.8');
 assert.equal(await page.evaluate(()=>window.request.host),'192.168.1.8');
 await page.evaluate(()=>pcResult({ok:true,op:'pair',host:'192.168.1.8',accounts:[
   {id:'desktopA',name:'active',runner:true,queue:[{key:'local',title:'shared session',updated:Date.now()}]},
   {id:'desktopB',name:'inactive',queue:[]}]}));
 assert.equal(await page.evaluate(()=>{state.selected=state.accounts.find(x=>x.pc==='desktopB').id;go('queue');return document.body.innerText.includes('shared session')}),true);
 await tap('忽略');
 assert.equal(await page.evaluate(()=>window.request.account),'desktopA');
 await page.evaluate(()=>{busy=false;go('home')});
 console.log('PASS discovery, paired queue and command routing across profiles');
 let views=0;
 for(const [w,h] of [[320,568],[360,740],[393,852],[412,915],[568,320],[844,390],[600,900],[768,1024],[1024,768]]){
   await page.setViewportSize({width:w,height:h});
   for(const dark of [false,true]){
     await page.emulateMedia({colorScheme:dark?'dark':'light',reducedMotion:'reduce'});
     for(const which of ['home','tasks','queue','log','prefs','new','week','pcRepeat','pcReset','accounts','delay','clean','pair','about','github']){
       let overflow=await page.evaluate(({which,dark})=>{
         document.body.style.fontSize=dark?'20px':'15px';go(pages[which]?which:'home');
         if(which==='week'){newEditor(a);editor.frequency='weekly';editor.days=5;drawEditor()}
         else if(which==='pcRepeat'||which==='pcReset'){newEditor(a);editor.source='pc';if(which==='pcRepeat'){editor.frequency='daily';editor.more=['08:00']}else{editor.kind='week'}drawEditor()}
         else if(!pages[which])run(which,'');
         const out=[document.documentElement,$('#sheet'),$('#app'),$('nav')].filter(x=>x.scrollWidth>x.clientWidth+2);
         return out.map(e=>e.id||e.tagName);
       },{which,dark});
       assert.deepEqual(overflow,[],w+'x'+h+' '+which+' overflow '+overflow);views++;
     }
   }
 }
 await page.evaluate(()=>{close();go('prefs');run('pickChats','')});
 const checks=page.locator('[name=chatOwner]');
 assert.equal(await checks.count(),4);assert.equal(await page.locator('[name=chatOwner]:checked').count(),4);
 await tap('清空选择');await tap('扫描并永久删除');assert.equal(await checks.count(),4);
 await checks.first().check();await tap('扫描并永久删除');
 assert.equal((await page.locator('[data-op=batchChats]').getAttribute('data-id')).split(',').length,1);
 await tap('取消');await page.locator('[data-op=pickChats]').click();assert.equal(await page.evaluate(()=>busy),false);await page.locator('[data-op=allChats]').click({timeout:3000});await tap('扫描并永久删除');
 assert.equal((await page.locator('[data-op=batchChats]').getAttribute('data-id')).split(',').length,4);
 await tap('取消');
 const config={deleteChats:true,chatPlan:{freq:'daily',clock:'05:00',rule:'keep',count:1}};
 assert.equal(Q.chatDue(config,fixed-1),false);assert.equal(Q.chatDue(config,fixed),true);
 const weekly={deleteChats:true,chatPlan:{freq:'weekly',clock:'05:00',weekday:new Date(fixed).getDay()}};
 assert.ok(Q.chatDue(weekly,fixed)&&!Q.chatDue(weekly,fixed+86400000));
 const pair=activation.tag+'@/c/00000000-0000-4000-8000-00000000000';
 const orphan={tasks:[],deleteChats:true,chatPlan:{freq:'saved',rule:'days',count:1}};
 const rows=Q.inventory(orphan,pair+'1,'+pair+'2',fixed);
 assert.ok(rows.length===2&&rows.every(r=>r.strict)&&!Q.chatDue(orphan,fixed));
 assert.equal(Q.chatTargets(orphan,rows,fixed+86400000).length,0);
 assert.equal(Q.chatTargets(orphan,rows,fixed+86400001).length,2);
 await page.evaluate(()=>planChat(state.accounts[0]));
 await page.selectOption('#freq','weekly');assert.ok(await page.isVisible('#chatDay'));
 await page.selectOption('#retain','keep');assert.match(await page.innerText('#sheet'),/保留最近的聊天条数/);
 await page.selectOption('#retain','all');assert.ok(!await page.isVisible('#chatCount'));
 await page.evaluate(()=>close());
 config.chatLast=fixed;assert.equal(Q.chatDue(config,fixed+60000),false);
 assert.equal(Q.chatDue(config,fixed+86400000),true);
 const sample=[{due:1,completed:fixed},{due:1,completed:fixed-4*86400000}];
 assert.deepEqual(Q.chatTargets(config,sample,fixed),[sample[1]]);
 config.chatPlan.rule='days';assert.deepEqual(Q.chatTargets(config,sample,fixed),[sample[1]]);
 await page.evaluate(t=>{
   const x=state.accounts[0];x.tasks=[{...t,id:'mock',owned:x.id}];calls.length=0;startChats([x],false);
 },activation);
 const respond=async(mode,code,matches='')=>{
    await page.waitForFunction(()=>calls.length>0,null,{timeout:4000});
    const request=await page.evaluate(()=>calls.shift());assert.equal(request.mode,mode);
    await page.evaluate(r=>portalResult(r),{...request,code,matches});
 };
 await respond('scanChats','scanned',activation.tag+'@/c/00000000-0000-4000-8000-000000000001');
 await page.waitForFunction(()=>!chatBatch);assert.equal(await page.evaluate(()=>calls.length),0);
 await page.evaluate(()=>{close();startChats([state.accounts[0]],true)});
 await respond('scanChats','scanned',activation.tag+'@/c/00000000-0000-4000-8000-000000000001');await respond('chat','chatSent');await respond('scanChats','scanned');
 await page.waitForFunction(()=>!chatBatch);
 assert.match(await page.innerText('#sheet'),/匹配 0 条/);
 await page.evaluate(()=>{
   close();const x=state.accounts[0],due=Date.now()-900000;
   const t={id:'stale',tag:'SQ-123456ABCD',source:'cloud',confirmed:true,priorDue:due+180000,due,requested:due};
   x.tasks=[t];x.logs=[];
   const receipt={account:x.id,id:t.id,tag:t.tag,mode:'check',code:'completedNoTime'};
   portalResult({...receipt,code:'ambiguous'});if(t.archived)throw Error('ambiguous edit');
   portalResult(receipt);portalResult(receipt);
   if(!t.archived||x.logs.length!==1||!x.logs[0].result.includes('改期未核实'))throw Error('completed edit');
 });
 await page.evaluate(()=>{
   close();busy=false;calls.length=0;
   const other=state.accounts.find(x=>x!==a);other.pc=null;other.at=Date.now()-900000;
   other.five=null;other.week=null;other.tasks=[];
   other.logs=[{source:'cloud',due:Date.now()-3600000,checked:Date.now(),activation:true,title:'fixture',result:'完成'}];
   const selected=a.id,initial=a.at;
   accounts();run('accountSync',other.id);
   const request=calls.pop();
   if(request.account!==other.id||!request.background)throw Error('sync wrong target');
   portalResult({...request,code:'network'});
   if(a.id!==selected||a.at!==initial)throw Error('profile changed');
   close();newEditor(other);
   const pending=calls.pop();
   if(!pending||pending.mode!=='sync'||planner(editor).five)throw Error('must sync before inference');
   $('#name').value='keep';$('#clock').value='09:43';$('#clock').dispatchEvent(new Event('input',{bubbles:true}));
   portalResult({...pending,code:'network'});
   if(!planner(editor).five?.inferred||other.five||$('#clock').value!=='09:43'||$('#name').value!=='keep')throw Error('fallback, cache or form');
   $('#kind').value='five';$('#kind').dispatchEvent(new Event('change',{bubbles:true}));
   if(formTask().due!==Q.round(other.logs[0].due+18000000+Number(editor.delays.five)*60000))throw Error('reset delay');
   run('editorSync','');
   portalResult({...calls.pop(),code:'usage',five:{reset:Date.now()+900000,left:65},week:{reset:Date.now()+9000000,left:84}});
   if(planner(editor).five.inferred||other.five.left!==65||a.at!==initial)throw Error('prefer synced quota');
   close();go('log');if(!document.querySelector('.runTime strong')||!document.body.innerText.includes('计划'))throw Error('history time');
 });
 console.log('PASS per-profile sync, sync before inference, preserving manual edits, real reset precedence, prominent times');
 await page.evaluate(()=>{
   close();busy=false;calls.length=0;state.pc='';state.accounts=state.accounts.slice(0,2);
   for(const x of state.accounts){x.pc='';x.tasks=[];x.deleteChats=false;x.at=0}
   state.selected=state.accounts[0].id;go('home');accounts();
   if(batch||$('#autoQuota').checked)throw Error('disabled startup sync');
   $('#autoQuota').click();syncOnOpen();syncAll();
   if(calls.length!==1||calls[0].account!==a.id)throw Error('duplicate batch');
   portalResult({...calls[0],code:'login'});
 });
 await page.waitForFunction(()=>calls.length===2);
 await page.evaluate(()=>{
   const second=calls[1];if(second.account===a.id||second.mode!=='sync'||!second.background)throw Error('second account');
   portalResult({...second,code:'usage',five:{left:80,reset:Date.now()+3600000},week:{left:95,reset:Date.now()+7200000}});
 });
 await page.waitForFunction(()=>!batch);
 await page.evaluate(()=>{
   if(!batchLabel.includes('1 / 2')||a.at||!state.accounts[1].at)throw Error('batch counts');
   close();calls.length=0;go('tasks');
   const fixture=()=>({source:'cloud',id:uid(),days:0,due:Q.round(Date.now()+86400000),tag:'SQ-AA01234567',title:'pending',kind:'custom'});
   const start=()=>{const t=fixture();a.tasks=[t];portal(a,'create',t);return [t,calls.pop(),a.id+'/'+t.id]};
   let [t,req,key]=start();
   run('edit',key);
   if(stopped.id!==t.id||reserve(a.id,t.id,req.due)||!editor)throw Error('edit must revoke old submit');
   portalResult({...req,code:'cancel'});close();
   [t,req,key]=start();
   run('del',key);if(!a.tasks.includes(t))throw Error('required confirmation');
   run('cancelCreation',key);
   if(a.tasks.length||reserve(a.id,t.id,req.due))throw Error('cancel before send');
   portalResult({...req,code:'cancel'});
   [t,req,key]=start();
   if(!reserve(a.id,t.id,req.due))throw Error('reserve edit');
   run('edit',key);run('bump','30');run('create','');
   if(!t.followUp||calls.length)throw Error('did not queue edit');
   portalResult({...req,code:'found',submitted:true});
   const edit=calls.pop();
   if(edit?.mode!=='edit'||edit.priorDue!==req.due||edit.due!==req.due+1800||edit.tag!==req.tag)throw Error('original identity changed');
   portalResult({...edit,code:'found'});
   [t,req,key]=start();
   if(!reserve(a.id,t.id,req.due))throw Error('reserve delete');
   run('del',key);run('cancelCreation',key);
   portalResult({...req,code:'ambiguous',submitted:true});
   if(calls.length||!t.followUp||!a.tasks.includes(t))throw Error('unsafe deletion');
   portalResult({...req,mode:'check',code:'found'});
   const del=calls.pop();if(del?.mode!=='delete'||del.tag!==req.tag)throw Error('deferred delete');
   portalResult({...del,code:'deleted'});if(a.tasks.length)throw Error('verified deletion');
 });
 console.log('PASS sync batch isolation and recovery, pre-send cancellation, edit and delete after verified receipt');
 assert.deepEqual(errors,[]);console.log('PASS touch UI, two accounts, save/reload, delays, weekday edit, deletion guards, usage parser, '+views+' viewport/theme/page checks');
 }finally{await browser.close()}
})().catch(err=>{console.error(err);process.exitCode=1});
