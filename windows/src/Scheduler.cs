using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace ShiQi
{
partial class Engine
{
    internal Func<bool> DesktopRunning=CodexDesktop.Running;
    public Config Data;
    public event Action Changed = delegate {};
    public event Action<string> Alert = delegate {};
    public Dictionary<string, Snapshot> Views = new Dictionary<string, Snapshot>();
    public Dictionary<string, string> Current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Errors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, long> SyncAt = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, long> Versions = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, long> Scanned = new Dictionary<string, long>();
    HashSet<string> Working = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, CancellationTokenSource> Jobs = new Dictionary<string, CancellationTokenSource>();
    readonly HashSet<string> OwnersRunning = new HashSet<string>();
    readonly Profile empty = new Profile {Id="", Name="暂无账号"};
    public Profile Selected
    {
        get {
            return Data.Accounts.FirstOrDefault(x => x.Id == Data.Selected) ?? empty;
        }
    }
    public Func<Profile,Task<string>> QuotaSync;
    public Snapshot PlannerView(Profile p)
    {
        var q=View(p);
        return p.Cached!=null && p.Cached.Owner==p.Owner && (q==null||p.Cached.At>q.At)?p.Cached:q;
    }
    public Snapshot View(Profile p)
    {
        Snapshot s;
        return Views.TryGetValue(p.Id, out s) ? s : p.Cached;
    }
    public bool Online(Profile p)
    {
        return Current.ContainsKey(p.Home) && Current[p.Home] == p.Id && !Errors.ContainsKey(p.Home);
    }
    public bool Busy(Profile p)
    {
        return Working.Contains(p.Home);
    }
    public bool IsTarget(Profile p)
    {
        return !Current.ContainsKey(p.Home) || Current[p.Home] == p.Id;
    }
    public Engine(Config c)
    {
        Data = c;
        foreach(var group in c.Accounts.GroupBy(a=>a.Home,StringComparer.OrdinalIgnoreCase)){
            var shared=new List<Pending>();
            foreach(var job in group.SelectMany(a=>a.Queue)){
                var old=shared.FirstOrDefault(x=>x.Same(job));
                if(old==null)shared.Add(job);
                else if(job.Ignored||old.Ignored)old.Ignore(true);
                else old.Checked|=job.Checked;
            }
            foreach(var a in group)a.Queue=shared;
        }
    }
    // Credentials never leave their Codex home. Account selection is just a display filter.
    public Profile Runner(Profile view){
        var local=Data.Accounts.Where(a=>String.Equals(a.Home,Config.DefaultHome(),StringComparison.OrdinalIgnoreCase)).ToList();
        return local.FirstOrDefault(Online) ?? local.FirstOrDefault() ?? Data.Accounts.FirstOrDefault(Online) ?? Data.Accounts.FirstOrDefault() ?? view;
    }
    public async Task ScanLocal(){
        var owner=Runner(Selected);
        var home=owner.Home;
        if(String.IsNullOrWhiteSpace(home))throw new Rule("未设置 Codex 本地目录");
        if(!Working.Add(home))throw new Rule("正在同步，请稍后重新扫描");
        try{
            Changed();
            var cli=Data.Cli;
            var list=await Task.Run(()=>{
                using(var w=new Wire(Client.Find(cli),home,CancellationToken.None))return w.Scan();
            });
            if(Data.Accounts.Contains(owner)){Merge(owner,list);Save();}
        }finally{Working.Remove(home);Changed();}
    }
    public async Task<Profile> RefreshRunner(Profile view){
        var home=Runner(view).Home;
        if(Working.Contains(home))return null;
        await Refresh(home);
        return Data.Accounts.FirstOrDefault(a=>Online(a)&&String.Equals(a.Home,home,StringComparison.OrdinalIgnoreCase));
    }
    public void Save()
    {
        Data.Save();
        Changed();
    }
    public static Profile Bind(Config c, string home, string owner)
    {
        var profiles =
            c.Accounts.Where(a => string.Equals(a.Home, home, StringComparison.OrdinalIgnoreCase)).ToList();
        Profile p = profiles.FirstOrDefault(a => a.Owner == owner) ?? profiles.FirstOrDefault(a => a.Owner == "");
        if (p == null)
        {
            p = new Profile { Home = home, Name = "账号 " + owner.Substring(0, 6) };
            c.Accounts.Add(p);
        }
        if (p.Owner == "")
            p.Owner = owner;
        return p;
    }
    public void SelectProfile(Profile profile, bool follow)
    {
        string live;
        Data.FollowLogin = follow;
        Data.Selected = follow && Current.TryGetValue(profile.Home, out live) ? live : profile.Id;
        Save();
    }

    public void RemoveProfile(Profile profile)
    {
        if (Busy(profile) || Jobs.ContainsKey(profile.Id)) throw new Rule("正在同步或执行，请完成后再删除。");
        if (!Data.Accounts.Contains(profile)) throw new Rule("账号列表已更新，请重新打开。");
        var home=profile.Home;
        string oldId=Data.Selected;
        int index=Data.Accounts.IndexOf(profile);
        Data.Accounts.RemoveAt(index);
        string key=Config.ExclusionKey(home,profile.Owner);
        bool exclude=profile.Owner!="" && !Data.Excluded.Contains(key) &&
            Data.Accounts.Any(x=>string.Equals(x.Home,home,StringComparison.OrdinalIgnoreCase));
        if(exclude) Data.Excluded.Add(key);
        if(oldId==profile.Id)
        {
            var next=Data.Accounts.FirstOrDefault(Online) ?? Data.Accounts.FirstOrDefault();
            Data.Selected=next==null ? "" : next.Id;
        }
        try { Data.Save(); }
        catch
        {
            Data.Accounts.Insert(index,profile);
            Data.Selected=oldId;
            if(exclude) Data.Excluded.Remove(key);
            throw;
        }
        Views.Remove(profile.Id);
        Scanned.Remove(profile.Id);
        if(IsTarget(profile) || !Data.Accounts.Any(x=>string.Equals(x.Home,home,StringComparison.OrdinalIgnoreCase)))
        {
            Current.Remove(home);
            SyncAt.Remove(home);
            Errors.Remove(home);
            Versions.Remove(home);
        }
        Changed();
    }
    public static void Merge(Profile p, List<Pending> list)
    {
        var all = new List<Pending>();
        foreach (var old in p.Queue)
        {
            var match = list.FirstOrDefault(x => x.Same(old));
            if (match != null)
            {
                match.Ignored=old.Ignored;
                match.Checked=old.Checked && !old.Ignored;
                all.Add(match);
            }
        }
        all.AddRange(list.Where(x => !all.Contains(x)));
        p.Queue.Clear();p.Queue.AddRange(all);
    }
    public const string ExcludedLogin="已删除当前登录的本地档案，可在账号管理中重新添加。";
    Profile Apply(string home, Snapshot snap, bool reconnect=false)
    {
        var key=Config.ExclusionKey(home,snap.Owner);
        if(reconnect) Data.Excluded.Remove(key);
        if(Data.Excluded.Contains(key))
        {
            Current.Remove(home);
            Errors[home]=ExcludedLogin;
            Versions[home]=Client.AuthVersion(home);
            SyncAt[home]=U.Now+120;
            return null;
        }
        var p = Bind(Data, home, snap.Owner);
        string prev;
        bool known = Current.TryGetValue(home, out prev);
        bool move = Data.FollowLogin && string.Equals(Selected.Home, home, StringComparison.OrdinalIgnoreCase) && Selected.Id != p.Id;
        if (move)
            Data.Selected = p.Id;
        if ((known && prev != p.Id) || move)
        {

            Alert("检测到账号切换 · " + p.DisplayName());
        }
        foreach(var prior in Data.Accounts.Where(x=>x!=p&&String.Equals(home,x.Home,StringComparison.OrdinalIgnoreCase))){
            p.Queue=prior.Queue;
            foreach(var plan in prior.Plans.Where(r=>r.FollowResume && !r.Finished && (r.Thread!=""||r.Batch!=null)).ToArray()){
                if(p.Plans.Any(r=>r.Id==plan.Id))continue;
                prior.Plans.Remove(plan);
                p.Plans.Add(plan);
            }
        }
        Current[home] = p.Id;
        Errors.Remove(home);
        Views[p.Id] = snap;
        p.Remember(snap);
        Versions[home] = Client.AuthVersion(home);
        SyncAt[home] = U.Now + 120;
        foreach (var x in p.Plans)
            x.Sync(snap, U.Now);
        return p;
    }
    public async Task Refresh(string home, bool queue = false, bool run = false, bool reconnect = false)
    {
        if (string.IsNullOrWhiteSpace(home) || !Data.Accounts.Any(x=>string.Equals(x.Home,home,StringComparison.OrdinalIgnoreCase)) || !Working.Add(home))
            return;
        Changed();
        Profile p = null;
        try
        {
            var settings = Data.Cli;
            var s = await Task.Run(
                () =>
                { using (var w = new Wire(Client.Find(settings), home, CancellationToken.None)) return w.Read(); });
            p = Apply(home, s, reconnect);
            if(p==null) return;
            if(reconnect) Data.Selected=p.Id;
            if (queue || !Scanned.ContainsKey(p.Id) || Scanned[p.Id] + 900 < U.Now)
            {
                Scanned[p.Id] = U.Now;
                try
                {
                    var v = await Task.Run(
                        () =>
                        {
                            using (var w = new Wire(Client.Find(settings), home, CancellationToken.None))
                            {
                                if (w.Read().Owner != p.Owner)
                                    throw new Rule("账号发生切换，请重新扫描");
                                var matches = w.Scan();
                                if (w.Read().Owner != p.Owner)
                                    throw new Rule("扫描过程中账号已切换，请重新扫描");
                                return matches;
                            }
                        });
                    if (Versions[home] != Client.AuthVersion(home))
                        throw new Rule("扫描过程中登录信息已变动");
                    Merge(p, v);
                }
                catch (Exception e)
                {
                    Scanned.Remove(p.Id);
                    if (e is Rule && (e.Message.Contains("切换") || e.Message.Contains("登录")))
                    {
                        Errors[home] = U.Err(e);
                        SyncAt[home] = U.Now + 3;
                    }

                    if (queue)
                        Alert(U.Err(e));
                }
            }
            Save();
        }
        catch (Exception e)
        {
            string info = U.Err(e);
            SyncAt[home] = U.Now + 60;
            var owner = Data.Accounts.FirstOrDefault(a => a.Home == home && IsTarget(a));
            if (owner != null && (!Errors.ContainsKey(home) || Errors[home] != info))
            {

                if (!Data.Quiet || queue)
                    Alert(info);
            }
            Errors[home] = info;
            Versions[home] = Client.AuthVersion(home);
        }
        finally
        {
            Working.Remove(home);
            Changed();
        }
        if (p != null && run && Online(p))
            await Due(p);
    }
    public async void Tick()
    {
        foreach (var home in Data.Accounts.Select(p => p.Home).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
        {
            if (Working.Contains(home))
                continue;
            var p = Data.Accounts.FirstOrDefault(a => a.Home == home && IsTarget(a));
            if (p == null)
                continue;
            var now = U.Now;
            long at;
            bool dirty = !SyncAt.TryGetValue(home, out at) || at <= now || !Versions.ContainsKey(home) ||
                         Versions[home] != Client.AuthVersion(home);
            bool ready = !Data.Paused && Online(p) &&
                         p.Plans.Any(r => r.Enabled && r.Due > 0 && r.Due <= now && r.RetryAt <= now);
            var snap = View(p);
            if (snap != null && Online(p) && snap.At < now - 3 &&
                new[] { snap.Five, snap.Week }.Any(w => w != null && w.Reset > snap.At && w.Reset <= now))
                dirty = true;
            if (dirty || ready)
                await Refresh(home, false, true);
        }
    }
    async Task Due(Profile p)
    {
        var time = U.Now;
        foreach (var plan in p.Plans) plan.CatchUp(time, p.Missed);
        foreach (var r in p.Plans.Where(r => r.Enabled && r.Due > 0 && r.Due <= U.Now).OrderBy(r => r.Due).ToList())
        {
            if (Data.Paused || !Online(p))
                return;
            if (!p.Plans.Contains(r) || !r.Enabled || r.RetryAt > U.Now)
                continue;
            if (U.Now - r.Due > p.Missed * 60 + 30)
            {
                r.Advance(U.Now, "错过执行时限");

                Save();
                continue;
            }
            var snap = View(p);
            bool zero=false;
            if(snap!=null && snap.WeekEmpty())
            {
                bool hasResume=Pick(p,r).Count>0;
                zero=hasResume?!DesktopRunning():r.Action!=1 && r.Thread=="" && r.Batch==null;
            }
            if (!zero && r.Kind >= 2 && r.Checks < 3 &&
                (snap == null || !snap.Allowed || snap.Five != null && snap.Five.Left == 0 ||
                 snap.Week != null && snap.Week.Left == 0))
            {
                r.Checks++;
                r.RetryAt = U.Now + 5 * r.Checks;
                r.Last = "等待服务端确认，稍后复查 " + r.Checks + "/3";
                Save();
                continue;
            }
            await Run(p, r, false);
        }
    }
    public static List<Pending> Pick(Profile p, Plan r)
    {
        if (r.Action == 0)
            return new List<Pending>();
        var allowed=p.Queue.Where(x=>!x.Ignored);
        if (r.Thread != "")
            return allowed.Where(x => x.Thread == r.Thread && x.Turn == r.Turn).Take(1).ToList();
        if(r.Batch!=null)
        {
            var keys=new HashSet<string>(r.Batch);
            return allowed.Where(x=>keys.Contains(x.Key()) && (!r.CheckedOnly || x.Checked)).ToList();
        }
        return allowed.Where(x => x.Checked).ToList();
    }
    // Exceptions inside DispatcherSynchronizationContext.Send may be routed to the
    // application exception handler. Return failures to the wire caller instead.
    static void OnScheduler(SynchronizationContext context,Action action)
    {
        Exception failure=null;
        context.Send(_=>{
            try{action();}catch(Exception err){failure=err;}
        },null);
        if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    public async Task Run(Profile p, Plan r, bool manual)
    {
        if (!Online(p) || p.Owner == "")
        {
            if (manual)
                Alert("当前登录与所选账号不符，请先刷新");
            return;
        }
        if (OwnersRunning.Contains(p.Owner) || !Working.Add(p.Home))
        {
            if (manual)
                Alert("正在同步或执行，请稍后再试");
            else
                r.RetryAt = U.Now + 15;
            return;
        }
        OwnersRunning.Add(p.Owner);
        var cancel = new CancellationTokenSource();
        Jobs[p.Id] = cancel;
        Changed();
        bool changed = false, keep = false;
        string report = "";
        string label = manual ? "" : r.Title + " · 预定 " + U.Stamp(r.Due) + " · ";
        long scheduledFor=manual?0:r.Due;
        Entry active=null;
        int sent = 0;
        var pending = Pick(p, r);
        try
        {
            var cli = Data.Cli;
            int guard = Data.Guard;
            if (pending.Count == 0 && (r.Action == 1 || r.Thread != "" || r.Batch!=null))
                throw new Rule("没有匹配的已授权中断任务");
            bool light=pending.Count==0, fallback=false;
            var requested=pending.ToArray();
            while(light || pending.Count>0)
            {
                var job=light?null:Pick(p,r).FirstOrDefault(x=>pending.Contains(x));
                if(!light && job==null)break;
                if(job!=null && (fallback || !DesktopRunning()))
                {
                    if(sent>0){report+=" · 客户端已退出，剩余任务留在队列";break;}
                    fallback=true;
                    label+="Codex 桌面端未运行，改为普通激活 · ";
                    job=null;
                }
                if(job==null)pending.Clear();
                else pending.Remove(job);
                light=false;
                var token = cancel.Token;
                token.ThrowIfCancellationRequested();
                if (!manual && (Data.Paused || !r.Enabled && sent == 0))
                {
                    keep = true;
                    report = "已暂停";
                    break;
                }
                if (!manual && job==null && CloudGuard.ScheduledAt(Data,p,scheduledFor))
                { report="同一分钟已有云端激活，本机未重复发送";break; }
                if (job == null && Data.Accounts.Any(x => x.Owner == p.Owner && U.Now - x.LastSent < 180))
                    throw new Rule("刚刚提交过请求，防止重复执行");
                using (var wire = await Task.Run(() => new Wire(Client.Find(cli), p.Home, token)))
                {
                    var snap = await Task.Run(() => wire.Read());
                    if (snap.Owner != p.Owner)
                    {
                        keep = true;
                        Apply(p.Home, snap);
                        throw new Rule("登录已切换，未发送任务");
                    }
                    Views[p.Id] = snap;
                    p.Remember(snap);
                    if(fallback && !Pick(p,r).Any(requested.Contains))throw new Rule("续跑任务已忽略或已移除");
                    if(job!=null && !Pick(p,r).Contains(job))continue;
                    if(job!=null && !DesktopRunning())
                    {
                        if(sent>0){report+=" · 客户端已退出，剩余任务留在队列";break;}
                        fallback=true;pending.Add(job);continue;
                    }
                    bool scheduled = !manual && job == null && !fallback;
                    if (scheduled && snap.WeekEmpty())
                        label += "周额度 0% · 单次尝试 · ";
                    bool zero = snap.ZeroAttempt(scheduled);
                    var block = zero ? "" : scheduled && snap.WeekEmpty() && (snap.Credits || snap.Spend)
                        ? "存在额外扣费风险或支出限制，已停止" : snap.Block(guard);
                    if (block != "")
                        throw new Rule(block);
                    if (!zero && job == null && Live(snap, U.Now, r.Kind))
                    {
                        report = "已有计时窗口，未发送请求";
                        break;
                    }
                    var context = SynchronizationContext.Current;
                    bool stopped=false,skipped=false;
                    try
                    {
                        await Task.Run(() => wire.Execute(p, job, guard, delegate {
                            OnScheduler(context,
                                () =>
                                {
                                    if (!manual && (Data.Paused || !p.Plans.Contains(r) || !r.Enabled && sent == 0))
                                        throw new Rule("计划已暂停");
                                    if (!Online(p) || Data.Guard != guard || Data.Cli != cli)
                                        throw new Rule("执行条件已变化");
                                    if(scheduled && CloudGuard.ScheduledAt(Data,p,scheduledFor))
                                        throw new Rule("同一分钟已有云端激活，本机未重复发送");
                                    if(fallback && !Pick(p,r).Any(requested.Contains))throw new Rule("续跑任务已忽略或已移除");
                                    if(job!=null && !Pick(p,r).Contains(job))
                                    { skipped=true;throw new Rule("任务已忽略或选择已变化"); }
                                    if(job!=null && !DesktopRunning())
                                    { stopped=true;throw new Rule("桌面端已退出，未发送续跑"); }
                                    if (!manual && sent == 0)
                                        r.Advance(U.Now, "已提交，等待结果");
                                    sent++;
                                    changed = true;
                                    p.LastSent = U.Now;

                                    Save();
                                });
                        }, r.Kind, scheduled, delegate {
                            OnScheduler(context,()=>{
                                active=p.BeginRun(job==null?r.Title:job.Title,job==null?"轻量激活":"任务续跑",
                                    job==null?U.Luna:job.Model,scheduledFor,manual);
                                Save();
                            });
                        }));
                    }
                    catch(Exception)
                    {
                        if(skipped){report="跳过已忽略或取消选择的任务";continue;}
                        if(!stopped)throw;
                        if(sent>0){report+=" · 客户端已退出，剩余任务留在队列";break;}
                        fallback=true;pending.Add(job);continue;
                    }
                    report = (job == null ? "轻量请求完成" : "续跑完成 · " + job.Title);
                    long finishedAt=U.Now;
                    if (wire.TokensIn + wire.TokensOut > 0)
                        report += " · 输入 " + wire.TokensIn + " / 输出 " + wire.TokensOut;
                    if (job != null)
                        p.Queue.Remove(job);
                    try
                    {
                        await Task.Delay(1400, token);
                        var after = await Task.Run(() => wire.Read());
                        if (after.Owner == p.Owner)
                        {
                            Views[p.Id] = after;
                            p.Remember(after);
                            if (snap.Five != null && after.Five != null)
                                report += " · 5h " + snap.Five.Left + "% → " + after.Five.Left + "%";
                            if (snap.Week != null && after.Week != null)
                                report += " · 周 " + snap.Week.Left + "% → " + after.Week.Left + "%";
                            if (job == null)
                            {
                                bool week = r.Kind == 3 || after.Five == null;
                                var a = week ? after.Week : after.Five;
                                long length = week ? 604800 : 18000;
                                report += a != null && Math.Abs(a.Reset - length - p.LastSent) <= 180
                                              ? " · 已确认重置 " + U.Stamp(a.Reset)
                                              : " · 计时待核验";
                            }
                        }
                    }
                    catch (Exception)
                    {
                        report += " · 状态待刷新";
                    }

                    active.End(label + report,false,wire.TokensIn,wire.TokensOut);
                    active.Ended=finishedAt;
                    active=null;
                    Save();
                }
            }

            if(fallback)report="桌面端未运行，转普通激活 · "+report;
            if (manual || !Data.Quiet)
                Alert(report);
        }
        catch (Exception ex)
        {
            report = ex is OperationCanceledException ? "已请求停止，请核对原会话" : U.Err(ex);
            if (!changed &&
                (report.Contains("登录") || report.Contains("账号已切换") || report.Contains("计划已暂停")))
            {
                keep = true;
                SyncAt[p.Home] = 0;
                r.RetryAt = U.Now + 60;
            }

            if(active!=null) active.End(label + report,true,0,0);
            Alert(report);
        }
        finally
        {
            if (!manual)
            {
                if (!changed && !keep)
                    r.Advance(U.Now, report);
                else
                    r.Last = report;
            }
            if(!manual && sent>0 && !r.Enabled && r.Kind!=1 && (r.Kind==0 || !r.Repeat))r.Finished=true;
            if (sent > 0)
                SyncAt[p.Home] = U.Now + 15;
            OwnersRunning.Remove(p.Owner);
            Jobs.Remove(p.Id);
            cancel.Dispose();
            Working.Remove(p.Home);
            Save();
        }
    }
}
}
