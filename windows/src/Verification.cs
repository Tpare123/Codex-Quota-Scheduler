using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace ShiQi
{
partial class MainWin
{
    readonly HashSet<CloudTask> checking=new HashSet<CloudTask>();
    readonly Dictionary<Plan,string> localChecks=new Dictionary<Plan,string>();
    static string DescribeCheck(string code)
    {
        switch(code)
        {
            case "found": return "已核对指令和计划时间";
            case "completedNoTime":return "指令匹配 · 官网未列运行时刻，额度变化未知";
            case "pausedNoTime":return "官网已暂停 · 未显示计划时间";
            case "content":return "编号相同 · 指令已变化或内容不完整";
            case "blocked":return "原任务或表单无法唯一确认，已停止";
            case "deleteUnknown":return "未核实官网删除结果";
            case "editUnknown":return "未核实官网修改结果";
            case "changed":return "排期已改变，请先自动检验";
            case "collision":return "同一时段有其他激活任务 · 已阻止重复提交";
            case "unreadable":return "发现相同编号 · 无法核实任务行";
            case "reserved":return "该任务或时段已有提交记录 · 未再发送";
            case "failed":return "官网显示执行失败 · 不自动补发";
            case "absent":return "官网列表未找到对应任务";
            case "paused":return "已创建 · 官网已暂停";
            case "done":return "已创建 · 官网显示已完成";
            case "rule":return "编号匹配 · 重复规则或时间不符";
            case "partial":return "编号匹配 · 官网未显示完整重复规则或时间";
            case "repeat":return "检测到重复执行，和单次计划不符";
            case "duplicatesDone":return "官网同编号多条均已完成 · 不自动清理";
            case "ambiguous":return "同一编号匹配多条 · 已停止提交和清理";
            case "empty":return "官网任务列表为空";
            case "past":return "只找到历史任务，未发现此时间的待执行任务";
            case "tag":return "编号与指令匹配 · 计划时间未知";
            case "time":return "已找到任务内容，日期或时间未匹配";
            case "login":return "请先在内置窗口登录此账号";
            case "wrong":return "网页账号不匹配，请切换登录";
            case "legacy":return "旧档案缺少邮箱校验信息，请在登录窗口补充";
            case "identity":return "网页未显示唯一登录邮箱，无法核实账号";
            case "network":return "官网加载失败，请检查网络后重试";
            case "calendar":return "官网日期未能确认，请检查草稿日期后重试";
            case "runtime":return "缺少 WebView2，请在偏好设置检查运行环境";
            case "error":return "检验中断，请检查 WebView2 后重试";
            case "timeout":return "官网响应超时，请稍后重试";
            case "":return "尚未检验";
            default:return "官网未显示可唯一匹配的任务，暂无法确认";
        }
    }
    static string ProbeScript(CloudTask task,string action,long due)
    {
        var arg=U.Json().Serialize(new {action=action,due=MinuteCeiling(due),tag=task.Tag(),tagRequired=task.Tagged,days=task.RepeatDays});
        using(var sr=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("verify.js")))
            return sr.ReadToEnd().Trim()+"("+arg+")";
    }
    static async Task<string> Inspect(WebView2 web,CloudTask item,string action,long due)
    {
        var json=await web.ExecuteScriptAsync(ProbeScript(item,action,due));
        return U.Json().Deserialize<string>(json)??"unknown";
    }
    static async Task<string> ReadSchedule(WebView2 web,Profile a,CloudTask item,bool preflight)
    {
        var env=await CoreWebView2Environment.CreateAsync(null,WebHome(a),null);
        await web.EnsureCoreWebView2Async(env);
        var core=web.CoreWebView2;
        core.Settings.AreHostObjectsAllowed=false;
        core.Settings.IsPasswordAutosaveEnabled=false;
        core.Settings.IsGeneralAutofillEnabled=false;
        core.Settings.IsWebMessageEnabled=false;
        core.Settings.AreDefaultScriptDialogsEnabled=false;
        core.NewWindowRequested+=(s,args)=>args.Handled=true;
        core.PermissionRequested+=(s,args)=>args.State=CoreWebView2PermissionState.Deny;
        bool failed=false,loaded=false,login=false;
        int generation=0;
        core.NavigationStarting+=(s,args)=>{
            generation++;loaded=false;
            Uri u;
            if(!Uri.TryCreate(args.Uri,UriKind.Absolute,out u) || u.Scheme!="https" ||
                !u.IsDefaultPort || u.Host!="chatgpt.com")
            {
                login=u!=null && u.Host=="auth.openai.com";
                args.Cancel=true;failed=true;
            }
        };
        core.NavigationCompleted+=(s,args)=>{loaded=args.IsSuccess;failed=!args.IsSuccess;};
        core.Navigate(AccountUrl);
        bool identified=false;
        int same=0;
        string last="identity",candidate=null;
        for(int i=0;i<34;i++)
        {
            await Task.Delay(580);
            if(login)return "login";
            if(failed)return "network";
            if(!loaded)continue;
            if(core.Source.Contains("/auth/"))return "login";
            int seq=generation;
            if(AccountPage(core.Source))
            {
                var address=U.Json().Deserialize<string>(await web.ExecuteScriptAsync(SettingsAddress));
                if(seq!=generation || !AccountPage(core.Source))continue;
                if(address=="login")return "login";
                int identity=CompareAddress(a,address);
                if(identity<0)return "wrong";
                if(identity==0)
                {
                    if(!String.IsNullOrEmpty(address))return "legacy";
                    continue;
                }
                if(candidate!=null)return candidate;
                identified=true;
                loaded=false;
                core.Navigate(U.Site);
                continue;
            }
            if(!SchedulePage(core.Source))
            {
                if(await web.ExecuteScriptAsync(@"[...document.querySelectorAll('button,a')].some(b=>b.getClientRects().length && /^(log in|sign in|登录|登入)$/i.test(b.innerText.trim()))")=="true")return "login";
                continue;
            }
            if(candidate!=null)continue;
            var email=U.Json().Deserialize<string>(await web.ExecuteScriptAsync(AddressScript));
            if(seq!=generation || !SchedulePage(core.Source))continue;
            int match=CompareAddress(a,email);
            if(match<0)return "wrong";
            if(!identified && match!=1)continue;
            var result=await Inspect(web,item,preflight?"preflight":"check",item.Next());
            if(generation!=seq || !SchedulePage(core.Source))continue;

            if(result=="login")return result;
            same=result==last?same+1:1;
            last=result;
            if(same>=2 && CloudTask.BlocksCreation(result) ||
                same>=4 && CloudGuard.Clear(result) || same>=6 && result=="unknown")
            {
                if(result=="partial" && item.Tagged && item.RepeatDays!=0)
                {
                    // Only inspect the verified row in this disposable browser. Never save the editor.
                    var due=item.Next();
                    var stage=await Inspect(web,item,"openWeek",due);
                    for(int n=0;n<10 && (stage=="opening" || stage=="reading");n++)
                    {
                        await Task.Delay(350);
                        if(generation!=seq || !SchedulePage(core.Source))return "partial";
                        var next=await Inspect(web,item,stage=="opening"?"inspectWeek":"readWeek",due);
                        if(next=="partial")continue;
                        stage=next;
                    }
                    if(generation!=seq || !SchedulePage(core.Source))return "partial";
                    if(stage=="found" || stage=="rule" || stage=="paused")last=stage;
                }
                candidate=last;
                loaded=false;
                core.Navigate(AccountUrl);
            }
        }
        return identified?"timeout":"identity";
    }
    const string AccountUrl="https://chatgpt.com/settings/account";
    static bool AccountPage(string url)
    {
        return url!=null && url.TrimEnd('/')==AccountUrl;
    }
    const string SettingsAddress=@"(()=>{
        if(location.origin!=='https://chatgpt.com'||location.pathname.replace(/\/$/,'')!=='/settings/account')return '';
        if([...document.querySelectorAll('button,a')].some(b=>b.getClientRects().length && /^(log in|sign in|登录|登入)$/i.test(b.innerText.trim())))return 'login';
        const main=document.querySelector('main,[role=main]');
        if(!main)return '';
        const addr=new Set((main.innerText.match(/[a-z0-9_.+%-]+@[a-z0-9.-]+\.[a-z]{2,}/ig)||[]).map(s=>s.toLowerCase()));
        return addr.size===1?[...addr][0]:'';
    })()";
    static async Task<string> BackgroundCheck(Profile a,CloudTask item,bool preflight=false)
    {
        var web=new WebView2();
        var host=new Window{Content=web,Width=1120,Height=820,Opacity=0,ShowInTaskbar=false,
            ShowActivated=false,WindowStyle=WindowStyle.None,IsHitTestVisible=false,Left=-20000,Top=-20000};
        try
        {
            host.Show();
            var scan=ReadSchedule(web,a,item,preflight);
            if(await Task.WhenAny(scan,Task.Delay(28000))==scan)return await scan;
            ObserveCompletion(scan);
            return "timeout";
        }
        finally {web.Dispose();host.Close();}
    }
    static async void ObserveCompletion(Task t)
    {
        try{await t;}catch(Exception){} // WebView disposal can cancel a late navigation.
    }
    bool reviewing;
    async void CheckPending()
    {
        if(reviewing)return;
        reviewing=true;
        try
        {
            await Task.Delay(400);
            foreach(var account in cfg.Accounts.ToArray())
                foreach(var item in account.Cloud.ToArray())
                {
                    if(page!=1 && page!=4)return;
                    if(!item.Archived && (item.Confirmed || item.SubmissionPending || item.Verdict=="ambiguous") && item.Result=="" && item.CleanedAt==0 &&
                        (item.CheckedAt==0 || item.CheckVersion<3 || ((item.SubmissionPending||item.Then!=null) && item.CheckedAt+300<U.Now) ||
                        (item.RepeatDays==0 && item.Due+120<U.Now && (item.CheckedAt<item.Due+120 || (item.CheckedAt+600<U.Now && item.Due+86400>U.Now)))) && cfg.Accounts.Contains(account))
                        await CheckOne(account,item);
                }
        }
        finally{reviewing=false;}
    }
    async void VerifyCloud(Profile owner,CloudTask task)
    {
        await CheckOne(owner,task);
    }
    async Task CheckOne(Profile owner,CloudTask task)
    {
        if(task.Archived||portalOpen.Contains(task)||cleaning==owner || task.CleanedAt>0 || !owner.Cloud.Contains(task) || submitting.Contains(task) || !checking.Add(task))return;
        long due=task.Due;
        int days=task.RepeatDays;
        string accountId=owner.Owner;
        if(page==1)Render();
        string code;
        try{code=RuntimeReady()?await CloudGuard.ReadPreflight(()=>BackgroundCheck(owner,task),
            ()=>!quitting && cfg.Accounts.Contains(owner) && owner.Owner==accountId && owner.Cloud.Contains(task) &&
                task.Due==due && task.RepeatDays==days && !task.Archived):"runtime";}
        catch(Exception){code="error";}
        finally{checking.Remove(task);}
        if(!cfg.Accounts.Contains(owner)||owner.Owner!=accountId||!owner.Cloud.Contains(task)||task.Due!=due||task.RepeatDays!=days)return;
        if(task.PriorDue>0 && Matched(code)){
            try{CloudGuard.UpdateClaim(owner,task,false);}
            catch(Exception){code="error";}
        }
        bool justScheduled=task.SubmissionPending||task.PriorDue>0;
        task.RecordCheck(code);
        if(justScheduled&&Matched(code)){owner.Cleanup.OnCloudSaved();nextSweep=0;}
        if((code=="done" || code=="completedNoTime") && task.OwnedBy(owner) && task.Due<=U.Now && task.CompletedAt==0)
        {task.CompletedAt=U.Now;task.CompletionEstimated=true;}
        e.Save();
        ApplyAfterCreate(owner,task);
        foreach(var other in owner.Cloud.Where(c=>c!=task&&c.Then!=null).ToArray())ApplyAfterCreate(owner,other);
    }
    static string StoredPlan(Config saved,Profile owner,Plan plan)
    {
        var a=saved.Accounts.SingleOrDefault(x=>x.Id==owner.Id && x.Owner==owner.Owner);
        var stored=a==null?null:a.Plans.SingleOrDefault(x=>x.Id==plan.Id);
        if(stored==null)return "本机未找到该计划";
        if(U.Json().Serialize(stored)!=U.Json().Serialize(plan))return "本机配置与当前任务不一致";
        return "已验证保存"+(!stored.Enabled?" · 已停用":saved.Paused?" · 已暂停":stored.Due<=0?" · 待计算时间":" · 已启用");
    }
    void VerifyLocal(Profile owner,Plan plan)
    {
        string result;
        try{result=StoredPlan(Config.Load(),owner,plan);}
        catch(Exception){result="无法读取唯一的本机计划";}
        localChecks[plan]=result+"   上次检验  "+DateTime.Now.ToString("MM/dd HH:mm");
        if(page==1)Render();
    }
}
}
