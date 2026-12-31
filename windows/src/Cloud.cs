using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Markup;
using System.IO;
using System.Reflection;
using System.Globalization;
using Microsoft.Win32;
using F = System.Windows.Forms;
using P = System.Windows.Shapes.Path;
using System.Threading.Tasks;
namespace ShiQi
{
partial class MainWin : Window
{
    static string CloudInstruction(DateTime when,string tag="",int days=0)
    {
        var zone=new DateTimeOffset(when).ToString("zzz",CultureInfo.InvariantCulture);
        if(days!=0)return "请创建重复定时任务，"+CloudTask.Frequency(days)+" "+when.ToString("HH:mm",CultureInfo.InvariantCulture)+
            "（本机时区 "+TimeZoneInfo.Local.DisplayName+"）执行，永不结束。请选择 GPT-6 Luna、轻度推理。任务内容为“只回复数字 1。不要调用工具。"+(tag==""?"":" ["+tag+"]")+"”";
        return "请创建一次性定时任务，在 " + when.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture) +
            "（UTC"+zone+"）执行，不重复。请选择 GPT-6 Luna、轻度推理。任务内容为“只回复数字 1。不要调用工具。"+(tag==""?"":" ["+tag+"]")+"”";
    }
    Action syncEditor;
    void Cloud()
    {
        var owner=p;
        var editing=draft;
        bool registered=editing!=null && (editing.Confirmed||editing.SubmissionPending);
        var queued=editing!=null&&editing.Then!=null&&!editing.Then.Delete?editing.Then:null;
        bool history=registered && editing.Result!="";
        var name=Edit(queued!=null?queued.Title:editing==null?"":editing.Title);
        var prepared=editing??new CloudTask{Tagged=true};
        name.MaxLength=48;
        var view=e.PlannerView(owner);
        bool attempted=false,busySync=false,editedTime=false,setting=false;
        var syncInfo=Txt(view==null?"等待同步":"上次同步 "+U.Stamp(view.At)+(e.Online(owner)?"":" · 本机执行需登录该账号"),12,Blue,true);
        Func<Snapshot> planning=()=>attempted?Planning.View(owner,e.PlannerView(owner),U.Now):e.PlannerView(owner);
        Func<int,bool> inferred=k=>{
            var source=e.PlannerView(owner);
            var next=planning();
            return attempted&&next!=null&&next.Target(k)>0&&(source==null||source.Target(k)!=next.Target(k));
        };
        var kind=Pick(new[]{"自定义时间","下一次五小时额度重置","下一次周额度重置"},0);
        var shift=DelayField(owner,kind,true);
        var fields=new MomentFields(this,queued!=null?U.Local(queued.Due):editing==null || editing.Next()<=U.Now ? SuggestedTime(view,owner) : U.Local(editing.Next()));
        var note=Txt("",12,Muted);
        var estimate=Txt("",13,Blue,true);
        var resetEstimate=Txt("",13,ResetGray);
        Action<long> showRange=due=>{
            estimate.Text=due>U.Now?"预计激活范围  "+U.ActivationRange(due)+"   ·   官网排期前后约 5 分钟":"";
            resetEstimate.Text=estimate.Text==""?"":U.ResetPreview(due,e.PlannerView(owner),U.Now);
            resetEstimate.Visibility=estimate.Visibility=estimate.Text==""?Visibility.Collapsed:Visibility.Visible;
        };
        var error=Txt("",12,Red);
        var suggested=Btn("填入建议时间",()=>fields.Set(SuggestedTime(planning(),owner)),Soft,Blue);
        var custom=Field("快捷设置",suggested);
        var delay=Field("重置后延迟（分钟）",shift);
        var right=new Grid();
        right.Children.Add(delay);
        right.Children.Add(custom);
        var calculated=Txt("",15,Ink,true);
        var calculatedBox=Box(calculated,Pale,13,8,false);
        var timeArea=new Grid();
        timeArea.Children.Add(fields);
        timeArea.Children.Add(calculatedBox);
        int selected=queued!=null?queued.Days:prepared.RepeatDays;
        int mode=selected==0?0:selected==127?1:selected==31?2:3;
        int week=mode==3?selected:0;
        var heading=Txt("",16,Ink,true);
        var triggers=Split(Pad(Field("触发条件",kind),0,10,12,4),Pad(right,0,0));
        var frequencies=new UniformGrid{Rows=1};
        var weekdays=new UniformGrid{Rows=1};
        var weekly=Field("选择星期  ·  可多选",weekdays);
        var nextText=Txt("",14,Blue,true);
        nextText.VerticalAlignment=VerticalAlignment.Center;
        var nextBox=Pad(Box(nextText,Soft,12,9,false),0,0,6);
        fields.Children.Add(nextBox);
        Action<Button,bool> highlight=(b,on)=>{
            b.Background=B(on?Blue:"White");b.BorderBrush=B(on?Blue:Line);
            b.Foreground=B(on?"White":Ink);
            System.Windows.Automation.AutomationProperties.SetName(b,b.Content+(on?"，已选":"，未选"));
        };
        Func<int> days=()=>mode==0?0:mode==1?127:mode==2?31:week;
        Action refresh=null;
        var labels=new[]{"不重复","每天","工作日","每周"};
        for(int i=0;i<4;i++)
        {
            int index=i;
            var b=Btn(labels[i],()=>{mode=index;error.Text="";refresh();});
            frequencies.Children.Add(Pad(b,i==0?0:3,0,i==3?0:3));
        }
        for(int i=0;i<7;i++)
        {
            int bit=1<<i;
            var b=Btn("周"+"一二三四五六日"[i],()=>{
                if(week==bit){error.Text="每周至少保留一天。";return;}
                week^=bit;error.Text="";refresh();
            });
            b.Padding=T(4,8,4,8);
            weekdays.Children.Add(Pad(b,i==0?0:3,0,i==6?0:3));
        }
        long resetDue=0;
        refresh=()=>{
            showRange(0);
            bool recurring=mode!=0;
            heading.Text=recurring?"重复轻量激活":"单次轻量激活";
            for(int i=0;i<4;i++)highlight((Button)frequencies.Children[i],i==mode);
            for(int i=0;i<7;i++)highlight((Button)weekdays.Children[i],(week&(1<<i))!=0);
            weekly.Visibility=mode==3?Visibility.Visible:Visibility.Collapsed;
            fields.DateButton.Visibility=triggers.Visibility=recurring?Visibility.Collapsed:Visibility.Visible;
            nextBox.Visibility=recurring?Visibility.Visible:Visibility.Collapsed;
            if(recurring)
            {
                fields.Visibility=Visibility.Visible;
                calculatedBox.Visibility=Visibility.Collapsed;
                if(days()==0)
                {
                    nextText.Text="请选择星期";
                    note.Text="选中一个或多个星期，按相同时间重复。";
                    return;
                }
                long upcoming=CloudTask.NextTime(days(),fields.Value,U.Now);
                showRange(upcoming);
                nextText.Text=upcoming==0?"暂无可用时间":"下次  "+U.Local(upcoming).ToString("M月d日 ddd  HH:mm",Chinese);
                note.Text=CloudTask.Frequency(days())+" "+fields.Value.ToString("HH:mm")+
                    (registered?"   ·   将自动核对官网重复规则。":"   ·   持续重复，直到在 ChatGPT 中暂停或删除。");
                return;
            }
            bool manual=kind.SelectedIndex==0;
            delay.Visibility=calculatedBox.Visibility=manual?Visibility.Collapsed:Visibility.Visible;
            fields.Visibility=custom.Visibility=manual?Visibility.Visible:Visibility.Collapsed;
            var snap=planning();
            var suggestion=Snapshot.Suggest(snap,owner:owner);
            if(manual)
            {
                if(fields.Value>DateTime.Now&&!TimeZoneInfo.Local.IsInvalidTime(fields.Value)&&!TimeZoneInfo.Local.IsAmbiguousTime(fields.Value))
                    showRange(U.Unix(fields.Value));
                suggested.Content=suggestion.Due>0?(inferred(suggestion.Kind)?"推算 · ":"")+(suggestion.Kind==3?"周重置":"5 小时重置")+"后 "+suggestion.Delay+" 分钟  ·  "+
                    U.Local(MinuteCeiling(suggestion.Due)).ToString("MM/dd HH:mm"):"从现在起 5 分钟后";
                note.Text=registered?"原时间  "+U.Stamp(editing.Due)+"   ·   自动同步后会重新核对官网时间。":editing!=null?(editing.Due<=U.Now?"原草稿已过期，已预填新的建议时间。请核对后再创建。":"仅修改当前草稿，保存后保留在此账号下。"):"点击日期或时间选择，支持鼠标滚轮和键盘。";
                return;
            }
            int mins;
            if(!int.TryParse(shift.Text,out mins) || mins<0 || mins>1440)
            {
                resetDue=0;
                calculated.Text="请填写 0 到 1440 之间的整数";
                note.Text="";
                return;
            }
            int k=kind.SelectedIndex+1;
            resetDue=snap==null?0:snap.Proposed(k,mins);
            showRange(resetDue);
            calculated.Text=resetDue==0?"暂无有效重置时间":U.Local(MinuteCeiling(resetDue)).ToString("yyyy年M月d日  ddd    HH:mm",Chinese);
            note.Text=resetDue==0?(busySync?"正在同步额度…":"暂无可靠时间，请同步额度或选择自定义时间。"):(inferred(k)?"按本账号激活记录推算重置  ":"重置时间  ")+U.Stamp(snap.Target(k))+"    ·    云端按分钟向上取整";
        };
        kind.SelectionChanged+=(s,args)=>{error.Text="";refresh();if(kind.SelectedIndex>0&&!attempted&&(planning()==null||planning().Target(kind.SelectedIndex+1)<=U.Now)&&syncEditor!=null)syncEditor();};
        shift.TextChanged+=(s,args)=>{error.Text="";refresh();};
        fields.Changed+=()=>{if(!setting)editedTime=true;error.Text="";refresh();};
        Button sync=null;
        Action request=async()=>{
            if(busySync||preview||refreshForm!=refresh)return;
            busySync=true;sync.IsEnabled=false;syncInfo.Text="正在同步此账号额度…";
            string message=await SyncQuota(owner);
            if(refreshForm!=refresh||owner!=p)return;
            attempted=true;busySync=false;sync.IsEnabled=true;
            var s=planning();
            syncInfo.Text=message+(inferred(2)||inferred(3)?" · "+(inferred(2)?"5h ":"")+(inferred(3)?"周 ":"")+"重置按本账号激活记录推算，仅供参考":"");
            if(editing==null&&!editedTime&&mode==0&&kind.SelectedIndex==0&&Snapshot.Suggest(s,owner:owner).Due>U.Now)
            {
                setting=true;fields.Set(SuggestedTime(s,owner));setting=false;
            }
            refresh();
        };
        sync=Btn("同步额度",request,Soft,Blue);
        syncEditor=request;
        if(!preview&&!history&&Planning.Stale(view,U.Now))sync.Loaded+=(sender,args)=>{if(!attempted)request();};
        refreshForm=refresh;
        refresh();
        Func<long> read=()=>{
            error.Text="";
            if(owner!=p || owner.Owner=="" || !cfg.Accounts.Contains(owner) || editing!=draft)
            {error.Text="账号已变化，请重新选择。";return 0;}
            if(mode!=0)
            {
                if(days()==0){error.Text="请至少选择一个星期。";return 0;}
                long due=CloudTask.NextTime(days(),fields.Value,U.Now);
                if(due<=U.Now || TimeZoneInfo.Local.IsAmbiguousTime(U.Local(due)))
                {error.Text="所选时刻无效或存在时区歧义，请调整时间。";return 0;}
                return due;
            }
            if(busySync&&(kind.SelectedIndex!=0||(!editedTime&&editing==null))){error.Text="请等待同步完成。";return 0;}
            if(kind.SelectedIndex!=0 && resetDue==0)
            {error.Text="请选择有效的重置时间或自定义时间。";return 0;}
            var when=kind.SelectedIndex==0?fields.Value:U.Local(MinuteCeiling(resetDue));
            if(when<=DateTime.Now || TimeZoneInfo.Local.IsInvalidTime(when) || TimeZoneInfo.Local.IsAmbiguousTime(when))
            {error.Text="请选择有效的未来时间。";return 0;}
            return U.Unix(when);
        };
        Action<bool> save=open=>{
            long stamp=read();
            if(stamp==0) return;
            var overlap=CloudGuard.Existing(cfg,owner,stamp,days(),editing);
            if(overlap!=null)
            {
                if(editing!=null || !CloudGuard.Covers(overlap,stamp,days()))
                {error.Text="此账号已有重叠的计划「"+overlap.Title+"」。请修改原计划或选择其他时段，官网不会重复创建。";return;}
                var account=cfg.Accounts.First(x=>x.Cloud.Contains(overlap));
                Go(1);
                if(open && overlap.CanSubmit() && account==owner && overlap.RepeatDays==days())
                {
                    Toast("同一时段已有草稿，沿用原编号创建。");
                    OpenCloud(owner,overlap);
                }
                else
                {
                    Toast("同一时段已有计划「"+overlap.Title+"」，已保留原任务，未重复创建。");
                    if(open && !overlap.CanSubmit())VerifyCloud(account,overlap);
                }
                return;
            }
            string title=mode!=0?"轻量激活":(kind.SelectedIndex==0?"自定义时间":
                Plan.Kinds[kind.SelectedIndex+1]+" +"+shift.Text.Trim()+" 分钟")+" · 轻量激活";
            if(!String.IsNullOrWhiteSpace(name.Text))title=name.Text.Trim();
            if(editing!=null&&editing.PriorDue==0&&(editing.SubmissionPending||editing.Then!=null||
                editing.Confirmed&&(creatingNow.ContainsKey(editing)||checking.Contains(editing)))){
                if(editing.Archived||editing.Result!=""){error.Text="原任务已结束，请返回列表。";return;}
                if(mode==0&&kind.SelectedIndex>0)owner.RememberDelay(kind.SelectedIndex+1,int.Parse(shift.Text));
                AfterSubmission(owner,editing,false,stamp,days(),title,!open);
                Go(1);Toast("已保存修改，核验原任务后自动处理");return;
            }
            try {
                registered=editing!=null&&editing.Confirmed;
                if(registered) owner.Reschedule(editing,stamp,title,days());
                else {owner.SaveDraft(editing,stamp,title,days());if(editing==null)owner.Cloud.Last().Id=prepared.Id;}
            }
            catch(Rule ex) {error.Text=ex.Message;return;}
            int minutes;
            if(mode==0 && kind.SelectedIndex>0 && int.TryParse(shift.Text,out minutes))
                owner.RememberDelay(kind.SelectedIndex+1,minutes);
            e.Save();
            Go(1);
            if(registered){
                if(open && editing.PriorDue>0) ChangeCloud(owner,editing,false);
                else if(open) Toast("已保存，官网排期未改变。");
                else Toast("已保存本机修改，官网时间尚未同步。");
            }
            else if(open) OpenCloud(owner,editing??owner.Cloud.Last());
            else Toast("仅保存了草稿，尚未提交到 ChatGPT。");
        };
        var alternative=editing==null?Btn("改用本机计划",()=>{
            var r=new Plan();
            if(mode!=0){if(read()==0)return;r.Kind=1;r.Days=days();r.Times=fields.Value.ToString("HH:mm",CultureInfo.InvariantCulture);}
            else if(kind.SelectedIndex==0)
            {
                r.Due=read(); if(r.Due==0) return;
            }
            else
            {
                int mins;
                if(!int.TryParse(shift.Text,out mins) || mins<0 || mins>1440)
                {error.Text="请核对延迟分钟数。";return;}
                r.Kind=kind.SelectedIndex+1;
                r.Delay=mins;
                r.Sync(e.View(owner),U.Now);
            }
            EditPlan(r,null,owner);
        }):Btn("取消修改",()=>Go(1));
        if(history)
        {
            Add(Box(V(Txt("已登记执行结果",16,Ink,true),Pad(Txt(U.Stamp(editing.Due)+" · 仅可修改本机名称，不改变执行记录。",13,Muted),0,8),
                Field("任务名称",name),Pad(H(Primary("保存名称",()=>{
                    if(owner!=p||!owner.Cloud.Contains(editing)||String.IsNullOrWhiteSpace(name.Text))return;
                    editing.Title=name.Text.Trim();e.Save();Go(1);
                }),Pad(alternative,8)),0,14))));
            return;
        }
        Add(Box(Row(V(Txt("ChatGPT 云端",16,Blue,true),
            Pad(Txt("云端任务创建成功后，电脑关机或断网也能执行。",13,Ink),0,5)),alternative),Soft,16,12,false));
        var copy=Btn("复制创建指令",()=>{
            long stamp=read(); if(stamp==0)return;
            if(CloudGuard.Existing(cfg,owner,stamp,days(),editing)!=null)
            {error.Text="此账号该时段已有计划，请使用原任务。";return;}
            Clipboard.SetText(CloudInstruction(U.Local(stamp),prepared.Tagged?prepared.Tag():"",days()));
            Toast("已复制时间和任务内容，请在对应账号的 ChatGPT 中粘贴并确认。");
        });
        Add(Box(V(
            Row(heading,H(Pad(Txt("GPT-6 Luna  ·  轻度",12,Blue,true),0,8,10),sync)),syncInfo,
            Field("任务名称（可选，仅在本机显示）",name),
            Field("重复",frequencies),weekly,triggers,
            Field("计划时间  ·  本机时区",timeArea),
            estimate,resetEstimate,Pad(note,0,4),error,
            Pad(registered?H(Primary(editing.SubmissionPending?"保存并等待核验":"保存并自动检验",()=>save(true)),Pad(Btn("仅保存本机修改",()=>save(false)),8)):
                H(Primary("创建并自动检验",()=>save(true)),Pad(Btn(editing==null?"保存草稿":"保存修改",()=>save(false)),8),Pad(copy,8)),0,16))));
        if(registered)
        {
            Add(Box(Txt("只修改匹配的原任务。若账号或原排期不符，将停止操作。仅保存本机修改不会同步到官网。",13,Muted)));
            return;
        }
        Add(Box(V(Txt("首次使用需分别登录 ChatGPT",15,Ink,true),
            Pad(Txt("点击「创建并自动检验」会按所选重复规则提交。账号、时间或模型无法匹配时会暂停。仅保存草稿不会执行。",13,Muted),0,8),
            Pad(Txt("同一账号可添加多条不同时间的任务。任务说明附带短编号，便于自动核对。",12,Muted),0,6)), "White",16));
    }
#if CHECK_UI
    static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        foreach (object o in LogicalTreeHelper.GetChildren(parent))
        {
            DependencyObject child = o as DependencyObject;
            if (child==null) continue;
            if (child is T) yield return (T)child;
            foreach (var k in Descendants<T>(child)) yield return k;
        }
    }
    static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void CheckRecurrence(Profile owner)
    {
        var monday=new DateTime(2027,1,4,10,0,0);
        foreach(int mask in Enumerable.Range(1,127))
        {
            for(int offset=0;offset<7;offset++)
            {
                DateTime at=monday.AddDays(offset);
                long stamp=U.Unix(at);
                foreach(var after in new[]{stamp-1,stamp,stamp+1})
                {
                    int expected=after<stamp?0:1;
                    while((mask&(1<<((offset+expected)%7)))==0)expected++;
                    if(CloudTask.NextTime(mask,at,after)!=U.Unix(at.AddDays(expected)))
                        throw new Exception("weekday rollover "+mask);
                }
            }
        }
        Action<string> click=label=>Click(Descendants<Button>(body).Single(b=>(b.Content as string)==label));
        Func<MomentFields> current=()=>Descendants<MomentFields>(body).Single();
        int original=owner.Cloud.Count;
        OpenEditor(owner,null);
        click("每天");
        current().Set(DateTime.Today.AddHours(5));
        if(current().DateButton.Visibility!=Visibility.Collapsed || !current().TimeButton.IsEnabled)
            throw new Exception("daily time picker");
        click("保存草稿");
        if(owner.Cloud.Count!=original+1 || owner.Cloud.Last().RepeatDays!=127)throw new Exception("daily save");
        var task=owner.Cloud.Last();
        OpenEditor(owner,task);
        click("工作日");
        click("保存修改");
        if(task.RepeatDays!=31)throw new Exception("weekdays");
        OpenEditor(owner,task);
        click("每周");
        click("保存修改");
        if(page!=3 || task.RepeatDays!=31)throw new Exception("empty weekly selection");
        click("周一");
        click("周一"); // cannot deselect the last day
        click("周三");
        current().Set(DateTime.Today.AddHours(10));
        click("保存修改");
        var stored=Config.Load().Accounts.Single(x=>x.Id==owner.Id).Cloud.Single(t=>t.Id==task.Id);
        if(stored.RepeatDays!=5 || U.Local(stored.Due).Hour!=10 || stored.Next()<=U.Now ||
           !CloudInstruction(U.Local(stored.Due),stored.Tag(),stored.RepeatDays).Contains("每周一、三 10:00"))
            throw new Exception("weekly draft roundtrip");
        OpenEditor(owner,task);
        if(current().DateButton.Visibility!=Visibility.Collapsed || current().Value.Hour!=10)throw new Exception("reopen weekly");
        click("周三");
        click("保存修改");
        if(task.RepeatDays!=1 || U.Local(task.Next()).DayOfWeek!=DayOfWeek.Monday)throw new Exception("weekly Monday");
        try {owner.SaveDraft(null,task.Next()+7*86400,"overlap",127);throw new Exception("duplicate");}catch(Rule){}
        if(CloudTask.Overlaps(task.Next(),1,task.Next()+86400,2))throw new Exception("separate weekdays");
        task.Due=U.Unix(U.Local(task.Next()).AddDays(-14));
        task.RecordCheck("partial");
        if(task.Confirmed || task.Status().Contains("过期") || task.Next()<=U.Now)throw new Exception("expired draft");
        task.RecordCheck("found");
        task.MarkSubmitted(owner);
        owner.FinishCloud(task,false);
        if(!task.Confirmed || task.OwnedBy(owner) || task.SubmittedDue!=0 || task.Result!="")throw new Exception("repeat protection");
        owner.Cloud.Remove(task);
        e.Save();
    }
    void CheckDraft(Profile other)
    {
        Go(3);
        var trigger=Descendants<ComboBox>(body).Single();
        var fields=Descendants<MomentFields>(body).Single();
        if (trigger.SelectedIndex!=0 || fields.Value!=U.Local(MinuteCeiling(other.Cached.Week.Reset+300)))
            throw new Exception("weekly custom default");
        Click(fields.DateButton);
        Click(fields.TimeButton);
        trigger.SelectedIndex=1;
        Descendants<TextBox>(body).Single(t=>t.Text=="5").Text="7";
        long due=MinuteCeiling(other.Cached.Five.Reset+420);
        Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="保存草稿"));
        var saved=Config.Load().Accounts.Single(a=>a.Id==other.Id);
        if(page!=1 || saved.Cloud.Count!=2 || saved.Cloud.Last().Due!=due || saved.Cloud.Last().Confirmed ||
            saved.Plans.Count!=0 || cfg.Accounts[0].Cloud.Count!=1)
            throw new Exception("archived profile draft ownership");
        var savedTag=other.Cloud.Last().Tag();
        Go(3);
        trigger=Descendants<ComboBox>(body).Single();
        trigger.SelectedIndex=1;
        var minutes=Descendants<TextBox>(body).Single(t=>t.Text!="");
        if(minutes.Text!="7")throw new Exception("saved five-hour delay not restored");
        trigger.SelectedIndex=2;
        if(minutes.Text!="5")throw new Exception("five-hour delay leaked into weekly");
        minutes.Text="0";
        trigger.SelectedIndex=1;
        if(minutes.Text!="7")throw new Exception("lost five-hour delay on switch");
        trigger.SelectedIndex=2;
        if(minutes.Text!="0")throw new Exception("lost pending weekly delay");
        Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="保存草稿"));
        if(page!=1 || other.Cloud.Last().Due!=MinuteCeiling(other.Cached.Week.Reset))
            throw new Exception("weekly immediate reset");
        other.Cloud.RemoveAt(other.Cloud.Count-1);
        e.Save();
        Go(3);
        if(Descendants<MomentFields>(body).Single().Value!=U.Local(MinuteCeiling(other.Cached.Week.Reset)))
            throw new Exception("weekly quick suggestion");
        trigger=Descendants<ComboBox>(body).Single();
        trigger.SelectedIndex=2;
        minutes=Descendants<TextBox>(body).Single(t=>t.Text!="");
        if(minutes.Text!="0")throw new Exception("zero was replaced");
        minutes.Text="1441";
        Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="保存草稿"));
        if(page!=3 || other.Cloud.Count!=2)throw new Exception("invalid delay saved");
        minutes.Text="27"; // leave without saving
        Go(3);
        fields=Descendants<MomentFields>(body).Single();
        fields.Set(U.Local(due));
        refreshForm();
        Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="保存草稿"));
        if(page!=1 || other.Cloud.Count!=2 || other.Cloud.Last().Tag()!=savedTag)
            throw new Exception("same-minute second draft must reuse original tag");
        var localOwner=cfg.Accounts[0];
        var local=localOwner.Plans.Single();
        if(!StoredPlan(Config.Load(),localOwner,local).StartsWith("已验证") || StoredPlan(Config.Load(),other,local).StartsWith("已验证"))
            throw new Exception("local verification ownership");
        var untouched=other.Cloud.First();
        if(Descendants<Button>(body).Count(b=>(b.Content as string)=="＋  新建任务")!=2 ||
            Descendants<Button>(body).Count(b=>(b.Content as string)=="自动检验")!=4)
            throw new Exception("task actions missing");
        var savedCard=Descendants<StackPanel>(body).Single(panel=>
            panel.Children.OfType<DockPanel>().Any(d=>Descendants<TextBlock>(d).Any(t=>t.Text==other.Cloud.Last().Tag())) &&
            Descendants<Button>(panel).Count(b=>(b.Content as string)=="编辑")==1);
        Click(Descendants<Button>(savedCard).Single(b=>(b.Content as string)=="编辑"));
        fields=Descendants<MomentFields>(body).Single();
        if(page!=3 || fields.Value!=U.Local(due) || draft!=other.Cloud.Last())
            throw new Exception("draft reopen");
        fields.Set(U.Local(due+600));
        refreshForm();
        Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="保存修改"));
        if(Config.Load().Accounts.Single(a=>a.Id==other.Id).Cloud.Last().Due!=due+600 || other.Cloud.First()!=untouched || other.Cloud.Count!=2)
            throw new Exception("draft update must be in-place");
        Click(Descendants<Button>(body).Last(b=>(b.Content as string)=="＋  新建任务"));
        if(page!=3 || draft!=null || p==other)throw new Exception("new task wrong owner");
        if(Descendants<ComboBox>(body).Single().SelectedIndex!=0 ||
           Descendants<MomentFields>(body).Single().Value!=U.Local(MinuteCeiling(e.View(p).Five.Reset+300)))
            throw new Exception("five hour suggestion controls");
        var mainTask=p.Cloud.Single();
        long previous=mainTask.Due;
        OpenEditor(p,mainTask);
        Descendants<MomentFields>(body).Single().Set(U.Local(due+1800));
        Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="仅保存本机修改"));
        if(page!=1 || mainTask.PriorDue!=previous || mainTask.Due!=due+1800 || !mainTask.Confirmed || p.Cloud.Count!=1)
            throw new Exception("registered task editing");
        if(!CloudInstruction(U.Local(due)).Contains(U.Local(due).ToString("yyyy-MM-dd HH:mm")))
            throw new Exception("missing time in clipboard instruction");
    }
    void CheckQueue()
    {
        Go(2);
        var account=p;
        var first=p.Queue.First();
        var second=p.Queue[1];
        var last=p.Queue.Last();
        body.Measure(new Size(580,900));body.Arrange(new Rect(0,0,580,900));body.UpdateLayout();
        var cards=body.Children.OfType<Border>().Where(x=>FindGrips(x).Any()).ToList();
        if(cards.Count!=3 || DropPosition(cards,0,900)!=2 || DropPosition(cards,2,0)!=0)
            throw new Exception("queue drag slots");
        var grip=FindGrips(cards[0]).Single();
        previewDragY=LayoutInformation.GetLayoutSlot(cards.First()).Top+20;
        grip.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});
        previewDragY=LayoutInformation.GetLayoutSlot(cards.Last()).Top+cards.Last().ActualHeight-2;
        grip.RaiseEvent(new DragDeltaEventArgs(0,180){RoutedEvent=Thumb.DragDeltaEvent});
        if(cards[1].RenderTransform.Value.OffsetY>=0 || cards[2].RenderTransform.Value.OffsetY>=0)
            throw new Exception("queue drag preview");
        grip.RaiseEvent(new DragCompletedEventArgs(0,180,true){RoutedEvent=Thumb.DragCompletedEvent});
        if(p.Queue[0]!=first)throw new Exception("drag cancel");
        grip.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});
        grip.RaiseEvent(new DragDeltaEventArgs(0,180){RoutedEvent=Thumb.DragDeltaEvent});
        grip.RaiseEvent(new DragCompletedEventArgs(0,180,false){RoutedEvent=Thumb.DragCompletedEvent});
        if(p.Queue.Last()!=first || Config.Load().Accounts.First().Queue.Last().Thread!="a")
            throw new Exception("drag and persist");
        previewDragY=null;
        MoveQueue(p,first,0);e.Save();
        grip=FindGrips(body).First();
        var key=new KeyEventArgs(Keyboard.PrimaryDevice,System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle),0,Key.Down)
            {RoutedEvent=Keyboard.PreviewKeyDownEvent};
        grip.RaiseEvent(key);
        if(p.Queue[0]!=second || p.Queue[1]!=first)throw new Exception("keyboard reorder");
        Click(Descendants<Button>(body).First(b=>(b.Content as string)=="忽略"));
        if(!second.Ignored || QueuePlan(p,e.View(p)).Batch.Count!=1 || Config.Load().Accounts.First().Queue[0].Thread!="b")
            throw new Exception("ignore and reorder persistence");
        Click(Descendants<Button>(body).First(b=>(b.Content as string)=="恢复"));
        if(second.Ignored || !last.Ignored)throw new Exception("restore only selected row");
        Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="按顺序安排续跑"));
        var plan=QueuePlan(p,e.View(p));
        if(!Engine.Pick(account,plan).SequenceEqual(new[]{second,first}))throw new Exception("batch order");
        first.Checked=true;
        if(!Engine.Pick(account,QueuePlan(p,e.View(p))).SequenceEqual(new[]{first}) ||
            !Engine.Pick(account,QueuePlan(p,e.View(p),false)).SequenceEqual(new[]{second,first}))
            throw new Exception("batch selection scope");
    }
    void CaptureDialog(Window dialog,string key)
    {
        var root = (FrameworkElement)dialog.Content;
        int w = (int)dialog.Width;
        root.Measure(new Size(w,dialog.MaxHeight));
        int h = (int)Math.Ceiling(Math.Min(root.DesiredSize.Height,dialog.MaxHeight));
        root.Arrange(new Rect(0,0,w,h));
        root.UpdateLayout();
        var bitmap = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var white = new DrawingVisual();
        using(var drawing = white.RenderOpen()) drawing.DrawRectangle(Brushes.White,null,new Rect(0,0,w,h));
        bitmap.Render(white);
        bitmap.Render(root);
        var png = new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file = File.Create(Path.Combine(Path.GetDirectoryName(Desk.Exe),@"..\work\preview",key+".png"))) png.Save(file);
    }
    async Task Preview(string[] args)
    {
        try
        {
            var dir = Path.Combine(Path.GetDirectoryName(Desk.Exe), @"..\work\preview");
            Directory.CreateDirectory(dir);
            CaptureDialog(ProjectDialog(),"github");
            var testWindow = new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
            if (TaskbarIdentity.ProcessId()!=TaskbarIdentity.Id ||
                TaskbarIdentity.ReadWindow(testWindow)!=TaskbarIdentity.Id)
                throw new Exception("taskbar ID mismatch");
            File.WriteAllText(Path.Combine(dir,"taskbar.txt"),"PASS process + WPF HWND: "+TaskbarIdentity.Id);
            if(args.Contains("--check-quota"))
            {
                string temp=U.Root;
                try
                {
                    U.Root=args.SkipWhile(x=>x!="--check-quota").Skip(1).First();
                    Directory.CreateDirectory(temp);
                    var saved=Config.Load();
                    foreach(var profile in saved.Accounts)
                    {
                        UsageResult data=null;
                        int match=await RecheckWebOwner(profile,async web=>{data=await ReadUsage(web);});
                        bool confirmed=match==1&&data!=null&&await RecheckWebOwner(profile)==1;
                        File.AppendAllText(Path.Combine(temp,"usage-check.txt"),
                            "owner="+match+" checked="+confirmed+" five="+(confirmed&&data.five!=null&&data.five.Read(18000)!=null&&data.five.reset>0)+
                            " week="+(confirmed&&data.week!=null&&data.week.Read(604800)!=null&&data.week.reset>0)+Environment.NewLine);
                    }
                }
                finally{U.Root=temp;}
                Application.Current.Shutdown();return;
            }
            if(args.Contains("--check-schedule"))
            {
                string temp=U.Root;
                try
                {
                    U.Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShiQi");
                    var saved=Config.Load();
                    var tag=args.SkipWhile(x=>x!="--check-schedule").Skip(1).FirstOrDefault();
                    var current=saved.Accounts.SelectMany(a=>a.Cloud.Where(c=>tag==null?c.Confirmed && c.Due>U.Now:c.Tag()==tag).Select(c=>new{a,c})).First();
                    string code=args.Contains("--preflight-only") ?
                        await BackgroundCheck(current.a,new CloudTask{Tagged=true,Due=MinuteCeiling(U.Now+46800)},true) :
                        await BackgroundCheck(current.a,current.c);
                    if(args.Contains("--check-isolation"))
                    {
                        var peer=saved.Accounts.First(x=>x.Owner!=current.a.Owner && x.Cached!=null &&
                            !String.IsNullOrEmpty(x.Cached.LoginHash) && x.Cached.LoginHash!=current.a.Cached.LoginHash);
                        if(WebHome(peer)==WebHome(current.a))throw new Exception("shared profile folder");
                        // Keep the browser fixed. Only vary which saved identity is expected, in memory.
                        var negative=new Profile{Owner=current.a.Owner,Id=current.a.Id,Cached=peer.Cached};
                        int wrong=await RecheckWebOwner(negative);
                        int right=await RecheckWebOwner(current.a);
                        int peerResult=await RecheckWebOwner(peer);
                        code+=" isolated=true expected="+right+" wrong="+wrong+" other="+peerResult;
                    }
                    File.WriteAllText(Path.Combine(dir,"schedule-check.txt"),code);
                }
                finally{U.Root=temp;}
                Application.Current.Shutdown();return;
            }
            if(args.Contains("--web-test")) { await TestWeb(dir); Application.Current.Shutdown();return; }
            if (args.Contains("--read-only"))
            {
                await e.Refresh(p.Home, true, false);
                if (!e.Online(p) || e.View(p) == null || e.View(p).Five == null)
                    throw new Exception("account read failed");
                var old = p.Id;
                e.Data.Save();
                if (Config.Load().Selected != old)
                    throw new Exception("account binding");
                foreach (int k in new[] { 0, 1, 2, 3, 4, 5 })
                {
                    Go(k);
                    Paint();
                }
                File.WriteAllText(Path.Combine(dir, "live.txt"),
                                  "OK real CLI engine, store, six WPF pages, no model turns, desktop="+CodexDesktop.Running());
                Application.Current.Shutdown();
                return;
            }
            var q = new Snapshot { Owner = "123456789012345678901234",
                                   Mask = "a•••e@example.com", Email = "alice@example.com",
                                   Plan = "plus",
                                   Allowed = true,
                                   At = U.Now,
                                   Five = new WindowData { Used = 23, Reset = U.Now + 12345 },
                                   Week = new WindowData { Used = 92, Reset = U.Now + 230000 } };
            p.Home=@"D:\Demo\Primary";
            p.Owner = q.Owner;
            p.Remember(q);
            e.Current[p.Home] = p.Id;
            e.Views[p.Id] = q;
            p.Queue.Add(new Pending { Thread="a",Turn="1",Title = "整理项目图表和标注", Model = "gpt-6-luna", Cwd = @"D:\Demo",
                                      Code = "额度耗尽", Updated = U.Now - 300 });
            p.Queue.Add(new Pending{Thread="b",Turn="2",Title="检查导出报告的排版",Cwd=@"D:\Demo\Reports",Model="gpt-6-luna",Code="额度耗尽",Updated=U.Now-650});
            p.Queue.Add(new Pending{Thread="c",Turn="3",Title="生成每周项目汇总",Cwd=@"D:\Demo\Weekly",Model="gpt-6-luna",Code="额度耗尽",Updated=U.Now-2500,Ignored=true});
            var morning=new Plan { Title="工作日晨间激活",Kind=1,Times="06:00",Days=31 };
            morning.Due=morning.Daily(U.Now);
            p.Plans.Add(morning);
            var sample=p.BeginRun("工作日晨间激活","轻量激活",U.Luna,U.Now-90,false);
            sample.Started=U.Now-88;
            sample.End("轻量请求完成 · 检测到新的五小时窗口",false,45,1);
            sample.Ended=sample.Started+3;
            Details(p,sample);
            e.Data.Accounts.Add(new Profile{Home=p.Home,Name="备用账号",Owner="ABCDEF123456789012345678"});
            p.Cloud.Add(new CloudTask{Title="五小时重置 +5 分钟 · 轻量激活",Due=MinuteCeiling(U.Now+12645), Confirmed=true,Tagged=true,CheckedAt=U.Now-360,Verdict="found"});
            var other = cfg.Accounts.Last();
            other.Cached=new Snapshot{Mask="b•••b@example.org",Owner=other.Owner,At=U.Now-3200,
                Week=new WindowData{Used=100,Reset=U.Now+9000},Five=q.Five};
            other.Cloud.Add(new CloudTask{Title="晨间准备",Due=CloudTask.NextTime(5,DateTime.Today.AddHours(10),U.Now),RepeatDays=5,Tagged=true});
            Accounts();
            EditPlan(null,null);
            foreach (int i in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                if (i==6)
                {
                    picker.SelectedIndex=1;
                    if (p!=other || e.Online(p) || Snapshot.Suggest(e.View(p)).Kind!=3)
                        throw new Exception("account selector isolation");
                }
                Go(i==6 ? 3 : i==7 ? 1 : i==8 ? 0 : i);
                if(i==6){
                    Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="每周"));
                    Click(Descendants<Button>(body).Single(b=>(b.Content as string)=="周一"));
                    var control=Descendants<MomentFields>(body).Single();
                    control.Set(DateTime.Today.AddHours(10));
                }
                await Task.Delay(30);
                var ui = (FrameworkElement)Content;
                var size = i>=6 ? new Size(884,620) : new Size(1040, 700);
                ui.Measure(size);
                ui.Arrange(new Rect(size));
                ui.UpdateLayout();
                if(i==1 || i==3 || i==6 || i==7){
                    var times=String.Join(" ",Descendants<TextBlock>(body).Select(x=>x.Text));
                    if(!times.Contains("预计激活范围")||(!times.Contains("5h 重置")&&!times.Contains("周额度重置")))
                        throw new Exception("cloud estimate missing on screen "+i);
                    var timeLabels=Descendants<TextBlock>(body).ToArray();
                    if(!timeLabels.Any(t=>t.Text.StartsWith("预计激活范围") && t.FontSize==13 && t.Foreground.ToString()=="#FF285BE2") ||
                       !timeLabels.Any(t=>t.Text.Contains("5h 重置") && t.Foreground.ToString()=="#FF606873"))
                        throw new Exception("cloud preview style "+i);
                }
                if(i==1 || i==7){
                    var labels=Descendants<TextBlock>(body).Select(x=>x.Text).ToArray();
                    if(!labels.Any(x=>x.Contains("上次检验")) || !labels.Any(x=>x=="06:00") ||
                       !labels.Any(x=>x=="10:00") || !labels.Any(x=>x.Contains("每周一、三")) ||
                       !labels.Any(x=>x.Contains("工作日")&&x.Contains("GPT-6 Luna")) ||
                       !labels.Any(x=>x.Contains("仅回复")))throw new Exception("task card schedule and check time");
                }
                if(i==6){scroll.ScrollToVerticalOffset(168);ui.UpdateLayout();}
                Paint();
                var bmp = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(ui);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bmp));
                using (var f = File.Create(Path.Combine(dir, i + ".png"))) png.Save(f);
            }
            // Keep the preview fixture separate from the editor's 10:00 schedule.
            other.Cloud.Clear();
            other.Cloud.Add(new CloudTask{Title="每周重置 +5 分钟 · 轻量激活",Due=U.Now+9300});
            CheckDraft(other);
            CheckRecurrence(other);
            var inflight=new CloudTask{Title="Pending",Due=U.Now+7200,Tagged=true};
            other.Cloud.Add(inflight);
            submitting.Add(inflight);
            bool stopped=false;
            creatingNow[inflight]=()=>{stopped=true;};
            var previewRow=CloudRow(other,inflight);
            var enabledActions=Descendants<Button>(previewRow).Where(b=>b.IsEnabled).Select(b=>b.Content as string).ToArray();
            if(!enabledActions.SequenceEqual(new[]{"编辑","删除"})||!StopUnsent(inflight)||!stopped)
                throw new Exception("in-flight creation actions unavailable");
            inflight.SubmissionPending=true;
            if(StopUnsent(inflight))throw new Exception("cannot abort after dispatch");
            submitting.Remove(inflight);creatingNow.Remove(inflight);other.Cloud.Remove(inflight);
            var reopened=Config.Load().Accounts.Single(x=>x.Id==other.Id);
            if(reopened.ResetDelay(2)!=7 || reopened.ResetDelay(3)!=0 ||
               QueuePlan(reopened,reopened.Cached).Delay!=0 ||
               QueuePlan(cfg.Accounts.First(),q).Delay!=5)
                throw new Exception("reset defaults after save, cancel, custom schedule and account switch");
            var localTrigger=Pick(Plan.Kinds,0);
            var localMinutes=DelayField(reopened,localTrigger,false);
            localTrigger.SelectedIndex=2;
            if(localMinutes.Text!="7")throw new Exception("local five-hour default");
            localTrigger.SelectedIndex=3;
            if(localMinutes.Text!="0")throw new Exception("local weekly default");
            localTrigger.SelectedIndex=4;
            if(localMinutes.Text!="5")throw new Exception("combined reset is independent");
            var editTrigger=Pick(Plan.Kinds,2);
            var editMinutes=DelayField(reopened,editTrigger,false,new Plan{Kind=2,Delay=16});
            editTrigger.SelectedIndex=3;
            editTrigger.SelectedIndex=2;
            if(editMinutes.Text!="16" || reopened.ResetDelay(2)!=7)
                throw new Exception("existing plan must keep its original delay");
            e.SelectProfile(cfg.Accounts.First(),false);
            CheckQueue();
            var oldCloud=cfg.Accounts.Select(a=>a.Cloud).ToList();
            var oldPlans=cfg.Accounts.Select(a=>a.Plans).ToList();
            foreach(var account in cfg.Accounts)
            {
                account.Cloud=new List<CloudTask>{new CloudTask{Archived=true,Due=U.Now-60}};
                account.Plans=new List<Plan>{new Plan{Finished=true,Enabled=false}};
            }
            Go(1);
            if(!Descendants<TextBlock>(body).Any(t=>t.Text=="暂无待办任务") ||
               Descendants<Button>(body).Any(b=>(b.Content as string)=="自动检验" || (b.Content as string)=="自动清理"))
                throw new Exception("archive must hide groups, actions and finished tasks");
            for(int j=0;j<cfg.Accounts.Count;j++){cfg.Accounts[j].Cloud=oldCloud[j];cfg.Accounts[j].Plans=oldPlans[j];}
            Go(2);
            CleanupSettings(p);
            e.RemoveProfile(other);
            Accounts();
            var originalId=p.Id;
            for(testDecision=0;testDecision<4;testDecision++)
            {
                bool requested=ConfirmRemoval(null,p);
                if(requested!=(testDecision==3) || p.Id!=originalId || cfg.Accounts.Count!=1)
                    throw new Exception("delete confirmation choice "+testDecision);
                if(requested) e.RemoveProfile(p);
            }
            File.WriteAllText(Path.Combine(dir,"confirm.txt"),"PASS cancel, close, Esc, explicit confirmation only, isolated demo profile");
            foreach(int section in new[]{0,1,2,3,4,5}) Go(section);
            if (cfg.Accounts.Count!=0 || Config.Load().Accounts.Count!=0 || picker.IsEnabled)
                throw new Exception("empty account state");
            File.WriteAllText(Path.Combine(dir, "forms.txt"),"PASS finished task and empty group filtering, task card summaries and verification labels, real WPF account selection, 2667 weekday cases, daily/weekly edit & guards, custom default, account-specific 5h/weekly delays, zero, invalid, cancel, local/cloud edit, save/reopen/edit, date & time controls, queue reorder/ignore/restore/batch");
            Application.Current.Shutdown();
        }
        catch (Exception err)
        {
            File.WriteAllText(Path.Combine(U.Root, "preview-error.txt"), err.ToString());
            Application.Current.Shutdown(2);
        }
    }
#endif
}
}
