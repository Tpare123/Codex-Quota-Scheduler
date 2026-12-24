(()=>{
 if(location.origin!=='https://chatgpt.com'||!/^\/(?:codex\/)?settings\/usage\/?$/.test(location.pathname))return null;
 const main=document.querySelector('[role=dialog] main,[role=dialog] [role=main],main,[role=main]');if(!main)return null;
 const marker=[...main.querySelectorAll('h1,h2,h3,h4,h5,[role=heading],span,div')].find(e=>e.childElementCount<2&&/^(套餐限额|Plan limits|使用限额|每周限额|Weekly limit)$/i.test(e.textContent.trim()));
 if(marker&&!marker.dataset.quotaShown){marker.dataset.quotaShown='1';marker.scrollIntoView({block:'start'});}
 const lines=main.innerText.split('\n').map(s=>s.trim()).filter(Boolean);
 const fiveLabel=/(?:5|五)\s*[- ]?(?:小时|hours?)\s*(?:用量|使用量|使用|usage|rate)?\s*(?:限额|限制|上限|额度|limit|allowance|$)/i;
 const weeklyLabel=/每周|周限额|weekly/i;
 function relative(text){
   const zh=text.match(/((?:\d+\s*(?:天|小时|分钟|秒)\s*)+)后\s*重置/);
   const en=text.match(/resets?\s+in\s+((?:\d+\s*(?:days?|hours?|minutes?|mins?|hrs?|seconds?|secs?|[dhms])\s*,?\s*)+)/i);
   const raw=zh?.[1]||en?.[1];if(!raw)return null;
   let seconds=0;
   for(const [,n,u] of raw.matchAll(/(\d+)\s*(天|小时|分钟|秒|[dhms])[a-z]*/ig)){
     seconds+=+n*({天:86400,小时:3600,分钟:60,秒:1,d:86400,h:3600,m:60,s:1})[u.toLowerCase()];
   }
   return seconds>0&&seconds<8*86400?Date.now()+seconds*1000:null;
 }
 function windowFor(pattern) {
   const i=lines.findIndex(s=>pattern.test(s)&&!/review|代码审查|代码审核/i.test(s));if(i<0)return null;
   const section=[lines[i]];
   for(const l of lines.slice(i+1,i+5)){
     if(/代码审查|代码审核|code review|使用限额重置/i.test(l)||weeklyLabel.test(l)||fiveLabel.test(l))break;
     section.push(l);
   }
   const text=section.join(' ');
   const match=text.match(/(?:剩余|还剩|剩下|可用)\s*(\d+(?:\.\d+)?)\s*%|(\d+(?:\.\d+)?)\s*%\s*(?:剩余|可用|left|remaining)/i);
   if(!match)return null;
   const left=+(match[1]||match[2]);if(left<0||left>100)return null;
   const estimated=relative(text);
   if(estimated)return {left,reset:estimated,approx:true};
   const stamp=text.match(/(?:重置(?:时间|于)?|resets?(?: at)?)\s*[:：]?\s*([^%]{1,48})/i);
   let reset=0;
   if(stamp){
      const s=stamp[1],clock=s.match(/(上午|下午|晚上)?\s*(\d{1,2})[:：](\d{2})\s*(am|pm)?/i);
      if(clock){
        let h=+clock[2],m=+clock[3];
        if(clock[1]||clock[4])h=h%12+(/下午|晚上|pm/i.test(clock[1]||clock[4])?12:0);
        const d=new Date(),now=+d;
        const day=s.match(/(?:(\d{4})[-年/])?(\d{1,2})[-月/](\d{1,2})/);
        const en=s.match(/\b(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)[a-z]*\s+(\d{1,2})(?:,\s*(\d{4}))?/i);
        if(day)d.setFullYear(+day[1]||d.getFullYear(),day[2]-1,+day[3]);
        if(en)d.setFullYear(+en[3]||d.getFullYear(),'jan feb mar apr may jun jul aug sep oct nov dec'.split(' ').indexOf(en[1].toLowerCase()),+en[2]);
        d.setHours(h,m,0,0);
        if(/明天|tomorrow/i.test(s))d.setDate(d.getDate()+1);
        else if(+d<now&&!day&&!en&&i===lines.findIndex(l=>/5\s*(?:小时|hour)/i.test(l)))d.setDate(d.getDate()+1);
        else if(+d<now&&(day||en))d.setFullYear(d.getFullYear()+1);
        if(+d>now&&+d-now<8*86400000&&h<24&&m<60)reset=+d;
      }
   }
   return {left,reset};
 }
 const five=windowFor(fiveLabel),week=windowFor(weeklyLabel);
 return five||week?{five,week}:null;
})()
