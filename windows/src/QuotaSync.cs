using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Wpf;

namespace ShiQi
{
// Estimates belong to the editor only. Never feed them to the scheduler or quota cache.
static class Planning
{
    public static bool Stale(Snapshot s,long now)
    {
        return s==null || s.At<now-300 || s.Target(s.DefaultKind())<=now;
    }
    public static bool Eligible(Profile a,Entry x)
    {
        return !x.Failed&&!x.Unknown&&!x.Running&&x.What=="轻量激活"&&
            ((x.Source=="云端 · 官网核验"&&x.WebStatus=="官网已完成"&&
              !(x.Detail??"").Contains("改期未核实")&&!a.Cloud.Any(c=>c.Id==x.Ref&&c.PriorDue>0))||
             ((x.Source??"").StartsWith("本机 · ")&&x.Started>0&&x.Ended>=x.Started));
    }
    public static Snapshot View(Profile a,Snapshot s,long now)
    {
        if(s!=null && s.Owner!=a.Owner)return null;
        var events=a.Log.Where(x=>Eligible(a,x))
            .Select(x=>x.Started>0?x.Started:x.Due).Where(t=>t>0&&t<=now&&t>now-604800).OrderBy(t=>t).ToList();
        if(events.Count==0)return s;
        long five=s==null?0:s.Target(2),week=s==null?0:s.Target(3);
        long latest=events.Last(),first=events.FirstOrDefault(t=>t>=week);
        var view=new Snapshot{Owner=a.Owner,Five=s==null?null:s.Five,Week=s==null?null:s.Week};
        if(five<=now && latest>=five && latest+18000>now)
            view.Five=new WindowData{Reset=latest+18000};
        if(week<=now && first>0)
            view.Week=new WindowData{Reset=first+604800,Used=s!=null&&s.WeekEmpty()?100:0};
        return view;
    }
}
partial class MainWin
{
    sealed class UsageWindow
    {
        public int left {get;set;}
        public UsageWindow(){left=-1;}
        public long reset {get;set;}
        public WindowData Read(int seconds)
        {
            if(left<0||left>100||reset<0||reset>(U.Now+seconds+120)*1000)return null;
            return new WindowData{Used=100-left,Reset=(reset+999)/1000};
        }
    }
    sealed class UsageResult
    {
        public UsageWindow five {get;set;}
        public UsageWindow week {get;set;}
    }
    const string UsageUrl="https://chatgpt.com/settings/usage", CodexUsageUrl="https://chatgpt.com/codex/settings/usage";
    internal static bool UsagePage(string url)
    {
        Uri uri;
        if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.Host!="chatgpt.com"||
            !uri.IsDefaultPort||uri.UserInfo!="")return false;
        var path=uri.AbsolutePath.TrimEnd('/');
        return path=="/settings/usage"||path=="/codex/settings/usage";
    }
    static async Task<UsageResult> ReadUsage(WebView2 web)
    {
        var core=web.CoreWebView2;
        var script=ResourceText("usage.js");
        UsageResult partial=null;
        foreach(var url in new[]{UsageUrl,CodexUsageUrl})
        {
            core.Navigate(url);
            for(int i=0;i<20;i++)
            {
                await Task.Delay(450);
                if(!UsagePage(core.Source))continue;
                var raw=await web.ExecuteScriptAsync(script);
                if(!UsagePage(core.Source)||raw=="null")continue;
                var row=U.Json().Deserialize<UsageResult>(raw);
                if(row==null)continue;
                if(row.five!=null&&row.week!=null&&row.five.reset>0&&row.week.reset>0)return row;
                if(row.five!=null||row.week!=null)partial=row;
            }
        }
        return partial;
    }
    readonly Dictionary<Profile,Task<string>> syncing=new Dictionary<Profile,Task<string>>();
    bool batchActive,starting=true;
    string batchStatus="";
    readonly Dictionary<Profile,string> batchResults=new Dictionary<Profile,string>();
    event Action BatchChanged=delegate{};
    async void SyncAll(bool automatic=false,long startup=0)
    {
        if(preview||quitting||batchActive||automatic&&!cfg.SyncOnOpen)return;
        var profiles=cfg.Accounts.Where(a=>a.Owner!="").OrderByDescending(a=>a==p).ToArray();
        if(profiles.Length==0)return;
        batchActive=true;
        batchResults.Clear();
        int done=0,success=0;
        try{
            foreach(var a in profiles){
                if(quitting)return;
                if(!cfg.Accounts.Contains(a))continue;
                batchStatus="同步全部账号  "+(done+1)+" / "+profiles.Length;
                batchResults[a]="正在同步…";BatchChanged();
                var before=e.PlannerView(a);
                bool refreshed=startup>0&&before!=null&&before.At>=startup&&e.Online(a)&&before.Target(before.DefaultKind())>U.Now;
                string message=refreshed?"已同步 Codex · "+U.Stamp(before.At):await SyncQuota(a);
                if(quitting)return;
                var after=e.PlannerView(a);
                if(refreshed||after!=null&&after!=before&&after.Owner==a.Owner)success++;
                batchResults[a]=message;
                if(a==p&&page==3&&refreshForm!=null)refreshForm();
                done++;
            }
        }
        finally{
            batchActive=false;
            batchStatus="已同步 "+success+" / "+done+" 个账号"+(success<done?" · 其余请检查登录或网络":"");
            if(!quitting){BatchChanged();Toast(batchStatus);}
        }
    }
    async Task<string> SyncQuota(Profile a)
    {
        Task<string> running;
        if(syncing.TryGetValue(a,out running))return await running;
        var task=TryFetchQuota(a);
        syncing.Add(a,task);
        try{return await task;}
        finally{syncing.Remove(a);}
    }
    async Task<string> TryFetchQuota(Profile a)
    {
        try{return await FetchQuota(a);}
        catch(Exception){return "同步失败，请检查网络和内置登录";}
    }
    async Task<string> FetchQuota(Profile a)
    {
        await Task.Yield();
        if(preview||quitting||!cfg.Accounts.Contains(a))return "账号不可用";
        string owner=a.Owner;
        long since=U.Now;
        if(e.IsTarget(a)||owner=="")
        {
            for(int i=0;e.Busy(a)&&i<40;i++)await Task.Delay(250);
            if(!e.Busy(a)&&cfg.Accounts.Contains(a))await e.Refresh(a.Home);
            var live=e.View(a);
            if(e.Online(a)&&live!=null&&live.Owner==owner&&live.At>=since&&live.Target(live.DefaultKind())>U.Now)
                return "已同步 Codex · "+U.Stamp(live.At);
        }
        var old=a.Cached;
        if(old==null||old.Owner!=owner||String.IsNullOrEmpty(old.LoginHash)||!RuntimeReady())
            return "无法核验登录，请连接此账号";
        var hash=old.LoginHash;
        Func<bool> valid=()=>!quitting&&cfg.Accounts.Contains(a)&&a.Owner==owner&&a.Cached!=null&&a.Cached.LoginHash==hash;
        UsageResult result=null;
        int match=await RecheckWebOwner(a,async web=>{if(valid())result=await ReadUsage(web);});
        if(match!=1||!valid())return match<0?"内置登录与目标账号不符":"未能核实内置登录，请检查网络或重新登录";
        if(result==null)return "官网未返回额度，请检查网络或稍后重试";
        var five=result.five==null?null:result.five.Read(18000);
        var week=result.week==null?null:result.week.Read(604800);
        if(five==null&&week==null)return "官网用量数据无效";
        if(await RecheckWebOwner(a)!=1||!valid())return "账号核验失败，已忽略本次结果";
        if(a.Cached!=old&&a.Cached.At>=since)return "已更新 Codex 快照，请核对重置时间";
        var snapshot=new Snapshot{Owner=owner,LoginHash=hash,Mask=old.Mask,Plan=old.Plan,
            At=U.Now,Five=five,Week=week,Email=old.Email};
        a.Cached=snapshot;
        try{cfg.Save();}
        catch{a.Cached=old;return "无法保存官网快照，已保留原数据";}
        // A web snapshot does not grant permission to run jobs.
        if(!e.Online(a))e.Views.Remove(a.Id);
        if(a==p&&page!=3&&page!=5)Render();
        else Paint();
        return (five==null||week==null?"官网仅返回部分额度":"已同步官网")+" · "+U.Stamp(snapshot.At);
    }
}
}
