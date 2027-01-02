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
    Window Dialog(string title, StackPanel panel, int w = 530)
    {
        var win = new Window { Owner = preview ? null : this,
                               Title = title,
                               Icon = logo, ShowInTaskbar = false,
                               FontFamily = FontFamily,
                               Background = B("White"),
                               Width = Math.Min(w, SystemParameters.WorkArea.Width),
                               MaxHeight = Math.Min(SystemParameters.WorkArea.Height - 32, 840),
                               SizeToContent = SizeToContent.Height,
                               WindowStartupLocation = WindowStartupLocation.CenterOwner,
                               ResizeMode = ResizeMode.NoResize };
        win.Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                         Content = Pad(panel, 23, 18, 23, 22) };
        return win;
    }
    void EditPlan(Plan existing, Pending single, Profile selected = null)
    {
        var target = selected ?? p;
        bool editing = existing != null && target.Plans.Contains(existing);
        var r = existing ?? new Plan();
        var title = Edit(r.Title);
        title.MaxLength = 38;
        var kind = Pick(Plan.Kinds, r.Kind);
        var choices=(string[])Plan.Actions.Clone();
        if(r.Batch!=null)choices[1]="按队列顺序续跑";
        var action = Pick(choices, r.Action);
        var date = new MomentFields(this,r.Kind==0 && r.Due>U.Now ? U.Local(MinuteCeiling(r.Due)) : SuggestedTime(e.View(target),target));
        var times = Edit(r.Times);
        var delay = DelayField(target,kind,false,r);
        var repeat = Pick(new[] { "仅下一次", "每一次" }, r.Repeat ? 1 : 0);
        var start = Edit(r.Start);
        var end = Edit(r.End);
        var days = Enumerable.Range(0, 7)
                       .Select(i => Check("一二三四五六日" [i].ToString(), (r.Days & (1 << i)) != 0))
                       .ToArray();
        var daybar = H(days.Select(x => Pad(x, 0, 5, 18, 5)).ToArray());
        var singleBox = Field("执行时间  ·  本机时区", date);
        var dailyBox = Field("每天的执行时间  ·  多个时间用逗号隔开，如 06:00,11:00", times);
        var resetBox =
            V(Split(Pad(Field("触发次数", repeat), 0, 10, 8, 4), Field("重置后延迟分钟数（0 为立即）", delay)),
              Split(Pad(Field("生效开始时间", start), 0, 10, 8, 4), Field("生效结束时间", end)),
              Pad(Txt("窗口外顺延到下一个生效时段。两种额度均恢复只跟踪已耗尽的窗口。", 12, Muted), 0, 3));
        var dayBox = Field("星期", daybar);
        var expected = Txt("",13,Blue,true);
        var tip = Txt("", 13, Muted);
        var error = Txt("", 13, Red);
        Action update = () =>
        {
            int k = kind.SelectedIndex;
            singleBox.Visibility = k == 0 ? Visibility.Visible : Visibility.Collapsed;
            dailyBox.Visibility = k == 1 ? Visibility.Visible : Visibility.Collapsed;
            resetBox.Visibility = k >= 2 ? Visibility.Visible : Visibility.Collapsed;
            dayBox.Visibility = k > 0 ? Visibility.Visible : Visibility.Collapsed;
            var view = e.View(target);
            int mins;
            var demo = new Plan { Kind=k, Start=start.Text.Trim(), End=end.Text.Trim(), Days=0 };
            for (int i=0;i<7;i++) if (days[i].IsChecked == true) demo.Days |= 1<<i;
            if (k >= 2 && int.TryParse(delay.Text, out mins) && mins >= 0 && mins <= 1440)
            {
                demo.Delay=mins;
                demo.Sync(view,U.Now);
            }
            expected.Text = k < 2 ? "" : demo.Due > 0 ? "预计执行   " + U.Stamp(demo.Due) +
                (e.Online(target) ? "" : "   ·   按上次同步估算") : "等待有效重置时间和生效时段";
            tip.Text = action.SelectedIndex == 0
                           ? "需开机联网并登录该账号。周额度为零时仍尝试一次轻量激活，失败会记入执行记录。"
                           : (single != null   ? "指定任务  " + single.Title
                              : r.Thread != "" ? "已绑定原任务的中断轮次"
                              : r.Batch!=null ? "按执行时队列顺序逐项续跑，跳过已忽略项"+(r.CheckedOnly?"和取消勾选的任务":"")
                                               : "执行时按顺序继续队列中勾选的任务") +
                                 (action.SelectedIndex == 2 ? "。没有已选任务时改用轻量激活。" : "。") +
                                 " 允许在工作区写入，使用原模型额度。桌面端未运行时仅尝试普通激活。";
        };
        if (r.Thread != "" || r.Batch!=null)
            action.IsEnabled = false;
        kind.SelectionChanged += (s, a) => update();
        action.SelectionChanged += (s, a) => update();
        foreach (var field in new[] {delay, start, end}) field.TextChanged += (s,a) => update();
        foreach (var day in days) day.Click += (s,a) => update();
        update();
        var form = V(Txt((editing ? "编辑" : "新建") + "本机计划", 20, Ink, true),
                     Pad(Txt(AccountLabel(target), 13, Muted), 0, 5),
                     Field("计划名称（留空自动命名）", title),
                     Split(Pad(Field("触发条件", kind), 0, 10, 8, 4), Field("执行方式", action)), singleBox, dailyBox,
                     resetBox, dayBox, Pad(expected,0,5), Pad(Box(tip, Pale, 11, 8, false), 0, 9), Pad(error, 0, 6));
        if(r.Batch!=null)
        {
            var items=V();
            var scope=Pick(new[]{"全部未忽略","仅已勾选"},r.CheckedOnly?1:0);
            scope.Width=142;
            scope.IsEnabled=!editing && target.Queue.Any(j=>!j.Ignored && j.Checked);
            var summary=Txt("",13,Blue,true);
            Action showOrder=()=>{
                var sequence=Engine.Pick(target,r);
                summary.Text="本次续跑顺序    "+sequence.Count+" 项";
                items.Children.Clear();
                for(int i=0;i<sequence.Count;i++)
                    items.Children.Add(Pad(Txt((i+1).ToString("00")+"    "+sequence[i].Title,13,Ink),0,3,0,3));
                if(sequence.Count==0)items.Children.Add(Txt("暂无匹配项，请先恢复或勾选任务。",12,Muted));
            };
            scope.SelectionChanged+=(s1,evt)=>{
                if(editing)return;
                var plan=QueuePlan(target,e.View(target),scope.SelectedIndex==1);
                r.Batch=plan.Batch;r.CheckedOnly=plan.CheckedOnly;
                showOrder();update();
            };
            showOrder();
            form.Children.Insert(2,Pad(Box(V(Row(summary,scope),
                Pad(new ScrollViewer{MaxHeight=96,Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},0,4)),Soft,11,9,false),0,9));
        }
        var win = Dialog(r.Batch==null?"本机计划":"安排顺序续跑", form, 565);
        var save = Primary(
            r.Batch==null?"保存并启用":"保存并启用续跑",
            () =>
            {
                if (!cfg.Accounts.Contains(target) || target.Owner == "")
                {
                    error.Text = "请先连接此账号一次，完成身份识别";
                    return;
                }
                var x = new Plan { Kind = kind.SelectedIndex, Action = action.SelectedIndex, Thread = r.Thread,
                                   Turn = r.Turn, Batch=r.Batch, CheckedOnly=r.CheckedOnly, Days = 0 };
                x.Title = title.Text.Trim() == "" ? Plan.Kinds[x.Kind] + " · " + x.ActionLabel()
                                                  : title.Text.Trim();
                if (x.Kind == 0)
                {
                    var value=date.Value;
                    if (value <= DateTime.Now || TimeZoneInfo.Local.IsInvalidTime(value) || TimeZoneInfo.Local.IsAmbiguousTime(value))
                    {
                        error.Text = "请选择有效的未来日期和时间";
                        return;
                    }
                    x.Due = U.Unix(value);
                }
                else
                {
                    for (int i = 0; i < 7; i++)
                        if (days[i].IsChecked == true)
                            x.Days |= 1 << i;
                    if (x.Days == 0)
                    {
                        error.Text = "请至少选择一天";
                        return;
                    }
                    int m;
                    if (x.Kind == 1)
                    {
                        var tokens = times.Text.Split(',', '，', ' ').Where(z => z != "").Distinct().ToArray();
                        if (tokens.Length == 0 || tokens.Any(z => !U.Time(z, out m)))
                        {
                            error.Text = "请使用 24 小时制，例如 06:00,11:00";
                            return;
                        }
                        x.Times = string.Join(",", tokens);
                        x.Repeat = true;
                    }
                    else
                    {
                        x.Start = start.Text.Trim();
                        x.End = end.Text.Trim();
                        x.Repeat = repeat.SelectedIndex == 1;
                        if (!U.Time(x.Start, out m) || !U.Time(x.End, out m) ||
                            !int.TryParse(delay.Text, out x.Delay) || x.Delay < 0 || x.Delay > 1440)
                        {
                            error.Text = "请检查时段，延迟范围为 0 到 1440 分钟";
                            return;
                        }
                        if (x.Kind == 2 && e.View(target) != null && e.View(target).Five == null && e.Online(target))
                        {
                            error.Text = "此账号没有五小时窗口";
                            return;
                        }
                    }
                    x.Sync(e.View(target), U.Now);
                }
                if (x.Action == 1 && Engine.Pick(target, x).Count == 0)
                {
                    error.Text = "请先选择待续跑任务，或检查绑定的会话";
                    return;
                }
                if (x.Action != 0 && x.Batch==null && !Ask("允许本计划按所选条件自动续跑，使用原模型额度并在工作区写入？"))
                    return;
                if (editing)
                {
                    int slot=target.Plans.IndexOf(r);
                    if(slot<0){error.Text="任务已移除，请返回列表。";return;}
                    x.Id=r.Id;
                    target.Plans[slot]=x;
                }
                else target.Plans.Add(x);
                x.FollowResume=x.Thread!=""||x.Batch!=null;
                target.RememberDelay(x.Kind,x.Delay);
                e.Save();
                win.Close();
                Go(1);
            });
        form.Children.Add(
            Pad(Row(Txt("本机时间", 12, Muted), H(Pad(Btn("取消", win.Close), 0, 0, 8), save)), 0, 12));
#if CHECK_UI
        if (preview) { CaptureDialog(win,r.Batch==null?"plan":"queue-plan");return; }
#endif
        win.ShowDialog();
    }
    string AccountSummary(Profile profile)
    {
        var q = e.PlannerView(profile);
        if (q == null || !e.Online(profile)&&q.At<U.Now-300)
            return (q == null ? "等待同步" : q.Mask + " · 上次同步 " + U.Stamp(q.At)) + " · 可预设计划";
        var next = profile.Plans.Where(x=>x.Enabled && x.Due>0).OrderBy(x=>x.Due).FirstOrDefault();
        return q.Mask + "  ·  " + q.Plan + "   |   5h " + (q.Five == null ? "—" : q.Five.Left + "%") +
            "   周 " + (q.Week == null ? "—" : q.Week.Left + "%") +
            (cfg.Paused ? "   |   全局暂停" : next == null ? "   |   暂无定时" : "   |   下次 " + U.Stamp(next.Due));
    }
    async void Reconnect(string home)
    {
        var a=cfg.Accounts.FirstOrDefault(x=>x.Home.Equals(home,StringComparison.OrdinalIgnoreCase));
        if(a!=null && e.Busy(a)) { Toast("正在同步，请稍后再试。");return; }
        if(a==null)
        {
            a=new Profile {Name="当前账号",Home=home};
            cfg.Accounts.Add(a);
        }
        cfg.Selected=a.Id;
        cfg.FollowLogin=true;
        e.Save();
        Go(0);
        await e.Refresh(home,false,false,true);
    }
#if CHECK_UI
    int testDecision;
#endif
    bool ConfirmRemoval(Window parent,Profile a)
    {
        var list=V(Txt("确定删除此账号的本地档案？",19,Ink,true),
            Pad(Txt(Identity(a),14,Blue,true),0,8,0,14),
            Box(V(Txt("将从调度器移除",13,Red,true),
                Pad(Txt(a.Plans.Count+" 个本机计划    ·    "+a.Cloud.Count(x=>!x.Confirmed)+" 份草稿    ·    "+
                    a.Cloud.Count(x=>x.Confirmed)+" 条云端登记",13,Ink),0,6),
                Pad(Txt("同时清空该账号的续跑队列和执行记录。",13,Ink),0,5)),"#FFF3F0",14,10,false),
            Pad(Txt("Codex 登录、原始会话和 ChatGPT 官网任务都会保留。",13,Muted),0,12));
        var popup=Dialog("删除本地账号档案",list,502);
        if(!preview) popup.Owner=parent;
        var cancel=Btn("取消",()=>popup.DialogResult=false,Pale,Ink);
        var confirm=Btn("确认删除",()=>popup.DialogResult=true,Red,"White");
        cancel.IsCancel=true;
        cancel.IsDefault=true;
        list.Children.Add(Pad(Split(Pad(cancel,0,0,6),Pad(confirm,6)),0,20));
        popup.ContentRendered+=(s,args)=>cancel.Focus();
        popup.PreviewKeyDown+=(s,args)=>{
            if(args.Key==Key.Escape) {args.Handled=true;popup.DialogResult=false;}
        };
#if CHECK_UI
        if(preview)
        {
            if(!cancel.IsDefault || !cancel.IsCancel || confirm.IsDefault) throw new Exception("unsafe default");
            if(testDecision==0) CaptureDialog(popup,"confirm-delete");
            popup.Opacity=0;
            popup.ShowActivated=false;
            popup.ContentRendered+=(s,args)=>{
                if(testDecision==0) Click(cancel);
                else if(testDecision==1) popup.Close();
                else if(testDecision==2)
                {
                    var source=PresentationSource.FromVisual(popup);
                    popup.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,Key.Escape)
                        { RoutedEvent=Keyboard.PreviewKeyDownEvent });
                }
                else Click(confirm);
            };
        }
#endif
        return popup.ShowDialog()==true;
    }
    void Accounts()
    {
        var list = V(Txt("已保存的账号", 20, Ink, true),
            Pad(Txt("自动记住识别过的账号和上次额度。选择账号即可预设任务，同一登录目录只执行当前账号的本机计划。", 13, Muted),0,8,0,10));
        var win = Dialog("账号管理", list, 660);
        var all=Btn("一键同步全部",()=>SyncAll(),Soft,Blue);
        var autoSync=Check("打开软件时自动同步全部账号",cfg.SyncOnOpen);
        autoSync.Click+=(s,args)=>{cfg.SyncOnOpen=autoSync.IsChecked==true;cfg.Save();};
        var progress=Txt("",12,Blue,true);
        Action update=()=>{
            all.IsEnabled=!batchActive&&cfg.Accounts.Any(a=>a.Owner!="");
            progress.Text=batchStatus;
            progress.Visibility=batchStatus==""?Visibility.Collapsed:Visibility.Visible;
        };
        list.Children.Add(Row(autoSync,all));
        list.Children.Add(progress);
        if(cfg.Accounts.Count>0)
            list.Children.Add(Pad(Row(Txt(cfg.FollowLogin ? "当前视图随登录切换" : "已固定查看档案",13,Blue,true),
                Btn("跟随当前登录",()=>{e.SelectProfile(p,true);win.Close();Go(0);})),0,4,0,8));
        else list.Children.Add(Pad(Txt("还没有保存的账号，可重新连接当前 Codex 登录。",13,Blue),0,6,0,8));
        foreach (var accountProfile in cfg.Accounts.ToList())
        {
            var a = accountProfile;
            var label = Edit(a.DisplayName());
            label.MaxLength = 18;
            var id = a.Owner == "" ? "未识别" : a.Owner.Substring(0, 6);
            var choose = Btn("查看", () =>
                                     {
                                         e.SelectProfile(a, e.IsTarget(a));
                                         win.Close();
                                         Go(0);
                                     });
            var rename = Btn("命名", () =>
                                     {
                                         if (label.Text.Trim() != "")
                                         {
                                             a.Name = label.Text.Trim();
                                             e.Save();
                                         }
                                     });
            var create = Btn("排期", () => { e.SelectProfile(a, false);win.Close();Go(3); },Soft,Blue);
            create.IsEnabled = a.Owner != "";
            var summary=Txt(AccountSummary(a),13,e.Online(a)?Teal:Muted,true);
            var syncInfo=Txt("",12,Blue);
            syncInfo.Visibility=Visibility.Collapsed;
            Button sync=null;
            sync=Btn("同步",async()=>{
                sync.IsEnabled=false;
                syncInfo.Visibility=Visibility.Visible;
                syncInfo.Text="正在同步此账号的额度…";
                syncInfo.Text=await SyncQuota(a);
                batchResults[a]=syncInfo.Text;
                summary.Text=AccountSummary(a);
                sync.IsEnabled=!batchActive;
                if(page==3&&p==a&&refreshForm!=null)refreshForm();
            },Soft,Blue);
            update+=()=>{
                sync.IsEnabled=a.Owner!=""&&!batchActive;
                summary.Text=AccountSummary(a);
                string value;
                syncInfo.Visibility=batchResults.TryGetValue(a,out value)?Visibility.Visible:Visibility.Collapsed;
                syncInfo.Text=value??"";
            };
            var buttons = H(Pad(rename,7,0,7), choose, Pad(sync,7), Pad(create,7));
            var remove = Btn("删除", () =>
            {
                if (syncing.ContainsKey(a) || e.Busy(a) || e.Jobs.ContainsKey(a.Id))
                {
                    MessageBox.Show(win,"正在同步或执行，请完成后再删除。","暂时无法删除",MessageBoxButton.OK,MessageBoxImage.Information);
                    return;
                }
                if(!ConfirmRemoval(win,a)) return;
                try { e.RemoveProfile(a); }
                catch(Exception ex)
                {
                    MessageBox.Show(win,U.Err(ex),"删除失败",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }
                win.Close();
                Go(0);
                Toast("本地账号档案已删除，Codex 登录和官网任务已保留。");
            },"#FFF1ED",Red);
            remove.ToolTip="删除调度器中的本地账号档案";
            buttons.Children.Add(Pad(remove,7));
            list.Children.Add(Pad(
                Box(V(Row(label, buttons),
                      Pad(summary,0,9),syncInfo,
                      Pad(Txt((e.Online(a) ? "在线" : "未连接") + "   ·   " + id + "   ·   " + a.Home, 12, Muted),
                          0, 8)),
                    Pale, 11),
                0, 5));
        }
        var input = Edit("");
        var warn = Txt("", 12, Red);
        list.Children.Add(
            Field("其他账号的 CODEX_HOME 目录", Row(input, Pad(Btn("浏览",
                                                                   () =>
                                                                   {
                                                                       using (var f = new F.FolderBrowserDialog())
                                                                       {
                                                                           if (f.ShowDialog() == F.DialogResult.OK)
                                                                               input.Text = f.SelectedPath;
                                                                       }
                                                                   }),
                                                               8))));
        list.Children.Add(
            Pad(Txt("可添加已有登录目录，也可新建隔离目录并通过官方 CLI 登录。调度器不复制凭据。", 12, Muted), 0, 5));
        list.Children.Add(warn);
        Action<string, bool> add = (folder, login) =>
        {
            if (!Path.IsPathRooted(folder) || !Directory.Exists(folder))
            {
                warn.Text = "请选择有效目录";
                return;
            }
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            if (cfg.Accounts.Any(a => a.Home.Equals(folder, StringComparison.OrdinalIgnoreCase)))
            {
                if(e.Errors.ContainsKey(folder) && e.Errors[folder]==Engine.ExcludedLogin)
                {
                    win.Close();
                    Reconnect(folder);
                }
                else warn.Text="该目录已添加。若刚切换登录，请先刷新。";
                return;
            }
            if (login)
            {
                try
                {
                    using(var loginProcess=new System.Diagnostics.Process { StartInfo=Client.Start(Client.Find(cfg.Cli),folder,"login",true) })
                        TrustedClient.Launch(loginProcess);
                }
                catch(Exception ex){warn.Text=ex.Message;return;}
            }
            var a2 = new Profile { Name = "独立账号 " + (cfg.Accounts.Count + 1), Home = folder };
            cfg.Accounts.Add(a2);
            win.Close();
            Reconnect(folder);
        };
        foreach(var folder in e.Errors.Where(pair=>pair.Value==Engine.ExcludedLogin).Select(pair=>pair.Key).ToList())
        {
            string h=folder;
            list.Children.Add(Pad(Btn("重新添加当前登录  ·  "+h,()=>{win.Close();Reconnect(h);},Soft,Blue),0,6));
        }
        update();
        if(!preview){BatchChanged+=update;win.Closed+=(s,args)=>BatchChanged-=update;}
        if(!cfg.Accounts.Any(a=>a.Home.Equals(Config.DefaultHome(),StringComparison.OrdinalIgnoreCase)))
            list.Children.Add(Pad(Btn("连接当前 Codex 账号",()=>{win.Close();Reconnect(Config.DefaultHome());},Soft,Blue),0,6));
        list.Children.Add(Pad(H(Btn("添加已有目录", () => add(input.Text.Trim(), false)),
                                Pad(Primary("新建目录并登录",
                                            () =>
                                            {
                                                var dir =
                                                    Path.Combine(U.Root, "accounts", Guid.NewGuid().ToString("N"));
                                                Directory.CreateDirectory(dir);
                                                add(dir, true);
                                            }),
                                    8),
                                Pad(Btn("关闭", win.Close), 8)),
                              0, 15));
#if CHECK_UI
        if (preview)
        {
            if(Descendants<Button>(list).Count(b=>(b.Content as string)=="同步")!=cfg.Accounts.Count)throw new Exception("missing sync button");
            if(Descendants<Button>(list).Count(b=>(b.Content as string)=="删除")!=cfg.Accounts.Count)
                throw new Exception("missing delete button");
            CaptureDialog(win,cfg.Accounts.Count==1?"single-account":"accounts");return;
        }
#endif
        win.ShowDialog();
    }
    void ChooseStorage(bool reset){
        try{
            string folder;
            if(reset)folder=Storage.DefaultParent();
            else using(var dialog=new F.FolderBrowserDialog{Description="选择保存位置，将新建专属数据目录，保留原件"}){
                if(dialog.ShowDialog()!=F.DialogResult.OK)return;
                folder=dialog.SelectedPath;
            }
            Storage.Request(folder);
            Toast("已设置。请从托盘退出并重新打开，启动时迁移数据并保留原件。");
        }catch(Exception ex){Toast(ex.Message);}
    }
    void Settings()
    {
        Add(Box(V(Txt("数据存储",16,Ink,true),Pad(Txt(U.Root,12,Muted),0,6),
            Pad(H(Btn("打开目录",()=>Desk.Open(U.Root)),Pad(Btn("更改位置",()=>ChooseStorage(false)),8),Pad(Btn("恢复默认",()=>ChooseStorage(true)),8)),0,8),
            Pad(Txt("更改后请从托盘退出并重启。将复制并核验原数据，旧目录保留。",12,Muted),0,6))));
        var owner = p;
        Add(Box(Row(V(Txt("激活聊天清理",16,Ink,true),Pad(Txt("全部账号或勾选账号 · 仅删除已核实的单次激活聊天",12,Muted),0,6)),
            Btn("选择账号",ChatPicker,Soft,Blue))));
        if(cfg.Accounts.Contains(owner))Add(Box(Row(V(Txt("官网任务自动清理",16,Ink,true),
            Pad(Txt(owner.DisplayName()+"   ·   "+owner.Cleanup.Label(),13,Muted),0,6)),
            Btn("自动清理",()=>CleanupSettings(owner),Soft,Blue))));
        var auto = Check("登录 Windows 后静默启动", cfg.AutoStart);
        var wake = Check("尝试从睡眠唤醒电脑（需硬件、电源策略及计划任务支持）", cfg.Wake);
        var quiet = Check("静默运行，仅失败时弹出通知", cfg.Quiet);
        var close = Check("关闭主窗口时退出程序并停止本地调度", cfg.CloseExit);
        var g = Edit(cfg.Guard.ToString());
        var missed = Edit(p.Missed.ToString());
        var cli = Edit(cfg.Cli);
        EnvironmentPanel(cli);
        Add(Box(V(Txt("调度与通知", 16, Ink, true), Pad(auto, 0, 13), wake, quiet, close)));
        Add(Box(
            V(Txt("额度保护", 16, Ink, true),
              Split(Pad(Field("周额度剩余不高于此百分比时停止", g), 0, 10, 12, 4),
                    Field("本账号允许补执行的分钟数（0–1440）", missed)),
              Pad(Txt("周额度为零时，定时轻量激活仍会尝试一次。检测到可用额外点数或支出限制时会拦截。续跑与手动激活始终遵循阈值。",
                      12, Muted),
                  0, 8))));
        Add(Box(V(Field("Codex CLI  ·  留空自动检测", Row(cli, Pad(Btn("浏览",
                                                                       () =>
                                                                       {
                                                                           var dlg = new OpenFileDialog {
                                                                               Filter = "Codex CLI|codex.exe"
                                                                           };
                                                                           if (dlg.ShowDialog() == true)
                                                                               cli.Text = dlg.FileName;
                                                                       }),
                                                                   9))),
                  Pad(Txt("使用官方 Codex 登录。更改可执行文件前请核实来源。", 12, Muted), 0, 6))));
        Add(Row(H(Btn("账号管理", Accounts),
                  Pad(Btn("获取 Codex", () => Desk.Open("https://developers.openai.com/codex/cli/")), 8)),
                Primary("保存设置", () =>
                                    {
                                        int limit, m;
                                        if (!int.TryParse(g.Text, out limit) || !int.TryParse(missed.Text, out m) ||
                                            limit < 0 || limit > 100 || m < 0 || m > 1440)
                                        {
                                            Toast("请输入正确的百分比和分钟数");
                                            return;
                                        }
                                        if (owner != p)
                                        {
                                            Render();
                                            Toast("账号已切换，请重新确认设置");
                                            return;
                                        }
                                        if (cli.Text.Trim() != "")
                                            Client.Find(cli.Text.Trim());
                                        if (cfg.AutoStart != auto.IsChecked.Value)
                                            Desk.Startup(auto.IsChecked.Value);
                                        cfg.AutoStart = auto.IsChecked.Value;
                                        cfg.Wake = wake.IsChecked.Value;
                                        cfg.Quiet = quiet.IsChecked.Value;
                                        cfg.CloseExit = close.IsChecked.Value;
                                        cfg.Guard = limit;
                                        owner.Missed = m;
                                        cfg.Cli = cli.Text.Trim();
                                        UpdateRuntimeWarning();
                                        e.SyncAt.Clear();
                                        Toast("设置已保存");
                                        e.Save();
                                        Render();
                                    })));
    }
}
}
