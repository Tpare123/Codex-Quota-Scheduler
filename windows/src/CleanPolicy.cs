using System;
using System.Collections.Generic;
using System.Linq;

namespace ShiQi
{
public class CleanPolicy
{
    public int Mode, Days=3, Keep=5;
    public long LastCheck,ChatCheck;
    public bool DeleteChats=true, ChatPending;
    public int ChatWeekday=-1;
    public Dictionary<string,long> ChatSeen=new Dictionary<string,long>();
    public void OnCloudSaved(){if(DeleteChats&&ChatMinute==-2)ChatPending=true;}
    public void UpgradeChats(){
        if(ChatMinute==-1){
            if(!DeleteChats&&ChatCheck!=0){ChatMinute=-2;return;}
            DeleteChats=true;ChatMinute=-2;ChatRetention=1;ChatCount=1;ChatWeekday=-1;
        }
    }
    public string ChatNote="",ChatResult="";
    public long ChatScan;
    public int ChatMinute=-2,ChatRetention=1,ChatCount=1;
    public bool ChatDue(long now){
        if(!DeleteChats)return false;
        if(ChatMinute==-2)return ChatPending;
        if(ChatMinute<0||ChatMinute>=1440)return false;
        if(ChatWeekday!=-1&&(int)U.Local(now).DayOfWeek!=ChatWeekday)return false;
        var today=U.Local(now).Date.AddMinutes(ChatMinute);
        return U.Local(now)>=today&&(ChatCheck<=0||U.Local(ChatCheck)<today);
    }
    public string ChatLabel(){
        if(!DeleteChats)return "定时清理已关闭";
        return (ChatMinute<0?"设置云端任务后":(ChatWeekday<0?"每天 ":"每周"+"日一二三四五六"[ChatWeekday]+" ")+DateTime.Today.AddMinutes(ChatMinute).ToString("HH:mm"))+
            (ChatRetention==0?" · 全部匹配":ChatRetention==1?" · 完成 "+ChatCount+" 天后":" · 保留最近 "+ChatCount+" 条");
    }
    public static bool ChatCandidate(Profile a,CloudTask t){
        return a.Cloud.Contains(t)&&t.OwnedBy(a,true)&&t.Due<=U.Now&&
            (t.Verdict=="completedNoTime"||t.Verdict=="done")&&a.Cloud.Count(v=>v.Tag()==t.Tag())==1;
    }
    public sealed class ChatRow{
        public string Tag,Path;
        public long At;
        public bool Strict;
    }
    public ChatRow[] Inventory(Profile a,string value,long now){
        if(ChatSeen==null)ChatSeen=new Dictionary<string,long>();
        var rows=new List<ChatRow>();
        var entries=value.Split(',');
        foreach(var pair in entries){
            if(!System.Text.RegularExpressions.Regex.IsMatch(pair,@"^SQ-[A-F0-9]{10}@/c/[a-fA-F0-9-]{36}$"))continue;
            var r=new ChatRow{Tag=pair.Substring(0,13),Path=pair.Substring(14)};
            var local=a.Cloud.Where(t=>t.Tag()==r.Tag).ToArray();
            if(local.Any(t=>t.RepeatDays!=0||t.SubmissionPending||t.PriorDue!=0||t.Due>now))continue;
            var key=U.Hash(a.Id+"|"+a.Owner+"|"+pair);
            long seen;
            if(!ChatSeen.TryGetValue(key,out seen)||seen<=0||seen>now)ChatSeen[key]=seen=now;
            r.At=seen;r.Strict=true;
            if(!ChatSeen.ContainsKey("strict"+key)&&local.Length==1&&ChatCandidate(a,local[0])&&entries.Count(x=>x.StartsWith(r.Tag+"@"))==1){
                var t=local[0];r.Strict=false;
                var at=t.CompletedAt>0?t.CompletedAt:t.CheckedAt;
                if(at>=t.Due&&at<=now)r.At=Math.Min(seen,at);
            }
            if(r.Strict)ChatSeen["strict"+key]=seen;
            rows.Add(r);
        }
        return rows.Where(r=>rows.Count(x=>x.Path==r.Path)==1).ToArray();
    }
    public ChatRow[] SelectChats(ChatRow[] rows,long now){
        if(DeleteChats&&ChatRetention==0)return rows;
        if(DeleteChats&&ChatCount>=1&&ChatCount<=365){
            if(ChatRetention==1)return rows.Where(r=>r.At>0&&now-r.At>ChatCount*86400L).ToArray();
            if(ChatRetention==2)return rows.OrderByDescending(r=>r.At).Skip(ChatCount).ToArray();
        }
        return new ChatRow[0];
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
