(({action,tag,id,tags,strict})=>{
  const fail='skip', all=(s,p=document)=>Array.from(p.querySelectorAll(s));
  if(location.origin!=='https://chatgpt.com'|| action!=='inventory'&&!/^SQ-[A-F0-9]{10}$/.test(tag))return fail;
  const prompt='只回复数字 1。不要调用工具。 ['+tag+']';
  const norm=s=>s.replace(/\s+/g,' ').trim();
  const title=e=>norm(e.textContent)===prompt;
  const links=all('nav a[href^="/c/"],#history a[href^="/c/"],aside a[href^="/c/"]');
  const matches=links.filter(a=>(!id||a.pathname===id)&&title(a)&&a.origin===location.origin&&/^\/c\/[0-9a-f-]{36}$/i.test(a.pathname));
  if(action==='scan'||action==='inventory'){
    if((action==='scan'&&!Array.isArray(tags))||location.pathname!=='/')return 'wait';
    // An empty expanded Recent section alone cannot distinguish an empty account from a network failure.
    if(!links.length){
      const visible=e=>e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden';
      const key='__quotaEmptyCheck', query='只回复数字 1。不要调用工具。';
      const state=document[key];
      if(document.readyState!=='complete'||all('[aria-busy=true],[role=alert],[role=alertdialog]').some(e=>visible(e)&&e.offsetWidth>0))return 'wait';
      const panels=all('[role=dialog]').filter(visible);
      if(!state){
        const recent=all('nav button[data-app-action-sidebar-section-toggle][aria-expanded=true]').filter(e=>visible(e)&&/^(最近|recents?)$/i.test(norm(e.innerText)));
        const search=all('button').filter(e=>visible(e)&&/^(搜索|search|search chats)$/i.test(e.ariaLabel));
        if(!panels.length&&recent.length===1&&search.length===1&&performance.now()>4000){
          document[key]={};search[0].click();
        }
        return 'wait';
      }
      if(panels.length!==1)return 'wait';
      const panel=panels[0], inputs=all('input',panel).filter(e=>visible(e)&&/^(搜索|search)/i.test(e.placeholder));
      if(inputs.length!==1)return 'wait';
      const field=inputs[0];
      if(!state.field&&!field.value){
        state.field=field;state.at=performance.now();
        Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(field,query);
        field.dispatchEvent(new Event('input',{bubbles:true}));
        return 'wait';
      }
      if(field!==state.field||field.value!==query||performance.now()-state.at<3000||
         panel.querySelector('[role=option],[role=progressbar],a[href*="/c/"]')||panel.innerText.includes('SQ-'))return 'wait';
      return /没有找到|无结果|没有结果|找不到|未找到|No results|没有匹配|未搜索到/i.test(panel.innerText)?'scan:':'wait';
    }
    if(action==='inventory'){
      const byPath=new Map();
      for(const a of links){
        const m=norm(a.textContent).match(/^只回复数字 1。不要调用工具。 \[(SQ-[A-F0-9]{10})\]$/);
        if(!m||a.origin!==location.origin||!/^\/c\/[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(a.pathname))continue;
        byPath.set(a.pathname,byPath.has(a.pathname)?null:m[1]);
      }
      return 'scan:'+Array.from(byPath).filter(([,t])=>t).map(([path,t])=>t+'@'+path).join(',');
    }
    const seen=new Map();
    for(const a of links){
      const hit=norm(a.textContent).match(/^只回复数字 1。不要调用工具。 \[(SQ-[A-F0-9]{10})\]$/);
      if(hit&&a.origin===location.origin&&/^\/c\/[0-9a-f-]{36}$/i.test(a.pathname))
        seen.set(hit[1],1+(seen.get(hit[1])||0));
    }
    return 'scan:'+tags.filter(t=>seen.get(t)===1).join(',');
  }
  if(action==='ready')return links.length?'ok':'wait';
  if(action==='visit'&&matches.length===1&&matches[0].pathname===id){matches[0].click();return 'ok'}
  if(action==='find')return matches.length===1?matches[0].pathname:fail;
  if(!/^\/c\/[0-9a-f-]{36}$/i.test(id)||location.pathname!==id)return fail;
  const one=list=>list.length===1?list[0]:null;
  const shown=e=>e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden';
  const main=one(all('main')),dialogs=all('[role=dialog],[role=alertdialog]').filter(d=>shown(d)&&norm(d.innerText));
  if(!main||main.querySelector('[aria-busy=true],textarea:not(:empty),[data-testid=stop-button],img,video,canvas,pre,iframe,[data-testid*=attachment]'))return fail;
  const turns=all('[data-message-author-role]',main);
  if(main.querySelector('[contenteditable=true]:not(:empty)')?.innerText.trim())return fail;
  if(!turns.length){
    // Task-generated chats render a task chip and a single final response.
    const final=one(all('[data-final-response][data-chatgpt-assistant-response]',main));
    const answer=one(all('[data-response-body]',main));
    const ref=one(all('[data-response-annotation-conversation]',main));
    // Hydration may replace the verified task caption by a run-history button.
    const caption=final&&one(all('button',final).filter(title));
    const history=final&&one(all('button',final).filter(b=>/^(运行历史记录|run history)$/i.test(norm(b.textContent))));
    const heading=one(all('[data-chat-title-menu]',main).filter(title));
    const chip=caption||(heading&&history&&final.__quotaVerifiedCaption===id+prompt?history:null);
    if(!final||!answer||!ref||!chip||!shown(chip)||!shown(answer)||
       ref.dataset.responseAnnotationConversation!==id.slice(3)||!answer.contains(ref)||!final.contains(answer)||
       norm(answer.textContent)!=='1'||all('[data-content-search-unit-key]',main).length!==1||
       all('[data-transcript-key]',main).length!==1||all('[data-turn-response]',main).length!==1||!final.closest('[data-turn-response=answer]')||
       main.querySelector('[data-user-message],[data-turn-role=user],[data-content-search-unit-key$=user]'))return fail;
    if(caption&&action==='open')final.__quotaVerifiedCaption=id+prompt;
  }else if(strict||turns.length!==2||turns[0].dataset.messageAuthorRole!=='user'||turns[1].dataset.messageAuthorRole!=='assistant'||
     !title(turns[0])||norm(turns[1].textContent)!=='1'||turns.some(t=>!shown(t))||
     all('article',main).length>2||all('button',main).some(b=>/previous response|next response|上一个回答|下一个回答|^\d+\s*\/\s*\d+$/i.test(b.getAttribute('aria-label')||b.innerText)))return fail;
  const click=b=>{if(!b||!shown(b)||b.disabled||b.getAttribute('aria-disabled')==='true')return fail;b.click();return 'ok'};
  if(action==='confirm'||action==='protect'){
    const dialog=one(dialogs);
    if(!dialog||!norm(dialog.textContent).includes(prompt)||!all('h1,h2,h3,[role=heading]',dialog).some(h=>/^(删除(此|这条|这个)?(聊天|对话)|delete chat)[？?]?$/i.test(norm(h.textContent))))return fail;
    if(!all('strong,b,span',dialog).some(title)&&!norm(dialog.innerText).includes('“'+prompt+'”')&&!norm(dialog.innerText).includes('"'+prompt+'"'))return fail;
    const attachments=all('input[type=checkbox]:checked,[role=checkbox][aria-checked=true],[role=switch][aria-checked=true]',dialog);
    if(action==='protect'){
      if(!attachments.length)return 'ok';
      const box=one(attachments.filter(x=>x.getAttribute('role')==='checkbox'));
      if(!box||!/(同时删除在此聊天中上传或创建的文件|also delete files)/i.test(dialog.innerText))return fail;
      return click(box);
    }
    if(attachments.length)return fail;
    const ok=one(all('button',dialog).filter(b=>/^(删除(聊天)?|delete( chat)?)$/i.test(norm(b.innerText))));
    return click(ok);
  }
  if(dialogs.length||matches.length!==1||matches[0].pathname!==id)return fail;
  let row=matches[0].parentElement;
  for(let i=0;i<5&&row&&!row.querySelector('button,[role=button]');i++)row=row.parentElement;
  if(!row||all('a[href^="/c/"]',row).length!==1)return fail;
  const trigger=one(all('button,[role=button]',row).filter(b=>b.getAttribute('aria-haspopup')==='menu'||/options|选项|更多/i.test(b.getAttribute('aria-label')||'')));
  if(!trigger)return fail;
  if(action==='open'&&!all('[role=menu]').some(shown))return click(trigger);
  if(action==='request'){
    const menu=one(all('[role=menu]').filter(shown));
    if(!menu||!menu.id||trigger.getAttribute('aria-controls')!==menu.id||trigger.getAttribute('aria-expanded')!=='true')return fail;
    return click(one(all('[role=menuitem]',menu).filter(b=>/^(删除|delete)$/i.test(norm(b.textContent)))));
  }
  return fail;
})
