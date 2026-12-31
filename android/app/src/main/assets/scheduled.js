// Browser extension only fills. The desktop host can request one guarded submission.
(() => {
  "use strict";
  if (!/^\/scheduled\/?$/.test(location.pathname) || window.top !== window) return;
  const embedded = typeof SHIQI_DESKTOP_TASK==="number";
  if(embedded && location.origin!=="https://chatgpt.com")return;
  if(embedded && document.getElementById("sq-active"))return;
  const match = embedded?[null,SHIQI_DESKTOP_TASK]: /^#shiqi=(\d{10})$/.exec(location.hash);
  if (!match) return;
  const when = new Date(Math.ceil(+match[1] / 60) * 60000);
  const pad = n => String(n).padStart(2, "0");
  const clock = pad(when.getHours()) + ":" + pad(when.getMinutes());
  const pretty = when.getFullYear() + "-" + pad(when.getMonth()+1) + "-" + pad(when.getDate()) + " " + clock;
  const prompt = "只回复数字 1。不要调用工具。" + (typeof SHIQI_TAG==="string" && SHIQI_TAG ? " ["+SHIQI_TAG+"]" : "");
  const shell = document.createElement("aside");
  const shadow = shell.attachShadow({mode:"closed"});
  shadow.innerHTML = '<style>article{position:fixed;bottom:18px;left:18px;z-index:2147483646;background:#122340;color:white;width:260px;padding:17px;border-radius:16px;box-shadow:0 6px 30px #13305633;font:14px/1.6 system-ui}b{color:#92f6df;font-size:16px}p{margin:8px 0}button{border:none;cursor:pointer;background:#3566f0;color:white;border-radius:8px;padding:8px 12px;margin-right:8px}button:disabled{opacity:0.5}button:last-child{background:#314768}</style><article><b>Codex 额度调度器 · 单次激活</b><p></p><div>GPT-6 Luna / 轻度</div><p role="status"></p><button>辅助填写</button><button>收起</button></article>';
  const [description,status]=shadow.querySelectorAll("p");
  description.textContent=pretty+"（本机时间，向上取整）";
  const [fill,close]=shadow.querySelectorAll("button");
  if(embedded){
    shell.id="sq-active";
    shell.style.display="none";
    const notice=()=>shell.setAttribute("data-message",status.textContent.slice(0,180));
    new MutationObserver(notice).observe(status,{childList:true,subtree:true});
  }
  document.documentElement.append(shell);
  close.onclick=()=>shell.remove();
  status.textContent="请核对网页账号及时区。填写后请检查并自行点击创建。";
  const pause=ms=>new Promise(ok=>setTimeout(ok,ms));
  const visible=el=>el.getClientRects().length && el.getAttribute("aria-hidden")!=="true";
  const name=el=>(el.getAttribute("aria-label")||el.innerText||el.textContent||"").trim().replace(/\s+/g," ");
  const many=(base,css)=>Array.from(base.querySelectorAll(css)).filter(visible);
  const choose=(base,css,re)=>many(base,css).find(el=>re.test(name(el)));
  async function wait(forIt,label){
    for(let i=0;i<125;i++){
      if(!shell.isConnected)throw Error("已停止");
      const found=forIt();if(found)return found;
      await pause(100);
    }
    throw Error(label);
  }
  const btn='button,[role="button"]';
  const modal=()=>many(document,'[role="dialog"],dialog').find(el=>el.querySelector('[role="switch"]'));
  function press(el){
    el.focus();
    for(const type of ['pointerdown','mousedown','pointerup','mouseup','click']){
      const EventType=type.startsWith('pointer')?PointerEvent:MouseEvent;
      el.dispatchEvent(new EventType(type,{pointerType:'mouse',bubbles:true,cancelable:true,
        button:0,view:window,detail:1,buttons:type.endsWith('down')?1:0}));
    }
  }
  function key(el,k){
    const code=k==='Enter'?'Enter':'Digit'+k;
    for(const type of ['keydown','keypress','keyup'])el.dispatchEvent(new KeyboardEvent(type,
      {key:k,code,view:window,bubbles:true,cancelable:true,keyCode:k==='Enter'?13:k.charCodeAt(0)}));
  }
  function clockMatches(el){
    if(!el.isConnected||el.getAttribute('aria-invalid')==='true')return false;
    let value=el.value.trim().replace('−','-');
    if(repeatDays){
      const local=Intl.DateTimeFormat().resolvedOptions().timeZone;
      const aliases=[local];
      for(const lang of locales)for(const timeZoneName of ["long","longGeneric","shortGeneric"]){
        try{aliases.push(new Intl.DateTimeFormat(lang,{timeZoneName}).formatToParts(when).find(p=>p.type==="timeZoneName")?.value);}catch{}
      }
      if(local==="Asia/Shanghai")aliases.push("中国时间");
      for(const alias of aliases)if(alias && value.startsWith(alias+" ")){value=value.slice(alias.length).trim();break;}
    }
    const m=/^(?:(?:GMT|UTC)([+-])(\d{1,2})(?::(\d{2}))?\s+)?(\d{1,2}):(\d{2})$/.exec(value);
    if(!m || +m[4]!==when.getHours() || +m[5]!==when.getMinutes())return false;
    return !m[1] || (m[1]==='-'?-1:1)*(+m[2]*60+Number(m[3]||0))===-when.getTimezoneOffset();
  }
  async function selectClock(el){
    if(el.readOnly && el.getAttribute('role')==='combobox'){
      press(el);await pause(260);
      key(el,clock[0]);await pause(160);
      if(!el.readOnly){
        Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(el,clock);
        el.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText',data:clock}));
        el.dispatchEvent(new Event('change',{bubbles:true}));
        await pause(350);
        if(el.value!==clock)throw Error('时间输入未生效');
        key(el,'Enter');await pause(160);
      }else{
        const list=document.getElementById(el.getAttribute('aria-controls'));
        const exact=list?many(list,'[role=option]').filter(e=>[clock,clock.replace(/^0/,'')].includes(name(e))):[];
        if(exact.length!==1)throw Error('官网没有提供目标时间');
        exact[0].click();
      }
      el.blur();
    }else input(el,clock);
    await pause(370);
    if(!clockMatches(el))throw Error('开始时间或时区未匹配');
  }
  async function click(getter,label){
    const el=await wait(getter,label);
    if(el.disabled)throw Error(label);
    if(el.matches('[aria-haspopup=dialog],[aria-haspopup=menu]'))press(el);
    else el.click();
    await pause(260);
  }
  function input(el,text) {
    el.focus();
    if(el.isContentEditable){
      if(el.textContent.trim())throw Error("说明框已有内容，请手动核对");
      document.execCommand("insertText",false,text);
    }else{
      const proto=el.tagName==="TEXTAREA"?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;
      Object.getOwnPropertyDescriptor(proto,"value").set.call(el,text);
      el.dispatchEvent(new Event("input",{bubbles:true}));
      el.dispatchEvent(new Event("change",{bubbles:true}));
    }
    el.blur();
  }
  const targetMonth=when.getFullYear()*12+when.getMonth();
  const locales=[...new Set(['en-US','en-GB','zh-CN','de-DE','fr-FR','ja-JP',navigator.language])];
  const fold=s=>s.toLowerCase().replace(/[\s.,\u200e\u200f]/g,'');
  const labels=new Set();
  for(const locale of locales)for(const month of ['long','short']){
    labels.add(fold(when.toLocaleDateString(locale,{year:'numeric',month,day:'numeric'})));
  }
  const matchesLabel=s=>labels.has(fold(s));
  const dateButton=d=>many(d,btn).find(e=>matchesLabel(e.innerText)||matchesLabel(name(e))||
    /^(?:date|datum|日期|日付)$|^\d{4}年.*月|^[a-z]{3,9} \d{1,2},? \d{4}$|^\d{1,2}\.?\s+[\p{L}.]+\s+\d{4}$/iu.test(name(e)));
  function month(s){
    if(!s)return NaN;
    const m=/^(\d{4})\s*年\s*(\d{1,2})\s*月$/.exec(s);if(m)return +m[1]*12+Number(m[2])-1;
    const year=s.match(/\b\d{4}\b/);
    if(!year)return NaN;
    for(let i=0;i<12;i++)for(const loc of locales)for(const month of ['short','long']){
      if(fold(new Date(+year[0],i,1).toLocaleDateString(loc,{year:'numeric',month}))===fold(s))return +year[0]*12+i;
    }
    return NaN;
  }
  async function selectDay(d){
    const date=()=>dateButton(d);
    const el=await wait(date,"请手动选择日期");
    const matchesDay=()=>{const selected=date();return !!selected && (matchesLabel(selected.innerText)||matchesLabel(name(selected)));};
    if(matchesDay())return matchesDay;
    await click(date,"日期");
    const calendar=()=>document.getElementById(el.getAttribute("aria-controls"))||document;
    // During a slide both months remain in the DOM, in either order.
    // Wait for the new heading before deciding whether another click is needed.
    const active=el=>!el.closest('[data-exiting],[aria-hidden="true"],[inert]');
    const current=()=>{
      const months=many(calendar(),"p,[aria-live],caption,h2").filter(active)
        .map(el=>({el,m:month(name(el))})).filter(x=>Number.isFinite(x.m));
      if(!months.length || months.some(x=>x.m!==months[0].m))return null;
      return months[0];
    };
    let previous=null;
    for(let steps=0;steps<14;steps++){
      const {el:header,m}=await wait(()=>{
        const view=current();
        return view && view.m!==previous && view;
      },"日历月份未更新");
      if(m===targetMonth){
        const panel=header.closest("[data-calendar]")||calendar();
        const targets=many(panel,btn).filter(b=>active(b) && !b.disabled && b.getAttribute("aria-disabled")!=="true" &&
          (b.closest("[data-day]")?b.closest("[data-day]").dataset.day===pretty.slice(0,10):b.innerText.trim()===String(when.getDate())));
        if(targets.length!==1)throw Error("请核对日期");
        await click(()=>targets[0],"选择日期");await wait(matchesDay,"日期未更新，请核对");return matchesDay;
      }
      previous=m;
      await click(()=>choose(calendar(),btn,m<targetMonth?/^(Next month|Nächster Monat|Mois suivant|下个月|下一月)$/i:/^(Previous month|Vorheriger Monat|Mois précédent|上个月|上一月)$/i),"月份");
    }
    throw Error("请手动选择月份");
  }
  async function menu(d,key,option,desc){
    const found=()=>choose(d,btn,key);
    const el=await wait(found,desc);
    if(option.test(el.innerText.trim()))return;
    await click(found,desc);
    await click(()=>choose(document,'[role="menuitem"],[role="menuitemradio"],[role="option"]',option),desc);
  }
  const repeatDays=typeof SHIQI_REPEAT==="undefined"?0:SHIQI_REPEAT;
  const weekNames=["Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday"];
  function weekMask(text){
    let mask=0;
    const rest=text.replace(/(?:星期|周)([一二三四五六日天])|Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday/ig,(full,cn)=>{
      const i=cn?"一二三四五六日".indexOf(cn==="天"?"日":cn):weekNames.findIndex(n=>n.toLowerCase()===full.toLowerCase());
      mask|=1<<i;return "";
    });
    return rest.replace(/and|[\s、,，和&]/ig,"")?0:mask;
  }
  async function selectRule(d,repeat){
    if(!Number.isInteger(repeatDays)||repeatDays<0||repeatDays>127)throw Error("重复规则无效");
    const enabled=String(repeatDays!==0);
    if(repeat.getAttribute("aria-checked")!==enabled)await click(()=>repeat,"重复开关");
    if(repeat.getAttribute("aria-checked")!==enabled)throw Error("重复开关未生效");
    if(!repeatDays){
      const matches=await selectDay(d);
      const date=dateButton(d);
      const original=date?name(date):"";
      return ()=>repeat.getAttribute("aria-checked")==="false"&&date?.isConnected&&name(date)===original&&matches();
    }
    if(!(repeatDays&(1<<((when.getDay()+6)%7))))throw Error("日期与重复规则不符");
    const frequency=/^(重复计划|Wiederholungsplan|Répétition|Repeat schedule|Frequency|Repeat frequency)$/i;
    const day=/^(星期几|Wochentage|Jour de la semaine|Days? of (?:the )?week|Weekdays?)$/i;
    const ends=/^(结束重复|Ende der Wiederholung|Fin de répétition|End repeat|Ends?|End repeating)$/i;
    const weekly=repeatDays!==127 && repeatDays!==31;
    const choice=weekly?/^(每周|Wöchentlich|Chaque semaine|Weekly)$/i:repeatDays===31?/^(工作日|Werktags|En semaine|Weekdays|Every weekday)$/i:/^(每天|Täglich|Chaque jour|Daily|Every day)$/i;
    const value=re=>choose(d,btn,re)?.innerText.trim()||"";
    await menu(d,frequency,choice,"重复频率");
    if(weekly){
      await click(()=>choose(d,btn,day),"选择星期");
      const options=()=>many(document,'[role=menuitemcheckbox]');
      await wait(()=>options().length===7,"星期选项");
      const mask=()=>options().reduce((result,b)=>result|(b.getAttribute("aria-checked")==="true"?weekMask(name(b)):0),0);
      if(options().reduce((bits,b)=>bits|weekMask(name(b)),0)!==127)throw Error("星期选项不完整");
      // Select desired days first: the website disallows an empty set.
      for(const on of [true,false])for(let bit=1;bit<=64;bit*=2){
        if(Boolean(repeatDays&bit)!==on||Boolean(mask()&bit)===on)continue;
        const option=options().find(b=>weekMask(name(b))===bit);
        if(!option||option.getAttribute("aria-checked")!==String(!on))throw Error("星期状态不明");
        option.click();await pause(200);
        if(Boolean(mask()&bit)!==on)throw Error("星期选择未生效");
      }
      if(mask()!==repeatDays)throw Error("星期组合不符");
      document.activeElement.dispatchEvent(new KeyboardEvent("keydown",{key:"Escape",code:"Escape",bubbles:true,cancelable:true}));
      await pause(320);
      if(options().length)throw Error("星期菜单未关闭");
    }
    const valid=()=>repeat.getAttribute("aria-checked")==="true" && choice.test(value(frequency)) &&
      (!weekly || weekMask(value(day))===repeatDays) && /^(永不|Nie|Jamais|Never)$/i.test(value(ends));
    if(!valid())throw Error("重复规则或结束条件未匹配");
    return valid;
  }
  // Only the host can authorize one submission in the managed creation dialog.
  const managed=embedded&&typeof SHIQI_COMMIT==="boolean"&&SHIQI_COMMIT;
  const editing=managed && typeof SHIQI_EDIT==="function";
  const submitLabel=editing?/^(保存|保存修改|保存更改|更新|更新任务|Save|Save changes|Update|Update task)$/i:/^(创建|创建任务|Create|Create task|Schedule|Erstellen|Aufgabe erstellen|Créer|Créer la tâche)$/i;
  let protectedForm=null,approved=null,consumed=false,submitting=false;
  const stop=e=>{e.preventDefault();e.stopImmediatePropagation();};
  if(managed){
    document.addEventListener("click",e=>{
      const button=e.target.closest(btn);
      if(!button||!protectedForm?.contains(button)||!submitLabel.test(name(button)))return;
      if(button!==approved||consumed){stop(e);return;}
      consumed=true;
    },true);
    document.addEventListener("submit",e=>{
      if(!protectedForm || !(protectedForm.contains(e.target)||e.target.contains(protectedForm)))return;
      if(!approved||!consumed||submitting){stop(e);return;}
      submitting=true;
    },true);
  }
  function duplicate(){
    if(!embedded||typeof SHIQI_TAG!=="string"||!SHIQI_TAG)return false;
    const m=document.querySelector('main,[role=main]');
    if(!m)return true;
    return [...m.querySelectorAll('[role=row],tr,li,article,[role=listitem],button,[aria-label],[data-testid*=task-item],[data-testid*=task-card]')]
      .some(el=>!el.closest('[role=dialog],dialog,form')&&!el.querySelector('[role=dialog],dialog,form')&&
        [el.innerText,el.getAttribute('aria-label'),el.title].some(v=>v&&v.toUpperCase().includes(SHIQI_TAG)));
  }
  fill.onclick=async event=>{
    if(!embedded && !event.isTrusted)return;
    fill.disabled=true;
    try{
      if(!editing && (duplicate() || (embedded && typeof SHIQI_TAG==="string" && SHIQI_TAG && document.querySelector("main")?.innerText.includes(SHIQI_TAG))))throw Error("官网已有相同编号");
      if(when<=Date.now())throw Error("时间已过");
      if(!editing && modal())throw Error("已有表单，请先核对或关闭");
      status.textContent="正在填写，尚未提交…";
      if(!editing)await click(()=>choose(document.querySelector("main")||document,btn,/^(添加|添加任务|新建任务|创建任务|新建定时任务|新建|Add|New task|Add task|Create task|New scheduled task|Hinzufügen|Neue Aufgabe|Ajouter|Nouvelle tâche)$/i),"新建任务入口");
      const d=await wait(modal,"任务表单");
      protectedForm=d;
      const editor=await wait(()=>many(d,'[contenteditable="true"],textarea')[0],"说明框");
      if(editing){
        if(!SHIQI_EDIT(d,editor))throw Error("原任务不匹配");
      }else input(editor,prompt);
      await pause(180);
      const repeat=many(d,'[role="switch"]')[0];
      if(!repeat)throw Error("重复执行选项");
      const validRule=await selectRule(d,repeat);
      const time=await wait(()=>many(d,'input[role="combobox"],input[type="time"]')[0],"开始时间");
      await selectClock(time);
      const adv=choose(d,btn,/^(高级|Advanced|Erweitert|Avancé)$/i);
      if(adv&&adv.getAttribute("aria-expanded")!=="true")await click(()=>adv,"高级选项");
      await menu(d,/^(模型|Model|Modell|Modèle|GPT-.*)$/i,/^GPT-6 Luna$/i,"模型");
      await menu(d,/^(推理|强度|Aufwand|Raisonnement|Effort de raisonnement|Denkaufwand|Reasoning|Effort|Medium|中|低|Low|轻度|High|高)$/i,/^(轻度|低|Low|Niedrig|Faible)$/i,"推理强度");
      if(!editor.textContent.includes(prompt)&&!(editor.value||"").includes(prompt))throw Error("请核对任务说明");
      status.textContent="尚未提交。请确认账号、日期或重复规则、时区、Luna 和轻度，再点击官网的创建。";
      if(embedded){
        let committing=false;
        d.addEventListener("click",e=>{
          const b=e.target.closest(btn);
          if((!e.isTrusted&&!committing)||!b||!submitLabel.test(name(b)))return;
          if(!editor.textContent.includes(prompt)&&!(editor.value||"").includes(prompt))return;
          if(!validRule()||!clockMatches(time))return;
          const notices=()=>many(document,'[role="status"],[role="alert"],[data-sonner-toast]');
          const before=new Set(notices().map(name));
          const start=Date.now();
          status.textContent="正在等待官网响应。如未检测到回执，请到任务列表核对。";
          const check=setInterval(()=>{
            if(Date.now()-start>18000){clearInterval(check);status.textContent="未识别到创建回执，正在自动检验。";return;}
            if(!modal() && notices().some(el=>!before.has(name(el)) && /^(任务已创建|定时任务已创建|已成功创建任务|已创建定时任务|Task created|Task scheduled|Scheduled task created)(?:$|[。.!！\s])/i.test(name(el)))){
              clearInterval(check);shell.dataset.ack="yes";status.textContent="网页已提示创建成功。";
            }
          },200);
        },true);
        // This hook is installed only in the desktop view after an explicit create request.
        if(typeof SHIQI_COMMIT==="boolean" && SHIQI_COMMIT && /^SQ-[A-F0-9]{10}$/.test(SHIQI_TAG)){
          const eligible=()=>{
            if(location.origin!=="https://chatgpt.com" || !/^\/scheduled\/?$/.test(location.pathname) || when<=Date.now() ||
              !shell.isConnected || modal()!==d || !d.contains(editor) || (editor.value||editor.innerText||"").trim()!==prompt ||
              !d.contains(repeat) || !d.contains(time) || !clockMatches(time) || !validRule())return null;
            const controls=many(d,btn);
            const model=controls.filter(el=>/^GPT-6 Luna$/i.test(el.innerText.trim()));
            const effort=controls.filter(el=>/^(轻度|低|Low|Niedrig|Faible)$/i.test(el.innerText.trim()));
            const zones=controls.filter(el=>/^(时区|time zone|timezone|Zeitzone|Fuseau horaire)$/i.test(name(el)));
            if(model.length!==1 || effort.length!==1 || zones.length!==1)return null;
            const zone=zones[0].innerText.trim(),local=Intl.DateTimeFormat().resolvedOptions().timeZone;
            const labels=locales.map(lang=>new Intl.DateTimeFormat(lang,{timeZoneName:"long"}).formatToParts(when).find(p=>p.type==="timeZoneName")?.value);
            if(![local,...labels].includes(zone))return null;
            const submit=controls.filter(b=>submitLabel.test(name(b)));
            if(submit.length!==1 || submit[0].disabled||submit[0].getAttribute("aria-disabled")==="true"||submit[0].closest('[inert]'))return null;
            return submit[0];
          };
          await pause(350);
          const target=eligible();
          if(!target)throw Error("时间、时区、模型或提交按钮无法唯一确认");
          shell.sqCommit=()=>{
            shell.sqCommit=null;
            if(consumed||(editing?!SHIQI_EDIT(d,editor):duplicate())||eligible()!==target)return false;
            committing=true;approved=target;
            try{target.click();return consumed;}finally{committing=false;approved=null;shell.dataset.sent=String(consumed);}
          };
          shell.dataset.ready="yes";
          status.textContent="表单已校验，准备提交。";
        }
      }
    }catch(error){status.textContent="未提交 · "+error.message+"。请手动核对表单。"+prompt;}
  };
  if(embedded) fill.onclick({isTrusted:false});
})();
