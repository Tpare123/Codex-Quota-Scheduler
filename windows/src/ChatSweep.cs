using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace ShiQi {
partial class MainWin {
    async void ChatSweep(Profile a,bool manual){
        if(cleaning!=null||!cfg.Accounts.Contains(a))return;
        cleaning=a;
        var owner=a.Owner;
        Func<bool> valid=()=>!quitting&&cfg.Accounts.Contains(a)&&a.Owner==owner&&(manual||a.Cleanup.DeleteChats)
            &&!a.Cloud.Any(t=>checking.Contains(t)||portalOpen.Contains(t)||submitting.Contains(t));
        var web=new WebView2();
        var host=new Window{Content=web,Width=1220,Height=820,Opacity=0,ShowInTaskbar=false,ShowActivated=false,
            WindowStyle=WindowStyle.None,IsHitTestVisible=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=-20000};
        int sent=0;
        string note="未找到可安全删除的聊天";
        try{
            if(!valid()||await RecheckWebOwner(a)!=1){note="账号未核实，已跳过";return;}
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
            core.Navigate(target);await Task.Delay(4200);
            foreach(var t in a.Cloud.Where(v=>CleanPolicy.ChatCandidate(a,v)).OrderByDescending(v=>v.Due).ToArray()){
                if(!valid())break;
                var tag=t.Tag();
                var id=await step("find",tag,"");
                if(id==null||!System.Text.RegularExpressions.Regex.IsMatch(id,@"^/c/[0-9a-fA-F-]{36}$"))continue;
                target=site+id;core.Navigate(target);await Task.Delay(3800);
                foreach(var action in new[]{"open","request","confirm"}){
                    if(!valid()||!CleanPolicy.ChatCandidate(a,t)||tag!=t.Tag())break;
                    if(action=="confirm"&&(await RecheckWebOwner(a)!=1||!valid()||!CleanPolicy.ChatCandidate(a,t)))break;
                    if(await step(action,tag,id)!="ok")break;
                    if(action=="confirm")sent++;
                    await Task.Delay(850);
                }
                if(!valid())break;
                target=site+"/";core.Navigate(target);await Task.Delay(3300);
            }
        }catch(Exception){note="网页未就绪或状态变化，已停止";}
        finally{
            web.Dispose();host.Close();cleaning=null;
            if(!quitting&&cfg.Accounts.Contains(a)){
                a.Cleanup.ChatCheck=U.Now;
                a.Cleanup.ChatNote=sent>0?"已提交删除 "+sent+" 条，以官网为准":note;
                try{e.Save();}catch(Exception){Toast("无法保存清理状态");}
                if(manual)Toast(a.Cleanup.ChatNote);
            }
        }
    }
}
}
