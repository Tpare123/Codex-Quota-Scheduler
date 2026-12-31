'use strict';
const Quota=(()=>{
 const pad=n=>String(n).padStart(2,'0'), date=d=>[d.getFullYear(),pad(d.getMonth()+1),pad(d.getDate())].join('-');
 const time=d=>pad(d.getHours())+':'+pad(d.getMinutes());
 const bit=d=>1<<((d.getDay()+6)%7), round=n=>Math.ceil(n/60000)*60000;
 const stamp=n=>n?date(new Date(n)).slice(5).replace('-','/')+' '+time(new Date(n)):'待同步';
 function activationRange(due){
   if(!Number.isFinite(due)||due<=0)return '';
   const center=round(due),left=new Date(center-300000),right=new Date(center+300000);
   const format=d=>date(left)===date(right)?time(d):stamp(+d);
   const offset=d=>left.getTimezoneOffset()===right.getTimezoneOffset()?'':' '+d.toTimeString().split(' ')[1];
   return format(left)+offset(left)+' – '+format(right)+offset(right);
 }
 function resetPreview(due,a,now=Date.now()){
   if(!Number.isFinite(due)||due<=0)return '';
   const center=round(due),five=a?.five,week=a?.week,at=a?.at;
   const active=five?.reset>Math.max(center,now)&&five.reset<=now+18000000&&(five.left<100||five.reset<=now+17995000);
   const reset=active?five.reset:center+18000000;
   let weekly='';
   if(week?.reset>Math.max(center,now)&&week.reset<=now+604800000){
     const elapsed=604800000-(week.reset-at);
     const usable=at<=now&&now-at<=18000000&&elapsed>=3600000&&week.left>0&&week.left<100;
     const early=usable&&elapsed*week.left<(Math.min(reset,week.reset)-at)*(100-week.left);
     weekly='\n周额度重置　'+stamp(week.reset);
     if(week.left===0)weekly+=' · 周额度已用完';
     else if(early)weekly+=' · 按本周平均用量预计先耗尽';
   }
   if(active)return '当前 5h 重置　'+stamp(reset)+(five.left===0?' · 额度不足，可能无法激活':' · 已在计时')+weekly;
   return '预计 5h 重置　'+stamp(reset)+' · 按新窗口估算 ±5 分钟'+weekly;
 }
 function future(days,clock,now=Date.now()){
   if(!Number.isInteger(days)||days<1||days>127||!/^([01]\d|2[0-3]):[0-5]\d$/.test(clock))throw Error('请选择星期和时间');
   const [h,m]=clock.split(':').map(Number);
   for(let i=0;i<15;i++){
     const x=new Date(now);x.setDate(x.getDate()+i);x.setHours(h,m,0,0);
     if((bit(x)&days)&&+x>now&&time(x)===clock)return +x;
   }
   throw Error('当前时区没有可用的执行时间');
 }
 function frequency(mask){
   if(!mask)return '仅一次';
   if(mask===127)return '每天';
   if(mask===31)return '工作日';
   return '每周'+[...'一二三四五六日'].filter((_,i)=>mask&(1<<i)).join('、');
 }
 function clocks(t){
   return t.days&&t.times?t.times.split(','):[time(new Date(t.due))];
 }
 function next(t,now=Date.now()){
   if(!t.days)return t.due;
   return Math.min(...(t.times?t.times.split(','):[t.clock]).map(c=>future(t.days,c,now)));
 }
 function overlap(a,b){
   if(a.archived||b.archived||a.paused||b.paused||!a.due||!b.due)return false;
   const x=new Date(a.due),y=new Date(b.due);
   if(!a.days&&!b.days)return round(a.due)===round(b.due);
   return clocks(a).some(c=>clocks(b).includes(c))&&!!((a.days||bit(x))&(b.days||bit(y)));
 }
 function delay(n){
    if(!/^\d+$/.test(String(n))||+n>1440)throw Error('延迟应为 0 到 1440 的整数');
    return +n;
 }
 // Keep estimates in an ephemeral editor view, never in the quota cache.
 function planning(a,now=Date.now()){
    const times=(a.logs||[]).filter(r=>r.activation===true||
        (r.activation==null&&r.source==='cloud'&&r.result==='官网已完成 · 未提供实际执行时间'&&
         !(a.tasks||[]).some(t=>t.id===r.id&&(t.priorDue||t.verdict==='duplicate'))))
        .map(r=>r.actual||r.due).filter(t=>t>0&&t<=now&&t>now-604800000).sort((x,y)=>x-y);
    const last=times[times.length-1],first=times.find(t=>t>=(a.week?.reset||0)),view={...a};
    if(!(a.five?.reset>now)&&last>=(a.five?.reset||0)&&last+18000000>now)
        view.five={reset:last+18000000,inferred:true};
    if(!(a.week?.reset>now)&&first)
        view.week={reset:first+604800000,left:a.week?.left,inferred:true};
    return view;
 }
 function suggest(a,now=Date.now()){
    const k=(a.week?.left===0||(!a.five&&a.week))?'week':'five';
    const n=a.delays?.[k]??5;
    const due=round((a[k]?.reset||0)+n*60000);
    return due>now&&a[k]?.reset>now?{kind:k,due,delay:n}:{kind:'custom',due:round(now+300000)};
 }
 function prepare(a,f,now=Date.now()){
   const t={...f,days:f.days||0};
   if(t.days){t.kind='custom';t.due=next(t,now)}
   else if(t.kind==='custom'){
     const d=new Date(t.date+'T'+t.clock+':00');
     if(isNaN(d)||time(d)!==t.clock||date(d)!==t.date) throw Error('日期或时间无效');
     t.due=+d;
   }else{
     t.delay=delay(t.delay);
     const reset=t.kind==='both'?Math.max(a.five?.reset||0,a.week?.reset||0):a[t.kind]?.reset;
     if(!reset||reset<=now)throw Error('请先同步当前账号的重置时间');
     t.due=round(reset+t.delay*60000);
   }
   if(t.due<=now)throw Error('请选择未来时间');
   if(a.tasks.some(x=>x.id!==t.id&&(overlap(x,t)||x.priorDue&&overlap({due:x.priorDue,days:x.priorDays},t)||x.followUp?.change&&overlap(x.followUp.change,t))))throw Error('此账号该时段已有计划，请编辑原任务');
   return t;
 }
 function archive(a,t,result,now=Date.now()){
    if(t.days||t.archived)return;
    t.archived=true;
    a.logs.unshift({id:t.id,title:t.title,account:a.email||a.name,due:t.due,actual:0,checked:now,result,
      activation:t.source==='cloud'&&t.verdict==='completed'&&!t.priorDue&&!t.changed,model:t.model||'GPT-6 Luna',source:t.source});
    a.logs=a.logs.slice(0,300);
 }
 function chats(a,now=Date.now()){
    return a.tasks.filter(t=>t.source==='cloud'&&!t.days&&t.archived&&t.confirmed&&!t.pending&&!t.changed&&
      t.owned===a.id&&t.submittedDue===t.due&&t.due>0&&t.due<=now&&t.verdict==='completed'&&
      t.completed>0&&t.completed<=now&&/^SQ-[A-F0-9]{10}$/.test(t.tag)&&a.tasks.filter(v=>v.tag===t.tag).length===1);
 }
 function inventory(a,value,now=Date.now()){
    const entries=value.split(',').filter(v=>/^SQ-[A-F0-9]{10}@\/c\/[a-fA-F0-9-]{36}$/.test(v));
    const seen=a.chatSeen||(a.chatSeen={}),known=chats(a,now);
    const rows=[];
    for(const key of entries){
       const [tag,path]=key.split('@');
       if(entries.filter(e=>e.endsWith('@'+path)).length!==1)continue;
       if(a.tasks.some(t=>t.tag===tag&&(t.days||t.priorDue||t.pending||t.due>now)))continue;
       const proof=!seen['strict'+key]&&entries.filter(e=>e.startsWith(tag+'@')).length===1&&known.find(t=>t.tag===tag);
       if(!(seen[key]>0&&seen[key]<=now))seen[key]=now;
       const completed=proof&&proof.completed>=proof.due?Math.min(proof.completed,seen[key]):seen[key];
       if(!proof)seen['strict'+key]=now;
       rows.push({tag,path,strict:!proof,completed,due:completed,days:0});
    }
    return rows;
 }
 function chatDue(a,now=Date.now()){
    if(!a.deleteChats)return false;
    const p=a.chatPlan||{},last=a.chatLast||0;
    if(p.freq==='weekly'){if(new Date(now).getDay()!==p.weekday)return false}else if(p.freq!=='daily')return false;
    if(!/^([01]\d|2[0-3]):[0-5]\d$/.test(p.clock))return false;
    const scheduled=new Date(now);scheduled.setHours(...p.clock.split(':').map(Number),0,0);
    return now>=+scheduled&&last<+scheduled;
 }
 function chatTargets(a,rows,now=Date.now()){
    const p=a.chatPlan||{rule:'all'};
    if(!a.deleteChats)return [];
    if(p.rule==='all')return rows;
    if(!Number.isInteger(p.count)||p.count<1||p.count>365)return [];
    if(p.rule==='days')return rows.filter(t=>t.completed>=t.due&&now-t.completed>p.count*86400000);
    return p.rule==='keep'?[...rows].sort((x,y)=>y.completed-x.completed||y.due-x.due).slice(p.count):[];
 }
 function cleanup(a,now=Date.now()){
    const {mode,count}=a.clean||{mode:'days',count:3};
    if(mode==='off'||!Number.isInteger(count)||count<1)return [];
    const items=a.tasks.filter(t=>t.source==='cloud'&&!t.days&&t.archived&&t.owned===a.id&&t.verdict==='completed'&&!t.removed&&t.completed>0&&t.completed<=now&&/^SQ-[A-F0-9]{10}$/.test(t.tag));
    items.sort((x,y)=>y.completed-x.completed||y.due-x.due);
    return mode==='keep'?items.slice(count):items.filter(t=>now-t.completed>=count*86400000);
 }
 function remaining(n){
   if(!n)return '—';
   if(n<=Date.now())return '等待刷新';
   const s=Math.floor((n-Date.now())/1000),d=Math.floor(s/86400);
   return (d?d+' 天 ':'')+pad(Math.floor(s/3600)%24)+':'+pad(Math.floor(s/60)%60)+':'+pad(s%60);
 }
 return {date,time,stamp,round,activationRange,resetPreview,future,next,frequency,overlap,delay,planning,suggest,prepare,archive,inventory,chats,chatDue,chatTargets,cleanup,remaining};
})();
if(typeof module!=='undefined')module.exports=Quota;
