using System;
using System.Linq;
using System.Windows.Controls;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace ShiQi {
partial class MainWin {
    bool batchChats;
    void ChatPicker(){
        if(cleaning!=null||batchChats){Toast("清理进行中，请稍候");return;}
        var panel=V(Txt("清理激活聊天",19,Ink,true),Pad(Txt("仅处理有创建凭据的已完成单次激活。额外消息和无法核实的会话会跳过。删除不可恢复。",13,Muted),0,8));
        var choices=cfg.Accounts.Select(x=>new{profile=x,box=Check(Identity(x),true)}).ToArray();
        panel.Children.Add(Pad(H(Btn("全选",()=>{foreach(var v in choices)v.box.IsChecked=true;}),
            Pad(Btn("清空选择",()=>{foreach(var v in choices)v.box.IsChecked=false;}),8)),0,12));
        foreach(var v in choices){
            panel.Children.Add(Pad(v.box,0,12));
            var policy=v.profile.Cleanup;
            panel.Children.Add(Pad(Txt("本机候选 "+v.profile.Cloud.Count(t=>CleanPolicy.ChatCandidate(v.profile,t))+" 条  "+policy.ChatNote,12,Muted),0,4));
        }
        var win=Dialog("激活聊天清理",panel,550);
        var warn=Txt("",12,Red);
        panel.Children.Add(warn);
        panel.Children.Add(Pad(H(Btn("取消",win.Close),Pad(Primary("扫描并永久删除",async ()=>{
            var selected=choices.Where(v=>v.box.IsChecked==true).Select(v=>v.profile).ToArray();
            if(selected.Length==0){warn.Text="请至少选择一个账号";return;}
            if(!Ask("永久删除以下账号中仅回复「1」的已核实激活聊天？无法恢复。\n"+String.Join("\n",selected.Select(x=>Identity(x)))))return;
            if(cleaning!=null||batchChats){warn.Text="清理进行中";return;}
            batchChats=true;win.Close();
            try{
                foreach(var x in selected){
                    if(quitting)break;
                    if(!cfg.Accounts.Contains(x))continue;
                    Toast("正在检查 "+x.DisplayName());
                    await SweepChats(x,false);
                }
            }finally{batchChats=false;}
            if(!quitting)Toast("扫描完成，请在激活聊天清理中查看各账号结果");
        }),8)),0,15));
        win.ShowDialog();
    }
    async void ChatSweep(Profile a,bool manual){if(!batchChats)await SweepChats(a,!manual);}
    async Task SweepChats(Profile a,bool automatic){
        bool manual=!automatic;
        if(cleaning!=null||!cfg.Accounts.Contains(a))return;
        cleaning=a;
        var owner=a.Owner;
        Func<bool> valid=()=>!quitting&&cfg.Accounts.Contains(a)&&a.Owner==owner&&(manual||a.Cleanup.DeleteChats)
            &&!a.Cloud.Any(t=>checking.Contains(t)||portalOpen.Contains(t)||submitting.Contains(t));
        try{
            var result=await ProcessChats(a,valid);
            if(!quitting&&cfg.Accounts.Contains(a)){
                a.Cleanup.ChatCheck=U.Now;a.Cleanup.ChatNote=result;
                try{e.Save();}catch(Exception){Toast("无法保存清理状态");}
                if(manual)Toast(result);
            }
        }finally{cleaning=null;}
    }
    internal static async Task<string> ProcessChats(Profile a,Func<bool> valid,Action<string> trace=null){
        var web=new WebView2();
        var host=new Window{Content=web,Width=1220,Height=820,Opacity=0,ShowInTaskbar=false,ShowActivated=false,
            WindowStyle=WindowStyle.None,IsHitTestVisible=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=-20000};
        int sent=0;
        string note="未找到可安全删除的聊天";
        try{
            if(!valid())return "账号正在处理其他操作，已跳过";
            int verified=await RecheckWebOwner(a);
            if(verified==0&&valid())verified=await RecheckWebOwner(a);
            if(verified!=1||!valid())return "账号未核实，已跳过";
            string script;
            using(var sr=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("chat.js")))script=sr.ReadToEnd().Trim();
            host.Show();
            await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null,WebHome(a),null));
            var core=web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;
            core.Settings.AreDefaultScriptDialogsEnabled=false;
            core.NewWindowRequested+=(s,args)=>args.Handled=true;
            core.PermissionRequested+=(s,args)=>args.State=CoreWebView2PermissionState.Deny;
            const string site="https://chatgpt.com";
            string target=site+"/";
            core.NavigationStarting+=(s,args)=>{if(args.Uri!=target)args.Cancel=true;};
            Func<string,string,string,Task<string>> step=async(action,tag,id)=>{
                if(!valid()||core.Source!=target)return "skip";
                var arg=U.Json().Serialize(new{action,tag,id});
                return U.Json().Deserialize<string>(await web.ExecuteScriptAsync(script+"("+arg+")"));
            };
            var tasks=a.Cloud.Where(v=>CleanPolicy.ChatCandidate(a,v)).OrderByDescending(v=>v.Due).ToList();
            if(tasks.Count==0)return "没有符合条件的本机任务";
            core.Navigate(target);
            int found=0;
            bool loaded=false;
            foreach(var t in tasks){
                if(!valid())break;
                var tag=t.Tag();
                if(!loaded){
                    for(int i=0;i<45&&valid();i++){
                        await Task.Delay(650);
                        if(await step("ready",tag,"")=="ok"){loaded=true;break;}
                    }
                    if(!loaded)return "已提交 "+sent+" 条 · 侧栏未加载或为空";
                    await Task.Delay(1800);
                }
                var id=await step("find",tag,"");
                if(id==null||!System.Text.RegularExpressions.Regex.IsMatch(id,@"^/c/[0-9a-fA-F-]{36}$"))continue;
                found++;
                if(await step("visit",tag,id)!="ok"){if(trace!=null)trace("visit skipped");continue;}
                target=site+id;loaded=false;
                bool opened=false;
                for(int i=0;i<30&&valid();i++){
                    await Task.Delay(650);
                    if(await step("open",tag,id)=="ok"){opened=true;break;}
                }
                if(!opened&&trace!=null)trace("content skipped");
                if(opened)foreach(var action in new[]{"request","protect","confirm"}){
                    await Task.Delay(850);
                    if(!valid()||!CleanPolicy.ChatCandidate(a,t)||tag!=t.Tag())break;
                    if(action=="confirm"){
                        var match=await RecheckWebOwner(a);
                        if(match==0&&valid())match=await RecheckWebOwner(a);
                        if(match!=1||!valid()||!CleanPolicy.ChatCandidate(a,t)){if(trace!=null)trace("owner skipped");break;}
                    }
                    if(await step(action,tag,id)!="ok"){if(trace!=null)trace(action+" skipped");break;}
                    if(action=="confirm"){sent++;if(trace!=null)trace("submitted");await Task.Delay(2600);}
                }
                if(!valid())break;
                target=site+"/";core.Navigate(target);
            }
            note="匹配 "+found+" 条 · 以官网为准";
        }catch(Exception){note="网页未就绪或状态变化，已停止";}
        finally{web.Dispose();host.Close();}
        return "已提交 "+sent+" 条 · "+note;
    }
}
}
