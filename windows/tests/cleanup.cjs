const {chromium}=require('playwright');
const assert=require('node:assert/strict');
const script=require('node:fs').readFileSync('extension/cleanup.js','utf8');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try {
 const page=await browser.newPage();
 await page.route('**/*',route=>route.fulfill({contentType:'text/html; charset=utf-8',body:'<main></main>'}));
 await page.goto('https://chatgpt.com/scheduled');
 const tag='SQ-012345ABCD', other='SQ-1223344556';
 const title=t=>'只回复数字 1。不要调用工具。 ['+t+']';
 const row=(t,status='已完成',kind='一次',text=title(t))=>'<div role=row><div role=cell><button aria-label="'+text+'">'+text+'</button></div>'+
   '<div role=cell>'+status+'</div><div role=cell>'+kind+'</div></div>';
 const step=(action,t=tag)=>page.evaluate(script+'('+JSON.stringify({action,tag:t,tags:[t]})+')');
 async function fixture(rows){
  await page.setContent('<main>'+rows+'</main>');
  await page.evaluate(()=>{
   window.changes=[];
   document.querySelectorAll('main button').forEach(b=>b.onclick=()=>{
     const section=document.createElement('div');section.setAttribute('role','presentation');
     section.innerHTML='<h2>'+b.innerText+'</h2><div>已完成 · 上次运行：昨天</div>'+
       '<button aria-label="关闭任务详情"></button><button id=trigger aria-label="更多任务操作" aria-haspopup=menu aria-controls=actions></button>';
     document.body.append(section);
     section.lastElementChild.onpointerdown=()=>{
       const menu=document.createElement('div');menu.setAttribute('role','menu');menu.id='actions';menu.setAttribute('aria-labelledby','trigger');
       menu.innerHTML='<button role=menuitem>删除</button>';document.body.append(menu);
       menu.firstElementChild.onclick=()=>{
         menu.remove();
         const modal=document.createElement('div');modal.setAttribute('role','alertdialog');
         modal.innerHTML='<h2>删除任务？</h2><button>取消</button><button>删除</button>';
         document.body.append(modal);
         modal.lastElementChild.onclick=()=>{window.changes.push(b.innerText);b.closest('[role=row]').remove();modal.remove();section.remove();};
       };
     };
   });
  });
 }
 for(const html of [row(other),row(tag,'已暂停'),row(tag,'进行中'),row(tag,'已完成','每天'),row(tag)+row(tag),row(tag,'已完成','一次','其他计划 '+tag),row(tag,'已完成','一次','只回复数字 1。不要调用工具。')]){
   await fixture(html);
   assert.equal((await step('scan')).records.length,0);
   assert.equal((await step('open')).state,'blocked');
 }
 // Official list decorates the title with a keycap. The deletion heading includes the exact name.
 for(const match of [true,false]){
   await fixture(row(tag).replace('<button aria-label=', '1️⃣<br><button aria-label='));
   assert.equal((await step('scan')).records.length,1);
   assert.equal((await step('open')).state,'opened');
   assert.equal((await step('menu')).state,'menu');
   assert.equal((await step('delete')).state,'requested');
   await page.evaluate(name=>{
     document.querySelector('[role=alertdialog] h2').innerText='删除 '+name+'？';
     document.querySelector('[role=alertdialog] button:last-child').innerText='删除定时任务';
   },title(match?tag:other));
   assert.equal((await step('confirm')).state,match?'confirmed':'blocked');
   assert.deepEqual(await page.evaluate(()=>window.changes),match?[title(tag)]:[]);
 }
 await fixture(row(tag).replace('<button aria-label=', '重要事项<br><button aria-label='));
 assert.equal((await step('scan')).records.length,0);
 const both=row(tag)+row(other);
 for(const mode of ['different menu','changed task','wrong confirmation','valid']){
   await fixture(both);
   assert.equal((await step('scan')).records[0].tag,tag);
   assert.equal((await step('open')).state,'opened');
   assert.equal((await step('menu')).state,'menu');
   if(mode==='different menu')await page.evaluate(()=>document.querySelector('#actions').id='wrong');
   if(mode==='changed task')await page.evaluate(()=>document.querySelectorAll('[role=cell]')[1].innerText='已暂停');
   const result=await step('delete');
   if(mode==='different menu'||mode==='changed task')assert.equal(result.state,'blocked');
   else {
     assert.equal(result.state,'requested');
     if(mode==='wrong confirmation')await page.evaluate(()=>document.querySelector('[role=alertdialog] h2').innerText='删除对话？');
     assert.equal((await step('confirm')).state,mode==='valid'?'confirmed':'blocked');
     assert.equal((await step('confirm')).state,'blocked');
   }
   assert.deepEqual(await page.evaluate(()=>window.changes),mode==='valid'?[title(tag)]:[]);
   assert.equal((await step('gone',other)).state,'unknown');
   if(mode==='valid')assert.equal((await step('gone')).state,'gone');
 }
 console.log('PASS cleanup: completed once only, exact tag, foreign tasks, duplicates, stale state, menu ownership, confirmation, removal verification');
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
