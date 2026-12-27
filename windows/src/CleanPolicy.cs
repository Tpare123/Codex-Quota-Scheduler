using System;
using System.Collections.Generic;
using System.Linq;

namespace ShiQi
{
public class CleanPolicy
{
    public int Mode, Days=3, Keep=5;
    public long LastCheck,ChatCheck;
    public bool DeleteChats;
    public string ChatNote="";
    public static bool ChatCandidate(Profile a,CloudTask t){
        return a.Cloud.Contains(t)&&t.OwnedBy(a,true)&&t.Due<=U.Now&&
            (t.Verdict=="completedNoTime"||t.Verdict=="done")&&a.Cloud.Count(v=>v.Tag()==t.Tag())==1;
    }
    public string Note="";
    public bool Active()
    {
        return Mode==0 && Days>=1 && Days<=365 || Mode==1 && Keep>=1 && Keep<=1000;
    }
    public string Label()
    {
        return !Active()?"自动清理已关闭":Mode==0?"完成 "+Days+" 天后清理":"保留最近 "+Keep+" 条";
    }
    public static List<CloudTask> Eligible(Profile a,long now)
    {
        return a.Cloud.Where(t=>t.Verdict!="duplicatesDone" && t.OwnedBy(a) && t.Due<=now && a.Cloud.Count(s=>s.Tag()==t.Tag())==1).ToList();
    }
    public List<CloudTask> Select(Profile a,ICollection<CloudTask> complete,long now)
    {
        if(!Active())return new List<CloudTask>();
        var rows=Eligible(a,now).Where(t=>complete.Contains(t) && t.CompletedAt>=t.Due && t.CompletedAt<=now)
            .OrderByDescending(t=>t.CompletedAt).ThenByDescending(t=>t.Due).ToList();
        return (Mode==0?rows.Where(t=>now-t.CompletedAt>=Days*86400L):rows.Skip(Keep)).Reverse().ToList();
    }
}
}
