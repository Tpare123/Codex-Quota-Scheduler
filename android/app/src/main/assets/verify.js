// Read only visible Scheduled UI. No network, browser storage or form submission.
(task => {
  if (location.origin !== 'https://chatgpt.com' || !/^\/scheduled\/?$/.test(location.pathname)) return 'outside';
  const shown = el => el.getClientRects().length && getComputedStyle(el).visibility !== 'hidden' && !el.closest('[hidden],[aria-hidden=true]');
  const all = (node, selector) => [...node.querySelectorAll(selector)].filter(shown);
  const label = el => (el.innerText || el.getAttribute('aria-label') || '').trim();
  const main = document.querySelector('main,[role=main]') || document.body;
  if (all(document,'button,a,[role=button]').some(b=>/^(log in|sign in|登录|登入)$/i.test(label(b)))) return 'login';
  const date = new Date(task.due * 1000);
  const key = d => [d.getFullYear(),d.getMonth()+1,d.getDate()].join('-');
  const today = new Date(), tomorrow = new Date();
  tomorrow.setDate(today.getDate()+1);
  const marker = /\bSQ-[0-9A-F]{10}\b/ig;
  const prompt='只回复数字 1。不要调用工具。';
  const expected=prompt+' ['+task.tag+']';
  const clean=s=>(s||'').replace(/\s+/g,' ').trim();
  // Hidden readback only. A weekly summary can omit selected days. Never edit any value.
  const one=nodes=>nodes.length===1?nodes[0]:null;
  const named=(root,pattern)=>one(all(root,'button[aria-label]').filter(b=>!b.disabled&&pattern.test(b.getAttribute('aria-label'))));
  const editor=()=>all(document,'[role=dialog],dialog');
  if(task.action==='inspectWeek'){
    const close=named(document,/^(关闭任务详情|Close task details)$/i);
    const pane=close?.closest('[role=presentation],aside,[role=dialog]');
    if(!pane || !clean(pane.innerText).includes(expected) || editor().some(d=>d!==pane))return 'partial';
    const edit=named(pane,/^(编辑任务|Edit task)$/i);
    if(!edit||edit.closest('form'))return 'partial';
    edit.click();
    return 'reading';
  }
  if(task.action==='readWeek'){
    const dialog=one(editor());
    if(!dialog || !task.tagRequired || !task.days)return 'partial';
    const name=one(all(dialog,'input').filter(n=>/^(名称|Name|Task name)$/i.test(n.getAttribute('aria-label'))));
    const body=one(all(dialog,'textarea,[contenteditable=true]'));
    if(clean(name?.value)!==expected || clean(body?.value||body?.innerText)!==expected)return 'partial';
    const repeat=one(all(dialog,'[role=switch]'));
    const frequency=named(dialog,/^(重复计划|Repeat schedule|Frequency|Repeat frequency)$/i);
    const days=named(dialog,/^(星期几|Days? of (?:the )?week|Weekdays?)$/i);
    const end=named(dialog,/^(结束重复|End repeat|Ends?|End repeating)$/i);
    const clock=one(all(dialog,'input').filter(n=>/^(时间|Time|Start time)$/i.test(n.getAttribute('aria-label')) && n.value));
    if(!repeat||!frequency||!days||!end||!clock)return 'partial';
    if(repeat.getAttribute('aria-checked')!=='true'|| !/^(每周|Weekly)$/i.test(label(frequency)) ||
       !/^(永不|Never)$/i.test(label(end)))return 'rule';
    const names=['monday','tuesday','wednesday','thursday','friday','saturday','sunday'];
    let mask=0;
    const rest=label(days).replace(/(?:星期|周)([一二三四五六日天])|Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday/ig,(full,cn)=>{
      const i=cn?'一二三四五六日'.indexOf(cn==='天'?'日':cn):names.indexOf(full.toLowerCase());
      mask|=1<<i;return '';
    });
    if(!mask||rest.replace(/\band\b|[\s、,，和&]/ig,''))return 'partial';
    if(mask!==task.days || !matchesTime(clock,clock.value))return 'rule';
    const controls=all(dialog,'button').map(label);
    if(controls.some(s=>/^(恢复|继续执行|启用|Resume|Enable)$/i.test(s)))return 'paused';
    return controls.some(s=>/^(暂停|Pause)$/i.test(s))?'found':'partial';
  }
  if (!main || !shown(main) || main.matches('[aria-busy=true]') || all(main,'[aria-busy=true],[role=progressbar]').length) return 'loading';
  function exact(el,visible){
    // Check a whole title, never a matching substring in a modified instruction.
    const candidates=all(el,'[role=cell],td,button,h1,h2,h3,[data-testid*=title]').filter(n=>
      !n.querySelector('[role=cell],td,button,h1,h2,h3,[data-testid*=title]'));
    if(el.matches('button,[role=button]'))candidates.push(el);
    const fields=candidates.filter(n=>[n.innerText,n.title,n.getAttribute('aria-label')].some(v=>v&&v.includes(task.tag)));
    if(fields.length)return fields.every(n=>{
      const content=clean(n.innerText);
      const meta=[n.title,n.getAttribute('aria-label')].map(clean).filter(x=>x.includes(task.tag));
      return (content===expected||(!content&&meta.includes(expected))) && meta.every(x=>x===expected);
    });
    return [...el.children].some(child=>clean(child.innerText)===expected) || clean(visible)===expected;
  }
  function localizedDates(text){
    const norm=x=>x.toLowerCase().replace(/[\u00a0\u202f]/g,' ').replace(/\s+/g,' ').trim();
    const source=norm(text);
    for(const locale of ['de-DE','fr-FR','en-GB',navigator.language]){
      for(const month of ['short','long']){
        const label=norm(date.toLocaleDateString(locale,{year:'numeric',month,day:'numeric'}));
        const at=source.indexOf(label);
        if(at>=0&&!/\d/.test(source[at-1]||'')&&!/\d/.test(source[at+label.length]||''))return true;
      }
    }
    return false;
  }
  function matchesTime(el, text) {
    const times = all(el,'time[datetime]').map(t=>t.dateTime).filter(s=>/T\d\d:\d\d/.test(s));
    if(times.length) return times.length === 1 && Math.floor(Date.parse(times[0])/60000) === Math.floor(task.due/60);
    const clocks=[...text.matchAll(/(上午|下午|晚上|中午|凌晨)?\s*\b(\d{1,2})[:：](\d{2})(?::\d{2})?\s*(am|pm)?\b/ig)];
    if(clocks.length!==1) return false;
    const [,cn,hh,mm,ampm] = clocks[0];
    let h=Number(hh);
    if(cn||ampm) h=h%12 + (/下午|晚上|中午|pm/i.test(cn||ampm)?12:0);
    if (date.getHours()!==h || date.getMinutes()!==Number(mm)) return false;
    const dates=[];
    for(const m of text.matchAll(/(?<!\d)(?:(\d{4})[年./-]\s*)?(\d{1,2})[月./-]\s*(\d{1,2})(?:日|号)?(?!\d)/g)) {
      const y=m[1] || (date.getFullYear()===today.getFullYear()?today.getFullYear():0);
      dates.push([y,+m[2],+m[3]].join('-'));
    }
    if (/今天|今日|\btoday\b/i.test(text)) dates.push(key(today));
    if (/明天|明日|\btomorrow\b/i.test(text)) dates.push(key(tomorrow));
    for(const m of text.matchAll(/\b(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)[a-z]*\.?\s+(\d{1,2})\b(?:,?\s+(\d{4}))?/ig)) {
      const y=m[3] || (date.getFullYear()===today.getFullYear()?today.getFullYear():0);
      dates.push([y,1+'jan feb mar apr may jun jul aug sep oct nov dec'.split(' ').indexOf(m[1].toLowerCase()),+m[2]].join('-'));
    }
    if(!dates.length && localizedDates(text))dates.push(key(date));
    return (task.days>0 && dates.length===0) || (dates.length===1 && dates[0]===key(date));
  }
  const rows = all(main,'[data-testid*=task-row],[data-testid*=task-item],[data-testid*=task-card],tr,li,article,[role=row],[role=listitem],a[href*="/scheduled/"],[role=button],button');
  function locate(el) {
    el.scrollIntoView({block:'center'});
    el.style.outline='3px solid #3868ef';
    el.style.outlineOffset='3px';
    const details=all(el,'button[aria-label]').filter(b=>b.offsetWidth>el.offsetWidth/2 && !b.closest('form') &&
      clean(b.getAttribute('aria-label'))===(task.tagRequired?expected:prompt) && !/删除|暂停|启动|恢复|立即执行|delete|pause|run now|resume/i.test(b.getAttribute('aria-label')));
    if(details.length===1)details[0].click();
  }
  function weekdayMask(text){
    let days=0;
    if(/每天|每日|\bdaily\b|\bevery day\b/i.test(text))days=127;
    else if(/工作日|\bweekdays\b|\bevery weekday\b/i.test(text))days=31;
    else if(/每周|每星期|\bweekly\b|\bevery\b/i.test(text)){
      const group=text.match(/每(?:周|星期)\s*(?:星期|周)?([一二三四五六日天](?:(?:[、,，和及]\s*)(?:星期|周)?[一二三四五六日天])*)/);
      if(group && !/至|到|[-~–]\s*(?:周|星期)|每(?:周|星期).*每(?:周|星期)/.test(text)){
        for(const day of group[1].match(/[一二三四五六日天]/g))
          days|=1<<(day==='天'?6:'一二三四五六日'.indexOf(day));
      }else{
        for(const [i,name] of ['Monday','Tuesday','Wednesday','Thursday','Friday','Saturday','Sunday'].entries())
          if(new RegExp('\\b'+name+'s?\\b','i').test(text))days|=1<<i;
      }
    }
    return days;
  }
  function sameSlot(el,text){
    const mask=weekdayMask(text);
    // A weekly row may hide other selected days. Its next date alone cannot rule out overlap.
    const hiddenDays=!mask && /每周|每星期|\bweekly\b/i.test(text);
    if(!mask && !task.days && !hiddenDays)return matchesTime(el,text);
    const bit=d=>1<<((d.getDay()+6)%7);
    const clocks=[...text.matchAll(/(上午|下午|晚上|中午|凌晨)?\s*\b(\d{1,2})[:：](\d{2})(?::\d{2})?\s*(am|pm)?\b/ig)];
    const stamps=all(el,'time[datetime]').map(t=>new Date(t.dateTime)).filter(d=>!isNaN(d));
    const sameClock=stamps.some(d=>d.getHours()===date.getHours() && d.getMinutes()===date.getMinutes()) ||
      clocks.some(([,cn,hh,mm,ampm])=>{
        const h=cn||ampm ? Number(hh)%12+(/下午|晚上|中午|pm/i.test(cn||ampm)?12:0) : Number(hh);
        return h===date.getHours() && Number(mm)===date.getMinutes();
      });
    if(!sameClock)return false;
    if(hiddenDays)return true;
    if(mask)return !!(mask & (task.days || bit(date)));
    // A later one-shot can overlap an occurrence other than the next one.
    if(stamps.length===1)return !!(bit(stamps[0])&task.days);
    const m=text.match(/(\d{4})[年./-]\s*(\d{1,2})[月./-]\s*(\d{1,2})/);
    if(m)return !!(bit(new Date(+m[1],+m[2]-1,+m[3]))&task.days);
    if(/今天|今日|\btoday\b/i.test(text))return !!(bit(today)&task.days);
    if(/明天|明日|\btomorrow\b/i.test(text))return !!(bit(tomorrow)&task.days);
    return true;
  }
  const records=[];
  const collisions=[];
  const containers='[data-testid*=task-row],[data-testid*=task-item],[data-testid*=task-card],tr,li,article,[role=row],[role=listitem]';
  const present=all(main,containers);
  for(const el of rows) {
    if(el.matches('button,[role=button],a') && el.parentElement.closest(containers))continue;
    if(el.closest('form,[role=dialog],nav,aside,[contenteditable=true]')) continue;
    if(el.querySelector('textarea,input:not([type=checkbox]),[contenteditable=true]')) continue;
    const visible=(el.innerText||'').trim();
    const meta=[el,...all(el,'time,[aria-label],[title]')].flatMap(e=>[e.getAttribute('title'),e.getAttribute('aria-label')]).filter(Boolean);
    const attrs=[...new Set(meta.filter(x=>!visible.includes(x)&&!/SQ-[0-9a-f]{10}/i.test(x)))];
    const text=clean([visible,...attrs].join(' '));
    const names=visible+' '+meta.join(' ');
    const tagged=names.toUpperCase().includes(task.tag);
    const legacy=!task.tagRequired && !(names.match(marker)||[]).length &&
      (text===prompt || text.startsWith(prompt+' '));
    if(!tagged&&!legacy){
      if(names.includes(prompt) && !/已完成|已结束|已暂停|已停用|completed|finished|paused|disabled/i.test(text) && sameSlot(el,text))collisions.push(el);
      continue;
    }
    const valid=legacy || (exact(el,visible) && (visible.match(marker)||[]).length<=1);
    records.push({el,text,time:matchesTime(el,text),valid,legacy});
  }
  if(task.action==='destination' && collisions.length)return 'collision';
  const unique=records.filter(r=>!records.some(other=>other!==r && r.el.contains(other.el)));
  if(unique.length>1){
    // Never pick a winner. Only a read-only check can report a group as finished.
    if(task.action==='check' && task.tagRequired && !task.days && date<=Date.now() &&
       unique.every(r=>r.valid && !r.legacy && /已完成|\bcompleted\b/i.test(r.text) &&
         /一次|单次|\bonce\b|\bone.time\b/i.test(r.text) &&
         !/每天|每日|工作日|每周|每星期|每月|每年|每隔|重复执行|已暂停|已停用|执行失败|正在运行|\b(daily|weekly|monthly|weekdays|every|yearly|recurring|paused|failed|running)\b/i.test(r.text) &&
         (r.time || (!/\d{1,2}[:：]\d{2}/.test(r.text) && !all(r.el,'time[datetime]').length))))
       return 'duplicatesDone';
    return 'ambiguous';
  }
  if(unique.length===1){
    const r=unique[0];
    if(!r.valid)return 'content';
    if(collisions.length && (task.days || date>Date.now()) && task.action!=='locate')return 'collision';
    if(task.action==='locate')locate(r.el);
    if(/\b(?:failed|error)\b|执行失败|运行失败/i.test(r.text))return 'failed';
  }else{
    if(collisions.length)return 'collision';
    if((main.innerText||'').toUpperCase().includes(task.tag))return 'unreadable';
    // A search, error or unfinished form can conceal an existing task. Never treat
    // that state as permission to create, even when a "no results" label is visible.
    if(all(main,'input[type=search],input[type=text],input:not([type]),[role=searchbox]').some(n=>clean(n.value)) ||
       all(main,'[role=alert],[role=dialog],dialog').length ||
       /加载失败|无法加载|failed to load|could not load|something went wrong/i.test(main.innerText))return 'loading';
    const ready=present.some(r=>!r.closest('form,nav,aside,[role=dialog]') &&
      (all(r,'[role=cell],td').length>=2 || (r.matches('[data-testid*=task-item],[data-testid*=task-card]')&&clean(r.innerText))));
    if(ready)return task.action==='preflight'?'absent':'unknown';
    const headings=all(main,'h1,h2,[role=heading]').map(h=>clean(label(h)));
    const gallery=headings.some(h=>/^(定时任务|排程任務|scheduled tasks|tasks|geplante aufgaben|tâches planifiées)$/i.test(h)) &&
      headings.some(h=>/^(安排任务|安排任務|schedule (?:a )?tasks?|planifier une tâche|aufgabe planen)$/i.test(h));
    if(gallery){
      const add=all(main,'button,[role=button]').filter(b=>!b.closest('li,[role=listitem],[inert]') &&
        !b.disabled && b.getAttribute('aria-disabled')!=='true' &&
        /^(添加|新增|add|add task|new task|hinzufügen|ajouter)$/i.test(clean(label(b))));
      const examples=all(main,'li button,[role=listitem] button,li [role=button]');
      if(add.length===1 && examples.length>=2 &&
         !all(main,'[role=row],tr,[data-testid*=task-row],time[datetime],a[href*="/scheduled/"]').length &&
         !marker.test(main.innerText))return 'empty';
      return 'loading';
    }
    if(/暂无(?:定时)?任务|没有(?:任何)?(?:定时)?任务|no (scheduled )?tasks\b|no scheduled tasks yet|尚无定时任务|还没有(?:任何)?(?:定时)?任务|还没有安排任务|尚未安排任务|keine (geplanten )?aufgaben|aucune tâche/i.test(main.innerText)) return 'empty';
    if(task.action==='preflight')return 'loading';
    return 'unknown';
  }
  if(task.days){
    const {el,text,time}=unique[0];
    if(!task.tagRequired || !text.includes(task.tag))return 'partial';
    if(/已完成|已结束|仅一次|单次|一次性|每月|每年|\b(completed|finished|once|monthly|yearly)\b/i.test(text))return 'rule';
    const days=weekdayMask(text);
    if(!days && task.action==='openWeek' && time && !editor().length &&
       !/暂停|已停用|\bpaused\b|\bdisabled\b/i.test(text) &&
       all(el,'[role=cell],td').some(cell=>/^(每周|Weekly)$/i.test(label(cell)))){
      const opener=one(all(el,'button[aria-label]').filter(b=>!b.disabled&&!b.closest('form')&&b.getAttribute('aria-label')===expected));
      if(opener){opener.click();return 'opening';}
    }
    if(!days)return 'partial';
    if(days!==task.days)return 'rule';
    if(!time)return /\d{1,2}[:：]\d{2}/.test(text)||all(el,'time[datetime]').length?'rule':'partial';
    return /已暂停|已停用|\bpaused\b|\bdisabled\b/i.test(text)?'paused':'found';
  }
  const {el,text,time,legacy}=unique[0];
  if(/每天|每日|工作日|每周|每星期|每月|每年|每隔|重复执行|\b(daily|weekly|monthly|weekdays|every|yearly|recurring)\b/i.test(text))return 'repeat';
  const completed=/已完成|已结束|\bcompleted\b|\bfinished\b/i.test(text);
  const paused=/已暂停|已停用|\bpaused\b|\bdisabled\b/i.test(text);
  if(completed && date>Date.now())return 'past';
  const hasClock=/\d{1,2}[:：]\d{2}/.test(text)||all(el,'time[datetime]').length;
  if(!time){
    if(legacy||hasClock)return 'time';
    if(completed && /一次|仅一次|单次|一次性|\bonce\b|\bone.time\b/i.test(text))return 'completedNoTime';
    if(paused)return 'pausedNoTime';
    return 'tag';
  }
  if(paused)return 'paused';
  return completed?'done':'found';
})
