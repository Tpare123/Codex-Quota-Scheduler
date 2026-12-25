const {chromium}=require('playwright');
const assert=require('node:assert/strict'), fs=require('node:fs');
const script=name=>{
 const src=fs.readFileSync('extension/'+name+'.js','utf8').trim();
 assert.equal(src,fs.readFileSync('../android/app/src/main/assets/'+name+'.js','utf8').trim());
 return src;
};
const mutate=script('mutate'),verify=script('verify'),fill=script('scheduled');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
 const page=await browser.newPage({timezoneId:'Asia/Shanghai'});
 const tag='SQ-0123456789',title='只回复数字 1。不要调用工具。 ['+tag+']';
 const task={tag,days:0,priorDays:0,priorDue:Date.parse('2035-12-25T14:15:00+08:00')/1000};
 task.due=task.priorDue+1800;
 const row=(name=title,time='14:15')=>'<div role=row><div role=cell><button aria-label="'+name+'" onclick="pane.hidden=false">'+name+'</button></div><div role=cell>2035年12月25日 '+time+'</div></div>';
 const html='<main>'+row()+'<button onclick="window.added=true">添加</button></main>'+
 '<aside id=pane hidden>'+title+'<button aria-label="关闭任务详情">×</button>'+
 '<button aria-label="编辑任务" onclick="formBox.show()">编辑</button>'+
 '<button id=trigger aria-controls="menu" aria-haspopup="menu" onpointerdown="menu.hidden=false">更多任务操作</button></aside>'+
 '<div id=menu role=menu aria-labelledby=trigger hidden><button role=menuitem onclick="menu.hidden=true;confirmBox.show()">删除</button></div>'+
 '<dialog id=confirmBox role=alertdialog><h2>删除任务？</h2><button>取消</button><button onclick="window.count++">删除</button></dialog>'+
 '<dialog id=formBox role=dialog><input aria-label="名称" value="'+title+'"><div contenteditable="true">'+title+'</div>'+
 '<button role=switch aria-checked=false>重复执行任务</button><button>Dec 25, 2035</button>'+
 '<input role=combobox aria-label=时间 value="14:15"><button>高级</button><button aria-label=模型>GPT-6 Luna</button>'+
 '<button aria-label=推理>轻度</button><button aria-label=时区>Asia/Shanghai</button>'+
 '<button onclick="window.count++">保存</button></dialog><script>window.count=0</script>';
 await page.route('**/*',r=>r.fulfill({contentType:'text/html; charset=utf-8',body:html}));
 const start=mode=>page.evaluate(mutate+'('+JSON.stringify({...task,mode})+','+verify+',SHIQI_EDIT=>{const SHIQI_DESKTOP_TASK='+task.due+',SHIQI_REPEAT=0,SHIQI_TAG="'+tag+'",SHIQI_COMMIT=true;\n'+fill+'\n})');
 await page.goto('https://example.org/scheduled');
 assert.equal(await start('delete'),'blocked');
 await page.goto('https://chatgpt.com/scheduled');
 for(const [content,expected] of [[row()+row(),'ambiguous'],[row()+row(title.replace(tag,'SQ-AAAAAAAAAA'),'14:45'),'collision'],[row(title,'14:30'),'time'],[row('OTHER '+title),'content']]){
   await page.locator('main').evaluate((m,v)=>m.innerHTML=v,content);
   assert.equal(await start('edit'),expected);
   assert.equal(await page.evaluate(()=>window.count),0);
 }
 for(const mode of ['edit','delete'])for(const tamper of [false,true]){
   await page.reload();
   assert.equal(await start(mode),'started');
   await page.waitForFunction(()=>window.sqChange.status!=='preparing',null,{timeout:12500});
   const info=await page.evaluate(()=>[sqChange.status,sqChange.step,document.getElementById('sq-active')?.dataset.message]);
   assert.equal(info[0],'ready',info.join(' '));
   if(mode==='edit')assert.equal(await page.locator('[aria-label=时间]').inputValue(),'14:45');
   assert.equal(await page.evaluate(()=>window.count),0);
   if(tamper)await page.locator('main [role=row]').evaluate(r=>r.parentElement.append(r.cloneNode(true)));
   assert.deepEqual(await page.evaluate(()=>[sqChange.commit(),!!sqChange.commit?.(),window.count,!!window.added]),[!tamper,false,tamper?0:1,false]);
 }
 console.log('PASS shared editor/deletion, original identity, collision, ambiguous rows, stale form, single commit, no creation');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
