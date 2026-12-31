'use strict';
const $=s=>document.querySelector(s), Q=Quota, native=window.Device;
const scheme=matchMedia('(prefers-color-scheme:dark)');
window.applyTheme=()=>document.body.classList.toggle('dark',native?.dark?.()??scheme.matches);
applyTheme();scheme.addEventListener('change',applyTheme);
const icons={
 home:'M3 10l9-7 9 7v10H3z M9 20v-7h6v7',tasks:'M9 5h12M9 12h12M9 19h12M3 5l1 1 2-3M3 12h2M3 19h2',
 queue:'M3 5h17M3 12h6M3 19h6M13 10l8 5-8 5z',log:'M3 11a9 9 0 1 1 2 7M3 4v7h6M12 7v6l3 2',
 prefs:'M3 6h5M12 6h9M3 18h10M17 18h4M8 3h4v6H8zM13 15h4v6h-4z',
 plus:'M12 4v16M4 12h16',close:'M6 6l12 12M6 18L18 6',down:'M6 9l6 6 6-6',
 refresh:'M20 10a8 8 0 0 0-14-4L3 9M3 4v5h5M4 14a8 8 0 0 0 14 4l3-3M21 20v-5h-5',
 bolt:'M14 2L4 14h7l-1 8 10-13h-7z',drag:'M4 8h16M4 12h16M4 16h16',pc:'M2 4h20v13H2zM8 21h8M12 17v4',
 trash:'M3 6h18M9 6V3h6v3M5 6l1 14q0 1 1 1h10q1 0 1-1l1-14M10 10v7M14 10v7',
 cloud:'M6 19a5 5 0 0 1-1-9 7 7 0 0 1 14-1 5 5 0 0 1 0 10z',ok:'M4 12l5 5L20 6',clock:'M12 3a9 9 0 1 0 .1 0M12 7v5l4 2'};
const svg=k=>'<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round"><path d="'+icons[k]+'"/></svg>';
const esc=s=>String(s??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const uid=()=>Array.from(crypto.getRandomValues(new Uint8Array(12)),x=>x.toString(16).padStart(2,'0')).join('');
const fresh=()=>({accounts:[],selected:'',paused:false,privacy:false});
let state=JSON.parse(native?native.load():localStorage.quota||'null')||fresh(),tab='home',a,editor,busy=false,toastTimer;
function defaultChats(x){
 if(!x.chatPlan||x.chatPlan.freq==='interval'){
   const enabled=x.deleteChats!==false;
   x.deleteChats=enabled;x.chatPlan={freq:enabled?'saved':'off',rule:'days',count:1};
 }
}
state.accounts.forEach(defaultChats);
const pages={home:'概览',tasks:'计划',queue:'续跑',log:'记录',prefs:'设置'};
const title=(t,extra='')=>'<div class="title"><h2>'+t+'</h2>'+extra+'</div>';
const btn=(label,op,cls='',id='',icon='')=>'<button type="button" data-op="'+op+'" data-id="'+esc(id)+'" class="'+cls+'">'+(icon?svg(icon):'')+label+'</button>';
const icon=(key,op,label)=>'<button class="icon" data-op="'+op+'" aria-label="'+label+'">'+svg(key)+'</button>';
const empty=(key,h,p,action='')=>'<div class="card empty">'+svg(key)+'<h3>'+h+'</h3><p>'+p+'</p>'+action+'</div>';
const line=(h,p,b='')=>'<div class="line"><div><h3>'+h+'</h3><small>'+p+'</small></div>'+b+'</div>';
const row=(x,y)=>'<div class="row">'+x+y+'</div>';
const actions=(...b)=>'<div class="actions">'+b.join('')+'</div>';
const card=s=>'<div class="card">'+s+'</div>';
const tag=s=>'<span class="chip">'+esc(s)+'</span>';
const mask=x=>!x?'添加账号':state.privacy?(x.email||x.name).slice(0,1)+'••• · '+x.id.slice(-4):x.name||x.email;
const account=id=>state.accounts.find(x=>x.id===id);
function toast(s){let o=$('output');o.textContent=s;o.hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>o.hidden=true,3400)}
function save(){const data=JSON.stringify(state);if(native){if(!native.save(data))throw Error('保存失败，请检查手机剩余空间')}else localStorage.quota=data}
function close(){ $('#shade').hidden=$('#sheet').hidden=true;$('#sheet').innerHTML='';$('#app').inert=false;$('nav').inert=false;editor=null;document.body.style.overflow=''}
function sheet(t,html){$('#sheet').innerHTML='<header><h2>'+esc(t)+'</h2>'+icon('close','close','关闭')+'</header>'+html;$('#shade').hidden=$('#sheet').hidden=false;$('#app').inert=true;$('nav').inert=true;$('#sheet').scrollTop=0;document.body.style.overflow='hidden'}
function confirmAction(h,p,action,id){sheet(h,'<p>'+esc(p)+'</p><div class="foot">'+actions(btn('取消','close'),btn('确认删除',action,'danger',id))+'</div>')}
function go(page){tab=page;close();render();window.scrollTo(0,0)}
function tick(){document.querySelectorAll('[data-reset]').forEach(el=>el.textContent=Q.remaining(+el.dataset.reset))}
function meter(label,w,color){
 const left=w?.left,percent=Number.isFinite(left)?Math.max(0,Math.min(100,left)):null;
 return '<div class="meter"><div class="legend"><span class="dot" style="background:'+color+'"></span>'+label+'</div><div class="ring"><svg viewBox="0 0 120 120"><g fill="none" stroke-width="9"><circle cx="60" cy="60" r="49" stroke="#ffffff21"/><circle cx="60" cy="60" r="49" stroke="'+color+'" stroke-linecap="round" stroke-dasharray="'+(percent*3.07876)+' 310" transform="rotate(-90 60 60)"/></g></svg><div><b>'+(percent===null?'—':percent+'%')+'</b><small>剩余</small></div></div><div class="clock" data-reset="'+(w?.reset||0)+'"></div><small>'+(w?.reset?(w.approx?'约 ':'')+Q.stamp(w.reset)+' 重置':'等待同步')+'</small></div>';
}
function next(t){return Q.next(t)}
function visible(x){return x.tasks.filter(t=>!t.archived).sort((l,r)=>next(l)-next(r))}
const newTask=()=>btn('新建计划','new','primary','','plus');
function task(x,t){
 let d=next(t),id=x.id+'/'+t.id;
 const mirror=t.source==='mirror',local=t.source==='pc',status=mirror?'电脑登记':t.changed?'官网待同步':t.paused?'已暂停':local?(t.status||'已在电脑保存'):t.pending?'提交待核实':t.confirmed?'官网已核验':'草稿';
 const day=d?Q.date(new Date(d)).slice(5).replace('-','/'):'等待重置';
 return '<div class="card task">'+row('<b class="time">'+(d?Q.time(new Date(d)):'—')+'</b>',tag((local?'电脑':'云端')+' · '+status))+
 '<small>'+day+'　'+Q.frequency(t.days)+'</small><h3>'+esc(t.title)+'</h3><small>'+esc(t.detail||'轻量激活 · GPT-6 Luna')+'</small>'+
 (!local&&d>0&&!t.paused?'<small class="activationRange rangeTime">预计激活范围　'+Q.activationRange(d)+(t.priorDue?' · 按申请时间估算，改期待核实':t.changed?' · 官网待同步':'')+'</small>':'')+
 (!local&&d>0&&d+300000>Date.now()&&!t.paused?'<small class="resetPreview">'+esc(Q.resetPreview(d,x))+'</small>':'')+
 (t.followUp?'<small class="activationRange">'+(t.followUp.change?'待改至 '+Q.stamp(t.followUp.change.due):'待删除')+' · 核验前原计划仍可能执行</small>':'')+
 (t.message?'<small>'+esc(t.message)+'</small>':'')+
 (t.checked?'<small>核验于 '+Q.stamp(t.checked)+'</small>':'')+
 (mirror?'':actions(local?btn(t.paused?'启用':'暂停','toggle','',id):!t.confirmed&&!t.pending?btn('创建','submit','primary',id):btn('官网','manage','',id),btn('检验','check','',id),btn('编辑','edit','',id),btn('删除','del','danger',id)))+'</div>';
}
function home(){
 const plan=a&&visible(a).find(t=>!t.paused&&!t.changed&&(t.confirmed||t.source==='pc')&&next(t)>Date.now());
 return '<h1>额度概览</h1><div class="grid"><div><div class="card hero"><div class="row">'+meter('五小时',a?.five,'#89baff')+meter('每周',a?.week,'#52e7c8')+'</div><footer>'+row('<span>'+esc(a?.plan||'Codex')+'</span>',a?.at?'同步于 '+Q.stamp(a.at):'尚未同步')+'</footer></div>'+(a?.syncError?'<p class="hint">'+esc(a.syncError)+'</p>':'')+'<div class="actions large">'+
 (a?newTask()+btn(a.pc?'立即激活':'5 分钟后激活','activate','','','bolt'):btn('连接 ChatGPT','add','primary','','plus')+btn('配对电脑','pair','','','pc'))+'</div></div><div>'+
 (a?title('下一次执行',btn('全部计划','tasks','text'))+(plan?task(a,plan):empty('clock','暂无已启用的计划',visible(a).length?'草稿与待核实任务可在计划页查看。':'可选择固定时间，或在额度重置后激活。'))+
 card(line('续跑队列',runner()?.pc?(runner().queue||[]).filter(t=>!t.ignored).length+' 项待处理':'配对电脑后查看中断的任务',btn('查看','queue'))):
 title('开始使用')+card(line('云端激活','通过 ChatGPT 账号创建和核验定时任务，电脑关机后仍由云端执行。')+line('电脑续跑','连接个人电脑，查看额度并安排中断的工程继续执行。')))+
 '</div></div>';
}
function plans(){
 const groups=state.accounts.filter(x=>visible(x).length);
 return row('<h1>激活计划</h1>',newTask())+(groups.length?groups.map(x=>title(esc(mask(x)),btn('添加','new','text',x.id,'plus'))+visible(x).map(t=>task(x,t)).join('')).join(''):empty('tasks','还没有待办计划','已完成的单次任务会自动移入执行记录。'));
}
function runner(){return state.accounts.find(x=>x.pc&&x.pc===state.runner)||state.accounts.find(x=>x.pc)||a}
function queue(){
 const a=runner();
 return row('<h1>续跑队列</h1>',btn('重新扫描','scan'))+(!a?.pc?empty('pc','连接工作电脑','续跑需要访问电脑上的 Codex 工程。',btn('配对电脑','pair','primary')):
 !a.queue.length?empty('queue','暂无中断任务','只显示最后一轮因额度耗尽而停止的任务。'):
 '<p class="sub">执行账号 · '+esc(mask(a))+'。扫描电脑本地会话，切换查看账号不影响队列，额度不足即停止。拖动手柄可排序。</p><div class="foot">'+actions(btn('按顺序安排','batch','primary'),btn('只选勾选项','checked'))+'</div><div id="sort">'+a.queue.map((t,i)=>'<article data-key="'+esc(t.key)+'" class="card '+(t.ignored?'fade':'')+'"><div class="row"><input aria-label="选择" type=checkbox data-key="'+esc(t.key)+'" '+(t.checked?'checked ':'')+(t.ignored?'disabled':'')+'><div style="flex:1"><h3>'+(i+1)+'　'+esc(t.title)+'</h3><small>'+esc(t.model)+' · '+Q.stamp(t.updated)+'</small></div><button class="grip" aria-label="调整顺序">'+svg('drag')+'</button></div><div class="foot">'+actions(btn(t.ignored?'恢复':'忽略','ignore','',t.key),btn('上移','up','',t.key),t.ignored?'':btn('定时','timed','',t.key)+btn('继续','resume','',t.key))+'</div></article>').join('')+'</div>');
}
function logs(){
 const entries=state.accounts.flatMap(x=>x.logs.map((r,i)=>({...r,x,i}))).sort((l,r)=>(r.actual||r.due||r.checked)-(l.actual||l.due||l.checked));
 return '<h1>执行记录</h1><p class="sub">全部账号 · 每个账号最多保留 300 条执行记录</p>'+(entries.length?entries.map(r=>card('<div class="runTime"><strong>'+Q.time(new Date(r.actual||r.due||r.checked))+'</strong><span>'+Q.stamp(r.actual||r.due||r.checked).slice(0,5)+' · '+(r.actual?'执行':r.due?'计划':r.source==='cloud'?'核验':'记录')+'</span></div>'+line(esc(r.title),esc(mask(r.x)),btn('详情','detail','',r.x.id+'/'+r.i))+'<p class="sub">'+esc(r.result)+'</p>')).join(''):empty('log','暂无执行记录','保存草稿和切换账号不会计入记录。'));
}
function prefs(){
 const clean=a?.clean;
 return '<h1>偏好设置</h1><p class="sub">本机记录和登录资料保存在 Android 应用私有空间。电脑端数据位置可在 Windows 偏好设置中更改。</p>'+title('账号与设备')+card(line('账号管理',state.accounts.length+' 个账号，独立保存任务和偏好',btn('管理','accounts'))+line('工作电脑',state.pc?'已配对 · '+esc(state.pc):'通过可信局域网连接',btn(state.pc?'管理':'配对','pair'))+line('隐藏账号信息',state.privacy?'已开启':'显示账号名称',btn(state.privacy?'关闭':'开启','privacy')))+
 title('调度')+card(line('激活聊天清理','按账号扫描，永久删除仅回复「1」的激活聊天',btn('选择账号','pickChats'))+(a?line('官网自动清理',clean.mode==='off'?'关闭':clean.mode==='days'?'完成 '+clean.count+' 天后清理':'保留最近 '+clean.count+' 条',btn('修改','clean'))+line('重置后延迟','五小时 '+a.delays.five+' 分钟 · 每周 '+a.delays.week+' 分钟',btn('修改','delay')):'')+
 line('到期核验提醒',native?.exact()?'精确闹钟可用':'系统可能延迟通知',btn('设置','alarms'))+
 (state.pc?line('电脑本地计划',state.paused?'已暂停':'已启用',btn(state.paused?'恢复':'暂停','pauseAll')):''))+
 title('关于')+card(line('Codex 额度调度器','Android · 1.19.4',btn('说明','about')));
}
function render(){
 a=account(state.selected)||state.accounts[0];
 $('#app').innerHTML='<div class="head"><button data-op="accounts"><div class="avatar">'+(a?esc((mask(a)[0]||'Q').toUpperCase()):svg('bolt'))+'</div><span><strong class="clip">'+esc(mask(a))+'</strong><small class="clip">'+esc(a?(a.pc?'电脑已配对':'ChatGPT 云端')+' · '+a.id.slice(-4).toUpperCase():'Codex 额度调度器')+'</small></span>'+svg('down')+'</button><button class="icon" data-op="github" aria-label="GitHub · 关于与检查更新"><svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M10.226 17.284c-2.965-.36-5.054-2.493-5.054-5.256 0-1.123.404-2.336 1.078-3.144-.292-.741-.247-2.314.09-2.965.898-.112 2.111.36 2.83 1.01.853-.269 1.752-.404 2.853-.404 1.1 0 1.999.135 2.807.382.696-.629 1.932-1.1 2.83-.988.315.606.36 2.179.067 2.942.72.854 1.101 2 1.101 3.167 0 2.763-2.089 4.852-5.098 5.234.763.494 1.28 1.572 1.28 2.807v2.336c0 .674.561 1.056 1.235.786 4.066-1.55 7.255-5.615 7.255-10.646C23.5 6.188 18.334 1 11.978 1 5.62 1 .5 6.188.5 12.545c0 4.986 3.167 9.12 7.435 10.669.606.225 1.19-.18 1.19-.786V20.63a2.9 2.9 0 0 1-1.078.224c-1.483 0-2.359-.808-2.987-2.313-.247-.607-.517-.966-1.034-1.033-.27-.023-.359-.135-.359-.27 0-.27.45-.471.898-.471.652 0 1.213.404 1.797 1.235.45.651.921.943 1.483.943.561 0 .92-.202 1.437-.719.382-.381.674-.718.944-.943"/></svg></button>'+icon('refresh','refresh','刷新')+'</div>'+({home,tasks:plans,queue,log:logs,prefs})[tab]();
 $('nav').innerHTML=Object.entries(pages).map(([k,v])=>btn('<i>'+svg(k)+'</i>'+v,k,tab===k?'on':'')).join('');
 tick();
}
function seg(key,choices,value){return '<div class="seg">'+Object.entries(choices).map(([k,v])=>btn(v,'set',String(value)===k?'on':'',key+'/'+k)).join('')+'</div>'}
function field(label,id,value,type='text',opts=''){return '<label>'+label+'<input type="'+type+'" id="'+id+'" value="'+esc(value)+'" '+opts+'></label>'}
function select(label,id,choices,v){return '<label>'+label+'<select id="'+id+'">'+Object.entries(choices).map(([k,t])=>'<option value="'+k+'" '+(k===v?'selected':'')+'>'+t+'</option>').join('')+'</select></label>'}
let quotaRequest=null;
let batch=null,batchLabel='',batchNotes=new Map(),resumeReview=false;
function refreshAccounts(){
 if($('#batchStatus')){
   const scroll=$('#sheet').scrollTop;
   accounts();$('#sheet').scrollTop=scroll;
 }
}
function syncAll(automatic=false){
 if(batch||!native||!state.accounts.length||automatic&&state.syncOnOpen===false)return;
 const pending=[...state.accounts].sort((x,y)=>Number(y===a)-Number(x===a));
 batch={pending,count:pending.length,ok:0};
 batchNotes.clear();batchLabel='等待同步…';
 refreshAccounts();nextSync();
}
function nextSync(){
 if(!batch||batch.active)return;
 if(busy||chatBatch||jobs.length||document.hidden){setTimeout(nextSync,600);return}
 const x=batch.pending.shift();
 if(!x){
   batchLabel='已同步 '+batch.ok+' / '+batch.count+' 个账号'+(batch.ok<batch.count?' · 其余请检查登录或网络':'');
   batch=null;refreshAccounts();toast(batchLabel);
   if(resumeReview){resumeReview=false;setTimeout(review,650)}
   return;
 }
 if(!state.accounts.includes(x)){nextSync();return}
 batch.active=x;batch.before=x.at||0;
 batchLabel='正在同步 '+(batch.count-batch.pending.length)+' / '+batch.count;
 batchNotes.set(x,'同步中…');refreshAccounts();
 try{syncFor(x,editor?.x===x&&$('#syncStatus')?editor:null)}
 catch(err){endSync(x,err.message)}
}
function endSync(x,msg){
 if(!batch||batch.active!==x)return;
 const ok=x.at>batch.before;
 if(ok)batch.ok++;
 batchNotes.set(x,ok?'已同步':msg||'未能更新');
 batch.active=null;
 refreshAccounts();setTimeout(nextSync,200);
}
window.syncOnOpen=()=>syncAll(true);
function planner(f){return f.tried&&f.source==='cloud'?Q.planning(f.x):f.x}
function syncFor(x,f=null){
 bridge();
 if(!x||!state.accounts.includes(x))return;
 if(f){readForm();$('#syncStatus').textContent='正在同步目标账号…'}
 quotaRequest={x,f};
 try{
   if(x.pc&&state.pc){document.body.classList.add('syncing');pc('refresh',x)}
   else portal(x,'sync',null,true);
 }catch(err){quotaRequest=null;busy=false;document.body.classList.remove('syncing');throw err}
}
function finishSync(x,msg){
 const request=quotaRequest;
 if(!request||request.x!==x)return;
 quotaRequest=null;document.body.classList.remove('syncing');
 endSync(x,msg);
 const f=request.f;
 if(!f){if($('#sheet [data-op=accountSync]'))accounts();return}
 if(f!==editor||!$('#syncStatus'))return;
 readForm();f.tried=true;f.syncMessage=msg;
 const v=planner(f),s=Q.suggest(v);
 if(!f.t&&!f.edited&&f.frequency==='once'&&f.kind==='custom'&&s.kind!=='custom'){
    const d=new Date(s.due);f.date=Q.date(d);f.clock=Q.time(d);
 }
 const scroll=$('#sheet').scrollTop;drawEditor();$('#sheet').scrollTop=scroll;
}
function newEditor(x,t,job){
 if(!x)return accounts();
 const plan=t?.followUp?.change||t;
 const s=Q.suggest(x),d=new Date(plan&&(plan.days||plan.due>Date.now())?next(plan):s.due);
 editor={x,t,lockedJob:!!job||!!(t?.job&&t.job!=='smart'),weekMask:t?.weekMask||127,more:t?.days&&t.times?t.times.split(',').filter(v=>v!==Q.time(d)):[],job:job||t?.job||'',name:t?.title||'',source:t?.source||(job?'pc':'cloud'),kind:t?.source==='pc'?t.kind:'custom',days:t?.days||0,repeat:t?.repeat||false,
   frequency:!t?.days?'once':t.days===127?'daily':t.days===31?'work':'weekly',date:Q.date(d),clock:Q.time(d),
   delays:{...x.delays,both:5},start:t?.start||'00:00',end:t?.end||'23:59'};
 if(t?.kind&&t.source==='pc'&&t.delay!=null)editor.delays[t.kind]=t.delay;
 if(plan&&plan!==t){
    editor.name=plan.title;editor.days=plan.days;
    editor.frequency=!plan.days?'once':plan.days===127?'daily':plan.days===31?'work':'weekly';
 }
 drawEditor();
 if(quotaRequest?.x===x)quotaRequest.f=editor;
 if(!job&&!t&&native&&!busy&&(x.at||x.logs?.length||x.email)&&(!x.at||Date.now()-x.at>300000||s.kind==='custom'))syncFor(x,editor);
}
function readForm(){
 const f=editor;if(!f)return;
 f.more.forEach((v,i)=>{if($('#time'+i))f.more[i]=$('#time'+i).value});
 for(const k of ['date','clock','start','end','name'])if($('#'+k))f[k]=$('#'+k).value;
 if($('#minutes'))f.delays[f.kind]=$('#minutes').value;
}
function drawEditor(){
 const f=editor,x=f.x,v=planner(f),s=Q.suggest(v),cloud=f.source==='cloud',once=f.frequency==='once',reset=once&&f.kind!=='custom';
 sheet(f.t?'编辑计划':f.job?'安排续跑':'新建激活',
 row('<small>'+esc(mask(x))+'</small>',btn('同步额度','editorSync','text'))+
 '<small id="syncStatus">'+esc(f.syncMessage||'')+(v.five?.inferred||v.week?.inferred?' · '+(v.five?.inferred?'5h ':'')+(v.week?.inferred?'周 ':'')+'重置按本账号激活记录推算，仅供参考':'')+'</small>'+
 (!f.t&&!f.lockedJob?seg('source',{cloud:'ChatGPT 云端',pc:'电脑本地'},f.source):'')+
 '<p class="sub">'+(cloud?'官网确认创建后，电脑关机也能执行。':'需配对电脑，计划由电脑上的调度器执行。')+'</p>'+
 field('计划名称（可选）','name',f.name,'text','maxlength=38 placeholder="轻量激活"')+
 (!cloud&&!f.lockedJob?'<label>执行方式</label>'+seg('job',{'':'轻量激活',smart:'优先续跑'},f.job):'')+
 (!reset?'<label>重复</label>'+seg('frequency',{once:'不重复',daily:'每天',work:'工作日',weekly:'每周'},f.frequency):'')+
 (f.frequency==='weekly'?'<div class="seg days">'+[...'一二三四五六日'].map((v,i)=>btn(v,'weekday',(f.days&(1<<i))?'on':'',i)).join('')+'</div>':'')+
 (once?select('触发条件','kind',{custom:'自定义时间',five:'下一次五小时额度重置',week:'下一次周额度重置',...(!cloud?{both:'额度均恢复'}:{})},f.kind):'')+
 (reset?field('重置后延迟（分钟）','minutes',f.delays[f.kind],'number','min=0 max=1440 inputmode=numeric')+
 (!cloud?'<label>允许执行的星期</label><div class="seg days">'+[...'一二三四五六日'].map((v,i)=>btn(v,'maskDay',(f.weekMask&(1<<i))?'on':'',i)).join('')+'</div>'+seg('repeat',{false:'仅下一次',true:'每次重置'},f.repeat)+'<div class="row form">'+field('允许开始','start',f.start,'time')+field('允许结束','end',f.end,'time')+'</div>':''):
 '<div class="row form">'+(once?field('日期','date',f.date,'date','min="'+Q.date(new Date())+'"'):'')+field('时间','clock',f.clock,'time')+'</div>'+
 (!once&&!cloud?f.more.map((v,i)=>'<div class="row form">'+field('其他时间','time'+i,v,'time')+btn('移除','dropTime','danger',i)+'</div>').join('')+btn('添加时间','moreTime','text','','plus'):'')+
 (once?btn((s.kind==='custom'?'从现在起 5 分钟':(s.kind==='week'?'周':'5 小时')+'重置后 '+s.delay+' 分钟')+' · '+Q.stamp(s.due),'suggest','text'):'')+
 actions(...[-5,5,30].map(n=>btn((n>0?'+':'')+n+' 分钟','bump','',n))))+
 '<div class="hint" id="expected"></div>'+
 (f.job?'<p class="sub">续跑允许在原工程写入。电脑 Codex 未运行时仅轻量激活，保留队列。</p>':'<p class="sub">GPT-6 Luna · 轻度 · 仅回复数字 1，仍可能消耗额度。</p>')+
 '<div class="foot">'+actions(cloud?btn(f.t?.confirmed?'仅保存本机修改':f.t?'保存修改':'保存草稿','draft'):'',btn(cloud?(f.t?.confirmed?'保存并自动检验':'创建并自动检验'):'保存并启用','create','primary'))+'</div>'+
 (cloud?btn('复制创建指令','copy','text wide'):''));
 preview();
}
function formTask(){
 readForm();const f=editor;
 if(f.frequency==='weekly'&&!f.days)throw Error('请至少选择一个星期');
 const days=({once:0,work:31,daily:127,weekly:f.days})[f.frequency];
 const times=days&&f.source==='pc'?[f.clock,...f.more]:[];
 if(times.length>30||times.includes('')||new Set(times).size!==times.length)throw Error('请填写最多 30 个不同的时间');
 if(f.source==='pc'&&!days&&f.kind!=='custom'&&!f.weekMask)throw Error('请选择允许执行的星期');
 const t=Q.prepare(planner(f),{times:times.sort().join(','),weekMask:f.weekMask,id:f.t?.id||uid(),date:f.date,clock:f.clock,days,delay:f.delays[f.kind],kind:f.kind,job:f.job,source:f.source,repeat:f.repeat,start:f.start,end:f.end});
 t.clock=Q.time(new Date(t.due));
 const detail=(t.kind==='custom'?Q.frequency(days):({five:'五小时重置',week:'周重置',both:'额度均恢复'})[t.kind]+' +'+t.delay+' 分钟');
 t.title=f.name.trim()||detail+' · '+(f.job?'续跑':'轻量激活');
 t.detail=detail+' · '+(f.job?'继续工作区任务':'GPT-6 Luna 轻度');
 return t;
}
function preview(){try{const t=formTask();$('#expected').textContent='下次执行　'+Q.stamp(t.due)+'　'+Intl.DateTimeFormat().resolvedOptions().timeZone+(editor.x[t.kind]?.approx?' · 重置时间按官网倒计时估算':'');
 if(t.source==='cloud'){
   const range=document.createElement('div');range.className='activationRange';
   range.textContent='预计激活范围　'+Q.activationRange(t.due)+' · 官网排期前后约 5 分钟';
   const reset=document.createElement('div');reset.className='resetPreview';reset.textContent=Q.resetPreview(t.due,editor.x);
   $('#expected').append(range,reset);
 }
 }catch(e){$('#expected').textContent=e.message}}
let creation=null;
function cancelUnsent(x,t){
 if(!t||creation!==t||t.sent||t.pending||t.confirmed)return false;
 // JS is also the only place that grants the final click. Revoke it before notifying Java.
 creation=null;
 native.cancelCreate(x.id,t.id,t.requested/1000);
 t.message='已停止提交 · 草稿';save();
 return true;
}
function deferCreation(x,t,change,open=true){
 if(!x.tasks.includes(t)||t.archived||!t.tag)throw Error('原任务已变化，请刷新');
 t.followUp={owner:x.id,tag:t.tag,due:t.due,days:t.days,change,open};
 save();go('tasks');
 if(!busy)portal(x,'check',t,true);
 toast('已保存，核验原任务后自动处理');
}
function afterReceipt(x,t,r){
 const job=t.followUp;
 if(!job||job.owner!==x.id||job.tag!==t.tag||t.tag!==r.tag||job.due!==t.due||job.days!==t.days||
    t.requested!==r.due*1000||!['create','check'].includes(r.mode)||t.archived||t.priorDue)return false;
 const unsent=r.code==='unsent'&&!t.sent&&!t.pending&&!t.confirmed;
 if(!unsent&&(!t.confirmed||t.pending||!['found','paused'].includes(r.code)))return false;
 const change=job.change;
 if(change){
    if(change.id!==t.id||change.tag!==t.tag||change.source!=='cloud'||(!change.days&&change.due<=Date.now())||
       x.tasks.some(v=>v!==t&&(Q.overlap(v,change)||v.priorDue&&Q.overlap({days:v.priorDays,due:v.priorDue},change)))){
       t.message='改期时间过期或冲突，请重新编辑';return false;
    }
    if(!unsent){
       change.confirmed=true;change.sent=t.sent;
       if(change.days!==t.days||change.due!==t.due){
         change.priorDue=t.due;change.priorDays=t.days;change.originalOwner=t.owned;
         change.changed=true;change.message='排期待同步，原计划仍可能执行';
       }else Object.assign(change,{owned:t.owned,submittedDue:t.submittedDue,paused:t.paused});
    }
    x.tasks[x.tasks.indexOf(t)]=change;
 }else if(unsent)x.tasks=x.tasks.filter(v=>v!==t);
 delete t.followUp;save();render();
 if(!change&&!unsent)portal(x,'delete',t);
 else if(change&&job.open&&(unsent||change.priorDue))portal(x,unsent?'create':'edit',change);
 else toast(change?'已保存修改':'已取消创建');
 return true;
}
function persist(open){
 const f=editor,x=f.x,t=formTask();
 if(busy&&open&&(!f.t||creation!==f.t)&&!f.t?.pending&&!f.t?.followUp)throw Error('正在使用官网，请稍后提交或先保存草稿');
 if(t.source==='pc'){if(!x.pc)throw Error('请先在设置中配对电脑');return pc('schedule',x,{task:t})}
 const original=f.t;
 if(original&&(!x.tasks.includes(original)||original.archived))throw Error('任务已变化，请返回列表');
 t.tag=original?.tag||'SQ-'+t.id.slice(0,10).toUpperCase();
 if(original?.pending||original?.followUp||creation&&creation===original){
   if(t.kind!=='custom')x.delays[t.kind]=t.delay;
   return deferCreation(x,original,t,open);
 }
 if(original?.confirmed){
   t.confirmed=true;t.sent=original.sent;
   const priorDue=original.priorDue||original.due,priorDays=original.priorDays??original.days;
   if(priorDue===t.due&&priorDays===t.days&&!original.priorDue){
     for(const k of ['owned','submittedDue','checked','paused','message','changed'])t[k]=original[k];
   }else{
     t.priorDue=priorDue;t.priorDays=priorDays;t.changed=true;
     t.originalOwner=original.originalOwner||original.owned;
     t.message='排期待同步，原计划仍可能执行';
   }
 }
 if(original)x.tasks[x.tasks.indexOf(original)]=t;else x.tasks.push(t);
 if(t.kind!=='custom')x.delays[t.kind]=t.delay;
 save();go('tasks');
 if(t.confirmed&&!t.priorDue)return toast('已保存，官网排期未改变');
 if(open)portal(x,t.confirmed?'edit':'create',t);
 else toast(t.confirmed?'已保存本地修改，请同步官网':'已保存草稿');
}
function add(email,name,id=uid()){
 const x={id,name,email,delays:{five:5,week:5},tasks:[],logs:[],queue:[],clean:{mode:'days',count:3}};
 defaultChats(x);state.accounts.push(x);state.selected=x.id;return x;
}
function accounts(){
 sheet('账号管理',(state.accounts.length?btn(batch?'同步中…':'一键同步全部','allSync','wide primary','','refresh'):'')+
 '<label class="autoSync"><input type="checkbox" id="autoQuota" '+(state.syncOnOpen===false?'':'checked')+'>打开软件时自动同步全部账号</label>'+
 '<small id="batchStatus">'+esc(batchLabel)+'</small>'+
 state.accounts.map(x=>line(esc(mask(x)),esc((state.privacy?'':x.email+' · ')+visible(x).length+' 项计划'+(x.at?' · '+Q.stamp(x.at)+' 同步':'')+(batchNotes.has(x)?' · '+batchNotes.get(x):'')),actions(btn('同步','accountSync','text',x.id),btn(x===a?'当前':'切换','switch','',x.id),btn('管理','account','',x.id)))).join('')+
 '<div class="foot">'+btn('添加 ChatGPT 账号','add','primary wide','','plus')+'</div>'+btn('配对工作电脑','pair','wide text'));
 if(batch)$('#sheet [data-op=allSync]').disabled=true;
 $('#autoQuota').onchange=e=>{state.syncOnOpen=e.target.checked;save()};
}
function editAccount(x){
 sheet(x?'管理账号':'添加账号',(x?.email?'<p>'+esc(x.email)+'</p>':field('ChatGPT 登录邮箱','email','','email','autocomplete=off'))+
 field('账号别名','alias',x?.name||'','text','maxlength=24')+
 '<p class="sub">使用独立的官网窗口登录，仅核对页面显示的邮箱。可先保存账号和草稿。</p>'+
 '<div class="foot">'+actions(btn('保存','saveAccount','',x?.id),btn('登录并同步','login','primary',x?.id))+'</div>'+
 (x?btn('删除账号','remove','danger wide',x.id):''));
}
function storeAccount(x,login){
 const mail=x?.email||$('#email').value.trim().toLowerCase();
 if(!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(mail))throw Error('请填写登录邮箱');
 if(!x?.email&&state.accounts.some(y=>y!==x&&y.email===mail))throw Error('账号已存在，请直接切换');
 const n=$('#alias').value.trim();x=x||add(mail,n);x.email=mail;x.name=n;state.selected=x.id;save();go('home');if(login)portal(x,'sync');
}
function settings(op){
 if(op==='delay')sheet('重置后延迟',field('五小时重置（分钟）','five',a.delays.five,'number')+field('每周重置（分钟）','week',a.delays.week,'number')+'<p class="sub">只用于此账号的新计划，填 0 表示立即。</p>'+btn('保存','saveDelay','primary wide foot'));
 if(op==='clean')sheet('官网自动清理',select('永久删除仅回复「1」的激活聊天','chatMode',{off:'关闭',on:'自动删除（不可恢复）'},a.deleteChats?'on':'off')+btn('立即清理激活聊天','chatNow','danger')+select('仅处理此账号由本应用创建且已完成的单次任务','mode',{days:'按完成天数清理',keep:'保留最近若干条',off:'关闭'},a.clean.mode)+field('天数或条数','count',a.clean.count,'number')+'<p class="sub">只清理核验通过的任务。清理无法撤销，保留本机执行记录。</p>'+actions(btn('保存设置','saveClean','primary'),btn('检查已完成任务','cleanup')));
 if(op==='pair')return state.pc?settings('manual'):findPC();
 if(op==='manual')sheet('配对电脑','<p>电脑与手机连接同一局域网，电脑可以使用网线。请在电脑上打开调度器。</p>'+field('电脑局域网地址','host',state.pc||'','text','placeholder="192.168.1.10"')+'<p class="sub">核对两端显示的配对码，再在电脑上允许连接。</p>'+actions(btn('自动搜索','searchPC'),btn('请求配对','connect','primary'))+(state.pc?btn('断开配对','disconnect','wide text'):''));
 if(op==='about')sheet('关于额度调度器','<p class="details">独立工具，与 OpenAI 无从属关系。激活会发出请求，无法增加或提前重置套餐额度。\n\n手机通过独立官网窗口登录。登录和官网内容不会发送到第三方服务。配对后电脑仅处理调度器指令。\n\n电脑关机时只能执行已在官网确认的云端任务。浏览器改版或账号登录过期时，打开官网重新核验。\n\nAndroidX WebKit 等组件使用 Apache 2.0 许可。</p>');
}
function findTask(key){const [id,k]=key.split('/'),x=account(id);return [x,x?.tasks.find(t=>t.id===k)]}
function details(id){let [key,i]=id.split('/'),x=account(key),t=x.logs[i],job=x.tasks.find(v=>v.id===t.id&&v.source==='cloud'&&v.archived&&!v.removed&&v.due===t.due);sheet('执行详情','<p class="details">'+esc([t.title,mask(x),t.source==='cloud'?'ChatGPT 云端':'电脑本地',t.model||'', '计划时间　'+Q.stamp(t.due),t.actual>0?'实际执行　'+new Date(t.actual).toLocaleString():'',t.ended>0?'完成时间　'+new Date(t.ended).toLocaleString():'',t.checked?(t.source==='cloud'?'核验时间　':'记录时间　')+Q.stamp(t.checked):'',t.result].filter(Boolean).join('\n'))+'</p>'+(job?actions(btn('官网查看','viewHistory','',x.id+'/'+job.id)):'') )}
function bridge(){if(!native)throw Error('此操作需要 Android 客户端');if(busy)throw Error('请等当前操作完成')}
function portal(x,mode,t,background=false){
 bridge();if(!x)return accounts();
 if(mode==='create'){
   if(t.confirmed||t.pending||t.sent||t.removed)throw Error('此任务已提交或待核验，请勿重复创建');
   if(!t.days&&t.due<=Date.now())throw Error('时间已过，请编辑计划');
   creation=t;t.message='正在校验并提交，可编辑或取消';render();
 }
 const changing=mode==='delete'||mode==='edit';
 if(changing&&(!t?.confirmed||t.pending||t.archived||t.source!=='cloud'||!t.tag))throw Error('请先核验原任务');
 const priorDays=t?.priorDays??t?.days,old=t?.priorDue||t?.due;
 const priorDue=t?Q.next({due:old,days:priorDays,clock:Q.time(new Date(old))}):0;
 const due=mode==='delete'?priorDue:t?next(t):0;
 if(changing||mode==='chat'||mode==='scanChats'||mode==='create'||mode==='check'&&t?.followUp)background=true;
 busy=true;
 if(t&&mode!=='chat'){t.requested=due;save()}
 if(background&&mode!=='create'&&!t?.followUp){document.body.classList.add('syncing');toast(mode==='scanChats'?'正在读取官网侧栏…':mode==='chat'?'正在核实激活聊天…':changing?'正在同步并核验官网任务…':'正在同步额度…')}
 native.portal(JSON.stringify({background,account:x.id,email:x.email,mode,chatPath:mode==='chat'?t.path:undefined,strict:mode==='chat'?t.strict:undefined,tag:t?.tag,priorDue:priorDue/1000,priorDays,days:mode==='delete'?priorDays:t?.days,due:due/1000,id:t?.id}));
}
window.reserve=(accountId,taskId,due)=>{
 const x=account(accountId),t=x?.tasks.find(t=>t.id===taskId);
 if(!busy||!t||creation!==t||t.sent||t.pending||t.confirmed||t.requested!==due*1000||next(t)!==due*1000)return false;
 t.sent=true;t.pending=true;t.message='已锁定提交，请等待官网核验';save();return true;
};
const verdicts={blocked:'无法确认原任务或表单，已停止',deleteUnknown:'未能确认删除，已保留本机记录',tag:'编号匹配，时间未确认',unreadable:'任务内容不可读，暂停提交',failed:'官网报告执行失败',repeat:'官网显示为重复计划',past:'官网完成日期与计划不符',pausedNoTime:'官网已暂停，时间未确认',empty:'官网暂无任务',absent:'官网未找到任务',unknown:'官网未找到匹配项',network:'连接失败，请检查网络',partial:'重复规则尚未核实',ambiguous:'发现多条同编号任务',wrong:'登录账号不一致',collision:'同一时段存在其他任务',time:'计划时间不符',rule:'重复规则不符',paused:'任务已暂停',content:'任务说明已变更',found:'已核对官网时间',completed:'官网已完成',login:'请在官网登录',timeout:'官网响应超时',cancel:'已关闭官网',cleaned:'已清理官网记录'};
let jobs=[],chatBatch=null;
function chatSelection(){
 const rows=state.accounts.map(x=>{
   const p=x.chatPlan||{},freq=!x.deleteChats?'关闭':p.freq==='daily'?'每天 '+p.clock:p.freq==='weekly'?'每周'+'日一二三四五六'[p.weekday]+' '+p.clock:'设置云端任务后';
   return card('<label class="line"><span>'+esc(mask(x))+'</span><input style="width:24px" type="checkbox" name="chatOwner" checked value="'+esc(x.id)+'"></label>'+
    line('定时清理 · '+freq,esc(x.chatResult||'尚未扫描官网'),btn('设置规则','chatPlan','',x.id)));
 });
 sheet('激活聊天清理','<p class="sub">扫描只读取官网已加载侧栏。手动永久删除不受定时保留规则限制。</p>'+actions(btn('全选','allChats'),btn('清空选择','noChats'))+rows.join('')+actions(btn('扫描','scanOnly','primary'),btn('扫描并永久删除','confirmChats','danger')));
}
function planChat(x){
 const p=x.chatPlan||{};
 sheet('定时清理 · '+mask(x),select('自动清理频率','freq',{off:'关闭',saved:'设置云端任务后',daily:'每天',weekly:'每周'},x.deleteChats?(p.freq||'saved'):'off')+
 select('执行日','chatDay',{1:'周一',2:'周二',3:'周三',4:'周四',5:'周五',6:'周六',0:'周日'},String(p.weekday??1))+
 field('执行时间（本机时间）','chatTime',p.clock||'03:00','time')+
 select('保留方式','retain',{all:'清理全部匹配',days:'按天数保留',keep:'按条数保留'},p.rule||'days')+
 field('保留天数（1–365 天）','chatCount',p.count||1,'number')+
 '<p class="sub">应用在前台时执行。无可靠完成时间时从首次发现起计时。自动永久删除无法恢复。</p>'+actions(btn('取消','pickChats'),btn('保存设置','saveChatPlan','primary',x.id)));
 function syncRule(){
   const freq=$('#freq').value,rule=$('#retain').value,count=$('#chatCount');
   $('#chatDay').parentElement.style.display=freq==='weekly'?'':'none';
   $('#chatTime').parentElement.style.display=['daily','weekly'].includes(freq)?'':'none';
   $('#retain').parentElement.style.display=freq==='off'?'none':'';
   count.parentElement.style.display=freq==='off'||rule==='all'?'none':'';
   count.parentElement.firstChild.textContent=rule==='keep'?'保留最近的聊天条数（1–365 条）':'保留天数（1–365 天）';
 }
 $('#freq').onchange=$('#retain').onchange=syncRule;syncRule();
}
function startChats(users,remove){
 if(busy||chatBatch)return;
 close();chatBatch=users.map(x=>({x,sent:0}));
 jobs=users.map(x=>[x,remove?'before':'scan',null,true]);advance();
}
function chatSummary(){
 const rows=chatBatch.map(r=>'<p>'+esc(mask(r.x))+' · 已提交 '+r.sent+' · '+esc(r.x.chatResult||'未核实')+'</p>');
 chatBatch=null;sheet('官网扫描结果',rows.join('')+'<p class="sub">仅覆盖官网已加载的侧栏。匹配后仍须核验正文才能删除。</p>'+btn('返回','pickChats'));
}
let scanJob=null;
function advance(){
 if(busy)return;
 while(jobs.length){
   const [x,m,t,manual]=jobs.shift();
   if(!state.accounts.includes(x))continue;
   if(m==='before'||m==='scan'){
     if(!manual&&!x.deleteChats)continue;

     scanJob={x,m,manual};portal(x,'scanChats');return;
   }
   if(m==='chat'){
     if(!(manual||x.deleteChats)||!t.path||x.tasks.some(v=>v.tag===t.tag&&(v.days||v.pending||v.priorDue||v.due>Date.now())))continue;
     if(!t.strict&&!Q.chats(x).some(v=>v.tag===t.tag))continue;
     portal(x,m,t);return;
   }
   if(x.tasks.includes(t)){portal(x,m,t);return}
 }
 if(chatBatch)chatSummary();
}
window.portalResult=r=>{
 document.body.classList.remove('syncing');busy=false;
 const x=account(r.account);if(!x)return;
 const t=x.tasks.find(t=>t.id===r.id);
 if(r.mode==='create'&&t===creation)creation=null;
 if(t?.followUp&&(r.tag!==t.tag||t.requested!==r.due*1000))return toast('原任务不匹配，已保留待处理请求');
 const pendingCheck=r.mode==='check'&&t?.pending;
 let msg=r.message||verdicts[r.code]||'尚未核实，请稍后重试';
 if(r.mode==='scanChats'){
   const job=scanJob;scanJob=null;
   if(!job||job.x!==x)return;
   const found=Q.inventory(x,r.code==='scanned'?r.matches||'':'');
   x.chatResult=Q.stamp(Date.now())+' · '+(r.code==='scanned'?'官网侧栏匹配 '+found.length+' 条':'未核实 · '+msg);
   if(job.m==='before'&&r.code==='scanned'){
     const targets=job.manual?found:Q.chatTargets(x,found);
     if(targets.length)jobs.unshift(...targets.map(t=>[x,'chat',t,job.manual]),[x,'scan',null,job.manual]);
   }
   save();setTimeout(advance,350);return;
 }
 if(r.mode==='chat'){
   const row=chatBatch?.find(y=>y.x===x);
   if(row&&r.code==='chatSent')row.sent++;
   if(['wrong','login','cancel','network','timeout','error'].includes(r.code)){
      x.chatResult='未核实 · '+msg;save();
      jobs=jobs.filter(j=>j[0]!==x);
   }
   toast(r.code==='chatSent'?'已提交聊天删除，以官网为准':r.code==='skip'?'未能安全核实聊天，已跳过':msg);
   setTimeout(advance,450);return;
 }
 const finishedEdit=t?.priorDue>0&&t.confirmed&&!t.pending&&t.tag===r.tag&&
   !t.days&&!t.priorDays&&t.due>0&&Math.max(t.priorDue,t.due)<=Date.now()&&r.code==='completedNoTime';
 if(r.mode==='delete'||r.mode==='edit'){
   if(!t||t.tag!==r.tag||!t.confirmed||t.requested!==r.due*1000)return toast('任务已变化，请重新检验');
   if(r.mode==='delete'&&!finishedEdit){
     if(r.code==='deleted'){x.tasks=x.tasks.filter(v=>v!==t);msg='已核验官网删除结果，已移除本机记录'}
     else{t.checked=Date.now();t.message=msg+' · 已保留本机记录'}
     save();render();toast(msg);return;
   }
   if(!finishedEdit&&!['found','paused'].includes(r.code)){t.message=msg+' · 改期未核实';save();render();toast(t.message);return}
 }
 if(r.mode==='sync'&&r.code!=='cancel')x.syncError=r.code==='usage'?(!r.five||!r.week?'官网只返回了一项额度，未显示的额度暂时无法确认。':''):msg+(x.at?'。上方时间与余额为上次同步结果。':'');
 if(r.code==='usage'){
   for(const k of ['five','week'])x[k]=r[k]||null;
   x.at=Date.now();x.plan=r.plan||'ChatGPT';msg='已同步官网额度';
 }else if(t&&r.code!=='cancel'){
   t.checked=Date.now();t.message=msg;
   if(t.confirmed&&['absent','empty','unknown','rule','time','content','collision','ambiguous','repeat','unreadable'].includes(r.code))t.changed=true;
   if(r.mode==='create'&&r.submitted===true&&t.sent&&t.requested===t.due&&!t.days)t.submittedDue=t.due;
   if(r.code==='cleaned'){t.removed=true}
   if(r.code==='unsent'){t.sent=false;t.pending=false}
   if(['done','completedNoTime','duplicatesDone'].includes(r.code)&&(!t.priorDue||finishedEdit||r.code==='done')){
     t.completed=t.completed||Date.now();t.verdict=r.code==='duplicatesDone'?'duplicate':'completed';
     t.pending=false;t.confirmed=true;Q.archive(x,t,finishedEdit?'官网已完成 · 改期未核实。原计划 '+Q.stamp(t.priorDue)+'，申请改至 '+Q.stamp(t.due):'官网已完成 · 未提供实际执行时间');msg='已归入执行记录';
   }
   if(['found','paused'].includes(r.code)){
     if(t.priorDue&&t.originalOwner===x.id&&!t.days)t.submittedDue=t.due;
     delete t.priorDue;delete t.priorDays;delete t.originalOwner;
     t.pending=false;t.confirmed=true;t.changed=false;t.paused=r.code==='paused';
     if(t.submittedDue===t.due&&!t.days)t.owned=x.id;
   }
 }
 if(t?.followUp&&afterReceipt(x,t,r))return;
 if(t&&x.deleteChats&&x.chatPlan?.freq==='saved'&&(pendingCheck||['edit','create'].includes(r.mode))&&
    ['found','paused','done','completedNoTime'].includes(r.code)&&t.confirmed)jobs.push([x,'before']);
 save();render();toast(msg);
 if(r.mode==='sync')finishSync(x,x.syncError||msg);
 if(r.mode!=='sync'&&['wrong','login','cancel','network','timeout'].includes(r.code))jobs=[];
 setTimeout(advance,450);
};
function pc(op,x=a,params={}){
 bridge();if(!state.pc&&!['pair','discover'].includes(op))return settings('pair');
 busy=true;toast('正在连接电脑…');
 native.pc(JSON.stringify({op,account:x?.pc||'',...params}));
}
function findPC(){
 if(!native)return settings('manual');
 sheet('连接工作电脑','<p id="discover">正在搜索同一局域网中的电脑…</p>');
 pc('discover',null);
}
window.pairCode=code=>sheet('核对配对码','<h1 style="letter-spacing:4px">'+esc(code)+'</h1><p>确认电脑上显示相同的数字后，在电脑上允许连接。若不一致请拒绝。</p>');
window.pcResult=r=>{
 busy=false;
 if(r.op==='discover'){
   if(!$('#discover'))return;
   const hosts=(r.hosts||[]).filter(x=>/^\d+(\.\d+){3}$/.test(x));
   sheet('连接工作电脑','<p>'+(hosts.length?'选择你的电脑，在电脑上核对一次配对码。':'未发现电脑。请检查两端是否同网，电脑防火墙是否允许专用网络连接。')+'</p>'+
    hosts.map(ip=>btn('连接 '+ip,'foundPC','wide primary foot',ip)).join('')+actions(btn('重新搜索','searchPC'),btn('手动连接','manual')));
   return;
 }
 if(!r.ok&&quotaRequest){const x=quotaRequest.x;if(x.email)return portal(x,'sync',null,true);finishSync(x,'电脑同步失败')}
 if(!r.ok){if($('#discover'))settings('manual');toast(r.message||'电脑连接失败');return}
 if(r.host)state.pc=r.host;
 const previous=state.selected;
 state.paused=!!r.paused;
 for(const y of r.accounts||[]){
   const email=(y.email||'').trim().toLowerCase();
   let x=state.accounts.find(p=>p.pc===y.id);
   if(!x&&email&&r.accounts.filter(z=>z.email?.trim().toLowerCase()===email).length===1)x=state.accounts.find(p=>!p.pc&&p.email===email);
   if(!x){x=add(email,y.name);x.delays={five:y.fiveDelay??5,week:y.weekDelay??5}}
   if(y.id===r.changedAccount&&['five','week'].includes(r.changedKind))x.delays[r.changedKind]=Q.delay(y[r.changedKind+'Delay']);
   if(!x.email&&email)x.email=email;
   if(y.runner)state.runner=y.id;
   x.pc=y.id;x.queue=y.queue||[];
   if(!x.at||y.at>=x.at){x.plan=y.plan;x.at=y.at;x.five=y.five;x.week=y.week}
   x.tasks=x.tasks.filter(t=>t.source==='cloud').concat(y.tasks||[],(y.cloud||[]).filter(c=>!x.tasks.some(t=>t.source==='cloud'&&t.tag===c.tag)));
   x.logs=x.logs.filter(l=>l.source!=='pc').concat(y.logs||[]).sort((a,b)=>(b.actual||b.checked)-(a.actual||a.checked)).slice(0,300);
 }
 if(quotaRequest&&account(previous))state.selected=previous;
 if(r.delay&&account(r.delay.id))account(r.delay.id).delays[r.delay.kind]=r.delay.minutes;
 save();
 if(r.op==='refresh'&&quotaRequest){
   const x=quotaRequest.x;render();
   if((!x.at||Date.now()-x.at>300000||Q.suggest(x).kind==='custom'||(quotaRequest.f?.kind==='week'&&!(x.week?.reset>Date.now())))&&x.email)return portal(x,'sync',null,true);
   finishSync(x,r.message||'已读取电脑快照');toast(r.message||'已读取电脑快照');return;
 }
 if(r.op==='pair')go('queue');else if(r.op==='schedule')go('tasks');else{close();render()}
 toast(r.message||'已同步电脑');
};
function order(keys){pc('order',runner(),{keys})}
const version=native?.version?.()||'1.19.4';
function showProject(){
 sheet('GitHub · 关于与更新',
    '<h3>Codex 额度调度器</h3><small>Android · v'+esc(version)+'　 MIT License</small>'+
    '<div class="release">'+row('<h3>版本更新</h3>',btn('检查更新','checkRelease','primary'))+
    '<p role="status" id="releaseState">仅在点击时访问 GitHub，更新由你自行安装。</p><div id="download"></div></div>'+
    '<h3>制作与维护　Tpare123</h3><p class="sub">大部分代码由 OpenAI Codex 协助完成。独立项目，与 OpenAI 和 GitHub 无官方关联。</p>'+
    '<div class="projectLinks">'+btn('Tpare123/Codex-Quota-Scheduler ↗','projectLink','','home')+
    actions(btn('发布与下载','projectLink','','releases'),btn('反馈问题','projectLink','','issues'),btn('作者主页','projectLink','','author'))+'</div>');
}
function newerVersion(v,local){
 const parts=local.split('.').map(Number);
 for(const [i,n] of v.split('.').map(Number).entries())if(n!==parts[i])return n>parts[i];
 return false;
}
window.projectResult=r=>{
 if(!$('#releaseState'))return;
 const v=r.version,valid=/^\d{1,8}\.\d{1,8}\.\d{1,8}$/.test(v),newer=valid&&newerVersion(v,version);
 $('[data-op="checkRelease"]').disabled=false;
 $('#releaseState').textContent=valid?(newer?'发现 Android 新版 v'+v:'当前已是最新版本 · GitHub 正式版 v'+v):
    r.error==='rate'?'GitHub 限制了请求，请稍后重试。':r.error==='asset'?'未找到匹配的 Android 安装包，请查看发布页。':'检查失败，请检查网络或直接查看发布页。';
 $('#download').innerHTML=newer?btn('查看新版并下载 ↗','projectLink','primary','latest'):'';
};
function run(op,id){
 if(document.body.classList.contains('syncing')&&!pages[op]&&op!=='close'&&!(quotaRequest&&['accounts','new','edit','set','weekday','bump','suggest','draft'].includes(op)))return toast('正在同步，请稍候');
 const [x,t]=findTask(id),target=account(id);
 if(pages[op]){
   go(op);
   if(op==='queue'&&native&&!busy){if(state.pc)pc('scan',runner());else findPC()}
   return;
 }
 switch(op){
 case 'close':return close();
 case 'accounts':return accounts();
 case 'allSync':return syncAll();
 case 'accountSync':return syncFor(target);
 case 'editorSync':return syncFor(editor.x,editor);
 case 'add':return editAccount(null);
 case 'account':return editAccount(target);
 case 'login':case 'saveAccount':return storeAccount(target,op==='login');
 case 'switch':state.selected=id;save();go(tab);break;
 case 'remove':return confirmAction('删除账号','删除此账号在手机上的草稿、登录资料和记录，不取消官网或电脑任务。','forget',id);
 case 'forget':if(busy)throw Error('请先结束正在进行的操作');native?.forget(id);state.accounts=state.accounts.filter(y=>y.id!==id);state.selected=state.accounts[0]?.id||'';save();go('home');break;
 case 'github':return showProject();
 case 'projectLink':bridge();return native.openProject(id);
 case 'checkRelease':
   bridge();$('[data-op="checkRelease"]').disabled=true;
   $('#releaseState').textContent='正在查询 GitHub 正式版…';$('#download').innerHTML='';
   return native.checkRelease();
 case 'refresh':if(tab==='queue'&&state.pc)return pc('scan',runner());return a?syncFor(a):accounts();
 case 'new':return newEditor(target||a);
 case 'edit':if(cancelUnsent(x,t))toast('已停止原提交，修改后再创建');return newEditor(x,t);
 case 'set':{
  readForm();const [k,v]=id.split('/');editor[k]=k==='repeat'?v==='true':v;
  if(k==='source'&&v==='cloud'){if(editor.kind==='both')editor.kind='custom';editor.job='';}
  if(k==='frequency'){editor.days=v==='weekly'?1:0;editor.kind='custom'}
  drawEditor();break}
 case 'moreTime':readForm();if(editor.more.length>=29)throw Error('最多支持 30 个时间');editor.more.push('');drawEditor();$('#time'+(editor.more.length-1)).scrollIntoView({block:'center'});break;
 case 'dropTime':readForm();editor.more.splice(+id,1);drawEditor();break;
 case 'maskDay':readForm();editor.weekMask^=1<<Number(id);drawEditor();break;
 case 'weekday':readForm();editor.days^=1<<Number(id);drawEditor();break;
 case 'bump':case 'suggest':{
   readForm();let d=op==='suggest'?new Date(Q.suggest(planner(editor)).due):new Date(editor.date+'T'+editor.clock);
   editor.edited=true;if(op==='bump')d.setMinutes(d.getMinutes()+Number(id));editor.date=Q.date(d);editor.clock=Q.time(d);drawEditor();break}
 case 'draft':case 'create':return persist(op==='create');
 case 'copy':{const v=formTask();const s='请创建定时任务，'+Q.frequency(v.days)+' '+(v.days?'':v.date+' ')+v.clock+'（'+Intl.DateTimeFormat().resolvedOptions().timeZone+'），选 GPT-6 Luna 轻度。只回复数字 1。不要调用工具。';if(native)native.copy(s);else navigator.clipboard.writeText(s);toast('已复制');break}
 case 'submit':return portal(x,'create',t);
 case 'check':return t.source==='pc'?pc('verify',x,{key:t.id}):portal(x,'check',t);
 case 'viewHistory':if(!t?.archived||t.removed||t.source!=='cloud')return;close();return portal(x,'manage',t);
 case 'manage':return portal(x,'manage',t);
 case 'toggle':return pc('toggle',x,{key:t.id});
 case 'deleteCloud':close();return portal(x,'delete',t);
 case 'cancelCreation':
   if(!t||t.archived)throw Error('任务已结束，请核对记录');
   if(cancelUnsent(x,t)||!t.pending&&!t.sent&&!t.confirmed&&!t.followUp){
      x.tasks=x.tasks.filter(v=>v!==t);save();go(tab);return toast('已取消创建');
   }
   if(t.confirmed&&!t.pending&&!busy&&!t.followUp){close();return portal(x,'delete',t)}
   return deferCreation(x,t,null);
 case 'del':
   if(t.source==='cloud'&&(creation===t||t.pending||t.followUp))
      return confirmAction('取消并删除这条任务？',mask(x)+' · '+t.title+' · '+Q.stamp(next(t))+'。未提交时立即取消，已发送时核验后删除云端及本机记录。核验前原计划仍可能执行。','cancelCreation',id);
   if(t.source==='cloud'&&t.confirmed&&!t.pending&&t.tag)return sheet('删除计划',
    '<p class="details">'+esc(mask(x)+'\n'+t.title+' · '+Q.stamp(next(t)))+'</p><p>确认后将自动删除官网任务，核验成功后移除本机记录。仅删除本机记录会保留官网排期。</p>'+
    actions(btn('取消','close'),btn('仅删除本机记录','erase','',id),btn('删除云端及本机','deleteCloud','danger',id,'trash')));
   return confirmAction('删除计划',t.source==='cloud'?'只移除本机记录。已提交的任务请在官网取消。':'将删除电脑上的此计划。','erase',id);
 case 'erase':if(t.source==='pc')return pc('delete',x,{key:t.id});x.tasks=x.tasks.filter(v=>v!==t);save();go(tab);break;
 case 'detail':return details(id);
 case 'privacy':state.privacy=!state.privacy;save();render();break;
 case 'about':case 'delay':case 'clean':case 'pair':return settings(op);
 case 'saveDelay':a.delays={five:Q.delay($('#five').value),week:Q.delay($('#week').value)};save();go(tab);break;
 case 'pickChats':if(!busy&&!chatBatch)chatSelection();break;
 case 'allChats':case 'noChats':document.querySelectorAll('[name=chatOwner]').forEach(b=>b.checked=op==='allChats');break;
 case 'chatPlan':planChat(target);break;
 case 'saveChatPlan':{
   const freq=$('#freq').value,clock=$('#chatTime').value,rule=$('#retain').value,count=+$('#chatCount').value;
   if(['daily','weekly'].includes(freq)&&!clock)return toast('请选择每日时间');
   if(freq!=='off'&&rule!=='all'&&(!Number.isInteger(count)||count<1||count>365))return toast('请输入 1–365');
   target.deleteChats=freq!=='off';target.chatPlan={freq,clock,rule,count,weekday:+$('#chatDay').value};target.chatLast=Date.now();save();chatSelection();break;
 }
 case 'scanOnly':case 'confirmChats':{
   const users=Array.from(document.querySelectorAll('[name=chatOwner]:checked'),b=>account(b.value)).filter(Boolean);
   if(!users.length)return toast('请至少选择一个账号');
   if(op==='scanOnly')return startChats(users,false);
   confirmAction('永久删除激活聊天？',users.map(x=>mask(x)).join('、')+' · 仅清理已核实且仅回复「1」的激活聊天。无法恢复。','batchChats',users.map(x=>x.id).join(','));break;
 }
 case 'batchChats':{
   if(busy||chatBatch)break;
   startChats(state.accounts.filter(x=>id.split(',').includes(x.id)),true);break;
 }
 case 'chatNow':confirmAction('永久删除激活聊天？','逐条核实当前账号的激活聊天，缺少本机记录时还要求官网任务标识，只有指定指令与回复「1」才会处理。无法恢复。','chatRun',a.id);break;
 case 'chatRun':{close();if(id!==a.id||busy)break;startChats([a],true);break}
 case 'saveClean':{let n=+$('#count').value;if(!Number.isInteger(n)||n<1||n>365)throw Error('请输入 1 到 365');a.deleteChats=$('#chatMode').value==='on';if(a.deleteChats&&a.chatPlan?.freq==='off')a.chatPlan.freq='saved';a.clean={mode:$('#mode').value,count:n};save();go(tab);break}
 case 'cleanup':close();jobs=Q.cleanup(a).map(t=>[a,'clean',t]);if(jobs.length)advance();else toast('暂无符合条件的已完成任务');break;
 case 'alarms':bridge();native.alarms();break;
 case 'searchPC':return findPC();
 case 'foundPC':return pc('pair',null,{host:id});
 case 'manual':return settings('manual');
 case 'connect':return pc('pair',null,{host:$('#host').value.trim()});
 case 'disconnect':native?.unpair();state.pc='';for(const x of state.accounts){delete x.pc;x.queue=[];x.tasks=x.tasks.filter(t=>t.source==='cloud')}save();go('prefs');break;
 case 'activate':if(!a.pc){newEditor(a);const d=new Date(Q.round(Date.now()+300000));editor.date=Q.date(d);editor.clock=Q.time(d);drawEditor();return toast('未配对电脑，可创建 5 分钟后的云端任务')}return pc('activate');
 case 'scan':return state.pc?pc(op,runner()):findPC();case 'pauseAll':return pc(op);
 case 'timed':case 'batch':case 'checked':return newEditor(runner(),null,id||op);
 case 'resume':return sheet('继续工程','<p>将使用电脑当前登录的账号，在原工作区写入并消耗额度。额度用尽或遇到授权请求时停止。</p>'+btn('继续此任务','run','primary wide foot',id));
 case 'run':case 'ignore':return pc(op,runner(),{key:id});
 case 'up':{let keys=runner().queue.map(t=>t.key),i=keys.indexOf(id);if(i>0){keys.splice(i,1);keys.splice(i-1,0,id);order(keys)}break}
 }
}
function attempt(fn){try{fn()}catch(e){toast(e.message)}}
document.addEventListener('click',e=>{if(e.target===$('#shade'))return close();const b=e.target.closest('[data-op]');if(b)attempt(()=>run(b.dataset.op,b.dataset.id||''))});
document.addEventListener('input',e=>{if(editor){if(['clock','date'].includes(e.target.id))editor.edited=true;preview()}});
document.addEventListener('change',e=>{const el=e.target;if(el.id==='kind'){readForm();editor.kind=el.value;drawEditor();if(native&&!busy&&!editor.tried&&['five','week'].includes(editor.kind)&&!(editor.x[editor.kind]?.reset>Date.now()))syncFor(editor.x,editor)}if(el.type==='checkbox'&&el.dataset.key)attempt(()=>pc('choose',runner(),{key:el.dataset.key,value:el.checked}))});
let drag;
document.addEventListener('pointerdown',e=>{if(e.target.closest('.grip')){drag=e.target.closest('article');drag.setPointerCapture(e.pointerId);drag.classList.add('lift')}});
document.addEventListener('pointermove',e=>{if(!drag)return;if(e.clientY<90)scrollBy(0,-14);if(e.clientY>innerHeight-100)scrollBy(0,14);const t=document.elementFromPoint(e.clientX,e.clientY)?.closest('article');if(t&&t!==drag){const r=t.getBoundingClientRect();t.parentNode.insertBefore(drag,e.clientY>r.top+r.height/2?t.nextSibling:t)}});
document.addEventListener('pointerup',()=>{if(drag){drag.classList.remove('lift');drag=null;attempt(()=>order([...document.querySelectorAll('#sort article')].map(el=>el.dataset.key)))}});
document.addEventListener('pointercancel',()=>{if(drag){drag=null;render()}});
document.addEventListener('visibilitychange',()=>{if(!document.hidden)setTimeout(review,600)});
window.back=()=>{if(!$('#sheet').hidden){close();return true}if(tab!=='home'){go('home');return true}return false};
function review(chatsOnly=false){
 if(batch){resumeReview=true;return}
 if(!native||busy||chatBatch||document.hidden||!$('#sheet').hidden)return;
 const now=Date.now();jobs=[];
 for(const x of state.accounts){
   if(!chatsOnly)for(const t of visible(x))if(t.source==='cloud'&&t.followUp&&(!t.checked||now-t.checked>300000))jobs.push([x,'check',t]);
   if(!chatsOnly)for(const t of visible(x))if(t.source==='cloud'&&!t.followUp&&!t.days&&(t.confirmed||t.pending)&&t.due+120000<now&&(!t.checked||now-t.checked>3600000))jobs.push([x,'check',t]);
   if(Q.chatDue(x,now)){x.chatLast=now;save();jobs.push([x,'before'])}
   if(!chatsOnly)jobs.push(...Q.cleanup(x).map(t=>[x,'clean',t]));
 }
 advance();
}
render();window.syncOnOpen();setInterval(tick,1000);setTimeout(review,2200);setInterval(review,3600000);setInterval(()=>{if(state.accounts.some(x=>x.deleteChats))review(true)},60000);
