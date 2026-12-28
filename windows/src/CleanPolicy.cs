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
    public string ChatNote="",ChatResult="";
    public long ChatScan;
    public int ChatMinute=-1,ChatRetention,ChatCount=3;
    public bool ChatDue(long now){
        if(!DeleteChats||ChatMinute< -1||ChatMinute>=1440)return false;
        if(ChatMinute<0)return now-ChatCheck>=600;
        var today=U.Local(now).Date.AddMinutes(ChatMinute);
        return U.Local(now)>=today&&(ChatCheck<=0||U.Local(ChatCheck)<today);
    }
    public string ChatLabel(){
        if(!DeleteChats)return "定时清理已关闭";
        return (ChatMinute<0?"每 10 分钟":"每天 "+DateTime.Today.AddMinutes(ChatMinute).ToString("HH:mm"))+
            (ChatRetention==0?" · 全部匹配":ChatRetention==1?" · 完成 "+ChatCount+" 天后":" · 保留最近 "+ChatCount+" 条");
    }
    public CloudTask[] Targets(CloudTask[] found,long now){
        if(!DeleteChats)return new CloudTask[0];
        if(ChatRetention==0)return found;
        if(ChatCount<1||ChatCount>365)return new CloudTask[0];
        Func<CloudTask,long> at=x=>x.CompletedAt>0?x.CompletedAt:x.CheckedAt;
        if(ChatRetention==1)return found.Where(t=>at(t)>=t.Due&&at(t)>0&&now-at(t)>=ChatCount*86400L).ToArray();
        if(ChatRetention==2)return found.OrderByDescending(x=>at(x)>0?at(x):x.Due).ThenByDescending(x=>x.Due).Skip(ChatCount).ToArray();
        return new CloudTask[0];
    }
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
