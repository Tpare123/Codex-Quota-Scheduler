using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Linq;
using System.IO;
using Map = System.Collections.Generic.Dictionary<string, object>;
namespace ShiQi
{
class Tests
{
    static int count;
    static void Ok(bool b, string name)
    {
        if (!b)
            throw new Exception("FAIL " + name);
        count++;
        Console.WriteLine("PASS " + name);
    }
    static Map MapOf(object x)
    {
        return (Map)U.Json().DeserializeObject(U.Json().Serialize(x));
    }
    static object Limits(string user, bool live, bool allowed)
    {
        return new { accountId = user, ordinaryUsageAllowed = allowed,
                     rateLimitsByLimitId =
                         new { codex = new { planType = "plus",
                                             secondary = new { windowDurationMins = 300, usedPercent = 0,
                                                               resetsAt = live ? U.Now + 17950 : 0 },
                                             primary = new { windowDurationMins = 10080, usedPercent = File.Exists(Flag("zero")) ? 100 : 92,
                                                             resetsAt = U.Now + 200000 } } } };
    }
    static void Reply(object v)
    {
        Console.WriteLine(U.Json().Serialize(v));
    }
    static string site;
    static string Flag(string f)
    {
        return Path.Combine(site, f);
    }
    static void Fake()
    {
        Console.InputEncoding = new System.Text.UTF8Encoding(false);
        Console.OutputEncoding = Console.InputEncoding;
        site = Environment.GetEnvironmentVariable("CODEX_HOME");
        string line;
        while ((line = Console.ReadLine()) != null)
        {
            var m = U.Json().DeserializeObject(line) as Map;
            var p = m.Obj("params");
            string method = m.S("method");
            object result = new {};
            if (m.Get("id") == null)
                continue;
            if(File.Exists(Flag("offline-scan")) && method.StartsWith("account/"))throw new Exception("login probe during scan");
            string user = File.ReadAllText(Flag("account"));
            if (method == "account/read")
                result = new { account = new { type = "chatgpt", email = "probe@invalid" }, userId = user };
            if (method == "account/rateLimits/read")
                result = Limits(user, File.Exists(Flag("live")), !File.Exists(Flag("block")));
            if (method == "model/list")
                result = new { data = new[] { new { model = File.Exists(Flag("nomodel")) ? "other" : U.Luna,
                                                    supportedReasoningEfforts =
                                                        new[] { new { reasoningEffort = "low" } } } } };
            if (method=="thread/list" && !object.Equals(p.Get("currentAccountOnly"),false))
                throw new Exception("account filter not disabled");
            if (method == "thread/list" && File.Exists(Flag("mid-scan")))
                File.WriteAllText(Flag("account"),"other");
            if (method == "thread/list")
                result = new { data = new[] { new { id = "local-test", name = "test", cwd = site,
                                                    modelProvider = "openai", model = "test-model",
                                                    status = new { type = "notLoaded" } } } };
            if (method == "thread/turns/list")
                result = new { data = new[] {
                    new { id = "stopped", status = File.Exists(Flag("done")) ? "completed" : "failed",
                          error = new { codexErrorInfo = "usageLimitExceeded", message = "usage" } }
                } };
            if (method == "thread/resume" || method == "thread/start")
            {
                bool warm = method == "thread/start";
                if (warm && (!object.Equals(p.Get("ephemeral"), true) || p.S("sandbox") != "read-only" ||
                             p.S("model") != U.Luna))
                    throw new Exception();
                if (!warm && (p.S("threadId") != "local-test" || p.S("sandbox") != "workspace-write"))
                    throw new Exception();
                if (File.Exists(Flag("switch")))
                    File.WriteAllText(Flag("account"), "other");
                result =
                    new { thread = new { id = warm ? "light" : "local-test" }, model = warm ? U.Luna : "test-model",
                          modelProvider = "openai", approvalPolicy = "on-request",
                          sandbox = new { type = warm ? "readOnly" : "workspaceWrite" } };
            }
            if (method == "turn/start")
            {
                File.AppendAllText(Flag("sent"), p.S("threadId") + "\n");
                File.WriteAllText(Flag("live"), "");
                Reply(new { id = m.Get("id"), result = new { turn = new { id = "turn" } } });
    Reply(new{method="thread/tokenUsage/updated",@params=new{tokenUsage=new{last=new{inputTokens=55,outputTokens=1}}}});
    if(File.Exists(Flag("reject")))
        Reply(new{method="turn/completed",@params=new{turn=new{id="turn",status="failed",error=new{codexErrorInfo="usageLimitExceeded",message="usage_limit_reached"}}}});
    else Reply(new{method="turn/completed",@params=new{turn=new{id="turn",status="completed"}}});
                        continue;
   }
   Reply(new{id=m.Get("id"),result=result});
  }
            }
            static void ArchiveChecks()
            {
                var p=new Profile{Owner="ownerA",Name="A"};
                Ok(U.ActivationRange(U.Unix(new DateTime(2027,1,2,10,0,0)))=="09:55 – 10:05","cloud range");
                Ok(U.ActivationRange(U.Unix(new DateTime(2027,1,2,23,59,1)))=="01/02 23:55 – 01/03 00:05","cloud range rounds before midnight");
                long at=U.Unix(new DateTime(2027,1,2,20,0,0));
                var forecast=new Snapshot{At=at,Week=new WindowData{Used=95,Reset=at+6*86400}};
                Ok(U.ResetPreview(at+600,forecast,at).StartsWith("预计 5h 重置  01/03 01:10") && U.ResetPreview(at+600,forecast,at).Contains("\n周额度重置"),"weekly pace runs out first");
                forecast.Week.Used=10;
                Ok(U.ResetPreview(at+600,forecast,at).EndsWith("周额度重置  01/08 20:00"),"normal weekly reset without warning");
                Ok(U.ResetPreview(at+600,forecast,at).Contains("01/03 01:10"),"next five-hour reset crosses midnight");
                forecast.Five=new WindowData{Used=40,Reset=at+3600};
                Ok(U.ResetPreview(at+600,forecast,at).Contains("01/02 21:00"),"active window retains reset");
                forecast.Week.Used=100;
                Ok(U.ResetPreview(at+600,forecast,at).StartsWith("当前 5h 重置  01/02 21:00") && U.ResetPreview(at+600,forecast,at).Contains("已用完")&&U.ResetPreview(at+7*86400,forecast,at).Contains("预计 5h"),"depleted week expires");
                long due=U.Now-900;
                var old=new CloudTask{Confirmed=true,Due=due,Tagged=true,CheckVersion=2,Verdict="completedNoTime",CheckedAt=U.Now-50,
                    CompletedAt=U.Now-50,CompletionEstimated=true,Title="old"};
                var group=new CloudTask{Due=due,Tagged=true,Title="group"};
                var active=new CloudTask{Due=due,Tagged=true,RepeatDays=127,Confirmed=true};
                var mixed=new CloudTask{Due=due,Confirmed=true};
                var pending=new CloudTask{Due=due,SubmissionPending=true};
                var draft=new CloudTask{Due=due};
                var edited=new CloudTask{Due=due,PriorDue=due-300,Confirmed=true};
                var manual=new CloudTask{Due=due,Confirmed=true};
                p.Cloud.AddRange(new[]{old,group,active,mixed,pending,draft,edited,manual});
                group.RecordCheck("duplicatesDone");
                active.RecordCheck("completedNoTime");
                mixed.RecordCheck("ambiguous");
                edited.RecordCheck("completedNoTime");
                p.FinishCloud(manual,true);
                p.ArchiveCompleted();p.ArchiveCompleted();
                Ok(p.Log.Count==3 && p.Cloud.Count(x=>x.Archived)==3 && old.Archived && group.Archived && manual.Archived,
                   "verified and manual completion archived once, active and ambiguous remain");
                var held=new Profile();
                var finishedEdit=new CloudTask{Due=due,PriorDue=due+180,Tagged=true,Confirmed=true};
                var futureEdit=new CloudTask{Due=due,PriorDue=U.Now+600,Tagged=true,Confirmed=true};
                var recurringEdit=new CloudTask{Due=due,PriorDue=due+180,PriorDays=1,Tagged=true,Confirmed=true};
                var ambiguousEdit=new CloudTask{Due=due,PriorDue=due+180,Tagged=true,Confirmed=true};
                held.Cloud.AddRange(new[]{finishedEdit,futureEdit,recurringEdit,ambiguousEdit});
                foreach(var t in held.Cloud)t.RecordCheck("completedNoTime");
                ambiguousEdit.RecordCheck("ambiguous");
                held.ArchiveCompleted();held.ArchiveCompleted();
                Ok(finishedEdit.Archived&&held.Log.Count==1&&held.Log[0].Detail.Contains("改期未核实")&&
                   finishedEdit.PriorDue==due+180&&held.Log[0].Ended==0,"completed unconfirmed reschedule leaves pending list once");
                Ok(!futureEdit.Archived&&!recurringEdit.Archived&&!ambiguousEdit.Archived,"future, recurring and ambiguous edits stay pending");
                var item=p.Log.Single(x=>x.Ref==old.Id);
                Ok(item.Ended==0 && item.Started==0 && item.Due==due && item.At==old.CheckedAt && item.Outcome()=="官网已完成" &&
                    item.Account==p.AccountStamp(),"archive does not invent run time or quota result");
                Ok(p.Log.Single(x=>x.Ref==group.Id).Outcome().Contains("多条") && !group.CanSubmit() &&
                    p.Log.Single(x=>x.Ref==manual.Id).Failed,"duplicate warning and manual failure preserved");
                p.Log.Clear();
                p.ArchiveCompleted();
                Ok(p.Log.Count==0,"expired history not recreated from retained metadata");
                var cleaned=new CloudTask{Due=due,Confirmed=true,CleanedAt=U.Now};
                p.Cloud.Add(cleaned);p.ArchiveCompleted();
                Ok(cleaned.Archived && p.Log.Single().Ref==cleaned.Id,"cleaned website metadata produces one history entry");
            }
            static void GuardChecks()
            {
                var old=U.Root;
                try
                {
                    U.Root=Path.Combine(old,"isolated-restart");
                    var cfg=new Config();
                    var a=new Profile{Owner="a",Cached=new Snapshot{Owner="a",LoginHash="login1"}};
                    var b=new Profile{Owner="b",Cached=new Snapshot{Owner="b",LoginHash="login2"}};
                    var due=(U.Now/60+80)*60;
                    a.SaveDraft(null,due,"A",127);
                    b.SaveDraft(null,due,"B",127);
                    cfg.Accounts.Add(a);cfg.Accounts.Add(b);
                    var first=a.Cloud.Single();
                    foreach(string code in new[]{"tag","ambiguous","content","time","collision","reserved","failed","partial","rule","repeat","unreadable","pausedNoTime"})
                    {
                        var test=new CloudTask{Tagged=true};
                        test.RecordCheck(code);
                        Ok(!test.Verified()&&!test.Confirmed&&!test.CanSubmit(),"block unverified "+code);
                    }
                    var past=new CloudTask{Tagged=true,Due=U.Now-120};
                    past.RecordCheck("completedNoTime");
                    Ok(!past.Verified() && past.Confirmed && !past.CanSubmit(),"completed without schedule evidence");
                    cfg.Save();
                    Ok(CloudGuard.Existing(cfg,a,due+86400,0)==first && CloudGuard.Covers(first,due+86400,0) &&
                        CloudGuard.Covers(first,due,31) && !CloudGuard.Covers(first,due+60,31),"daily covers one-shot and weekday, separate minute retained");
                    Ok(!CloudGuard.ScheduledAt(cfg,a,due),"draft does not suppress local activation");
                    Ok(CloudGuard.Reserve(cfg,a,first),"reserve before submitting");
                    Ok(!CloudGuard.Reserve(cfg,a,first),"second click blocked");
                    Ok(CloudGuard.ScheduledAt(cfg,a,due+86400+15)&&!CloudGuard.ScheduledAt(cfg,b,due)&&
                        !CloudGuard.ScheduledAt(cfg,a,due+60),"pending daily occurrence suppresses local light only for same login and minute");
                    var copy=Config.Load();
                    Ok(copy.Accounts[0].Cloud.Single().SubmissionPending,"pending survives process restart");
                    File.WriteAllText(Config.PathName,"{bad");
                    copy=Config.Load();
                    Ok(copy.Paused && !copy.Wake && copy.Accounts.All(p=>p.Cleanup.Mode==2) &&
                        Directory.GetFiles(U.Root,"*.damaged-*").Length==1,"recovery pauses scheduling and cleanup");
                    var recovered=copy.Accounts[0].Cloud.Single();
                    Ok(recovered.SubmissionPending&&!recovered.CanSubmit(),"older backup respects independent submit journal");
                    Ok(CloudGuard.Reserve(cfg,b,b.Cloud.Single()),"independent account may use same time");
                    CloudGuard.NotSent(cfg,b,b.Cloud.Single());
                    Ok(!CloudGuard.HasClaim(b,b.Cloud.Single())&&b.Cloud.Single().CanSubmit(),"explicit non-click permits retry");
                    var alias=new Profile{Owner="alt",Cached=new Snapshot{Owner="alt",LoginHash="login1"}};
                    alias.SaveDraft(null,due+86400,"next day");
                    cfg.Accounts.Add(alias);
                    Ok(!CloudGuard.Reserve(cfg,alias,alias.Cloud.Single()),"shared login weekly overlap blocked");
                    cfg.Accounts.Remove(a);
                    Ok(!CloudGuard.Reserve(cfg,alias,alias.Cloud.Single()),"removed and re-added profile cannot double submit");
                    alias.SaveDraft(alias.Cloud.Single(),due+120,"other");
                    Ok(CloudGuard.Reserve(cfg,alias,alias.Cloud.Single()),"other minute allowed");
                    File.WriteAllText(Config.PathName,"{}");
                    File.WriteAllText(Config.PathName+".bak","{\"Accounts\":[null]}");
                    bool refused=false;
                    try{Config.Load();}catch(Rule){refused=true;}
                    Ok(refused && File.ReadAllText(Config.PathName)=="{}","invalid primary and backup never overwritten");
                }
                finally{U.Root=old;}
            }
            static async Task Check()
            {
                site = U.Root;
                Directory.CreateDirectory(site);
                int reads=0;
                var recovered=await CloudGuard.ReadPreflight(()=>Task.FromResult(++reads==1?"network":"empty"),()=>true);
                Ok(reads==2 && recovered=="empty","temporary network error rechecks only the read-only list");
                foreach(var firstResult in new[]{"empty","absent","found","collision","wrong","ambiguous","identity","login","network","timeout"})
                {
                    reads=0;
                    var verdict=await CloudGuard.ReadPreflight(()=>{reads++;return Task.FromResult(firstResult);},()=>true);
                    Ok(reads==((firstResult=="network"||firstResult=="timeout")?2:1) && verdict==firstResult,
                       "preflight bounded and preserves verdict "+firstResult);
                }
                reads=0;
                var stopped=await CloudGuard.ReadPreflight(()=>{reads++;return Task.FromResult("network");},()=>false);
                Ok(reads==1 && stopped=="network","cancelled creation cannot start another website check");
                ArchiveChecks();
                GuardChecks();
                var executable = Path.Combine(site, "codex.exe");
                File.Copy(Desk.Exe, executable);
                bool rejected=false;
                try { Client.Find(executable); } catch(Rule) { rejected=true; }
                Ok(rejected,"reject renamed unsigned executable");
                File.Copy(Path.Combine(Environment.SystemDirectory,"cmd.exe"),executable,true);
                Ok(!TrustedClient.Valid(executable),"reject signed foreign publisher");
                executable=Desk.Exe;
                var official=Environment.GetEnvironmentVariable("SHIQI_TEST_OFFICIAL");
                if(!String.IsNullOrEmpty(official))
                {
                    string testCliHome=Path.Combine(U.Root,"empty-cli-home");
                    Directory.CreateDirectory(testCliHome);
                    using(var wire=new Wire(Client.Find(official),testCliHome,System.Threading.CancellationToken.None))
                        Ok(true,"signed Codex stdio initialize without account or turn");
                }
                long n = U.Now;
                var leap=new DateTime(2028,2,29,9,58,0);
                Ok(MainWin.RollValue(leap,0,1).Day==28,"leap year coerces day");
                Ok(MainWin.RollValue(new DateTime(2028,1,31),1,1).Day==29,"month-end wheel clamp");
                Ok(MainWin.RollValue(leap,4,2).Minute==0 && MainWin.RollValue(leap,3,-10).Hour==23,"independent cyclic hour and minute wheels");
                var tempOwner=new Profile();
                tempOwner.SaveDraft(null,n+400,"original");
                var original=tempOwner.Cloud.Single();
                tempOwner.SaveDraft(original,n+800,"edited");
                Ok(original.Due==n+800 && original.Title=="edited" && !original.Confirmed && tempOwner.Cloud.Count==1,"silent save and modify same draft");
                bool collision=false;
                try {tempOwner.SaveDraft(null,n+800,"copy");} catch(Rule){collision=true;}
                Ok(collision && tempOwner.Cloud.Count==1,"duplicate drafts refused");
                var stranger=new Profile();
                bool isolatedDraft=false;
                try {stranger.SaveDraft(original,n+1400,"wrong account");} catch(Rule){isolatedDraft=true;}
                Ok(isolatedDraft && stranger.Cloud.Count==0 && original.Due==n+800,"cross account edits refused");
                tempOwner.ConfirmCloud(original);
                bool confirmed=false;
                try {tempOwner.SaveDraft(original,n+1200,"confirmed");} catch(Rule){confirmed=true;}
                Ok(confirmed && original.Due==n+800,"confirmed schedules are not silently rewritten");
                tempOwner.SaveDraft(null,n+1600,"second");
                var sibling=tempOwner.Cloud.Last();
                original.RecordCheck("wrong");
                Ok(!original.Verified() && original.CheckedAt>0 && !sibling.Confirmed,"wrong account cannot verify a sibling");
                original.RecordCheck("found");
                tempOwner.Reschedule(original,n+2000,"revised");
                Ok(original.PriorDue==n+800 && original.Verdict=="" && sibling.Due==n+1600 && original.Tag()!=sibling.Tag(),"isolated registered edit and invalidation");
                original.RecordCheck("found");
                Ok(original.PriorDue==0 && original.Verified() && tempOwner.Log.Count==0,"verified reschedule not logged as a run");
                tempOwner.Cloud.Remove(original);
                Ok(tempOwner.Cloud.Single()==sibling,"delete only selected task");
                var c = new Config { Cli = executable };
                var s = Snapshot.Parse(MapOf(Limits("a", true, true)), "a", "");
                Ok(s.Five.Left == 100 && s.Week.Left == 8 && Engine.Live(s, n),
                   "duration lookup, live with rounded 100%");
                Ok(s.Block(8) != "" && s.Block(7) == "", "weekly threshold");
                var mixed = new Snapshot { Five = s.Five, Week = new WindowData() };
                Ok(!Engine.Live(mixed,n,3) && Engine.Live(mixed,n,2),"weekly reset independent of running five-hour timer");
                Ok(Snapshot.Parse(MapOf(Limits("a", false, false)), "a", "").Block(0) != "",
                   "no ordinary use, no request");
                var profile = Engine.Bind(c, site, s.Owner);
                c.Selected = profile.Id;
                if (Environment.GetEnvironmentVariable("SHIQI_TEST_WAKE") == "1")
                {
                    c.Wake = true;
                    profile.Plans.Add(new Plan { Due = n + 3600 });
                    Desk.Wake(c, a => true, true);
                    Ok(Desk.Registered < 0, "Windows Task Scheduler validates without registering");
                    profile.Plans.Clear();
                    c.Wake = false;
                }
                var plan = new Plan { Kind = 2, Delay = 10, Repeat = true };
                plan.Sync(s, n);
                long due = plan.Due;
                Ok(due == s.Five.Reset + 600, "5h delay +600");
                s.Five.Reset += 18000;
                plan.Sync(s, due - 550);
                Ok(plan.Due == due, "delayed reset retained after edge");
                plan.Advance(due, "sent");
                plan.Sync(s, due);
                Ok(plan.Enabled && plan.Due == due + 18000, "next repeat follows server");
                var week = new Plan { Kind = 3 };
                week.Sync(s, n);
                Ok(week.Due == s.Week.Reset, "week immediate");
                week.Advance(week.Due, "test");
                Ok(!week.Enabled, "only once");
                s.Five.Used = s.Week.Used = 100;
                Ok(s.Target(4) == s.Week.Reset, "both exhausted take later");
                var d = new Plan { Kind = 1, Days = 31, Times = "15:30,08:00" };
                var friday = new DateTime(2026, 12, 18, 15, 30, 0);
                Ok(U.Local(d.Daily(U.Unix(friday))) == friday.Date.AddDays(3).AddHours(8),
                   "weekdays and sorted times");
                var stale = new Plan {Kind=1,Times="14:30,15:11,17:45",Days=31,Due=U.Unix(friday.AddDays(-4))};
                stale.CatchUp(U.Unix(friday), 60);
                Ok(stale.Due == U.Unix(friday.Date.AddHours(15).AddMinutes(11)), "newest missed slot survives several days offline");
                stale.Advance(U.Unix(friday),"done");
                Ok(stale.Due == U.Unix(friday.Date.AddHours(17).AddMinutes(45)), "coalesced slot does not replay");
                stale.Due=U.Unix(friday.AddDays(-7));stale.CatchUp(U.Unix(friday),0);
                Ok(stale.Due==U.Unix(friday.AddDays(-7)), "zero catch-up skips older missed times");
                stale.Times="23:55,07:30";stale.CatchUp(U.Unix(friday.Date.AddDays(1).AddMinutes(14)),25);
                Ok(stale.Due==U.Unix(friday.Date.AddHours(23).AddMinutes(55)),"weekday catchup crosses midnight");
                var both = new Plan{Kind=4,Anchor=n-10,Due=n-10,Checks=2};
                both.Sync(s,n);
                Ok(both.Due==s.Week.Reset && both.Checks==0,"newly exhausted second limit postpones both-ready trigger");
                Ok(Snapshot.Masked("testuser@example.org")=="t•••r" && Snapshot.Masked("")=="已登录","account display avoids full email");
                d.Start = "22:00";
                d.End = "06:00";
                Ok(U.Local(d.AllowedTime(U.Unix(friday))) == friday.Date.AddHours(22), "night range");
                foreach (string status in new[] { "interrupted", "completed", "inProgress" })
                    Ok(!Pending.Quota(
                           MapOf(new { status = status, error = new { codexErrorInfo = "usageLimitExceeded" } })),
                       "ignore " + status);
                foreach (string err in new[] { "network", "429", "capacity", "timeout", "approval required" })
                    Ok(!Pending.Quota(MapOf(new { status = "failed", error = new { message = err } })),
                       "ignore " + err);
                profile.Plans.Add(plan);
                var b = Engine.Bind(c, site, "b111111");
                Ok(b.Plans.Count == 0 && Engine.Bind(c, site, s.Owner).Id == profile.Id,
                   "account isolation and return");
                var now = new Plan { Kind = 0, Due = n - 5000 };
                profile.Plans.Add(now);
                Ok(CodexDesktop.IsApp(@"C:\Program Files\WindowsApps\OpenAI.Codex_26.12_x64__demo\app\ChatGPT.exe",false,"") &&
                   CodexDesktop.IsApp(@"C:\Program Files\Codex\Codex.exe",true,"Codex"), "desktop package and standalone app recognized");
                Ok(!CodexDesktop.IsApp(@"D:\OpenAI\Codex\bin\123\codex.exe",true,"Codex") &&
                   !CodexDesktop.IsApp(@"D:\OpenAI.ChatGPT_1\app\ChatGPT.exe",true,"ChatGPT"),"CLI and unrelated chat apps are not desktop Codex");
                var queueOwner=new Profile();
                var firstJob=new Pending{Thread="1",Turn="a",Checked=true};
                var nextJob=new Pending{Thread="2",Turn="b",Checked=true};
                queueOwner.Queue.AddRange(new[]{nextJob,firstJob});
                var batch=new Plan{Action=1,Batch=new List<string>{firstJob.Key(),nextJob.Key()}};
                Ok(Engine.Pick(queueOwner,batch).SequenceEqual(new[]{nextJob,firstJob}),"batch follows current priority");
                nextJob.Ignore(true);
                Engine.Merge(queueOwner,new List<Pending>{new Pending{Thread="1",Turn="a"},new Pending{Thread="2",Turn="b"},new Pending{Thread="3",Turn="c"}});
                Ok(queueOwner.Queue.First().Ignored && !queueOwner.Queue.First().Checked &&
                   Engine.Pick(queueOwner,batch).Single().Thread=="1","rescans preserve order, ignore, exclude new tasks");
                Ok(Engine.Pick(queueOwner,new Plan{Action=1,Thread="2",Turn="b"}).Count==0 &&
                    Engine.Pick(queueOwner,new Plan{Action=2}).Single().Thread=="1","ignored task excluded from bound and smart plans");
                queueOwner.Queue.First().Ignore(false);
                Ok(Engine.Pick(queueOwner,batch).Count==2,"restore keeps original priority");
                var engine = new Engine(c);
                var oldDir=Path.Combine(U.Root,"storage-fixture");
                Directory.CreateDirectory(oldDir);
                File.WriteAllText(Path.Combine(oldDir,"sample"),"中文");
                var moved=Storage.Transfer(oldDir,U.Root);
                Ok(File.ReadAllText(Path.Combine(moved,"sample"))=="中文"&&Directory.Exists(oldDir),"verified storage transfer preserves original");
                Ok(Storage.Transfer(oldDir,U.Root)!=moved,"existing storage target not overwritten");
                bool nested=false;
                try{Storage.Transfer(oldDir,oldDir);}catch(Rule){nested=true;}
                Ok(nested,"nested destination rejected");
                engine.DesktopRunning=()=>true;
                File.WriteAllText(Flag("account"), "a");
                File.WriteAllText(Flag("offline-scan"),"");
                await engine.ScanLocal();
                Ok(profile.Queue.Count==1 && !engine.Online(profile),"local queue scans without login or quota");
                File.Delete(Flag("offline-scan"));
                await engine.Refresh(site, true, true);
                Ok(engine.Online(profile) && !now.Enabled && !File.Exists(Flag("sent")), "expired run skipped");
                var j = profile.Queue.Single();
                Ok(!j.Checked && Engine.Pick(profile, new Plan { Action = 1 }).Count == 0, "no implicit consent");
                j.Checked = true;
                File.WriteAllText(Flag("switch"), "");
                await engine.Run(profile, new Plan(), true);
                Ok(!File.Exists(Flag("sent")), "switch inside submission blocked");
                await engine.Refresh(site, true);
                Ok(engine.Selected.Id != profile.Id && !engine.Online(profile), "switch detected");
                var switched = engine.Selected;
                Ok(Object.ReferenceEquals(profile.Queue,switched.Queue)&&switched.Queue.Single().Checked,
                   "account switch preserves shared queue and selection");
                Ok(engine.Runner(profile)==switched,"pinned view resolves active runner");
                var moving=new Plan{Action=1,Thread=j.Thread,Turn=j.Turn,FollowResume=true,Enabled=false};
                profile.Plans.Add(moving);
                await engine.Refresh(site,true);
                Ok(switched.Plans.Contains(moving)&&!profile.Plans.Contains(moving),"bound resume follows login");
                switched.Plans.Remove(moving);
                switched.Queue.Single().Ignore(true);
                Ok(profile.Queue.Single().Ignored,"ignore is global");
                switched.Queue.Single().Ignore(false);profile.Queue.Single().Checked=true;
                engine.Save();
                engine.SelectProfile(profile,false);
                var fresh = new Engine(Config.Load());
                await fresh.Refresh(site,true);
                Ok(fresh.Selected.Id==profile.Id && !fresh.Online(fresh.Selected),"pinned inactive account survives restart");
                fresh.SelectProfile(fresh.Selected,true);
                Ok(fresh.Selected.Id==switched.Id && fresh.Online(fresh.Selected),"follow login selects active owner");
                var isolated = new Plan{Kind=0,Due=U.Now};
                fresh.Data.Accounts.First(x=>x.Id==profile.Id).Plans.Add(isolated);
                await fresh.Refresh(site,false,true);
                Ok(isolated.Enabled && !File.Exists(Flag("sent")), "never schedule inactive account");
                fresh.DesktopRunning=()=>true;
                File.Delete(Flag("switch"));
                var activeRunner=await fresh.RefreshRunner(fresh.Data.Accounts.First(x=>x.Id==profile.Id));
                var resumeOther=new Plan{Action=1,Thread=j.Thread,Turn=j.Turn};
                File.WriteAllText(Flag("zero"),"");
                await fresh.Run(activeRunner,resumeOther,true);
                Ok(!File.Exists(Flag("sent"))&&activeRunner.Queue.Count==1,"exhausted new login stops without consuming queue");
                File.Delete(Flag("zero"));
                await fresh.Run(activeRunner,resumeOther,true);
                Ok(activeRunner.Id==switched.Id&&File.ReadAllLines(Flag("sent")).Single()=="local-test"&&activeRunner.Queue.Count==0,
                   "new login resumes original local thread exactly once");
                File.Delete(Flag("sent"));File.Delete(Flag("live"));
                Ok(new Profile{Name="当前账号",Owner=profile.Owner}.DisplayName()!="当前账号","old default label converted to stable short ID");
                File.Delete(Flag("switch"));
                File.WriteAllText(Flag("account"), "a");
                await engine.Refresh(site, true);
                Ok(engine.Selected.Id == profile.Id && profile.Queue.Single().Checked, "restore same consent only");
                File.WriteAllText(Flag("nomodel"), "");
                await engine.Run(profile, new Plan(), true);
                Ok(!File.Exists(Flag("sent")), "no costly fallback");
                File.Delete(Flag("nomodel"));
                engine.DesktopRunning=()=>false;
                var wake = new Plan { Kind = 0, Due = U.Now,Action=1,Batch=new List<string>{profile.Queue.Single().Key()} };
                profile.Plans.Add(wake);
                c.Paused = true;
                await engine.Refresh(site, false, true);
                Ok(wake.Enabled && !File.Exists(Flag("sent")), "pause");
                c.Paused = false;
                await engine.Refresh(site, false, true);
                Ok(File.Exists(Flag("sent")) && File.ReadAllLines(Flag("sent")).Single() == "light" &&
                       !wake.Enabled,
                   "single scheduled light request");
                Ok(profile.Queue.Single().Checked && profile.Log.First().What=="轻量激活" &&
                    profile.Log.First().Detail.Contains("桌面端未运行"),"closed desktop sends light once and leaves queue untouched");
                engine.DesktopRunning=()=>true;
                Ok(profile.Log.Any(z => z.Detail.Contains("55")), "token event");
                profile.LastSent = 0;
                await engine.Run(profile, new Plan(), true);
                Ok(File.ReadAllLines(Flag("sent")).Length == 1, "do not repeat active window");
                await CheckFallback(engine,profile);
                CheckRetention();
                File.WriteAllText(Flag("done"), "");
                await engine.Run(profile, new Plan { Action = 1 }, true);
                Ok(File.ReadAllLines(Flag("sent")).Length == 1, "no stale resumes");
                File.Delete(Flag("done"));
                await engine.Run(profile, new Plan { Action = 2 }, true);
                Ok(File.ReadAllLines(Flag("sent")).Last() == "local-test" && profile.Queue.Count == 0,
                   "smart resume, no extra wake");
                var saved = Config.Load();
                Ok(saved.Accounts.Count == 3 && saved.Accounts.First().Plans.Last().Enabled == false,
                   "atomic persistence");
                var deferred = new Plan { Kind = 2, Anchor = U.Now - 1, Due = U.Now - 1 };
                profile.Plans.Add(deferred);
                File.WriteAllText(Flag("block"), "");
                await engine.Refresh(site, false, true);
                Ok(deferred.Enabled && deferred.Checks == 1 && deferred.RetryAt > U.Now,
                   "stale server read rechecks before consuming slot");
                File.Delete(Flag("block"));
                deferred.RetryAt = 0;
                await engine.Refresh(site, false, true);
                Ok(!deferred.Enabled && File.ReadAllLines(Flag("sent")).Length == 2,
                   "recovery does not duplicate an active window");
                var copy = new Profile { Owner = profile.Owner, LastSent = U.Now };
                c.Accounts.Add(copy);
                profile.LastSent = 0;
                File.Delete(Flag("live"));
                await engine.Run(profile, new Plan(), true);
                Ok(File.ReadAllLines(Flag("sent")).Length == 2, "same login in two homes deduplicates");
                var item = new Pending { Thread = "A", Turn = "old", Checked = true };
                profile.Queue.Add(item);
                Engine.Merge(profile, new List<Pending> { new Pending { Thread = "A", Turn = "new" } });
                Ok(!profile.Queue.First().Checked, "new interruption requires new consent");
                Ok(Engine.Pick(profile, new Plan { Action = 1, Thread = "A", Turn = "old" }).Count == 0,
                   "stale turn id never matches new one");
                Ok(!Pending.Quota(
                       MapOf(new { status = "failed", error = new { codexErrorInfo = "apiKeySpendLimitExceeded",
                                                                    message = "usage_limit_reached" } })),
                   "ignore non-plan errors");
                File.WriteAllText(Flag("mid-scan"),"");
                await engine.Refresh(site,true,true);
                Ok(!engine.Online(profile) && profile.Queue.Count==1 && profile.Queue[0].Thread=="A","account changed during scan discards incoming queue");
                File.Delete(Flag("mid-scan"));
                File.WriteAllText(Flag("account"),"a");
                await engine.Refresh(site,true);
                Ok(engine.Online(profile)&&profile.Queue.Single().Thread=="local-test","queue refreshed after recovery");
                var skipped = new Plan { Kind = 2, Days = 31, Start = "08:00", End = "18:00" };
                Ok(U.Local(skipped.AllowedTime(U.Unix(friday.AddDays(1)))) == friday.Date.AddDays(3).AddHours(8),
                   "weekend deferral");
                c.Accounts.Remove(copy);
                copy.LastSent = 0;
                File.WriteAllText(Flag("live"),"");
                await engine.Refresh(site);
                var latest = engine.View(profile);
                var defaults=U.Json().Deserialize<Profile>("{}");
                Ok(defaults.ResetDelay(2)==5 && defaults.ResetDelay(3)==5,"legacy profiles retain both defaults");
                defaults.RememberDelay(2,0);
                defaults.RememberDelay(3,1440);
                defaults.RememberDelay(2,-1);
                defaults.RememberDelay(3,1441);
                defaults.RememberDelay(4,22);
                Ok(defaults.ResetDelay(2)==0 && defaults.ResetDelay(3)==1440 && defaults.ResetDelay(4)==5,"independent valid reset delays");
                Ok(Snapshot.Suggest(latest,owner:defaults).Due==latest.Five.Reset,"zero delay five-hour suggestion");
                var normal = Snapshot.Suggest(latest);
                Ok(normal.Kind==2 && normal.Delay==5 && !normal.Repeat && normal.Due==latest.Five.Reset+300, "default 5h reset +5");
                var expired = new Snapshot{Five=new WindowData{Reset=U.Now-400}};
                Ok(Snapshot.Suggest(expired).Due==0,"expired snapshot does not invent a date");
                File.WriteAllText(Flag("block"),"");
                File.WriteAllText(Flag("zero"),"");
                File.WriteAllText(Flag("reject"),"");
                await engine.Refresh(site);
                latest=engine.View(profile);
                Ok(Snapshot.Suggest(latest,owner:defaults).Due==latest.Week.Reset+86400,"weekly suggestion uses its own delay");
                var proposed = Snapshot.Suggest(latest);
                Ok(proposed.Kind==3 && proposed.Due==latest.Week.Reset+300 && !proposed.Repeat,"empty week defaults to weekly +5");
                var locked=new Plan{Kind=2,Anchor=n+1290,Due=n+1590,Delay=5};
                locked.Sync(latest,n);
                Ok(locked.Due==n+1590,"empty week preserves scheduled five-hour activation time");
                Ok(!latest.ZeroAttempt(false) && latest.ZeroAttempt(true),"zero exception only for schedule");
                latest.Credits=true;
                Ok(!latest.ZeroAttempt(true),"no zero attempt with extra credits");
                latest.Credits=false;
                profile.LastSent=0;
                await engine.Run(profile,new Plan(),true);
                await engine.Run(profile,new Plan{Action=1},true);
                Ok(File.ReadAllLines(Flag("sent")).Length==2,"zero never bypasses manual or resume guards");
                var fiveSlot = new Plan { Title="EmptyFive", Kind=2, Anchor=U.Now-301, Due=U.Now-1, Delay=5 };
                profile.Plans.Add(fiveSlot);
                await engine.Refresh(site,false,true);
                Ok(File.ReadAllLines(Flag("sent")).Length==3 && !fiveSlot.Enabled &&
                    profile.Log.Any(l=>l.Failed && l.Detail.Contains("EmptyFive") && l.Detail.Contains("额度耗尽")),
                    "zero 5h sends once and records actual quota rejection");
                await engine.Refresh(site,false,true);
                Ok(File.ReadAllLines(Flag("sent")).Length==3 && !Config.Load().Accounts.First(x=>x.Id==profile.Id).Plans.Last().Enabled,
                    "rejected slot stays consumed on disk");
                profile.LastSent=0;
                var weeklySlot = new Plan { Title="EmptyWeek", Kind=3, Anchor=U.Now-301, Due=U.Now-1, Delay=5, Repeat=true };
                profile.Plans.Add(weeklySlot);
                await engine.Refresh(site,false,true);
                await engine.Refresh(site,false,true);
                Ok(File.ReadAllLines(Flag("sent")).Length==4 && weeklySlot.Enabled && weeklySlot.Due>U.Now &&
                    profile.Log.Any(l=>l.Failed && l.Detail.Contains("EmptyWeek")), "weekly repeat failure only re-arms next reset");
                profile.LastSent=0;
                File.Delete(Flag("reject"));
                var success = new Plan { Title="Accepted", Kind=3, Anchor=U.Now-301, Due=U.Now-1, Delay=5 };
                profile.Plans.Add(success);
                await engine.Refresh(site,false,true);
                Ok(File.ReadAllLines(Flag("sent")).Length==5 && !success.Enabled &&
                    profile.Log.Any(l=>!l.Failed && l.Detail.Contains("Accepted") && l.Detail.Contains("轻量请求完成")),
                    "accepted zero request logged without retries");
                var draft = new CloudTask{Title="draft", Due=U.Now-1200};
                profile.Cloud.Add(draft);
                profile.Remember(engine.View(profile));
                Ok(draft.Observation=="","cloud draft never treated as scheduled");
                profile.ConfirmCloud(draft);
                await engine.Refresh(site,false,true);
                await engine.Refresh(site,false,true);
                Ok(profile.Log.Count(l=>l.What.Contains("云端核对"))==0 && draft.Result=="" &&
                    File.ReadAllLines(Flag("sent")).Length==5,"cloud status unverified, never replay locally");
                Ok(draft.Observation.Contains("未检测到") && !profile.Log.Any(l=>l.What.Contains("未能验证")),"window checks stay on task only");
                Ok(profile.Log.Count==5 && profile.Log.All(l=>l.Started>0 && l.Ended>=l.Started && !l.Running && l.Account!=""),
                   "one detailed row per sent request only");
                var migrated=new Profile{Owner="ABCDEF",Name="test"};
                foreach(var name in new[]{"计划已启用","账号切换","云端核对 · 未能验证","已手动确认创建","保存云端草稿","修改云端草稿","刷新失败","轻量激活","准备提交","未完成","已提交","跳过"})
                    migrated.Log.Add(new Entry{What=name,At=n});
                migrated.MigrateLog();migrated.MigrateLog();
                Ok(migrated.Log.Count==2 && migrated.Log[0].Started==0 && migrated.Log.Last().What=="未完成","legacy filter and unknown time");
                var interrupted=migrated.BeginRun("run","轻量激活",U.Luna,0,true);
                migrated.MigrateLog();
                Ok(interrupted.Unknown && !interrupted.Running && interrupted.Outcome()=="结果未知","interrupted result never appears successful");
                var seen = new CloudTask{Title="observed", Due=U.Now-1300, Confirmed=true};
                profile.Cloud.Add(seen);
                profile.Remember(new Snapshot{Owner=profile.Owner,Five=new WindowData{Used=0,Reset=seen.Due+18000},At=U.Now});
                Ok(seen.Result=="" && seen.Observation.Contains("新窗口"),"window observation is not proof of cloud success");
                profile.Cloud.Remove(seen);
                profile.Remember(latest);
                profile.FinishCloud(draft,true);
                Ok(profile.Log.First().Failed && draft.Result=="失败","manual website failure recorded");
                engine.Save();
                var round=Config.Load();
                var offline=round.Accounts.Single(x=>x.Id==profile.Id);
                var restarted=new Engine(round);
                Ok(restarted.View(offline).WeekEmpty() && !restarted.Online(offline) && offline.Cloud.Single().Result=="失败",
                    "cached weekly zero & cloud list available before login");
                Ok(!File.ReadAllText(Config.PathName).Contains("probe@invalid") && restarted.View(offline).Email=="",
                    "full login email never cached");
                var prepared=Snapshot.Suggest(restarted.View(offline));
                offline.Plans.Add(prepared);
                restarted.SelectProfile(offline,false);
                File.WriteAllText(Flag("account"),"other");
                await restarted.Refresh(site,false,true);
                Ok(restarted.Selected==offline && !restarted.Online(offline) && prepared.Due>U.Now &&
                    round.Accounts.Where(z=>z!=offline).All(z=>z.Cloud.Count==0 && !z.Plans.Contains(prepared)),
                    "offline scheduled plan and cloud result stay with owner");
                var removalData=new Config {Cli=executable};
                var first=new Profile{Name="first", Home=site};
                removalData.Accounts.Add(first);
                removalData.Selected=first.Id;
                var removal=new Engine(removalData);
                File.WriteAllText(Flag("account"),"first");
                await removal.Refresh(site);
                first.Cloud.Add(new CloudTask {Title="test draft",Due=U.Now+600});
                first.Plans.Add(new Plan { Title="removed job",Due=U.Now+900 });
                var second=Engine.Bind(removalData,site,U.Hash("second|second"));
                second.Cloud.Add(new CloudTask{ Title="retained",Due=U.Now+1200 });
                removal.Jobs[first.Id]=new CancellationTokenSource();
                bool deletingBusy=false;
                try { removal.RemoveProfile(first); } catch(Rule) { deletingBusy=true; }
                Ok(deletingBusy && removalData.Accounts.Count==2,"protect executing account");
                removal.Jobs[first.Id].Dispose();
                removal.Jobs.Remove(first.Id);
                removal.RemoveProfile(first);
                Ok(removal.Selected==second && removalData.Accounts.Count==1 &&
                    second.Cloud.Single().Title=="retained" && !removal.Views.ContainsKey(first.Id) &&
                    !removal.Current.ContainsKey(site),"delete first profile with selection and cache cleanup");
                var again=new Engine(Config.Load());
                await again.Refresh(site);
                Ok(again.Data.Accounts.Count==1 && !again.Online(again.Selected) &&
                    again.Errors[site]==Engine.ExcludedLogin,"deleted login stays excluded on shared directory after restart");
                await again.Refresh(site,false,false,true);
                Ok(again.Data.Accounts.Count==2 && again.Online(again.Selected) && again.Selected.Owner==first.Owner &&
                    again.Selected.Cloud.Count==0 && again.Selected.Plans.Count==0,"explicit reconnect without stale plans");
                again.RemoveProfile(again.Data.Accounts.First());
                Ok(again.Online(again.Selected) && again.Data.Accounts.Count==1,"removing inactive profile keeps live profile");
                again.RemoveProfile(again.Selected);
                var last=new Engine(Config.Load());
                await last.Refresh(site);
                Ok(last.Data.Accounts.Count==0 && last.Selected.Id=="" && last.Data.Selected=="" &&
                    File.ReadAllText(Flag("account"))=="first","delete last profile survives restart, login retained");
            }
            static void CheckRetention()
            {
                var a=new Profile{Owner="one",Cached=new Snapshot{Owner="one",LoginHash="test"}};
                long now=U.Now;
                Func<long,CloudTask> add=age=>{
                    var t=new CloudTask{Due=now-age-90,CompletedAt=now-age,Tagged=true,Confirmed=true};
                    a.Cloud.Add(t); t.MarkSubmitted(a);return t;
                };
                var first=add(5*86400);
                var second=add(3*86400);
                var young=add(3*86400-1);
                var recent=add(15);
                var alien=add(600000);alien.ForgetSubmission();
                var draft=add(600000);draft.Confirmed=false;
                var other=new Profile{Owner="two",Cached=new Snapshot{Owner="two",LoginHash="test2"}};
                var changed=add(600000);changed.Due++;
                var complete=a.Cloud.ToList();
                Ok(a.Cleanup.Select(a,complete,now).SequenceEqual(new[]{first,second}),"default 72 hours, exact boundary, preserve unknown origin/draft/edited");
                Ok(!first.OwnedBy(other),"cross-account cleanup blocked");
                a.Cleanup.Mode=1;a.Cleanup.Keep=2;
                Ok(a.Cleanup.Select(a,complete,now).SequenceEqual(new[]{first,second}) && other.Cleanup.Mode==0,"keep latest two, account settings independent");
                complete.Remove(first);
                Ok(a.Cleanup.Select(a,complete,now).Single()==second,"only currently observed completed records eligible");
                second.CleanedAt=now;
                Ok(a.Cleanup.Select(a,complete,now).Count==0,"cleaned entries excluded");
                a.Cleanup.Mode=2; a.Cleanup.Keep=1;
                Ok(!a.Cleanup.Select(a,complete,now).Any(),"disabled cleanup");
                a.Cleanup.Mode=1;a.Cleanup.Keep=0;
                Ok(!a.Cleanup.Select(a,complete,now).Any(),"invalid keep count fails closed");
                a.Cleanup.Keep=1;
                a.Cloud.Add(new CloudTask{Id=young.Id});
                Ok(!a.Cleanup.Select(a,complete,now).Any(),"duplicate local identity blocked");
                var round=U.Json().Deserialize<Profile>(U.Json().Serialize(a));
                Ok(round.Cleanup.Keep==1 && round.Cloud.First().OwnedBy(round),"cleanup proof survives reload");
                a.Cached.LoginHash="changed";
                Ok(!recent.OwnedBy(a),"changed web identity excluded");
            }
            static async Task CheckFallback(Engine engine,Profile p)
            {
                var j=p.Queue.Single();
                var original=File.ReadAllText(Flag("sent"));
                var originalLog=p.Log.ToList();
                Func<int> countSent=()=>File.Exists(Flag("sent"))?File.ReadAllLines(Flag("sent")).Length:0;
                var plan=new Plan{Action=1,Thread=j.Thread,Turn=j.Turn};
                engine.DesktopRunning=()=>false;
                await engine.Run(p,plan,true);
                Ok(countSent()==1 && p.Queue.Single()==j,"closed + live window does not send");
                File.Delete(Flag("live"));
                j.Ignore(true);
                await engine.Run(p,plan,true);
                Ok(countSent()==1,"closed + ignored single job cannot trigger light");
                j.Ignore(false);j.Checked=true;
                p.LastSent=U.Now;
                await engine.Run(p,plan,true);
                Ok(countSent()==1,"closed + duplicate suppression");
                p.LastSent=0;
                File.WriteAllText(Flag("block"),"");
                await engine.Run(p,plan,true);
                Ok(countSent()==1,"closed + quota blocked");
                File.Delete(Flag("block"));
                File.WriteAllText(Flag("switch"),"");
                await engine.Run(p,plan,true);
                Ok(countSent()==1 && p.Queue.Single()==j,"closed + switch at preflight prevents submission");
                File.Delete(Flag("switch"));File.WriteAllText(Flag("account"),"a");
                var later=new Pending{Thread="later",Turn="second",Checked=true};
                p.Queue.Add(later);
                var minute=(U.Now/60)*60;
                var guardTask=new CloudTask{Due=minute,Confirmed=true,Tagged=true,RepeatDays=127};
                p.Cloud.Add(guardTask);
                engine.DesktopRunning=()=>false;
                foreach(int action in new[]{0,1})
                {
                    File.Delete(Flag("sent"));p.LastSent=0;
                    var local=new Plan{Action=action,Due=minute+5};
                    p.Plans.Add(local);
                    await engine.Run(p,local,false);
                    Ok(local.Last.Contains("云端激活") && !local.Enabled && countSent()==0 && p.Queue.Contains(j),
                       "same-minute cloud suppresses local and preserves queue "+action);
                    p.Plans.Remove(local);
                }
                p.Cloud.Remove(guardTask);
                foreach(int step in new[]{1,2,3})
                {
                    p.LastSent=0;int checks=0;
                    engine.DesktopRunning=()=>++checks<step;
                    File.Delete(Flag("live"));File.Delete(Flag("sent"));
                    var scheduled=new Plan{Action=1,Due=U.Now,Batch=new List<string>{j.Key(),later.Key()}};
                    p.Plans.Add(scheduled);
                    await engine.Run(p,scheduled,false);
                    Ok(checks==step && countSent()==1 && File.ReadAllLines(Flag("sent")).Single()=="light" &&
                        !scheduled.Enabled && p.Queue.SequenceEqual(new[]{j,later}) && j.Checked && later.Checked &&
                        !p.Log.First().Failed && p.Log.First().What=="轻量激活","single fallback, no queue loss at desktop check "+step);
                    p.Plans.Remove(scheduled);
                }
                p.LastSent=0;File.Delete(Flag("live"));File.Delete(Flag("sent"));
                engine.DesktopRunning=()=>countSent()==0;
                await engine.Run(p,new Plan{Action=1},true);
                Ok(countSent()==1 && File.ReadAllLines(Flag("sent")).Single()=="local-test" && p.Queue.Single()==later,
                    "desktop exits after first resume, no additional light, preserve rest");
                engine.DesktopRunning=()=>true;
                var extra=p.Log.Except(originalLog).ToList();
                Ok(extra.Count==4 && extra.Count(x=>x.What=="轻量激活")==3 && extra.Count(x=>x.What=="任务续跑")==1 &&
                    extra.All(x=>x.Ended>=x.Started && x.Started>0 && !x.Running && !x.Failed),"exactly one log per extra test request");
                p.Log=originalLog;
                p.Queue.Clear();p.Queue.Add(j);p.LastSent=0;
                File.WriteAllText(Flag("sent"),original);
                File.WriteAllText(Flag("live"),"");
            }
            [STAThread]
            public static int Main(string[] args)
            {
                if (args.Contains("app-server"))
                {
                    Fake();
                    return 0;
                }
                U.Root = Path.Combine(Path.GetTempPath(), "ShiQiTests-" + Guid.NewGuid().ToString("N"));
                int code = 0;
                Ok(MainWin.UsagePage("https://chatgpt.com/settings/usage?tab=limits#top")&&MainWin.UsagePage("https://chatgpt.com/codex/settings/usage/")&&
                    !MainWin.UsagePage("https://chatgpt.com.example.com/settings/usage")&&!MainWin.UsagePage("http://chatgpt.com/settings/usage")&&
                    !MainWin.UsagePage("https://chatgpt.com/settings/usage/other"),"usage URL allows parameters, exact host and path only");
                var acct=new Profile{Owner="test",FiveDelay=9,WeekDelay=7};
                var creating=new CloudTask{Tagged=true,SubmissionPending=true,Due=U.Now+7200};
                acct.Cloud.Add(creating);
                var change=new AfterCreate{Owner=acct.Owner,Id=creating.Id,Due=creating.Due+3600,Original=creating.Due};
                creating.Then=change;
                var persisted=U.Json().Deserialize<Profile>(U.Json().Serialize(acct));
                var pending=persisted.Cloud.Single();
                Ok(pending.Then.Matches(persisted,pending)&&!pending.Then.Ready(persisted,pending),"post-submit intent persists without premature action");
                pending.RecordCheck("wrong");
                Ok(!pending.Then.Ready(persisted,pending),"wrong login blocks queued edit");
                pending.RecordCheck("ambiguous");
                Ok(!pending.Then.Ready(persisted,pending),"ambiguous receipt cannot change cloud task");
                pending.RecordCheck("found");
                Ok(pending.Then.Ready(persisted,pending),"matching receipt releases edit");
                pending.Then.Delete=true;
                Ok(pending.Then.Ready(persisted,pending),"matching receipt releases delete");
                pending.Due++;
                Ok(!pending.Then.Ready(persisted,pending),"changed time invalidates deferred operation");
                pending.Due--;pending.RecordCheck("done");
                Ok(!pending.Then.Ready(persisted,pending),"completed task never deleted through pending action");
                acct.Cloud.Clear();
                Ok(U.Json().Deserialize<Config>("{}").SyncOnOpen&&!U.Json().Deserialize<Config>("{\"SyncOnOpen\":false}").SyncOnOpen,"auto-sync defaults on, respects opt-out");
                var now=U.Now;
                var expired=new Snapshot{Owner=acct.Owner,Five=new WindowData{Reset=now-3600},Week=new WindowData{Reset=now-7200}};
                var act=new Entry{Source="云端 · 官网核验",What="轻量激活",WebStatus="官网已完成",At=now,Due=now-1800};
                acct.Log.Add(act);
                var proposed=Planning.View(acct,expired,now);
                Ok(proposed.Target(2)==act.Due+18000&&proposed.Target(3)==act.Due+604800,"verified activation time, not check time");
                Ok(expired.Target(2)<now&&Snapshot.Suggest(proposed,owner:acct).Delay==9,"suggest only, independent delay");
                Ok(Planning.View(new Profile{Owner="other"},expired,now)==null,"wrong profile rejected");
                act.Failed=true;
                Ok(Planning.View(acct,expired,now)==expired,"ignore failed runs");
                act.Failed=false;act.Due=now-20000;
                Ok(Planning.View(acct,expired,now).Target(2)<now,"never roll an expired five hour window");
                act.Due=now-300;expired.Five.Reset=now+50;
                Ok(Planning.View(acct,expired,now).Target(2)==now+50,"prefer synced reset");
                act.WebStatus="已完成 · 同编号多条";
                Ok(Planning.View(acct,expired,now)==expired,"ignore ambiguous activations");
                string json = "{\"tag_name\":\"v1.10.0\",\"assets\":[{\"name\":\"CodexQuotaScheduler-1.10.0-Windows.zip\"}]}";
                Ok(System.Net.ServicePointManager.SecurityProtocol == (System.Net.SecurityProtocolType)0, "use system TLS defaults for GitHub");
                Ok(Releases.ReadVersion(json) > new Version(1,9,0), "numeric version comparison");
                foreach (var invalid in new[] {json.Replace("Windows.zip","Android.apk"),json.Replace("v1.10.0","v1.10.0-beta"),json.Insert(1,"\"prerelease\":true,"),json.Insert(1,"\"draft\":true,")})
                {
                    bool rejected=false;
                    try { Releases.ReadVersion(invalid); } catch (FormatException) { rejected=true; }
                    Ok(rejected,"unsupported release rejected");
                }
                Dispatcher.CurrentDispatcher.InvokeAsync(async delegate {
                    try
                    {
                        var policy=new CleanPolicy{DeleteChats=true,ChatMinute=300};
                        var when=U.Now-((U.Local(U.Now).Hour*60+U.Local(U.Now).Minute)-300)*60;
                        Ok(!policy.ChatDue(when-60)&&policy.ChatDue(when),"daily chat boundary");
                        var chatsPolicy=new CleanPolicy();
                        Ok(!chatsPolicy.ChatDue(when),"no timer before cloud save");
                        chatsPolicy.OnCloudSaved();
                        Ok(chatsPolicy.ChatDue(when),"cloud save queues chat cleanup");
                        var duplicate="SQ-123456ABCD@/c/00000000-0000-4000-8000-00000000000";
                        var orphanOwner=new Profile();var chatRows=chatsPolicy.Inventory(orphanOwner,duplicate+"1,"+duplicate+"2",when);
                        Ok(chatRows.Length==2&&chatRows.All(x=>x.Strict),"missing local and duplicate require task proof");
                        Ok(chatsPolicy.SelectChats(chatRows,when+86400).Length==0&&chatsPolicy.SelectChats(chatRows,when+86401).Length==2,"strict age boundary");
                        Ok(chatsPolicy.Inventory(orphanOwner,duplicate+"1",when+1).Single().At==when,"retain first seen by conversation");
                        var disabled=new CleanPolicy{DeleteChats=false,ChatMinute=-1,ChatCheck=when};
                        disabled.UpgradeChats();disabled.OnCloudSaved();Ok(!disabled.ChatDue(when),"preserve disabled");
                        chatsPolicy.ChatMinute=300;chatsPolicy.ChatWeekday=(int)U.Local(when).DayOfWeek;
                        Ok(chatsPolicy.ChatDue(when)&&!chatsPolicy.ChatDue(when+86400),"weekday guard");
                        policy.ChatCheck=when;
                        Ok(!policy.ChatDue(when+60)&&policy.ChatDue(when+90000),"daily chat runs once");
                        var recent=new CleanPolicy.ChatRow{At=when};var oldChat=new CleanPolicy.ChatRow{At=when-4*86400};
                        var rows=new[]{oldChat,recent};
                        policy.ChatRetention=1;
                        Ok(policy.SelectChats(rows,when).Single()==oldChat,"age retention");
                        policy.ChatRetention=2;policy.ChatCount=1;
                        Ok(policy.SelectChats(rows,when).Single()==oldChat,"retain newest");
                        policy.DeleteChats=false;
                        Ok(!policy.ChatDue(when+90000)&&policy.SelectChats(rows,when).Length==0,"chat cleanup opt-out");
                        await Check();
                        Console.WriteLine(count + " checks");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(ex);
                        code = 1;
                    }
                    finally
                    {
                        Dispatcher.CurrentDispatcher.InvokeShutdown();
                    }
                });
                Dispatcher.Run();
                return code;
            }
        }
    }
