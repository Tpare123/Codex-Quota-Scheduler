using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace ShiQi
{
partial class MainWin
{
    Profile cleaning;
    readonly HashSet<CloudTask> portalOpen=new HashSet<CloudTask>();
    long nextSweep=U.Now+30;
    void CleanupSettings(Profile a)
    {
        var policy=a.Cleanup;
        var mode=Pick(new[]{"完成一段时间后删除","只保留最近几条","关闭自动清理"},policy.Mode);
        var amount=Edit("");
        var hint=Txt("",12,Muted);
        var unit=Txt("",13,Ink,true);
        var box=V(unit,Pad(amount,0,6));
        var feedback=Txt("",12,Red);
        Action update=()=>{
            bool days=mode.SelectedIndex==0;
            unit.Text=days?"保留天数（1–365）":"保留条数（1–1000）";
            amount.Text=(days?policy.Days:policy.Keep).ToString();
            box.Visibility=mode.SelectedIndex==2?Visibility.Collapsed:Visibility.Visible;
            hint.Text=mode.SelectedIndex==2?"此账号暂停清理。":days?
                "官网未显示准确时间时，从首次检测到已完成开始计时。":
                "按完成时间从早到晚删除多余项。时间未知时用首次检测时间，同次检测按计划时间排序。";
            feedback.Text="";
        };
        mode.SelectionChanged+=(s,v)=>update();update();
        Window window=null;var chats=Check("自动永久删除仅回复「1」的激活聊天",policy.DeleteChats);
        var panel=V(Txt("官网任务自动清理",19,Ink,true),Pad(Txt(Identity(a),13,Blue),0,5),
            Pad(chats,0,10),Pad(Txt("仅处理本账号已核实的单次激活，聊天删除不可恢复。"+policy.ChatLabel(),12,Muted),0,4),
            Pad(Btn("立即清理激活聊天",()=>{
                if(cleaning!=null){Toast("正在清理，请稍后重试");return;}
                if(Ask("永久删除 "+a.DisplayName()+" 已完成且仅回复「1」的激活聊天？此操作无法撤销。")){
                    window.Close();ChatSweep(a,true);
                }
            }),0,6),Field("官网定时任务保留方式",mode),Pad(box,0,12),Pad(hint,0,7),
            Pad(Box(Txt("仅清理本软件提交、官网已完成的单次激活任务。调度器运行时自动检查，保留本机记录。删除官网任务后无法通过本机备份恢复。",12,Muted),Soft,12,9,false),0,12),
            Pad(Txt(policy.LastCheck==0?"尚未检查":U.Stamp(policy.LastCheck)+"  "+policy.Note,12,Muted),0,10),feedback);
        window=Dialog("自动清理",panel,480);
        var cancel=Btn("取消",window.Close);cancel.IsCancel=true;
        var save=Primary("保存设置",()=>{
            if(!cfg.Accounts.Contains(a)){window.Close();return;}
            int count=0,m=mode.SelectedIndex;
            if(m!=2 && (!int.TryParse(amount.Text,out count)||count<1||count>(m==0?365:1000)))
            {feedback.Text="请输入范围内的整数";return;}
            if(m==0)policy.Days=count;
            if(m==1)policy.Keep=count;
            if(policy.DeleteChats!=(chats.IsChecked==true))policy.ChatCheck=0;policy.DeleteChats=chats.IsChecked==true;
            policy.Mode=m;policy.LastCheck=0;policy.Note="";
            nextSweep=U.Now+4;
            e.Save();window.Close();
            if(page==5)Render();
            Toast("已保存 "+a.DisplayName()+" 的官网清理设置");
        });
        panel.Children.Add(Pad(H(cancel,Pad(save,8)),0,15));
#if CHECK_UI
        if(preview){CaptureDialog(window,"cleanup");return;}
#endif
        window.ShowDialog();
    }
    async void CleanupTick()
    {
        if(preview||quitting||batchChats||cleaning!=null||U.Now<nextSweep)return;
        nextSweep=U.Now+60;
        var chat=cfg.Accounts.FirstOrDefault(x=>x.Cleanup.ChatDue(U.Now)&&
            x.Cloud.Any(v=>CleanPolicy.ChatCandidate(x,v))&&!x.Cloud.Any(v=>checking.Contains(v)||portalOpen.Contains(v)||submitting.Contains(v)));
        if(chat!=null){ChatSweep(chat,false);return;}
        var a=cfg.Accounts.FirstOrDefault(x=>x.Cleanup.Active() && U.Now-x.Cleanup.LastCheck>=3600 &&
            !x.Cloud.Any(t=>checking.Contains(t)||portalOpen.Contains(t)||submitting.Contains(t)) &&
            CleanPolicy.Eligible(x,U.Now).Any());
        if(a==null)return;
        cleaning=a;
        string status;
        var rule=a.Cleanup.Label();
        try{status=await Sweep(a,rule);}
        catch(Exception){status="未能核实官网状态，下次自动复查";}
        finally{cleaning=null;}
        if(!quitting && cfg.Accounts.Contains(a) && a.Cleanup.Label()==rule)
        {
            a.Cleanup.LastCheck=U.Now;a.Cleanup.Note=status;
            try{e.Save();}catch(Exception){Toast("官网清理状态保存失败");}
        }
    }
    sealed class CompletedRow { public string tag{get;set;} public long completed{get;set;} }
    sealed class ScanResult { public string state{get;set;} public CompletedRow[] records{get;set;} }
    static async Task<ScanResult> CleanStep(WebView2 web,string action,CloudTask task=null,string[] tags=null)
    {
        if(!SchedulePage(web.CoreWebView2.Source))throw new Rule("官网页面已切换");
        string script;
        using(var sr=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("cleanup.js")))
            script=sr.ReadToEnd().Trim();
        var arg=U.Json().Serialize(new{action=action,tag=task==null?"":task.Tag(),tags=tags});
        var result=await web.ExecuteScriptAsync(script+"("+arg+")");
        return U.Json().Deserialize<ScanResult>(result)??new ScanResult{state="blocked"};
    }
    static async Task<bool> LoadList(WebView2 web)
    {
        var core=web.CoreWebView2;
        var tcs=new TaskCompletionSource<bool>();
        EventHandler<CoreWebView2NavigationCompletedEventArgs> done=(s,args)=>tcs.TrySetResult(args.IsSuccess);
        core.NavigationCompleted+=done;
        try
        {
            core.Navigate(U.Site);
            if(await Task.WhenAny(tcs.Task,Task.Delay(18000))!=tcs.Task||!await tcs.Task)return false;
            await Task.Delay(1600);
            return SchedulePage(core.Source);
        }
        finally{core.NavigationCompleted-=done;}
    }
    async Task<string> Sweep(Profile a,string rule)
    {
        var owner=a.Owner;
        Func<bool> valid=()=>!quitting && cfg.Accounts.Contains(a) && a.Owner==owner && a.Cleanup.Active() &&
            a.Cleanup.Label()==rule && !a.Cloud.Any(t=>portalOpen.Contains(t)||submitting.Contains(t));
        if(await RecheckWebOwner(a)!=1||!valid())return "账号未匹配，请检查内置登录";
        var web=new WebView2();
        var host=new Window{Content=web,Width=1120,Height=820,Opacity=0,ShowInTaskbar=false,ShowActivated=false,
            WindowStyle=WindowStyle.None,IsHitTestVisible=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=-20000};
        try
        {
            host.Show();
            var env=await CoreWebView2Environment.CreateAsync(null,WebHome(a),null);
            await web.EnsureCoreWebView2Async(env);
            var core=web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.AreDefaultScriptDialogsEnabled=false;
            core.NewWindowRequested+=(s,args)=>args.Handled=true;
            core.PermissionRequested+=(s,args)=>args.State=CoreWebView2PermissionState.Deny;
            core.NavigationStarting+=(s,args)=>{if(!SchedulePage(args.Uri))args.Cancel=true;};
            if(!await LoadList(web)||!valid())return "官网未就绪，已跳过";
            var local=CleanPolicy.Eligible(a,U.Now);
            var tags=local.Select(x=>x.Tag()).ToArray();
            ScanResult scan=null;
            for(int i=0;i<7;i++)
            {
                scan=await CleanStep(web,"scan",null,tags);
                if(scan.state=="ok" && scan.records!=null)break;
                await Task.Delay(750);
            }
            if(scan.records==null || !valid() || await RecheckWebOwner(a)!=1 || !valid())return "网页或账号无法确认";
            var complete=new List<CloudTask>();
            long now=U.Now;
            foreach(var task in local)
            {
                var record=scan.records.SingleOrDefault(x=>x.tag==task.Tag());
                if(!a.Cloud.Contains(task)||!task.OwnedBy(a)||record==null||task.Verdict=="ambiguous"||task.Verdict=="duplicatesDone"||task.Verdict=="content")continue;
                if(record.completed>=task.Due && record.completed<=now)
                {task.CompletedAt=record.completed;task.CompletionEstimated=false;}
                else if(task.CompletedAt==0){task.CompletedAt=now;task.CompletionEstimated=true;}
                if(task.Verdict!="done")task.RecordCheck("completedNoTime");
                complete.Add(task);
            }
            cfg.Save();
            int removed=0;
            var targets=a.Cleanup.Select(a,complete,now);
            foreach(var task in targets)
            {
                Func<bool> safe=()=>valid() && task.OwnedBy(a) && a.Cleanup.Select(a,complete,U.Now).Contains(task);
                if(!safe())break;
                if((await CleanStep(web,"open",task)).state!="opened")break;
                await Task.Delay(1250);
                if(!safe() || (await CleanStep(web,"menu",task)).state!="menu")break;
                await Task.Delay(500);
                if(await RecheckWebOwner(a)!=1||!safe())break;
                if((await CleanStep(web,"delete",task)).state!="requested")break;
                await Task.Delay(850);
                if(!safe())break;
                await CleanStep(web,"confirm",task);
                await Task.Delay(1600);
                if(!valid()||!await LoadList(web)||!SchedulePage(core.Source))break;
                await Task.Delay(1250);
                if((await CleanStep(web,"gone",task)).state!="gone" || await RecheckWebOwner(a)!=1 || !valid())break;
                task.CleanedAt=U.Now;removed++;cfg.Save();
            }
            return "已完成 "+complete.Count+" 条，清理 "+removed+" 条"+(removed<targets.Count?"，有未核实项，下次复查":"");
        }
        finally{web.Dispose();host.Close();}
    }
}
}
