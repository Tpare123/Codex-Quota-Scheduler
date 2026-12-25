// An isolated Scheduled page, one user action, one host-authorized commit.
// Never open Add. The host checks the account before preparation and before commit.
((task,verify,fill)=>{
  const here=()=>window===top && location.origin==='https://chatgpt.com' && /^\/scheduled\/?$/.test(location.pathname);
  const {tag,mode,priorDue,priorDays,due,days}=task;
  if(!here()||!/^SQ-[A-F0-9]{10}$/.test(tag)||!['edit','delete'].includes(mode)||
     ![priorDue,due].every(t=>Number.isInteger(t)&&t>0)||![priorDays,days].every(n=>Number.isInteger(n)&&n>=0&&n<=127)||
     window.sqChange)return 'blocked';
  const prior={tag,tagRequired:true,due:priorDue,days:priorDays,action:'check'};
  const result=verify(prior);
  const weekly=result==='partial'&&priorDays!==0;
  if(!weekly&&!['found','paused'].includes(result))return result;
  if(mode==='edit'&&verify({...prior,due,days,action:'destination'})==='collision')return 'collision';
  const title='只回复数字 1。不要调用工具。 ['+tag+']';
  const state=window.sqChange={status:'preparing',step:'row'};
  const all=(s,base=document)=>[...base.querySelectorAll(s)].filter(el=>el.getClientRects().length&&getComputedStyle(el).visibility!=='hidden'&&!el.closest('[hidden]'));
  const one=items=>items.length===1?items[0]:null;
  const label=b=>(b?.getAttribute('aria-label')||b?.innerText||'').trim();
  const value=e=>(e?.value||e?.innerText||'').trim();
  const enabled=b=>b&&!b.disabled&&b.getAttribute('aria-disabled')!=='true';
  const button=(base,re)=>one(all('button,[role=button]',base).filter(b=>enabled(b)&&re.test(label(b))));
  const dialogs=()=>all('[role=dialog],[role=alertdialog],dialog');
  const menus=()=>all('[role=menu]');
  const wait=async(fn,step)=>{
    state.step=step;
    for(let i=0;i<65&&here();i++){
      const v=fn();if(v)return v;
      await new Promise(ok=>setTimeout(ok,140));
    }
    throw Error(step);
  };
  const gate=fn=>{
    state.commit=()=>{
      state.commit=null;
      if(!here())return false;
      state.status='submitting';
      return fn();
    };
    state.status='ready';
  };
  const origin=()=>one(all('main button[aria-label],[role=main] button[aria-label]').filter(b=>
    label(b)===title&&enabled(b)&&!b.closest('aside,form,dialog,[role=dialog],nav')&&b.closest('[role=row],tr,li,article,[role=listitem],[data-testid*=task-row],[data-testid*=task-item],[data-testid*=task-card]')));
  const panel=()=>{
    const pane=button(document,/^(关闭任务详情|Close task details)$/i)?.closest('[role=presentation],aside,[role=dialog]');
    const text=value(pane);
    if(pane&&text.includes(title)&&!(text.match(/SQ-[A-F0-9]{10}/ig)||[]).some(x=>x!==tag))return pane;
  };
  const matches=(d,body)=>one(dialogs().filter(el=>el.querySelector('[role=switch]')))===d &&
      value(one(all('input[aria-label]',d).filter(el=>/^(名称|Name|Task name)$/i.test(label(el)))))===title &&
      one(all('textarea,[contenteditable=true]',d))===body&&value(body)===title;
  async function run(){
    const row=origin();
    if(!row||dialogs().length||menus().length||panel())throw Error('row');
    // A rerender or another row appearing during the account check invalidates the operation.
    const originalRow=()=>row.isConnected&&label(row)===title&&origin()===row;
    row.click();
    let pane=await wait(panel,'detail');
    if(mode==='edit'||weekly){
      const edit=await wait(()=>button(pane,/^(编辑任务|Edit task)$/i),'edit');
      if(panel()!==pane)throw Error('detail');
      edit.click();
      const d=await wait(()=>one(dialogs().filter(el=>el.querySelector('[role=switch]'))),'form');
      const body=await wait(()=>one(all('textarea,[contenteditable=true]',d)),'instructions');
      if(!matches(d,body))throw Error('instructions');
      if(weekly&&!['found','paused'].includes(verify({...prior,action:'readWeek'})))throw Error('week');
      if(mode==='edit'){
        fill((form,field)=>form===d&&field===body&&matches(d,body));
        const shell=await wait(()=>{
          const s=document.getElementById('sq-active');
          if(s?.sqCommit)return s;
          if(s?.dataset.message?.startsWith('未提交'))throw Error('fill');
        },'fill');
        gate(()=>originalRow()&&shell.sqCommit?.()===true);
        return;
      }
      const close=button(d,/^(关闭对话框|关闭|取消|Close dialog|Close|Cancel)$/i);
      if(!close||!matches(d,body))throw Error('close');
      close.click();
      pane=await wait(()=>!dialogs().some(el=>el!==panel())&&panel(),'detail');
    }
    const trigger=await wait(()=>button(pane,/^(更多任务操作|More task actions|More task options)$/i),'menu');
    if(panel()!==pane||!originalRow()||trigger.getAttribute('aria-haspopup')!=='menu')throw Error('menu');
    trigger.dispatchEvent(new PointerEvent('pointerdown',{pointerType:'mouse',button:0,bubbles:true,cancelable:true}));
    const menu=await wait(()=>one(menus()),'menu');
    const del=/^(删除|删除任务|删除定时任务|Delete|Delete task|Delete scheduled task)$/i;
    const item=one(all('[role=menuitem]',menu).filter(el=>enabled(el)&&del.test(value(el))));
    if(!item||!menu.id||!trigger.id||trigger.getAttribute('aria-controls')!==menu.id||
       menu.getAttribute('aria-labelledby')!==trigger.id||panel()!==pane||dialogs().some(el=>el!==pane))throw Error('menu');
    item.click();
    const confirm=()=>{
      const modal=one(dialogs().filter(x=>x!==pane));
      if(!modal||menus().length||!originalRow())return null;
      const refs=value(modal).match(/SQ-[A-F0-9]{10}/ig)||[];
      if(refs.some(x=>x!==tag)||(!refs.length&&panel()!==pane))return null;
      const head=value(one(all('h1,h2,h3,[role=heading]',modal)));
      if(!['删除 '+title,'删除 '+title+'？','删除 '+title+'?'].includes(head)&&
        !/^(删除(?:此|这项|这个|该)?(?:定时)?任务|Delete (?:this )?(?:scheduled )?task)[?？]?$/i.test(head))return null;
      return button(modal,/^(取消|Cancel)$/i)&&button(modal,del);
    };
    const yes=await wait(confirm,'confirm');
    gate(()=>{if(confirm()!==yes)return false;yes.click();return true});
  }
  run().catch(()=>{state.status='blocked'});
  return 'started';
})
