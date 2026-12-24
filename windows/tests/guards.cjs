const {chromium}=require('playwright');
const assert=require('node:assert/strict');
const read=name=>require('node:fs').readFileSync('extension/'+name+'.js','utf8');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
 const page=await browser.newPage({timezoneId:'Asia/Shanghai',serviceWorkers:'block'});
 await page.route('**/*',route=>route.fulfill({contentType:'text/html; charset=utf-8',body:'<main></main>'}));
 await page.goto('https://chatgpt.com/scheduled');
 const tag='SQ-1122334455',title='只回复数字 1。不要调用工具。 ['+tag+']',when='2025年6月12日 11:35';
 const row=(info,name=title)=>'<div role=row><div role=cell><button aria-label="'+name+'">'+name+'</button></div><div role=cell>'+info+'</div></div>';
 const task={tag,due:Date.parse('2025-06-12T11:35:00+08:00')/1000,tagRequired:true,action:'preflight'};
 const other=title.replace(tag,'SQ-9999999999');
 // First visit has two headings and a gallery of templates instead of a table or "no tasks".
 const first='<h1>定时任务</h1><input type=text placeholder="搜索定时任务"><button>添加</button>'+
   '<section><h1>安排任务</h1><div>ChatGPT 可以帮你处理持续性任务，让你不必亲自动手。</div>'+
   '<ul>'+Array.from({length:6},(_,i)=>'<li><button>示例 '+i+'</button></li>').join('')+'</ul></section>';
 const scenarios=[
  [first,'empty'],[first,'empty',{action:'check'}],
  [first.replace('定时任务','Scheduled tasks').replace('安排任务','Schedule a task').replace('添加','Add'),'empty'],
  [first.replace('type=text','type=text value=foo'),'loading'],
  [first.replace('<button>添加','<button disabled>添加'),'loading'],
  [first.replace('安排任务','加载中'),'loading'],
  [first+'<div role=alert>加载失败</div>','loading'],
  [first+'<div aria-busy=true>加载中</div>','loading'],
  [first+'<div role=dialog>创建任务</div>','loading'],
  [first+row(when),'found'],[first+row(when,other),'collision'],
  [first+row('下周','其他内容'),'absent'],
  [first+'<aside>'+tag+'</aside>','unreadable'],
  ['<button>添加</button><h1>安排任务</h1>','loading'],
  ['<input type=search value="x"><p>暂无任务</p>','loading'],
  [row('每天 11:35',other),'collision'],
  [row('每周四 11:35',other),'collision'],
  [row('每周五 11:35',other),'absent'],
  [row('2025年6月16日 11:35 每周',other),'collision'],
  [row('2025年6月16日 11:35 每周',other),'collision',{days:2}],
  [row('2025年6月16日 11:36 每周',other),'absent'],
  [row('每天 11:35',other),'collision',{days:1}],
  [row('每周一、三 11:35',other),'collision',{days:5}],
  [row('每周二、四 11:35',other),'absent',{days:5}],
  [row('2025年6月16日 11:35',other),'collision',{days:1}],
  [row('2025年6月17日 11:35',other),'absent',{days:1}],
  [row('每天 11:36',other),'absent',{days:127}],
  [row('已完成 一次 '+when,other),'absent'],
  [row('每天 11:35')+row('每周一 11:35',other),'collision',{days:127}],
  [row('每天 11:35','工作会议'),'absent',{days:127}],
  [row(when),'found'],[row(when+' 已完成'),'done'],[row(when+' 已暂停'),'paused'],
  [row('一次 已完成'),'completedNoTime'],[row('一次 已暂停'),'pausedNoTime'],[row('已安排'),'tag'],
  [row(when+' 执行失败'),'failed'],[row(when+' 每天'),'repeat'],
  [row(when,title+' 加内容'),'content'],[row(when,'其他 '+title),'content'],
  [row(when,title+'<br>其他'),'content'],[row(when,tag),'content'],
  [row(when).replace('aria-label="'+title,'aria-label="错误 '+title),'content'],
  [row(when)+row('昨天 12:45'),'ambiguous'],[row(when)+row(when,title+' 其他'),'ambiguous'],
  [row('已完成 一次')+row('已完成 一次'),'duplicatesDone',{action:'check'}],
  [row('已完成 一次')+row('待执行 一次'),'ambiguous',{action:'check'}],
  [row('已完成 一次')+row('已完成 每周一次'),'ambiguous',{action:'check'}],
  [row('已完成 一次')+row('已完成 一次',title+' test'),'ambiguous',{action:'check'}],
  [row('已完成 一次')+row('已完成 一次'),'ambiguous'],[row('2025年6月12日 11:30'),'time'],
  [row(when,title.replace(tag,'SQ-8888888888')),'collision'],[row('12:42','其他任务'),'absent'],
  ['<p>No scheduled tasks</p>','empty'],['','loading'],['<div aria-busy=true></div>'+row(when),'loading'],
  ['<div>'+title+'</div>','unreadable'],['<button>登录</button>'+row(when),'login'],
  [row(when),'found',{action:'locate'}],[row(when+' 每天'),'found',{days:127}],
  [row(when+' 每周一'),'rule',{days:127}],[row(when+' 每天')+row(when),'ambiguous',{days:127}]
 ];
 const verify=read('verify');
 for(const [html,verdict,extra] of scenarios){
   await page.setContent('<main>'+html+'</main>');
   assert.equal(await page.evaluate(verify+'('+JSON.stringify({...task,...extra})+')'),verdict,html);
 }
 // Weekly summaries omit the selected days. Only a matching editor may complete the check.
 const request=action=>page.evaluate(verify+'('+JSON.stringify({...task,days:8,action})+')');
 const weeklyRow=row(when+'</div><div role=cell>每周');
 await page.setContent('<main>'+weeklyRow+'</main>');
 assert.equal(await request('check'),'partial');
 assert.equal(await request('openWeek'),'opening');
 await page.evaluate(title=>document.body.insertAdjacentHTML('beforeend','<aside>'+title+
   '<button aria-label="编辑任务"></button><button aria-label="关闭任务详情"></button></aside>'),title);
 assert.equal(await request('inspectWeek'),'reading');
 const editor='<div role=dialog><input aria-label=名称 value="'+title+'">'+
   '<div contenteditable=true aria-label="说明…">'+title+'</div><button role=switch aria-checked=true>重复执行任务</button>'+
   '<button aria-label=重复计划>每周</button><button aria-label=星期几>星期四</button>'+
   '<input aria-label=时间 value="中国时间 11:35"><button aria-label=结束重复>永不</button>'+
   '<button>暂停</button><button onclick="window.saved=true">保存</button></div>';
 for(const [html,verdict] of [[editor,'found'],[editor.replace('星期四','星期四和星期五'),'rule'],
   [editor.replace('星期四','星期一'),'rule'],[editor.replace('11:35','11:36'),'rule'],
   [editor.replace('永不','月底'),'rule'],[editor.replace('暂停','恢复'),'paused'],
   [editor.replace(title,other),'partial'],[editor.replace('</div>','X</div>'),'partial'],
   [editor.replace('星期四','星期四至星期日'),'partial'],[editor+editor,'partial']]){
   await page.setContent('<main aria-hidden=true></main>'+html);
   assert.equal(await request('readWeek'),verdict,html);
   assert.equal(await page.evaluate(()=>!!window.saved),false);
 }
 await page.setContent('<main>'+weeklyRow+weeklyRow+'</main>');
 assert.equal(await request('openWeek'),'ambiguous');
 const complete=row('已完成</div><div role=cell>一次');
 await page.setContent('<main>'+complete+complete+'</main>');
 const result=await page.evaluate(read('cleanup')+'('+JSON.stringify({action:'scan',tags:[tag]})+')');
 assert.deepEqual(result.records,[]);
 console.log('PASS '+scenarios.length+' verification/preflight cases and duplicate cleanup exclusion');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
