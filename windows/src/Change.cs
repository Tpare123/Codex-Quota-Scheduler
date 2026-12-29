using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace ShiQi {
partial class MainWin {
    static string ResourceText(string name)
    {
        using(var s=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
            return s.ReadToEnd().Trim();
    }
    static bool Matched(string value){return value=="found"||value=="paused";}
    static async Task<string> ChangeOnWeb(Profile a,CloudTask c,bool delete,Func<bool> valid,Action<string> trace=null)
    {
        if(!c.Confirmed||!c.Tagged||c.SubmissionPending||c.Archived||!valid())return "unreadable";
        var previous=new CloudTask{Id=c.Id,Tagged=true,Due=c.PriorDue>0?c.PriorDue:c.Due,
            RepeatDays=c.PriorDue>0?c.PriorDays:c.RepeatDays};
        long due=MinuteCeiling(c.Next()),oldDue=MinuteCeiling(previous.Next());
        if(!delete && due<=U.Now)return "past";
        int id=await RecheckWebOwner(a);
        if(id!=1||!valid())return id<0?"wrong":"identity";
        var web=new WebView2();
        var host=new Window{Content=web,Width=1160,Height=860,Opacity=0,ShowInTaskbar=false,ShowActivated=false,
            WindowStyle=WindowStyle.None,IsHitTestVisible=false,Left=-20000,Top=-20000};
        try {
            host.Show();
            await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null,WebHome(a),null));
            var core=web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;
            core.Settings.AreDefaultScriptDialogsEnabled=false;
            core.NewWindowRequested+=(s,args)=>args.Handled=true;
            core.PermissionRequested+=(s,args)=>args.State=CoreWebView2PermissionState.Deny;
            int navigations=0;
            core.NavigationStarting+=(s,args)=>{navigations++;if(!SchedulePage(args.Uri))args.Cancel=true;};
            if(!await LoadList(web)||!valid())return "network";
            int seq=navigations;
            Func<bool> safe=()=>valid() && SchedulePage(core.Source) && seq==navigations;
            string before="loading",last="";
            for(int i=0;i<36 && safe();i++){
                before=await Inspect(web,previous,"preflight",oldDue);
                if(before==last && before!="loading" && before!="unknown")break;
                last=before;await Task.Delay(450);
            }
            if(!safe())return "network";
            if(!Matched(before)&&!(before=="partial"&&previous.RepeatDays!=0)){
                if(c.PriorDue>0){
                    var current=await BackgroundCheck(a,c);
                    if(Matched(current))return delete?"changed":current;
                }
                return CloudGuard.Clear(before)?"unknown":before;
            }
            var task=U.Json().Serialize(new{mode=delete?"delete":"edit",tag=c.Tag(),priorDue=oldDue,
                priorDays=previous.RepeatDays,due=due,days=c.RepeatDays});
            var script=ResourceText("mutate.js")+"("+task+","+ResourceText("verify.js")+
                ",SHIQI_EDIT=>{"+EmbeddedScript(due,c.Tag(),true,c.RepeatDays)+"})";
            if(!safe())return "network";
            string started=U.Json().Deserialize<string>(await web.ExecuteScriptAsync(script));
            if(started!="started")return started??"blocked";
            for(int n=0;n<90&&safe();n++){
                await Task.Delay(320);
                string state=U.Json().Deserialize<string>(await web.ExecuteScriptAsync("window.sqChange?.status||'blocked'"));
                if(state=="preparing")continue;
                if(trace!=null)trace(await web.ExecuteScriptAsync("[window.sqChange?.step,window.sqChange?.status,document.getElementById('sq-active')?.dataset.message?.slice(0,48)]"));
                if(state!="ready")return "blocked";
                id=await RecheckWebOwner(a);
                if(id!=1||!safe())return id<0?"wrong":"identity";
                if(!delete&&due<=U.Now)return "past";
                if(await web.ExecuteScriptAsync("window.sqChange?.commit?.()===true")!="true")return "blocked";
                await Task.Delay(3500);
                if(!valid())return "unknown";
                var check=await BackgroundCheck(a,c,true);
                if(trace!=null)trace("readback "+check);
                if(delete)return CloudGuard.Clear(check)?"deleted":"deleteUnknown";
                return Matched(check)?check:"editUnknown";
            }
            return "timeout";
        }finally{web.Dispose();host.Close();}
    }
    async void ChangeCloud(Profile a,CloudTask c,bool delete)
    {
        if(!RuntimeReady()||cleaning==a||a.Cloud.Any(t=>portalOpen.Contains(t)||submitting.Contains(t)||checking.Contains(t))){
            Toast("官网正在处理其他任务或服务不可用，请稍后重试");return;}
        var login=a.Cached==null?"":a.Cached.LoginHash;
        var account=a.Owner;var due=c.Due;var days=c.RepeatDays;var old=c.PriorDue;var oldDays=c.PriorDays;
        Func<bool> valid=()=>!quitting && cfg.Accounts.Contains(a)&&a.Cloud.Contains(c)&&!c.Archived&&
            a.Cached!=null&&a.Cached.Owner==account&&a.Cached.LoginHash==login&&a.Owner==account&&
            !String.IsNullOrEmpty(login)&&c.Due==due&&c.RepeatDays==days&&c.PriorDue==old&&c.PriorDays==oldDays;
        if(!valid()){Toast("请先核对目标账号和任务");return;}
        submitting.Add(c);
        if(page==1)Render();
        Toast(delete?"正在删除并核验官网任务…":"正在同步并核验官网排期…");
        try{
            var code=await ChangeOnWeb(a,c,delete,valid);
            if(!valid())return;
            if(delete&&code=="deleted"){
                CloudGuard.UpdateClaim(a,c,true);
                a.Cloud.Remove(c);e.Save();Toast("已确认官网任务删除，已移除本机记录");
            }else if(!delete&&Matched(code)){
                CloudGuard.UpdateClaim(a,c,false);
                c.RecordCheck(code);if(CloudGuard.HasClaim(a,c))c.MarkSubmitted(a);a.Cleanup.OnCloudSaved();nextSweep=0;e.Save();Toast("已核验官网新排期");
            }else{
                c.RecordCheck(code);e.Save();Toast(c.Archived?"官网任务已完成，已移至执行记录。未删除官网记录。":DescribeCheck(code)+"，已保留本机记录");
            }
        }catch(Exception){Toast("官网操作未能核实，请检查原任务");}
        finally{
            submitting.Remove(c);
            if(!quitting&&page==1)Render();
            if(!quitting&&cfg.Accounts.Contains(a))
                foreach(var other in a.Cloud.Where(t=>t!=c&&t.Then!=null).ToArray())ApplyAfterCreate(a,other);
        }
    }
}
}
