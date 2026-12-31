using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Globalization;
using System.Text.RegularExpressions;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace ShiQi
{
static class U
{
    public const string Title = "Codex 额度调度器", Luna = "gpt-6-luna", Site = "https://chatgpt.com/scheduled";
    public static string Root =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShiQi");
    public static long Now
    {
        get {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
    }
    public static long Unix(DateTime d)
    {
        return new DateTimeOffset(d).ToUnixTimeSeconds();
    }
    public static DateTime Local(long n)
    {
        return DateTimeOffset.FromUnixTimeSeconds(n).LocalDateTime;
    }
    public static string ActivationRange(long due)
    {
        if(due<=0 || due>253402214399L)return "";
        long center=(due+59)/60*60;
        var start=Local(center-300);
        var end=Local(center+300);
        string format=start.Date==end.Date?"HH:mm":"MM/dd HH:mm";
        if(start.ToUniversalTime().Subtract(start)!=end.ToUniversalTime().Subtract(end))format+=" zzz";
        return start.ToString(format,CultureInfo.InvariantCulture)+" – "+end.ToString(format,CultureInfo.InvariantCulture);
    }
    // Linear projection from this account's seven-day window. Never used by the scheduler.
    public static string ResetPreview(long due, Snapshot snapshot, long now)
    {
        if(due<=0 || due>253402214399L)return "";
        long center=(due+59)/60*60;
        var five=snapshot==null?null:snapshot.Five;
        var week=snapshot==null?null:snapshot.Week;
        bool active=five!=null && five.Reset>center && five.Active(now,300) && five.Reset<=now+18000;
        long reset=active?five.Reset:center+18000;
        string weekly="";
        if(week!=null && week.Reset>Math.Max(center,now) && week.Reset<=now+604800){
            long elapsed=604800-(week.Reset-snapshot.At);
            bool usable=snapshot.At<=now && now-snapshot.At<=18000 && elapsed>=3600 && week.Used>0 && week.Used<100;
            bool early=usable && elapsed*week.Left < (Math.Min(reset,week.Reset)-snapshot.At)*week.Used;
            weekly="\n周额度重置  "+Local(week.Reset).ToString("MM/dd HH:mm");
            if(week.Left==0)weekly+="  ·  周额度已用完";
            else if(early)weekly+="  ·  按本周平均用量预计先耗尽";
        }
        if(active)return "当前 5h 重置  "+Local(reset).ToString("MM/dd HH:mm")+(five.Left==0?"  ·  额度不足，可能无法激活":"  ·  已在计时")+weekly;
        return "预计 5h 重置  "+Local(reset).ToString("MM/dd HH:mm")+"  ·  按新窗口估算 ±5 分钟"+weekly;
    }
    public static string Stamp(long n)
    {
        return n <= 0 ? "待同步" : Local(n).ToString("MM/dd HH:mm:ss");
    }
    public static string Left(long n)
    {
        if (n <= 0)
            return "暂无窗口";
        if (n <= Now)
            return "等待刷新";
        var t = TimeSpan.FromSeconds(n - Now);
        return (t.Days > 0 ? t.Days + "天 " : "") + t.ToString(@"hh\:mm\:ss");
    }
    public static string Hash(string s)
    {
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s)))
            .Replace("-", "")
            .Substring(0, 24);
    }
    public static JavaScriptSerializer Json()
    {
        return new JavaScriptSerializer { MaxJsonLength = 32000000, RecursionLimit = 120 };
    }
    public static object Get(this Map m, string k)
    {
        object o;
        return m != null && m.TryGetValue(k, out o) ? o : null;
    }
    public static Map Obj(this Map m, string k)
    {
        return m.Get(k) as Map;
    }
    public static string S(this Map m, string k)
    {
        return Convert.ToString(m.Get(k), CultureInfo.InvariantCulture);
    }
    public static long L(this Map m, string k)
    {
        long n;
        return long.TryParse(m.S(k), out n) ? n : 0;
    }
    public static IEnumerable<Map> Rows(this Map m, string k)
    {
        return (m.Get(k) as object[] ?? new object[0]).OfType<Map>();
    }
    public static string Err(Exception e)
    {
        while (e is AggregateException && e.InnerException != null)
            e = e.InnerException;
        return e is Rule ? e.Message : "操作失败 · " + e.GetType().Name + "，请检查登录、网络和目录权限";
    }
    public static bool Time(string val, out int min)
    {
        DateTime t;
        bool ok = DateTime.TryParseExact(val, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
        min = t.Hour * 60 + t.Minute;
        return ok;
    }
    public static string Safe(string s)
    {
        return Regex.Replace(s ?? "", @"[\r\n\t]", " ").Trim();
    }
}
class Rule : Exception
{
    public Rule(string s) : base(s) {}
}
public class Config
{
    public List<Profile> Accounts = new List<Profile>();
    public string Selected = "", Cli = "";
    // A directory may still be monitored for another user. Keep only an opaque exclusion key.
    public List<string> Excluded = new List<string>();
    public static string ExclusionKey(string home,string owner)
    {
        return U.Hash(home.TrimEnd('\\').ToUpperInvariant()+"|"+owner);
    }
    public static string DefaultHome()
    {
        return Environment.GetEnvironmentVariable("CODEX_HOME") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
    }
    public bool Paused, Wake, AutoStart, Quiet, CloseExit;
    public bool FollowLogin = true, LanEnabled = true, SyncOnOpen = true;
    public int Guard = 0;
    public static string PathName
    {
        get {
            return Path.Combine(U.Root, "settings.json");
        }
    }
    public string RecoveryNotice="";
    static Config ParseFile(string file)
    {
        var raw=File.ReadAllText(file,new UTF8Encoding(false,true));
        var js=U.Json();
        var obj=js.DeserializeObject(raw) as Map;
        if(obj==null || !obj.ContainsKey("Accounts"))throw new InvalidDataException();
        var c=js.ConvertToType<Config>(obj);
        if(c==null||c.Accounts==null||c.Excluded==null || c.Cli==null ||
           c.Accounts.Any(a=>a==null||String.IsNullOrWhiteSpace(a.Id)||a.Name==null||a.Owner==null||a.Home==null||
               a.Queue==null||a.Cloud==null||a.Plans==null||a.Log==null||a.Cleanup==null||
               a.Log.Any(l=>l==null)||a.Queue.Any(j=>j==null)||
               a.Plans.Any(r=>r==null||r.Kind<0||r.Kind>=Plan.Kinds.Length||r.Action<0||r.Action>=Plan.Actions.Length||
                   r.Times==null||r.Days<0||r.Days>127||r.Due<0||r.Due>253402214399L)||
               a.Cloud.Any(t=>t==null||String.IsNullOrWhiteSpace(t.Id)||t.Title==null||t.RepeatDays<0||t.RepeatDays>127||
                   t.Due<0||t.Due>253402214399L)) ||
           c.Accounts.GroupBy(a=>a.Id).Any(g=>g.Count()!=1))throw new InvalidDataException();
        return c;
    }
    static Config TryRead(string file)
    {
        if(!File.Exists(file))return null;
        try{return ParseFile(file);}
        catch(ArgumentException){return null;}
        catch(InvalidOperationException){return null;}
        catch(InvalidDataException){return null;}
        catch(FormatException){return null;}
        catch(OverflowException){return null;}
        catch(InvalidCastException){return null;}
    }
    static void WriteFile(string name,string json)
    {
        using(var stream=new FileStream(name,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            byte[] bytes=new UTF8Encoding(false).GetBytes(json);
            stream.Write(bytes,0,bytes.Length);
            stream.Flush(true);
        }
    }
    public static Config Load()
    {
        Directory.CreateDirectory(U.Root);
        var file=PathName;
        var c=TryRead(file);
        if(c==null)
        {
            if(!File.Exists(file)&&!File.Exists(file+".bak")&&!File.Exists(file+".new"))
            {
                c=new Config();
                c.Accounts.Add(new Profile{Name="当前账号",Home=DefaultHome()});
            }
            else
            {
                c=TryRead(file+".bak")??TryRead(file+".new");
                if(c==null)throw new Rule("配置和备份均无法读取，原文件已保留。请从备份还原 settings.json。");
                c.Paused=true;c.Wake=false;
                c.RecoveryNotice="已恢复备用配置。本机排程和官网清理已暂停，请核对账号与任务后分别恢复。";
                foreach(var a in c.Accounts)
                {
                    a.Cleanup.Mode=2;a.Cleanup.DeleteChats=false;a.Cleanup.ChatMinute=-2;
                    foreach(var t in a.Cloud)
                    {
                        t.CheckedAt=0;t.CheckVersion=0;t.Verdict="";
                        if(!t.Confirmed && t.Tagged && CloudGuard.HasClaim(a,t))t.SubmissionPending=true;
                    }
                }
                string scratch=file+".restore-"+Guid.NewGuid().ToString("N");
                WriteFile(scratch,U.Json().Serialize(c));
                ParseFile(scratch);
                if(File.Exists(file))File.Replace(scratch,file,file+".damaged-"+Guid.NewGuid().ToString("N"),true);
                else File.Move(scratch,file);
            }
        }
        if (!c.Accounts.Any(p => p.Id == c.Selected))
            c.Selected = c.Accounts.Count==0 ? "" : c.Accounts.First().Id;
        foreach(var account in c.Accounts)
        {
            account.Cleanup.UpgradeChats();account.MigrateLog();
            account.ArchiveCompleted();
            foreach(var task in account.Cloud)
            {
                if(task.CheckVersion<2 && task.CheckedAt!=0)task.Verdict="";
                if(!task.Confirmed && task.Tagged && CloudGuard.HasClaim(account,task))task.SubmissionPending=true;
            }
        }
        return c;
    }
    public void Save()
    {
        Directory.CreateDirectory(U.Root);
        var file = PathName;
        foreach(var account in Accounts)account.ArchiveCompleted();
        WriteFile(file + ".new",U.Json().Serialize(this));
        if (File.Exists(file))
            File.Replace(file + ".new", file, file + ".bak", true);
        else
            File.Move(file + ".new", file);
    }
}
public class Profile
{
    public string Id = Guid.NewGuid().ToString("N"), Name = "", Home = "", Owner = "";
    public Snapshot Cached;
    public CleanPolicy Cleanup=new CleanPolicy();
    public int FiveDelay = 5, WeekDelay = 5;
    public int ResetDelay(int kind)
    {
        int value = kind == 2 ? FiveDelay : kind == 3 ? WeekDelay : 5;
        return value >= 0 && value <= 1440 ? value : 5;
    }
    public void RememberDelay(int kind, int minutes)
    {
        if (minutes < 0 || minutes > 1440) return;
        if (kind == 2) FiveDelay = minutes;
        if (kind == 3) WeekDelay = minutes;
    }
    public List<CloudTask> Cloud = new List<CloudTask>();
    public void Remember(Snapshot s)
    {
        if (s == null || Owner == "" || Owner != s.Owner) throw new Rule("账号不匹配");
        Cached = s;
        foreach (var c in Cloud)
        {
            if (c.RepeatDays!=0 || !c.Confirmed || c.PriorDue>0 || c.Result != "" || c.Observation != "" || s.At < c.Due + 900) continue;
            bool seen = new[] { s.Five, s.Week }.Any(w => w != null &&
                Math.Abs(w.Reset - (w == s.Five ? 18000 : 604800) - c.Due) <= 420 && w.Reset > s.At + 1 &&
                (w.Used > 0 || w.Reset < s.At + (w == s.Five ? 18000 : 604800) - 5));
            c.Observation = seen ? "附近检测到新窗口，来源待核实" : "未检测到对应窗口，请核对官网结果";

        }
    }
    public void SaveDraft(CloudTask task,long due,string title,int days=0)
    {
        if (task!=null && (!Cloud.Contains(task) || task.Confirmed || task.SubmissionPending))
            throw new Rule("此草稿已更改，请返回任务列表核对。");
        SaveSchedule(task,due,title,days);
    }
    public void Reschedule(CloudTask task,long due,string title,int days=0)
    {
        if(task==null || !Cloud.Contains(task) || !task.Confirmed || task.Result!="")
            throw new Rule("该任务已移除或已有执行结果。");
        int previousDays=task.PriorDue>0?task.PriorDays:task.RepeatDays;
        long previous=task.PriorDue>0?task.PriorDue:task.Due;
        SaveSchedule(task,due,title,days);
        task.PriorDue=previous==due && previousDays==days?0:previous;
        task.PriorDays=task.PriorDue==0?0:previousDays;
        task.WebAcknowledged=false;
    }
    void SaveSchedule(CloudTask task,long due,string title,int days=0)
    {
        if (due<=U.Now) throw new Rule("请选择未来的时间。");
        if(days<0 || days>127 || (days!=0 && (days & CloudTask.DayBit(U.Local(due)))==0))
            throw new Rule("请核对重复日期。");
        if (Cloud.Any(c=>c!=task && (CloudTask.Overlaps(c.Due,c.RepeatDays,due,days) ||
             CloudTask.Overlaps(c.PriorDue,c.PriorDays,due,days))))
            throw new Rule("此账号在该分钟已有云端任务或草稿，请修改原任务。");
        bool adding=task==null;
        if(adding) { task=new CloudTask{Tagged=true}; Cloud.Add(task); }
        task.Title=title;
        if(task.SubmittedDue!=due || days!=task.RepeatDays)task.ForgetSubmission();
        task.RepeatDays=days;
        task.Due=due;
        task.Observation=task.Verdict="";
        task.CheckedAt=0;

    }
    public void ConfirmCloud(CloudTask task)
    {
        if (!Cloud.Contains(task) || task.Confirmed) return;
        task.Confirmed = true;

    }
    public void FinishCloud(CloudTask task, bool failed, long actual=0)
    {
        if (task.RepeatDays!=0 || !Cloud.Contains(task) || !task.Confirmed || task.PriorDue>0 || task.Due > U.Now + 300) return;
        task.Result = failed ? "失败" : "成功";
        Log.RemoveAll(x=>x.Ref==task.Id);
        Insert(new Entry{At=U.Now, Started=actual, Due=task.Due, Ref=task.Id, Account=AccountStamp(),
            Source="云端 · 手动登记", Title=task.Title, What="轻量激活", Failed=failed,
            Detail="按用户在 ChatGPT 核对的结果登记。"+(actual==0?"未提供实际执行时间。":"时间由用户填写。")});
    }
    public List<Plan> Plans = new List<Plan>();
    public List<Entry> Log = new List<Entry>();
    public List<Pending> Queue = new List<Pending>();
    public long LastSent;
    public string DisplayName()
    {
        if (Name != "当前账号" || Owner.Length < 6) return Name;
        return "账号 " + Owner.Substring(0, 6);
    }
    public int Missed = 60;
    public string AccountStamp()
    {
        string id=Owner.Length>=6?Owner.Substring(0,6):"";
        string name=DisplayName();
        return (Cached!=null && Cached.Mask!="" ? Cached.Mask+"  /  ":"")+name+
            (id=="" || name.Contains(id) ? "" : "  ·  "+id);
    }
    public void MigrateLog()
    {
        // Earlier versions mixed UI events with results. A failed preflight alone is not a run.
        for(int i=0;i<Log.Count;i++)
        {
            var x=Log[i];
            if(!String.IsNullOrEmpty(x.Source))
            {
                if(x.Running) {x.Running=false; x.Unknown=true; x.Detail="上次退出前没有收到最终结果。";}
                continue;
            }
            bool cloud=x.What=="云端成功 · 手动登记" || x.What=="云端失败 · 手动登记";
            bool submitted=i+1<Log.Count && (Log[i+1].What=="准备提交" || Log[i+1].What=="已提交");
            if(!cloud && x.What!="轻量激活" && x.What!="任务续跑" && !(submitted && x.What=="未完成"))
            { Log.RemoveAt(i--); continue; }
            x.Source=cloud?"云端 · 手动登记":"本机 · 旧版记录";
            x.Account=AccountStamp();
            x.Ended=cloud?0:x.At;
        }
    }
    // Keep cloud metadata available to the cleanup and submission guards.
    // Archived is persisted even after the 300-entry history limit evicts a run.
    public void ArchiveCompleted()
    {
        foreach(var task in Cloud)
        {
            if(task.Archived || task.RepeatDays!=0 || task.Due<=0)continue;
            // A completed one-shot can outlive an unconfirmed edit. Keep both times for audit.
            bool unresolved=task.PriorDue!=0;
            if(unresolved && (!task.Confirmed || !task.Tagged || task.SubmissionPending || task.PriorDays!=0 ||
                task.PriorDue<0 || task.CheckVersion<3 || task.CheckedAt<Math.Max(task.PriorDue,task.Due) ||
                task.CheckedAt>U.Now || task.Verdict!="completedNoTime"))continue;
            bool manual=!String.IsNullOrEmpty(task.Result);
            bool duplicates=task.Verdict=="duplicatesDone";
            bool completed=task.CompletedAt>0 || task.CleanedAt>0 ||
                (task.CheckVersion>=2 && (task.Verdict=="done" || task.Verdict=="completedNoTime" || duplicates));
            if(!manual && (!completed || task.Due>U.Now || task.Verdict=="ambiguous" || task.Verdict=="content"))continue;
            task.Archived=true;
            if(Log.Any(x=>x.Ref==task.Id))continue;
            long at=task.CompletedAt>0?task.CompletedAt:task.CheckedAt>0?task.CheckedAt:task.CleanedAt>0?task.CleanedAt:task.Due;
            string info=manual?"已手动登记执行结果。":duplicates?
                "官网同一编号有多条已完成的单次任务，合并展示。执行次数和额度变化无法确认，不自动清理。":
                "官网显示单次任务已完成。额度变化未知。";
            if(unresolved)info+=" 改期未核实。原计划 "+U.Stamp(task.PriorDue)+"，申请改至 "+U.Stamp(task.Due)+"。";
            var run=new Entry{At=at,Due=task.Due,Ref=task.Id,Title=task.Title,Account=AccountStamp(),
                Source=manual?"云端 · 手动登记":"云端 · 官网核验",What="轻量激活",Failed=task.Result=="失败",
                WebStatus=manual?"":duplicates?"已完成 · 同编号多条":"官网已完成",
                Ended=task.CompletionEstimated?0:task.CompletedAt,Detail=info+(task.Tagged?"  "+task.Tag():"")};
            int index=Log.FindIndex(x=>x.At<at);
            Log.Insert(index<0?Log.Count:index,run);
            if(Log.Count>300)Log.RemoveRange(300,Log.Count-300);
        }
    }
    public void Insert(Entry x)
    {
        Log.Insert(0,x);
        if(Log.Count>300) Log.RemoveRange(300,Log.Count-300);
    }
    public Entry BeginRun(string title,string action,string model,long due,bool manual)
    {
        var x=new Entry { At=U.Now,Started=U.Now,Due=due,Account=AccountStamp(),Title=title,
            What=action,Model=model,Source=manual?"本机 · 手动":"本机 · 定时",Running=true,Detail="已发送请求，等待结果。"};
        Insert(x);
        return x;
    }
}
// Website reminders are never local jobs, even after the PC wakes up.
public class CloudTask
{
    public string Title = "", Result = "", Observation = "", Id=Guid.NewGuid().ToString("N");
    public long Due;
    // Monday = bit 0, Sunday = bit 6. Zero preserves legacy one-shot schedules.
    public int RepeatDays, PriorDays;
    public static int DayBit(DateTime d) {return 1<<(((int)d.DayOfWeek+6)%7);}
    public static string Frequency(int days)
    {
        if(days==0)return "不重复";
        if(days==127)return "每天";
        if(days==31)return "工作日";
        return "每周"+String.Join("、",Enumerable.Range(0,7).Where(i=>(days&(1<<i))!=0).Select(i=>"一二三四五六日"[i].ToString()));
    }
    public static long NextTime(int days,DateTime time,long after)
    {
        if(days<=0 || days>127)return 0;
        var plan=new Plan{Days=days,Times=time.ToString("HH:mm",CultureInfo.InvariantCulture)};
        return plan.Daily(after,14);
    }
    public long Next()
    {
        return RepeatDays==0?Due:NextTime(RepeatDays,U.Local(Due),U.Now);
    }
    public string Schedule()
    {
        return RepeatDays==0?U.Stamp(Due):Frequency(RepeatDays)+" "+U.Local(Due).ToString("HH:mm")+
            "   ·   下次 "+U.Local(Next()).ToString("MM/dd ddd",CultureInfo.GetCultureInfo("zh-CN"));
    }
    public static bool Overlaps(long a,int daysA,long b,int daysB)
    {
        if(a<=0 || b<=0)return false;
        if(daysA==0 && daysB==0)return (a+59)/60==(b+59)/60;
        if((daysA==0 && a<=U.Now)||(daysB==0 && b<=U.Now))return false;
        var x=U.Local(((a+59)/60)*60);
        var y=U.Local(((b+59)/60)*60);
        return x.TimeOfDay==y.TimeOfDay && ((daysA==0?DayBit(x):daysA)&(daysB==0?DayBit(y):daysB))!=0;
    }
    public bool Archived;
    public bool Confirmed, WebAcknowledged, Tagged, SubmissionPending;
    public AfterCreate Then;
    public long CheckedAt, PriorDue, SubmittedDue, CompletedAt, CleanedAt;
    public string SubmissionOwner="";
    public bool CompletionEstimated;
    public void ForgetSubmission()
    {
        SubmissionOwner="";SubmittedDue=CompletedAt=0;CompletionEstimated=false;
    }
    public void MarkSubmitted(Profile a)
    {
        if(RepeatDays!=0 || !Tagged || a.Cached==null || a.Cached.Owner!=a.Owner || String.IsNullOrEmpty(a.Cached.LoginHash))return;
        SubmittedDue=Due;
        SubmissionOwner=U.Hash(a.Id+"|"+a.Owner+"|"+a.Cached.LoginHash+"|"+Id+"|"+Due);
    }
    public bool OwnedBy(Profile a,bool includeCleaned=false)
    {
        return RepeatDays==0 && a.Cached!=null && a.Cached.Owner==a.Owner && !String.IsNullOrEmpty(a.Cached.LoginHash) &&
            !String.IsNullOrEmpty(a.Owner) && !String.IsNullOrEmpty(Id) && Tagged && Confirmed && !SubmissionPending &&
            PriorDue==0 && Due>0 && Due==SubmittedDue && (includeCleaned||CleanedAt==0) &&
            SubmissionOwner==U.Hash(a.Id+"|"+a.Owner+"|"+a.Cached.LoginHash+"|"+Id+"|"+Due);
    }
    public string Verdict="";
    public string Tag()
    {
        return "SQ-"+U.Hash(Id).Substring(0,10).ToUpperInvariant();
    }
    public bool CanSubmit()
    {
        return !Archived && !Confirmed && !SubmissionPending && !WebAcknowledged && SubmittedDue==0 && CleanedAt==0 &&
            Result=="" && PriorDue==0 && !BlocksCreation(Verdict);
    }
    public static bool BlocksCreation(string code)
    {
        return new[]{"duplicatesDone","ambiguous","content","tag","completedNoTime","pausedNoTime","collision","unreadable","reserved",
            "failed","time","rule","past","partial","repeat","found","done","paused"}.Contains(code);
    }
    public int CheckVersion;
    public bool Verified()
    {
        if(RepeatDays!=0)return Verdict=="found" || Verdict=="paused";
        return Verdict=="found" || Verdict=="done" || Verdict=="paused";
    }
    public void RecordCheck(string code)
    {
        Verdict=code;
        CheckVersion=3;
        CheckedAt=U.Now;
        if((code=="completedNoTime" || code=="duplicatesDone") && PriorDue==0 && RepeatDays==0){Confirmed=true;SubmissionPending=false;}
        if(Verified()) { Confirmed=true; SubmissionPending=false; PriorDue=0; PriorDays=0; }
    }
    public string Status()
    {
        if(CleanedAt==0 && (Verdict=="ambiguous"||Verdict=="content"||Verdict=="collision"||Verdict=="reserved"))
            return "已阻止重复创建，请在官网管理中核对";
        if(Verdict=="completedNoTime" && PriorDue==0 && CleanedAt==0)return "官网已完成 · 实际时间未知";
        if(CleanedAt>0)return "官网已清理 · "+U.Stamp(CleanedAt);
        if(CompletedAt>0)return (CompletionEstimated?"首次确认完成 ":"已完成 ")+U.Stamp(CompletedAt);
        if (Result != "") return Result + " · 手动登记";
        if (PriorDue>0) return "待官网改期 · 原时间 "+U.Stamp(PriorDue);
        if (Verified()) return "云端"+(Observation==""?"":" · "+Observation);
        if (SubmissionPending) return "提交结果待核实 · 仅复查，不补发";
        if (!Confirmed) return RepeatDays==0 && Due <= U.Now ? "草稿已过期 · 未确认创建" : "本机草稿 · 未确认创建";
        string source=WebAcknowledged?"网页提示已创建":"已登记 · 创建待确认";
        if (Observation != "") return source+" · "+Observation;
        return source+(RepeatDays==0 && Due<=U.Now?" · 待核实结果":"");
    }
}
public class Entry
{
    public long At, Due, Started, Ended, Input, Output;
    public string What="",Detail="",Title="",Model="",Account="",Source="",Ref="";
    public bool Failed,Running,Unknown;
    public void End(string detail,bool failed,long input,long output)
    {
        Ended=U.Now;
        Running=false;
        Detail=detail;
        Failed=failed;
        Input=input;
        Output=output;
    }
    public string WebStatus="";
    public string Outcome()
    {
        if(!String.IsNullOrEmpty(WebStatus))return WebStatus;
        return Running?"执行中":Unknown?"结果未知":Failed?"失败":"成功";
    }
}
public class WindowData
{
    public int Used;
    public long Reset;
    public int Left
    {
        get {
            return 100 - Used;
        }
    }
    public bool Active(long now, int minutes)
    {
        return Reset > now && (Used > 0 || Reset <= now + minutes * 60 - 5);
    }
}
public class Snapshot
{
    public WindowData Five, Week;
    public string Owner = "", Plan = "", Mask = "";
    [ScriptIgnore] public string Email = "";
    public string LoginHash="";
    public bool Allowed, Spend, Credits;
    public bool WeekEmpty() { return Week != null && Week.Left == 0; }
    public bool ZeroAttempt(bool scheduledActivation)
    {
        return scheduledActivation && WeekEmpty() && !Spend && !Credits;
    }
    public int DefaultKind() { return WeekEmpty() || (Five == null && Week != null) ? 3 : 2; }
    public long Proposed(int kind, int delay)
    {
        long reset = Target(kind);
        return reset > 0 && reset + delay * 60L > U.Now ? reset + delay * 60L : 0;
    }
    public static Plan Suggest(Snapshot s, int action = 0, Profile owner = null)
    {
        int kind = s == null ? 2 : s.DefaultKind();
        var r = new Plan { Kind = kind, Delay = owner == null ? 5 : owner.ResetDelay(kind), Action = action };
        r.Sync(s, U.Now);
        return r;
    }
    public long At;
    public static string Masked(string email)
    {
        if (String.IsNullOrEmpty(email) || email.IndexOf('@') <= 0) return "已登录";
        int end = email.IndexOf('@');
        return email.Substring(0, 1) + "•••" + (end > 3 ? email.Substring(end - 1, 1) : "");
    }
    public static Snapshot Parse(Map q, string user, string email)
    {
        var a = q.Obj("rateLimitsByLimitId").Obj("codex") ?? q.Obj("rateLimits");
        if (a == null || (a.S("limitId") != "" && a.S("limitId") != "codex"))
            throw new Rule("缺少官方 Codex 窗口");
        string id = q.S("accountId");
        if (String.IsNullOrEmpty(id) && String.IsNullOrEmpty(user) && String.IsNullOrEmpty(email))
            throw new Rule("无法验证账号身份");
        var s = new Snapshot { At = U.Now,
                               Plan = a.S("planType"),
                               Email = email ?? "", LoginHash=String.IsNullOrWhiteSpace(email)?"":U.Hash(email.Trim().ToLowerInvariant()),
                               Mask = Masked(email) + (email != null && email.IndexOf('@') > 0 ? email.Substring(email.IndexOf('@')) : ""),
                               Credits = object.Equals(a.Obj("credits").Get("hasCredits"), true) ||
                                         object.Equals(a.Obj("credits").Get("unlimited"), true),
                               Owner = U.Hash(id + "|" + (user != "" ? user : email)),
                               Allowed = object.Equals(q.Get("ordinaryUsageAllowed"), true),
                               Spend = object.Equals(a.Get("spendControlReached"), true) };
        foreach (var w in new[] { a.Obj("primary"), a.Obj("secondary") })
        {
            if (w == null || w.Get("usedPercent") == null)
                continue;
            int used;
            if (!int.TryParse(w.S("usedPercent"), out used) || used < 0 || used > 100)
                throw new Rule("未知的额度格式");
            var x = new WindowData { Used = used, Reset = w.L("resetsAt") };
            if (w.L("windowDurationMins") == 300)
                s.Five = x;
            if (w.L("windowDurationMins") == 10080)
                s.Week = x;
        }
        if (s.Five == null && s.Week == null)
            throw new Rule("套餐未返回可识别的额度窗口");
        return s;
    }
    public string Block(int guard)
    {
        if (!Allowed || Spend)
            return "服务端未确认套餐可用，已拦截请求";
        if (Week == null)
            return "缺少周额度，停止自动执行";
        if (Week.Left <= guard)
            return "周额度不足或达到保护阈值";
        if (Five != null && Five.Left == 0)
            return "五小时额度不足";
        return "";
    }
    public long Target(int kind)
    {
        return kind == 3   ? (Week == null ? 0 : Week.Reset)
               : kind == 2 ? (Five == null ? 0 : Five.Reset)
                           : Math.Max(Five != null && Five.Used == 100 ? Five.Reset : 0,
                                      Week != null && Week.Used == 100 ? Week.Reset : 0);
    }
}
public class Pending
{
    public string Thread = "", Turn = "", Title = "", Cwd = "", Code = "", Model = "";
    public bool Checked, Ignored;
    public string Key()
    {
        return U.Hash(U.Json().Serialize(new[]{Thread,Turn,Cwd,Model}));
    }
    public void Ignore(bool value)
    {
        Ignored=value;
        if(value)Checked=false;
    }
    public long Updated;
    public bool Same(Pending p)
    {
        return p != null && p.Thread == Thread && p.Turn == Turn && p.Cwd == Cwd && p.Model == Model;
    }
    public static bool Quota(Map turn)
    {
        if (turn.S("status") != "failed")
            return false;
        var error = turn.Obj("error");
        var code = error.S("codexErrorInfo");
        if (code != "" && code != "usageLimitExceeded" && code != "usage_limit_reached")
            return false;
        if (Regex.IsMatch(error.S("message"),
                          @"capacity|overloaded|429|not included|workspace.*limit|try again in \d+ " +
                          @"ms|未包含|工作区|服务器繁忙",
                          RegexOptions.IgnoreCase))
            return false;
        return code != "" ||
               Regex.IsMatch(error.S("message"),
                             @"usage_limit_reached|you['’]ve hit your usage limit|已达到.{0,6}使用限额",
                             RegexOptions.IgnoreCase);
    }
}
public class Plan
{
    public static readonly string[] Kinds = { "自定义时间", "按周重复", "五小时重置", "每周重置", "额度均恢复" };
    public static readonly string[] Actions = { "轻量激活", "续跑所选任务", "智能优先续跑" };
    public string Id = Guid.NewGuid().ToString("N"), Title = "", Times = "06:00", Start = "00:00", End = "23:59",
                  Last = "", Thread = "", Turn = "";
    public List<string> Batch;
    public bool CheckedOnly;
    public string ActionLabel()
    {
        return Batch==null?Actions[Action]:"按队列续跑 · "+Batch.Count+" 项";
    }
    public bool Enabled = true, Repeat, Finished, FollowResume;
    public int Kind, Action, Days = 127, Delay;
    public long Due, Anchor, LastAnchor, RetryAt;
    public int Checks;
    public string Label()
    {
        if(Kind==1)return CloudTask.Frequency(Days)+"  "+Times;
        return Kinds[Kind] + (Kind == 0 ? "" : Repeat ? " · 每次" : " · 下次");
    }
    public bool Day(DateTime t)
    {
        return (Days & CloudTask.DayBit(t)) != 0;
    }
    public long Daily(long after,int horizon=7)
    {
        DateTime t = U.Local(after);
        for (int day = 0; day <= horizon; day++)
        {
            DateTime d = t.Date.AddDays(day);
            if (!Day(d))
                continue;
            foreach (string token in Times.Split(',').OrderBy(x => x))
            {
                int m;
                if (!U.Time(token, out m))
                    continue;
                var z = d.AddMinutes(m);
                if (TimeZoneInfo.Local.IsInvalidTime(z))
                    continue;
                long n = U.Unix(z);
                if (n > after)
                    return n;
            }
        }
        return 0;
    }
    // Coalesce downtime to the newest eligible slot without replaying the whole backlog.
    public void CatchUp(long now, int graceMinutes)
    {
        if (!Enabled || Kind != 1 || Due <= 0 || Due >= now) return;
        var today = U.Local(now).Date;
        long lower = Math.Max(Due, now - graceMinutes * 60L - 30);
        for (var date = today; date >= U.Local(lower).Date; date = date.AddDays(-1))
        {
            if (!Day(date)) continue;
            foreach (var token in Times.Split(',').OrderByDescending(x => x, StringComparer.Ordinal))
            {
                int minutes;
                if (!U.Time(token, out minutes)) continue;
                var local = date.AddMinutes(minutes);
                if (TimeZoneInfo.Local.IsInvalidTime(local)) continue;
                long candidate = U.Unix(local);
                if (candidate < lower || candidate > now) continue;
                Due = candidate;
                return;
            }
        }
    }
    public long AllowedTime(long at)
    {
        if (at <= 0)
            return 0;
        int lo, hi;
        if (!U.Time(Start, out lo) || !U.Time(End, out hi))
            return 0;
        DateTime t = U.Local(at);
        int m = t.Hour * 60 + t.Minute;
        if (Day(t) && (lo <= hi ? m >= lo && m <= hi : m >= lo || m <= hi))
            return at;
        for (int i = 0; i <= 7; i++)
        {
            DateTime d = t.Date.AddDays(i);
            if (!Day(d))
                continue;
            foreach (int k in lo > hi ? new int[] { 0, lo } : new int[] { lo })
            {
                var z = d.AddMinutes(k);
                if (!TimeZoneInfo.Local.IsInvalidTime(z) && U.Unix(z) > at)
                    return U.Unix(z);
            }
        }
        return 0;
    }
    public void Sync(Snapshot s, long now)
    {
        if (!Enabled)
            return;
        if (Kind == 1 && Due == 0)
            Due = Daily(now - 1);
        if (Kind < 2 || s == null)
            return;
        long candidate = s.Target(Kind);
        // If the second window also runs out, "both available" must wait for it.
        if (Kind == 4 && Anchor > 0 && candidate > Anchor && candidate > now)
        {
            Anchor = candidate;
            Due = AllowedTime(candidate + Delay * 60L);
            Checks = 0;
            RetryAt = 0;
            return;
        }
        if (Anchor > 0 && (Anchor <= now || (Kind == 2 || Kind == 3) && s.WeekEmpty() && Action == 0))
            return;
        if (candidate > 0 && candidate + Delay * 60L >= now && candidate > LastAnchor && candidate != Anchor)
        {
            Anchor = candidate;
            Due = AllowedTime(candidate + Delay * 60L);
        }
    }
    public void Advance(long now, string reason)
    {
        RetryAt = 0;
        Checks = 0;
        Last = reason;
        LastAnchor = Anchor;
        Anchor = 0;
        Due = 0;
        if (Kind == 1)
            Due = Daily(now);
        else if (!Repeat || Kind == 0)
            Enabled = false;
    }
}
}
