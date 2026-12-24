// All network requests are intercepted. Exercise repeat selection and pre-commit checks.
const {chromium}=require('playwright'),assert=require('node:assert/strict'),fs=require('node:fs');
const script=fs.readFileSync('extension/scheduled.js','utf8');
const verify=fs.readFileSync('extension/verify.js','utf8');
const tag='SQ-AB01234567';
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
 const page=await browser.newPage({timezoneId:'Asia/Shanghai'});
 await page.route('**/*',route=>route.fulfill({contentType:'text/html; charset=utf-8',body:
 '<main><button onclick="document.querySelector(\'dialog\').show()">添加</button></main>'+
 '<dialog role=dialog><textarea></textarea><button role=switch aria-checked=true>重复执行任务</button>'+
 '<button aria-label=重复计划 id=freq>每天</button><div id=choices hidden></div>'+
 '<button aria-label=星期几 id=week hidden>星期日</button><div id=options hidden></div>'+
 '<button aria-label=结束重复 id=until>永不</button><input role=combobox aria-label=时间>'+
 '<button aria-label=模型>GPT-6 Luna</button><button aria-label=强度>轻度</button>'+
 '<button aria-label=时区>Asia/Shanghai</button><button onclick="window.sent++">创建</button></dialog>'}));
 for(const [days,tamper] of [[127,''],[31,''],[1,''],[5,''],[5,'week'],[1,'until'],[127,'freq'],[31,'time']]){
  await page.goto('https://chatgpt.com/scheduled');
  const due=await page.evaluate(days=>{
    window.sent=0;
    const get=id=>document.getElementById(id);
    let bits=64;
    const labels=[...'一二三四五六日'].map(c=>'星期'+c);
    get('freq').onclick=()=>get('choices').hidden=false;
    for(const label of ['每天','工作日','每周']){
      const b=document.createElement('button');b.innerText=label;b.setAttribute('role','menuitem');
      b.onclick=()=>{get('choices').hidden=true;get('freq').innerText=label;get('week').hidden=label!=='每周'};
      get('choices').append(b);
    }
    get('week').onclick=()=>get('options').hidden=false;
    document.onkeydown=e=>{if(e.key==='Escape')get('options').hidden=true};
    labels.forEach((name,i)=>{
      const b=document.createElement('button');b.innerText=name;b.setAttribute('role','menuitemcheckbox');
      const refresh=()=>{b.setAttribute('aria-checked',String(!!(bits&(1<<i))));get('week').innerText=labels.filter((_,index)=>bits&(1<<index)).join('和')};
      b.onclick=()=>{if(bits!==(1<<i))bits^=1<<i;refresh()};refresh();get('options').append(b);
    });
    const d=new Date();d.setHours(days===127?5:10,0,0,0);
    while(d<=Date.now()||!(days&(1<<((d.getDay()+6)%7))))d.setDate(d.getDate()+1);
    return d.getTime()/1000;
  },days);
  await page.addScriptTag({content:"(()=>{const SHIQI_DESKTOP_TASK="+due+",SHIQI_TAG='"+tag+"',SHIQI_REPEAT="+days+",SHIQI_COMMIT=true;"+script+"})();"});
  await page.waitForFunction(()=>document.getElementById('sq-active')?.sqCommit,null,{timeout:7200});
  const count=await page.evaluate(t=>{
    const s=document.getElementById('sq-active');
    if(t==='time')document.querySelector('input').value='00:01';
    else if(t)document.getElementById(t).innerText='修改';
    s.sqCommit();s.sqCommit?.();return window.sent;
  },tamper);
  assert.equal(count,tamper?0:1);
  if(!tamper){
    const title=({127:'每天 05:00',31:'工作日 10:00',1:'每周一 10:00',5:'每周一、三 10:00'})[days];
    for(const [label,out] of [[title,'found'],[title+' 已暂停','paused'],[title+' 已完成','rule'],[title.replace(':00',':08'),'rule'],['每周','partial'],['每周日 10:00','rule']]){
      await page.evaluate(text=>document.querySelector('main').innerHTML='<article><div role=cell>'+text.split('\n')[0]+'</div><div role=cell>'+text.split('\n')[1]+'</div></article>','只回复数字 1。不要调用工具。 ['+tag+']\n'+label);
      assert.equal(await page.evaluate(verify+'('+JSON.stringify({due,tag,tagRequired:true,days})+')'),out,label);
    }
  }
 }
 console.log('PASS daily/workday/weekly/multiple days, 4 guarded commits, 4 tampered forms blocked, 24 recurring verification checks');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
