(({action,tag,id})=>{
  const fail='skip', all=(s,p=document)=>Array.from(p.querySelectorAll(s));
  if(location.origin!=='https://chatgpt.com'|| !/^SQ-[A-F0-9]{10}$/.test(tag))return fail;
  const prompt='只回复数字 1。不要调用工具。 ['+tag+']';
  const norm=s=>s.replace(/\s+/g,' ').trim();
  const title=e=>norm(e.textContent)===prompt;
  const links=all('nav a[href^="/c/"],#history a[href^="/c/"],aside a[href^="/c/"]');
  const matches=links.filter(a=>title(a)&&a.origin===location.origin&&/^\/c\/[0-9a-f-]{36}$/i.test(a.pathname));
  if(action==='find')return matches.length===1?matches[0].pathname:fail;
  if(!/^\/c\/[0-9a-f-]{36}$/i.test(id)||location.pathname!==id)return fail;
  const one=list=>list.length===1?list[0]:null;
  const shown=e=>e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden';
  const main=one(all('main')),dialogs=all('[role=dialog],[role=alertdialog]').filter(shown);
  if(!main||main.querySelector('[aria-busy=true],textarea:not(:empty),[data-testid=stop-button],img,video,canvas,pre,iframe,[data-testid*=attachment]'))return fail;
  const turns=all('[data-message-author-role]',main);
  if(turns.length!==2||turns[0].dataset.messageAuthorRole!=='user'||turns[1].dataset.messageAuthorRole!=='assistant'||
     !title(turns[0])||norm(turns[1].textContent)!=='1'||turns.some(t=>!shown(t))||
     all('article',main).length>2||all('button',main).some(b=>/previous response|next response|上一个回答|下一个回答|^\d+\s*\/\s*\d+$/i.test(b.getAttribute('aria-label')||b.innerText)))return fail;
  const click=b=>{if(!b||!shown(b)||b.disabled||b.getAttribute('aria-disabled')==='true')return fail;b.click();return 'ok'};
  if(action==='confirm'){
    const dialog=one(dialogs);
    if(!dialog||!norm(dialog.textContent).includes(prompt)||!all('h1,h2,h3,[role=heading]',dialog).some(h=>/^(删除(此|这条|这个)?(聊天|对话)|delete chat)[？?]?$/i.test(norm(h.textContent))))return fail;
    return click(one(all('button',dialog).filter(b=>/^(删除|delete)$/i.test(norm(b.textContent)))));
  }
  if(dialogs.length||matches.length!==1||matches[0].pathname!==id)return fail;
  const row=matches[0].closest('li')||matches[0].parentElement;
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
