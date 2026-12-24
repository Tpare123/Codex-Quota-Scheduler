// Called only by the desktop app, in a dedicated account-specific WebView.
(({action,tags,tag})=>{
  const fail={state:'blocked'};
  if(location.origin!=='https://chatgpt.com'||!/^\/scheduled\/?$/.test(location.pathname)||window!==top)return fail;
  const visible=e=>e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden'&&!e.closest('[hidden]');
  const all=(s,base=document)=>[...base.querySelectorAll(s)].filter(visible);
  const one=a=>a.length===1?a[0]:null;
  const val=e=>(e.innerText||'').trim().replace(/\s+/g,' ');
  const label=e=>(e.getAttribute('aria-label')||'').trim();
  const main=one(all('main,[role=main]'));
  if(!main||all('[aria-busy=true],[role=progressbar]',main).length)return fail;
  const rows=all('[role=row],tr',main);
  const prompt=t=>'只回复数字 1。不要调用工具。 ['+t+']';
  const matches=t=>rows.filter(r=>val(r).includes(t)||all('button[aria-label]',r).some(b=>label(b).includes(t)));
  function eligible(t){
    if(!/^SQ-[0-9A-F]{10}$/.test(t))return null;
    const r=one(matches(t));if(!r)return null;
    const cells=all('[role=cell],td',r);
    if(!cells.some(e=>/^(已完成|Completed)$/i.test(val(e))) ||
       !cells.some(e=>/^(一次|仅一次|一次性|Once|One.time)$/i.test(val(e))))return null;
    const button=one(all('button[aria-label]',r).filter(b=>label(b)===prompt(t)));
    if(!button||button.disabled||!cells.some(c=>c.contains(button) && val(c).replace(/^1\uFE0F?\u20E3\s*/u,'')===prompt(t))||button.closest('form'))return null;
    if(/已暂停|暂停中|正在运行|已停用|\bpaused\b|\brunning\b|\bdisabled\b/i.test(val(r)))return null;
    return {r,button};
  }
  if(action==='scan'){
    if(!rows.length && !/暂无任务|没有定时任务|No (scheduled )?tasks/i.test(val(main)))return fail;
    const records=[];
    for(const t of tags){
      const item=eligible(t);if(!item)continue;
      const stamp=one(all('time[datetime]',item.r));
      let completed=0;
      if(stamp && /完成时间|完成于|上次运行|completed at|last run/i.test(label(stamp)+' '+val(stamp.parentElement)) &&
         /T\d\d:\d\d/.test(stamp.dateTime))completed=Math.floor(Date.parse(stamp.dateTime)/1000)||0;
      records.push({tag:t,completed});
    }
    return {state:'ok',records};
  }
  if(!/^SQ-[0-9A-F]{10}$/.test(tag))return fail;
  if(action==='gone'){
    const valid=rows.some(r=>all('[role=cell],td',r).length>=2)||/暂无任务|没有定时任务|No (scheduled )?tasks/i.test(val(main));
    return {state:valid && !matches(tag).length && !val(main).includes(tag)?'gone':'unknown'};
  }
  const target=eligible(tag);
  if(!target)return fail;
  const dialogs=()=>all('[role=alertdialog],[role=dialog],dialog');
  const menus=()=>all('[role=menu]');
  if(action==='open'){
    if(dialogs().length||menus().length||all('button[aria-label*=关闭任务详情]').length)return fail;
    window.sqCleaning={tag,row:target.r,button:target.button};
    target.button.click();
    return {state:'opened'};
  }
  const ctx=window.sqCleaning;
  if(!ctx||ctx.tag!==tag||ctx.row!==target.r||ctx.button!==target.button)return fail;
  const close=one(all('button[aria-label]').filter(e=>/^(关闭任务详情|Close task details)$/i.test(label(e))));
  const detail=close?.closest('[role=presentation],aside,[role=dialog]');
  if(!detail || !val(detail).includes(prompt(tag)) || !/已完成|\bcompleted\b/i.test(val(detail)))return fail;
  const trigger=one(all('button[aria-haspopup=menu]',detail).filter(b=>/^(更多任务操作|More task actions|More task options)$/i.test(label(b))));
  if(!trigger)return fail;
  if(action==='menu'){
    if(menus().length||dialogs().some(x=>x!==detail))return fail;
    ctx.detail=detail;ctx.trigger=trigger;
    trigger.dispatchEvent(new PointerEvent('pointerdown',{pointerType:'mouse',button:0,bubbles:true,cancelable:true}));
    return {state:'menu'};
  }
  if(ctx.trigger!==trigger||ctx.detail!==detail)return fail;
  const isDelete=e=>/^(删除|删除任务|删除定时任务|Delete|Delete task)$/i.test(val(e))&&!e.disabled&&e.getAttribute('aria-disabled')!=='true';
  if(action==='delete'){
    const menu=one(menus());
    if(!menu||!menu.id||!trigger.id||trigger.getAttribute('aria-controls')!==menu.id||
       menu.getAttribute('aria-labelledby')!==trigger.id||dialogs().some(x=>x!==detail)||ctx.clicked)return fail;
    const button=one(all('[role=menuitem]',menu).filter(isDelete));if(!button)return fail;
    ctx.clicked=true;
    button.click();
    return {state:'requested'};
  }
  if(action==='confirm' && ctx.clicked && !ctx.confirmed){
    const modal=one(dialogs().filter(x=>x!==detail));
    if(!modal||menus().length)return fail;
    const title=one(all('h1,h2,h3,[role=heading]',modal));
    const exactTitle=title && ['删除 '+prompt(tag),'删除 '+prompt(tag)+'？','删除 '+prompt(tag)+'?'].includes(val(title));
    if(!title||(!exactTitle && !/^(删除(?:此|这项|这个|该)?(?:定时)?任务|Delete (?:this )?(?:scheduled )?task)[?？]?$/i.test(val(title))))return fail;
    const refs=val(modal).match(/SQ-[A-F0-9]{10}/ig)||[];
    if(refs.some(t=>t!==tag))return fail;
    const button=one(all('button',modal).filter(isDelete));
    if(!button||!one(all('button',modal).filter(e=>/^(取消|Cancel)$/i.test(val(e)))))return fail;
    ctx.confirmed=true;button.click();
    return {state:'confirmed'};
  }
  return fail;
})
