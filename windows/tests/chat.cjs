const {chromium}=require('playwright'),assert=require('node:assert/strict'),fs=require('node:fs');
const script=fs.readFileSync('extension/chat.js','utf8');
assert.equal(script,fs.readFileSync('../android/app/src/main/assets/chat.js','utf8'));
const tag='SQ-123456ABCD',title='只回复数字 1。不要调用工具。 ['+tag+']',id='/c/00000000-0000-4000-8000-000000000000';
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
 const page=await browser.newPage();
 await page.route('**/*',r=>r.fulfill({contentType:'text/html',body:'<html></html>'}));
 await page.goto('https://chatgpt.com'+id);
 const step=(action,over={})=>page.evaluate(script+'('+JSON.stringify({action,tag,id,...over})+')');
 const body='<nav><li><a href="'+id+'">'+title+'</a><button aria-haspopup="menu" aria-controls="m" aria-expanded="true">...</button></li></nav><main><article data-message-author-role="user">'+title+'</article><article data-message-author-role="assistant">1</article></main>';
 const dialog='<section role="dialog"><h2>删除聊天？</h2><strong>'+title+'</strong><button onclick="window.hit=true">删除</button></section>';
 await page.goto('https://chatgpt.com/');
 await page.setContent(body.replace('<button','<button onclick="window.hit=true"'));
 assert.equal(await step('scan',{tags:[tag]}),'scan:'+tag);
 const id2=id.replace(/0$/,'1');
 await page.setContent(body+body.split('<main>')[0].replaceAll(id,id2));
 assert.equal(await step('inventory',{tag:null}),'scan:'+tag+'@'+id+','+tag+'@'+id2);
 assert.equal(await step('find',{id:id2}),id2);
 assert.equal(await step('find',{id:''}),'skip');
 await page.setContent(body.replace(title,'other'));
 assert.equal(await step('inventory',{tag:null}),'scan:');
 assert.ok(!await page.evaluate(()=>window.hit));
 await page.setContent(body.replace(title,'ordinary'));
 assert.equal(await step('scan',{tags:[tag]}),'scan:');
 await page.setContent('<nav></nav>');assert.equal(await step('scan',{tags:[tag]}),'wait');
 await page.setContent('<nav><button data-app-action-sidebar-section-toggle aria-expanded="true">最近</button><button aria-label="搜索" onclick="document.querySelector('+"'dialog'"+').showModal()">搜索</button></nav><dialog role="dialog"><input placeholder="搜索…"><p>没有结果</p></dialog>');
 await page.evaluate(()=>{window.clock=5000;performance.now=()=>window.clock});
 const scan=()=>step('scan',{tags:[tag]});
 assert.equal(await scan(),'wait');assert.equal(await scan(),'wait');
 assert.equal(await page.inputValue('input'),'只回复数字 1。不要调用工具。');
 assert.equal(await scan(),'wait');
 await page.evaluate(()=>window.clock+=4000);
 assert.equal(await scan(),'scan:');
 await page.evaluate(()=>document.querySelector('p').innerText='无法加载');
 assert.equal(await scan(),'wait');
 await page.evaluate(()=>document.querySelector('p').innerText='没有结果 SQ-123456ABCD');
 assert.equal(await scan(),'wait');
 await page.goto('https://chatgpt.com'+id);
 await page.setContent(body);assert.equal(await step('find'),id);assert.equal(await step('open'),'ok');
 for(const bad of [body.replace('>1<','>11<'),body.replace('>1<','>1。<'),body.replace('</main>','<article data-message-author-role="user">other</article></main>'),body.replaceAll(title,'ordinary'),body.replace('</main>','<button>1/2</button></main>'),body.replace('</main>','<img></main>'),body.replace('assistant','tool'),body.replace('user','system')]){
   await page.setContent(bad+dialog);assert.equal(await step('confirm'),'skip');assert.ok(!await page.evaluate(()=>window.hit));
 }
 await page.setContent(body+body);assert.equal(await step('find'),'skip');
 await page.setContent(body+'<div role="menu" id="x"><button role="menuitem">删除</button></div>');assert.equal(await step('request'),'skip');
 await page.setContent(body+'<div role="menu" id="m"><button role="menuitem">删除</button></div>');assert.equal(await step('request'),'ok');
 for(const bad of [dialog+dialog,dialog.replace(tag,'SQ-AAAAAAAAAA'),dialog.replace('聊天','任务')]){
   await page.setContent(body+bad);assert.equal(await step('confirm'),'skip');
 }
 await page.setContent(body+dialog);assert.equal(await step('confirm',{strict:true}),'skip');assert.equal(await step('confirm',{id:id+'1'}),'skip');assert.equal(await step('confirm',{tag:'SQ-AAAAAAAAAA'}),'skip');
 assert.equal(await step('confirm'),'ok');assert.equal(await page.evaluate(()=>window.hit),true);
 const task=body.split('<main>')[0]+'<main><div data-transcript-key="assistant-message-0" data-turn-response="answer"><div data-final-response data-chatgpt-assistant-response data-content-search-unit-key="assistant"><button>'+title+'</button><div data-response-body><div data-response-annotation-conversation="'+id.slice(3)+'">1</div></div></div></div></main>';
 const withFiles=dialog.replace('<strong>','<button role="checkbox" aria-checked="true" onclick="this.setAttribute(&quot;aria-checked&quot;,&quot;false&quot;)">同时删除在此聊天中上传或创建的文件</button><strong>').replace('>删除</button>','>删除聊天</button>');
 await page.setContent(task+dialog);assert.equal(await step('confirm',{strict:true}),'ok');
 await page.setContent(task+task.split('<main>')[0].replaceAll(id,id2)+dialog);
 assert.equal(await step('confirm',{strict:true,id:id2}),'skip');
 assert.equal(await step('confirm',{strict:true,id}),'ok');
 await page.setContent(task+withFiles);
 assert.equal(await step('confirm'),'skip');assert.equal(await step('protect'),'ok');assert.equal(await step('confirm'),'ok');
 for(const bad of [task.replace('</main>','<div data-transcript-key="user">extra</div></main>'),task.replace(id.slice(3)+'">1','foreign">1'),task.replace('>1<','>12<'),task.replace('</main>','<div data-user-message>other</div></main>')]){
   await page.setContent(bad+dialog);assert.equal(await step('confirm'),'skip');
 }
 const hydrated=task.replace('<main>','<main><button data-chat-title-menu>'+title+'</button>');
 await page.setContent(hydrated);
 assert.equal(await step('open'),'ok');
 await page.evaluate(d=>{document.querySelector('[data-final-response] button').innerText='运行历史记录';document.body.insertAdjacentHTML('beforeend',d)},dialog);
 assert.equal(await step('confirm'),'ok');
 await page.setContent(hydrated.replace('<button>'+title,'<button>运行历史记录')+dialog);
 assert.equal(await step('confirm'),'skip');
 console.log('PASS shared chat guard: history, exact pair, unexpected replies, extra messages, attachments, branches, tag, menu, dialog and route');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
