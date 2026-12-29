using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text;
using System.Globalization;

namespace ShiQi
{
    // A request may have reached the website even when WebView2 returned no reply.
    // This journal is independent of settings.json and survives a restore of an older config.
    static class CloudGuard
    {
        internal class Claim
        {
            public string Tag;
            public long Due;
            public int Days;
        }
        public static bool SameOwner(Profile a,Profile b)
        {
            return a==b || (!string.IsNullOrEmpty(a.Owner) && a.Owner==b.Owner) ||
                (a.Cached!=null && b.Cached!=null && !string.IsNullOrEmpty(a.Cached.LoginHash) &&
                a.Cached.LoginHash==b.Cached.LoginHash);
        }
        // A recurring slot covers one occurrence, or a subset of its weekday mask.
        public static bool Covers(CloudTask x,long due,int days)
        {
            return x.PriorDue==0 && x.CleanedAt==0 && CloudTask.Overlaps(x.Due,x.RepeatDays,due,days) &&
                (days==0 || (x.RepeatDays & days)==days);
        }
        public static CloudTask Existing(Config cfg,Profile owner,long due,int days,CloudTask editing=null)
        {
            return cfg.Accounts.Where(a=>SameOwner(owner,a)).SelectMany(a=>a.Cloud)
                .Where(t=>t!=editing && t.CleanedAt==0 &&
                    (CloudTask.Overlaps(t.Due,t.RepeatDays,due,days) || CloudTask.Overlaps(t.PriorDue,t.PriorDays,due,days) ||
                    (t.Then!=null&&!t.Then.Delete&&CloudTask.Overlaps(t.Then.Due,t.Then.Days,due,days))))
                .OrderByDescending(t=>t.Confirmed || t.SubmissionPending).FirstOrDefault();
        }
        public static bool ScheduledAt(Config cfg,Profile owner,long due)
        {
            if(due<=0)return false;
            return cfg.Accounts.Where(a=>SameOwner(owner,a)).SelectMany(a=>a.Cloud).Any(t=>
                t.CleanedAt==0 && (t.Confirmed || t.SubmissionPending || t.WebAcknowledged || t.SubmittedDue>0 ||
                    CloudTask.BlocksCreation(t.Verdict)) && t.Verdict!="paused" && t.Verdict!="pausedNoTime" &&
                (OccursAt(t.Due,t.RepeatDays,due)||OccursAt(t.PriorDue,t.PriorDays,due)));
        }
        static bool OccursAt(long cloud,int days,long local)
        {
            if(cloud<=0)return false;
            long minute=((cloud+59)/60)*60;
            if(days==0)return minute/60==local/60;
            var x=U.Local(minute);
            var y=U.Local(local);
            return x.Hour==y.Hour && x.Minute==y.Minute && (days&CloudTask.DayBit(y))!=0;
        }
        public static async Task<string> ReadPreflight(Func<Task<string>> read,Func<bool> valid)
        {
            var result=await read();
            // This delegate only reads the list. A submit must never run in a retry loop.
            if((result=="network" || result=="timeout") && valid())
            {
                await Task.Delay(1100);
                if(valid())return await read();
            }
            return result;
        }
        public static bool Clear(string result)
        {
            return result=="empty" || result=="absent";
        }
        static string Folder(Profile a)
        {
            if(a.Cached==null || string.IsNullOrEmpty(a.Owner) || a.Cached.Owner!=a.Owner || string.IsNullOrEmpty(a.Cached.LoginHash))
                throw new Rule("尚未核实官网身份。");
            return Path.Combine(U.Root,"cloud-outbox",U.Hash(a.Cached.LoginHash));
        }
        public static bool HasClaim(Profile a,CloudTask task)
        {
            return a.Cached!=null && a.Cached.Owner==a.Owner && !string.IsNullOrEmpty(a.Owner) &&
                !string.IsNullOrEmpty(a.Cached.LoginHash) && File.Exists(Path.Combine(Folder(a),task.Tag()+".json"));
        }
        static bool Conflicts(string path,CloudTask c)
        {
            foreach(string file in Directory.EnumerateFiles(path,"*.json"))
            {
                var x=U.Json().Deserialize<Claim>(File.ReadAllText(file));
                if(x==null || String.IsNullOrEmpty(x.Tag) || x.Due<=0 || x.Days<0 || x.Days>127)
                    throw new Rule("提交记录不完整，已停止创建。");
                if(x.Tag==c.Tag() || CloudTask.Overlaps(x.Due,x.Days,c.Due,c.RepeatDays))return true;
            }
            return false;
        }
        public static bool Reserve(Config cfg,Profile a,CloudTask c)
        {
            if(!cfg.Accounts.Contains(a)||!a.Cloud.Contains(c)||!c.CanSubmit()||!c.Tagged||c.Due<=U.Now)return false;
            if(cfg.Accounts.Where(b=>SameOwner(a,b)).SelectMany(b=>b.Cloud).Any(x=>x!=c && x.CleanedAt==0 &&
                (x.Tag()==c.Tag() || CloudTask.Overlaps(x.Due,x.RepeatDays,c.Due,c.RepeatDays) ||
                 CloudTask.Overlaps(x.PriorDue,x.PriorDays,c.Due,c.RepeatDays))))return false;
            var dir=Folder(a);
            Directory.CreateDirectory(dir);
            using(new FileStream(Path.Combine(dir,"gate"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None))
            {
                if(Conflicts(dir,c))return false;
                var entry=new Claim {Tag=c.Tag(),Due=c.Due,Days=c.RepeatDays};
                byte[] bytes=Encoding.UTF8.GetBytes(U.Json().Serialize(entry));
                using(var f=new FileStream(Path.Combine(dir,c.Tag()+".json"),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    f.Write(bytes,0,bytes.Length);
                    f.Flush(true);
                }
                c.SubmissionPending=true;
                c.CheckedAt=0;
                c.Verdict="";
                cfg.Save();
                return true;
            }
        }
        public static void UpdateClaim(Profile a,CloudTask c,bool delete)
        {
            if(!HasClaim(a,c))return;
            var dir=Folder(a);
            using(new FileStream(Path.Combine(dir,"gate"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
                var file=Path.Combine(dir,c.Tag()+".json");
                var entry=U.Json().Deserialize<Claim>(File.ReadAllText(file));
                if(entry.Tag!=c.Tag())throw new Rule("任务编号不一致");
                if(delete){File.Delete(file);return;}
                entry.Due=c.Due;entry.Days=c.RepeatDays;
                File.WriteAllText(file+".tmp",U.Json().Serialize(entry),new UTF8Encoding(false));
                File.Replace(file+".tmp",file,null);
            }
        }
        // Called only when JS explicitly reports that it never clicked Create.
        public static void NotSent(Config cfg,Profile a,CloudTask c)
        {
            var dir=Folder(a);
            using(new FileStream(Path.Combine(dir,"gate"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None))
            {
                var file=Path.Combine(dir,c.Tag()+".json");
                var entry=U.Json().Deserialize<Claim>(File.ReadAllText(file));
                if(entry.Tag!=c.Tag()||entry.Due!=c.Due||entry.Days!=c.RepeatDays||c.Confirmed||!c.SubmissionPending)return;
                File.Delete(file);
                c.SubmissionPending=false;
                cfg.Save();
            }
        }
    }
}
