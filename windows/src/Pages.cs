using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
    FrameworkElement Meter(WindowData w, bool weekly)
    {
        string tint = weekly ? Teal : Blue;
        var phase = !e.Online(p) ? "上次同步" : w == null ? "未返回" : w.Reset <= U.Now ? "待刷新" : w.Left == 0 ? "已耗尽" : "可用";
        var badge = Box(Txt("  " + phase + "  ", 12, w != null && w.Left == 0 ? Red : tint, true),
                        weekly ? "#E1F7F0" : Soft, 5, 7, false);
        var top = Row(H(Glyph(Icons[weekly ? 1 : 4], tint, 17),
                        Pad(Txt(weekly ? "每周额度" : "五小时额度", 15, Ink, true), 9)),
                      badge);
        var value = Txt(w == null ? "—" : w.Left + "%", 35, Ink, true);
        value.FontFamily = new FontFamily("Segoe UI");
        var bar = Box(null, "#EAF0F6", 0, 4, false);
        bar.Height = 8;
        var fill = Box(null, weekly ? "#13AD99" : "#386CFF", 0, 4, false);
        fill.Height = 8;
        fill.HorizontalAlignment = HorizontalAlignment.Left;
        var g = new Grid();
        g.Children.Add(bar);
        g.Children.Add(fill);
        fill.Width = 0;
        g.SizeChanged += (s, a) => fill.Width = Math.Max(0, g.ActualWidth * (w == null ? 0 : w.Left) / 100);
        var time = Txt("", 17, tint, true);
        live.Add(() => time.Text = w == null ? "—" : U.Left(w.Reset));
        var when = Txt(w == null ? "—" : U.Stamp(w.Reset), 13, Ink, true);
        return Box(V(top, Pad(H(value, Pad(Txt("剩余", 12, Muted), 9, 10)), 0, 5), Pad(g, 0, 9, 0, 15),
                     Row(Txt("距离重置", 13, Muted), time), Pad(Row(Txt("重置时间", 13, Muted), when), 0, 6)),
                   "White", 18);
    }
    Button NewPlan()
    {
        return Primary("＋  新建激活", () => Go(3));
    }
    void Overview()
    {
        var snap = e.View(p);
        var next = p.Plans.Where(x => x.Enabled && x.Due > U.Now).OrderBy(x => x.Due).FirstOrDefault();
        Add(Split(Pad(Meter(snap == null ? null : snap.Five, false), 0, 0, 7),
                  Pad(Meter(snap == null ? null : snap.Week, true), 7)));
        var cloud = p.Cloud.Where(x => !x.Archived && x.Confirmed && x.Verdict!="paused" && x.Result == "" && x.Next() > U.Now).OrderBy(x=>x.Next()).FirstOrDefault();
        var proposal = Snapshot.Suggest(snap,owner:p);
        bool showCloud = cloud != null && (cfg.Paused || next == null || cloud.Next() <= next.Due);
        bool upcoming = showCloud || (!cfg.Paused && next != null);
        string status = showCloud ? (cloud.CheckVersion>=2&&cloud.Verdict=="found"?"云端 · 已验证  ":"云端 · 待核实  ") + U.Stamp(cloud.Next()) :
            upcoming ? "本机  ·  " + U.Stamp(next.Due) + (e.Online(p) ? "" : "  ·  等待登录") :
            proposal.Due > 0 ? U.Stamp(proposal.Due) + "   ·   " + Plan.Kinds[proposal.Kind] + "后 "+proposal.Delay+" 分钟" : "等待有效的重置时间";
        var quick = Btn("本机立即激活", Manual, Soft, Blue);
        if (e.Jobs.ContainsKey(p.Id))
            quick = Btn("停止执行", () => e.Jobs[p.Id].Cancel(), "#FFF1ED", Red);
        else
            quick.IsEnabled = e.Online(p) && !e.Busy(p);
        Add(Box(Row(V(Txt(upcoming ? "下一次计划" : "建议激活时间  ·  仅供参考", 12, Muted), Pad(Txt(status, 16, Ink, true), 0, 6)),
                    H(quick, Pad(NewPlan(), 9))),
                "White", 20));
        string limit = snap == null ? "同步后显示套餐状态" : snap.Block(cfg.Guard);
        var hint = !e.Online(p) ? "当前为历史记录，切换上方账号即可预设计划" :
                   snap != null && snap.WeekEmpty() ? "周额度已用完，已排定的轻量激活仍会尝试一次" :
                   limit != "" ? limit : Engine.Live(snap, U.Now) ? "窗口正在计时，本机轻量激活会跳过重复请求"
                   : "本机激活前会再次核对账号和额度";
        Add(Box(Row(H(Glyph("M12,2 L21,6 V13 Q20,19 12,23 Q4,19 3,13 V6 Z M8,12 L11,15 L16,9", Blue, 16),
                      Pad(Txt(hint, 13, Blue), 10)),
                    Txt("GPT-6 Luna  ·  轻度", 12, Blue, true)),
                Soft, 14, 10, false),
            20);
        Add(Split(Pad(Box(V(Row(Txt("续跑队列", 16, Ink, true), Btn("查看队列", () => Go(2))),
                            Pad(Txt(p.Queue.Count + " 条中断   /   " + p.Queue.Count(a => a.Checked && !a.Ignored) + " 条已选",
                                    14, Ink),
                                0, 14),
                            Pad(Txt("仅续跑你明确选择的会话", 12, Muted), 0, 6))),
                      0, 0, 7),
                  Pad(Box(V(Row(Txt("我的任务", 16, Ink, true), Btn("全部账号", () => Go(1))),
                            Pad(Txt("云端登记 " + p.Cloud.Count(x=>!x.Archived && x.Confirmed && x.Result=="") + "   /   本机 " +
                                p.Plans.Count(x=>x.Enabled) + "   /   草稿 " + p.Cloud.Count(x=>!x.Archived && !x.Confirmed), 14, Ink),0,14),
                            Pad(Txt("创建后会自动检验官网任务",12,Muted),0,6))),7)));
        if (p.Log.Count > 0)
            Add(Pad(Txt("最近  ·  " + p.Log[0].What + "    " + p.Log[0].Detail, 12, Muted), 1, 1), 0);
    }
    void OpenEditor(Profile a,CloudTask task=null)
    {
        if(!cfg.Accounts.Contains(a) || a.Owner==""){Toast("请先连接此账号");return;}
        if(task!=null && !a.Cloud.Contains(task))return;
        if(task!=null&&StopUnsent(task))Toast("已停止原提交，修改后再创建");
        if(p!=a)e.SelectProfile(a,false);
        Go(3,task);
    }
    static Button TaskButton(string caption,Action action,string color=Ink,string bg="White")
    {
        var button=Btn(caption,action,bg,color);
        button.Padding=T(11,6,11,6);
        button.Margin=T(6,0,0,0);
        return button;
    }
    void DeleteTask(Profile a,CloudTask c)
    {
        if(!a.Cloud.Contains(c))return;
        string detail=Identity(a)+"\n"+c.Title+"   "+c.Schedule();
        if(creatingNow.ContainsKey(c)||c.SubmissionPending||c.Then!=null||checking.Contains(c)&&c.Confirmed){
            if(!Ask("确认取消并删除这条任务？\n\n"+detail+"\n\n未提交时立即取消。若已发送，将核验原任务并删除云端及本机记录。核验前原计划仍可能执行。"))return;
            if(!a.Cloud.Contains(c)||c.Archived)return;
            if(StopUnsent(c)||c.CanSubmit()){a.Cloud.Remove(c);e.Save();Toast("已取消未提交的任务");}
            else AfterSubmission(a,c,true);
            return;
        }
        if(!c.CanSubmit())
        {
            bool sync=c.Confirmed&&c.Tagged&&!c.SubmissionPending;
            var panel=V(Txt("删除这条任务？",18,Ink,true),Pad(Txt(detail,13,Ink),0,12),
                Pad(Txt(sync?"确认后将自动删除官网任务，核验成功后移除本机记录。仅删除本机记录会保留官网排期。":"任务尚未核实，请先检验。仅删除本机记录不会取消官网排期。",13,Muted),0,12));
            var window=Dialog("删除任务",panel,490);
            var cancel=Btn("取消",window.Close);
            cancel.IsCancel=true;
            var manage=sync?Btn("删除云端及本机",()=>{window.Close();ChangeCloud(a,c,true);},"#FFF0EF",Red):Btn("管理官网任务",()=>{window.Close();OpenCloud(a,c,true);},Soft,Blue);
            var remove=Btn("仅删除本机记录",()=>{window.DialogResult=true;},Soft,Blue);
            panel.Children.Add(Pad(H(cancel,Pad(manage,7),Pad(remove,7)),0,18));
            if(window.ShowDialog()!=true)return;
        }
        else if(!Ask("删除这条草稿？\n\n"+detail+"\n\n只删除本机草稿，不影响官网任务。"))return;
        a.Cloud.Remove(c);
        e.Save();
    }
    // Keep the scheduled time visually separate from the website verification timestamp.
    static FrameworkElement TaskHeading(long due,string source,string title,string summary,string accent,string tag="")
    {
        var local=due>0?U.Local(due):DateTime.MinValue;
        var date=due<=0?"计划时间":local.Date==DateTime.Today?"今天  "+local.ToString("MM/dd"):
            local.Date==DateTime.Today.AddDays(1)?"明天  "+local.ToString("MM/dd"):
            local.ToString(local.Year==DateTime.Today.Year?"MM/dd  ddd":"yyyy/MM/dd",Chinese);
        var clock=Txt(due>0?local.ToString(local.Second==0?"HH:mm":"HH:mm:ss",CultureInfo.InvariantCulture):"待定",
            local.Second==0?23:19,due>0 && due>=U.Now?Ink:Muted,true);
        clock.TextAlignment=TextAlignment.Center;
        var day=Txt(date,11,Muted);
        day.TextAlignment=TextAlignment.Center;
        var slot=new Border{Child=V(clock,Pad(day,0,1)),Width=100,Padding=T(0,0,12,0),
            BorderBrush=B("#D8E1F0"),BorderThickness=T(0,0,1,0),VerticalAlignment=VerticalAlignment.Center,
            ToolTip=due>0?"计划时间  "+ExactTime(due):"暂未确定执行时间"};
        var line=Row(Txt(source+"    "+title,14,accent,true),Pad(Txt(tag,11,Muted),7));
        var details=Pad(V(line,Pad(Txt(summary,12,Ink),0,5)),14);
        details.VerticalAlignment=VerticalAlignment.Center;
        var panel=new DockPanel();
        DockPanel.SetDock(slot,Dock.Left);
        panel.Children.Add(slot);
        panel.Children.Add(details);
        return panel;
    }
    static string LocalSummary(Plan r)
    {
        string rule=r.Kind==0?"单次":r.Kind==1?CloudTask.Frequency(r.Days)+
            (r.Times.Contains(",")||r.Due<=0?"  "+r.Times.Replace(",","、"):""):
            (r.Repeat?"每次":"下次")+Plan.Kinds[r.Kind]+(r.Delay==0?"后立即":"后 "+r.Delay+" 分钟");
        if(r.Kind>=2 && (r.Start!="00:00" || r.End!="23:59" || r.Days!=127))
            rule+="  ·  "+CloudTask.Frequency(r.Days)+" "+r.Start+"–"+r.End;
        return rule+"  ·  "+r.ActionLabel()+(r.Action==0?"  ·  GPT-6 Luna":"");
    }
    FrameworkElement CloudRow(Profile a,CloudTask c)
    {
        bool busy=checking.Contains(c)||submitting.Contains(c);
        var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        bool login=new[]{"wrong","legacy","identity","login"}.Contains(c.Verdict);
        if(c.CanSubmit() && c.Next()>U.Now && !login)
            tools.Children.Add(TaskButton("创建并检验",()=>OpenCloud(a,c),Blue));
        if(c.RepeatDays==0 && c.Confirmed && c.Due<=U.Now && c.PriorDue==0 && c.Result=="")
            tools.Children.Add(TaskButton("登记结果",()=>ReportCloud(a,c)));
        if(!c.CanSubmit() || login || c.Next()<=U.Now)
            tools.Children.Add(TaskButton(login?"登录账号":"官网管理",()=>OpenCloud(a,c,true)));
        tools.Children.Add(TaskButton(submitting.Contains(c)?"同步中…":busy?"检验中…":"自动检验",()=>VerifyCloud(a,c),Blue,Soft));
        foreach(UIElement action in tools.Children)action.IsEnabled=!busy&&c.Then==null;
        bool editable=!busy||creatingNow.ContainsKey(c)||checking.Contains(c)&&(c.SubmissionPending||c.Confirmed)&&c.PriorDue==0;
        tools.Children.Add(TaskButton("编辑",()=>OpenEditor(a,c)));
        tools.Children.Add(TaskButton("删除",()=>DeleteTask(a,c),Red));
        tools.IsEnabled=editable&&cleaning!=a;
        if(!busy&&c.Then!=null)tools.Children.Add(TaskButton("重新核验",()=>VerifyCloud(a,c),Blue,Soft));
        string kind=c.Confirmed?"云端":!c.CanSubmit()?"待核实":"草稿";
        string result=submitting.Contains(c)?"正在校验并提交…":busy?"正在核对官网账号和任务…":DescribeCheck(c.Verdict);
        if(!busy && c.CanSubmit() && c.Verdict=="empty" && c.Next()>U.Now)
            result="官网暂无任务 · 点击「创建并检验」提交此草稿";
        string time=c.CheckedAt>0&&!busy?"上次检验  "+U.Local(c.CheckedAt).ToString("MM/dd HH:mm"):"";
        string color=busy ? Blue:c.CheckedAt==0?Muted:c.Verdict=="found"?Teal:"#A15B15";
        if(c.RepeatDays==0 && c.Confirmed && !c.OwnedBy(a) && !busy)result+=" · 不自动清理";
        if(c.RepeatDays!=0 && c.Verdict=="found" && !busy)result="已验证创建 · 重复规则和时间匹配";
        if(c.PriorDue>0 && c.Verdict=="tag")result="编号匹配 · 改期时间仍待核实";
        if(c.Then!=null)result=(c.Then.Delete?"待删除":("待改至 "+U.Stamp(c.Then.Due)))+
            " · "+(busy?"正在核验原任务":DescribeCheck(c.Verdict))+"，原计划仍可能执行";
        string rule=c.RepeatDays==0?"单次":CloudTask.Frequency(c.RepeatDays);
        string summary=rule+"激活  ·  GPT-6 Luna 轻度  ·  仅回复「1」";
        if(c.Verdict=="content")summary=rule+"计划  ·  官网指令不符，请核对原任务";
        if(c.Verdict=="ambiguous")summary=rule+"计划  ·  官网有多条记录，无法唯一确认";
        if(c.CheckVersion<2 && c.CheckedAt>0&&!busy){result="旧版检验结果 · 待重新核实";color=Muted;}
        long next=c.Next();
        var card=V(TaskHeading(next,kind,c.Title,summary,c.Confirmed?Teal:Ink,c.Tagged?c.Tag():""));
        if(next>0 && c.Verdict!="paused" && c.Verdict!="pausedNoTime" && c.Verdict!="content" && c.Verdict!="ambiguous")
        {
            card.Children.Add(Pad(Txt("预计激活范围  "+U.ActivationRange(next)+(c.PriorDue>0?"   ·   按申请时间估算，改期待核实":c.CanSubmit()?"   ·   草稿未提交":""),13,Blue,true),0,6));
            if(next+300>U.Now)card.Children.Add(Pad(Txt(U.ResetPreview(next,e.View(a),U.Now),13,Blue,true),0,3));
        }
        string status=c.Status();
        if(status!="云端")card.Children.Add(Pad(Txt(status,12,Muted),0,6));
        var check=V(Txt(result,12,color,true));
        if(time!="")check.Children.Add(Pad(Txt(time,11,Muted),0,2));
        check.VerticalAlignment=VerticalAlignment.Center;
        card.Children.Add(Pad(tools.Children.Count>=5?(FrameworkElement)V(check,Pad(tools,0,6)):Row(check,tools),0,9));
        return card;
    }
    void Plans()
    {
        var groups=cfg.Accounts.OrderByDescending(x=>x==p).Select(a=>new {
            Account=a, Cloud=a.Cloud.Where(t=>!t.Archived).ToList(),
            Local=a.Plans.Where(r=>!r.Finished).ToList()
        }).Where(g=>g.Cloud.Count+g.Local.Count>0).ToList();
        if(groups.Count==0)
        {
            sub.Text="";
            var empty=V(Glyph(Icons[1],Blue,32),Pad(Txt("暂无待办任务",19,Ink,true),0,13),
                Pad(Txt("已完成的任务可在「执行记录」中查看。",13,Muted),0,6),
                Pad(H(NewPlan(),Pad(Btn("查看执行记录",()=>{allRuns=true;Go(4);}),10)),0,19));
            foreach(FrameworkElement child in empty.Children)child.HorizontalAlignment=HorizontalAlignment.Center;
            Add(Box(empty,"White",34));
            if(cfg.Paused)Add(Row(Txt("本机计划已暂停",13,Muted),Btn("恢复本机计划",()=>Command("--toggle"))));
            return;
        }
        Add(Row(Txt(groups.Count + " 个账号   ·   " + groups.Sum(g=>g.Cloud.Count + g.Local.Count) +
            " 条待办与草稿",13,Muted), H(Btn(cfg.Paused ? "恢复本机计划" : "暂停本机计划", () => Command("--toggle")),
                Pad(NewPlan(),8))));
        foreach (var group in groups)
        {
            var a = group.Account;
            var create = Btn("＋  新建任务", () => OpenEditor(a),Soft,Blue);
            create.IsEnabled = a.Owner!="" && cleaning!=a;
            var cleanup=Btn("自动清理",()=>CleanupSettings(a));
            cleanup.ToolTip=a.Cleanup.Label();
            var panel = V(Row(V(Txt(Identity(a),15,Ink,true),
                Pad(Txt((e.Online(a) ? "已登录" : "已保存 · 本机任务等待登录") +
                    "     云端登记 " + group.Cloud.Count(x=>x.Confirmed) + "   /   本机 " + group.Local.Count +
                    "   /   草稿 " + group.Cloud.Count(x=>!x.Confirmed),12,e.Online(a)?Teal:Muted),0,5)),H(cleanup,Pad(create,7))));
            panel.Children.Add(Pad(Txt("官网  ·  "+a.Cleanup.Label()+(cleaning==a?"   ·   检查中…":
                a.Cleanup.LastCheck>0?"   ·   "+a.Cleanup.Note:""),12,Muted),0,6));
            var rows = new List<Tuple<long,FrameworkElement>>();
            foreach (var task in group.Cloud)
            {
                rows.Add(Tuple.Create(task.Result==""?task.Next():long.MaxValue,CloudRow(a,task)));
            }
            foreach (var plan in group.Local)
            {
                var r = plan;
                string state=!r.Enabled?"已停用":cfg.Paused?"已暂停":!e.Online(a)?"等待登录":r.Due>0?"已启用":"等待重置时间";
                var detail=V(TaskHeading(r.Due,"本机",r.Title,LocalSummary(r),r.Enabled?Blue:Muted));
                var info=V(Txt(state+(r.Last!=""?"  ·  上次  "+r.Last:""),12,Muted));
                info.VerticalAlignment=VerticalAlignment.Center;
                var options = H(TaskButton(r.Enabled ? "停用" : "启用", () => {
                    if (!r.Enabled && r.Kind == 0 && r.Due <= U.Now) { EditPlan(r,null,a); return; }
                    localChecks.Remove(r);
                    r.Enabled = !r.Enabled;
                    if (r.Kind != 0) {
                        r.Due = r.Anchor = r.RetryAt = 0;
                        r.Checks = 0;
                        r.Sync(e.View(a),U.Now);
                    }
                    e.Save();
                }),TaskButton("自动检验",()=>VerifyLocal(a,r),Blue,Soft),TaskButton("编辑",()=>EditPlan(r,null,a)),TaskButton("删除",()=>{
                    if (Ask("删除 " + Identity(a) + " 的本机计划“" + r.Title + "”？\n"+U.Stamp(r.Due)))
                    { localChecks.Remove(r); a.Plans.Remove(r); e.Save(); }
                },Red));
                string check;
                if(localChecks.TryGetValue(r,out check))info.Children.Add(Pad(Txt(check,12,check.StartsWith("已验证")?Teal:Red,true),0,5));
                detail.Children.Add(Pad(Row(info,options),0,9));
                rows.Add(Tuple.Create(r.Enabled && r.Due>0 ? r.Due : long.MaxValue,(FrameworkElement)detail));
            }
            foreach (var row in rows.OrderBy(t=>t.Item1))
                panel.Children.Add(Pad(Box(row.Item2,Pale,11,9,false),0,11));
            Add(Box(panel));
        }
        Add(Txt("已完成的单次任务自动移至「执行记录」。重复计划保留在此。",12,Muted));
    }
    static string ExactTime(long value)
    {
        return value>0?U.Local(value).ToString("yyyy-MM-dd HH:mm:ss zzz",CultureInfo.InvariantCulture):"未知";
    }
    void Details(Profile owner,Entry x)
    {
        var tag=Box(Txt("  "+x.Outcome()+"  ",12,x.Failed?Red:x.Unknown?Muted:Teal,true),
            x.Failed?"#FFF1ED":"#E6F7F2",6,7,false);
        var panel=V(Row(Txt(x.What,19,Ink,true),tag),Pad(Txt(x.Source,13,Muted),0,5,0,13));
        Action<string,string> line=(key,value)=>{
            var caption=Txt(key,13,Muted);caption.Width=98;
            var row=new DockPanel();
            row.Children.Add(caption);row.Children.Add(Txt(value,14,Ink,true));
            panel.Children.Add(Pad(row,0,6,0,6));
        };
        line("执行账号",x.Account!=""?x.Account:owner.AccountStamp());
        line("任务名称",x.Title==""?x.What:x.Title);
        line("计划时间",x.Due>0?ExactTime(x.Due):x.Source=="本机 · 手动"?"手动触发":"未知");
        if(x.Started>0) line("实际执行",ExactTime(x.Started));
        if(x.Ended>0 || x.Running) line("完成时间",x.Running?"正在执行":ExactTime(x.Ended));
        if(x.Ended>0 && x.Started>0) line("执行用时",Math.Max(0,x.Ended-x.Started)+" 秒");
        if(x.Started==0 || x.Source.StartsWith("云端")) line(x.Source.StartsWith("云端")?"核验时间":"记录时间",ExactTime(x.At));
        if(x.Model!="") line("执行模型",x.Model);
        if(x.Input+x.Output>0) line("Token 用量","输入 "+x.Input+"   /   输出 "+x.Output);
        panel.Children.Add(Pad(Box(V(Txt("执行详情",13,Muted),Pad(Txt(x.Detail.Replace("额度变化未知。","未核实额度变化。"),13,x.Failed?Red:Ink),0,6)),Pale,14,9,false),0,12));
        var win=Dialog("执行记录详情",panel,550);
        var close=Primary("关闭",win.Close);close.IsCancel=true;
        panel.Children.Add(Pad(close,0,16));
#if CHECK_UI
        if(preview){ CaptureDialog(win,"details");return; }
#endif
        win.ShowDialog();
    }
    bool allRuns=true;
    void Logs()
    {
        var rows=cfg.Accounts.Where(a=>allRuns || a==p).SelectMany(a=>a.Log.Select(x=>new {Owner=a, Run=x}))
            .OrderByDescending(z=>z.Run.Started>0?z.Run.Started:z.Run.Due>0?z.Run.Due:z.Run.At).ToList();
        Add(Row(Txt(rows.Count+" 条记录    ·    本机时区",13,Muted),
            H(Btn(allRuns?"只看当前账号":"全部账号",()=>{allRuns=!allRuns;Go(4);},Soft,Blue),
              Pad(Btn("数据目录",()=>Desk.Open(U.Root)),8))));
        if(rows.Count==0)
            Add(Box(V(Txt("暂无执行记录",17,Ink,true),
                Pad(Txt("这里只显示已发出的本机请求和已核实登记的云端执行结果。草稿与待核实状态请在任务列表查看。",13,Muted),0,9),
                Pad(Btn("查看任务列表",()=>Go(1),Soft,Blue),0,16)),"White",22));
        foreach(var row in rows)
        {
            var owner=row.Owner; var x=row.Run;
            var when=U.Local(x.Started>0?x.Started:x.Due>0?x.Due:x.At);
            string label=x.Started>0?"执行":x.Due>0?"计划":x.Source.StartsWith("云端")?"核验":"记录";
            var stamp=Box(V(Txt(when.ToString("HH:mm:ss"),19,Ink,true),
                Pad(Txt(when.ToString("MM/dd")+" · "+label,12,Blue,true),0,3)),Soft,9,9,false);
            stamp.MinWidth=111;
            stamp.VerticalAlignment=VerticalAlignment.Center;
            bool duplicate=x.WebStatus=="已完成 · 同编号多条";
            var status=Box(Txt("  "+x.Outcome()+"  ",12,x.Failed?Red:duplicate?"#975814":x.Unknown?Muted:Teal,true),
                x.Failed?"#FFF1ED":duplicate?"#FFF3E3":"#E6F7F2",5,7,false);
            var info=V(Txt(x.What+"    ·    "+x.Source,14,Ink,true),
                Pad(Txt(x.Account==""?owner.AccountStamp():x.Account,13,Muted),0,6),
                Pad(Txt(x.Title!=""?x.Title:x.Detail,13,Ink),0,5));
            var left=new DockPanel();left.Children.Add(Pad(stamp,0,0,14));left.Children.Add(info);
            Add(Box(Row(Pad(left,0,0,14),H(status,Pad(Btn("详情",()=>Details(owner,x)),10))),"White",16),9);
        }
    }
}
}
