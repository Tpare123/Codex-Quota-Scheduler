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
        var panel=V(Txt("清理激活聊天",19,Ink,true),Pad(Txt("按会话核对指令和唯一回复「1」。无本机凭据还须核实官网任务标识。额外消息和无法核实的会话会跳过。删除不可恢复。",13,Muted),0,8));
        var choices=cfg.Accounts.Select(x=>new{profile=x,box=Check(Identity(x),true)}).ToArray();
        panel.Children.Add(Pad(H(Btn("全选",()=>{foreach(var v in choices)v.box.IsChecked=true;}),
            Pad(Btn("清空选择",()=>{foreach(var v in choices)v.box.IsChecked=false;}),8)),0,12));
        var labels=choices.Select(v=>Txt("",12,Muted)).ToArray();
        Action refresh=()=>{
            for(int i=0;i<choices.Length;i++){
                var p=choices[i].profile.Cleanup;
                labels[i].Text=p.ChatLabel()+"\n"+(p.ChatScan>0?U.Stamp(p.ChatScan)+"  "+p.ChatResult:"尚未扫描官网");
            }
        };
        for(int i=0;i<choices.Length;i++){
            var v=choices[i];
            panel.Children.Add(Pad(Row(v.box,Btn("定时清理",()=>{if(!batchChats){ChatSchedule(v.profile);refresh();}})),0,10));
            panel.Children.Add(labels[i]);
        }
        refresh();
        var win=Dialog("激活聊天清理",panel,590);
        var warn=Txt("扫描仅核对官网已加载侧栏的任务编号，不删除聊天。",12,Muted);
        panel.Children.Add(Pad(warn,0,12));
        Func<bool,Task> run=async scan=>{
            if(batchChats||cleaning!=null)return;
            var selected=choices.Where(v=>v.box.IsChecked==true).Select(v=>v.profile).ToArray();
            if(selected.Length==0){warn.Text="请至少选择一个账号";return;}
            if(!scan&&!Ask("永久删除以下账号中仅回复「1」的已核实激活聊天？手动删除不受定时保留规则限制。无法恢复。\n"+String.Join("\n",selected.Select(x=>Identity(x)))))return;
            batchChats=true;
            try{
                foreach(var x in selected){
                    if(quitting||!win.IsVisible)break;
                    if(!cfg.Accounts.Contains(x))continue;
                    warn.Text=(scan?"正在扫描 ":"正在清理并复查 ")+x.DisplayName();
                    await SweepChats(x,false,scan);
                    refresh();
                }
            }finally{batchChats=false;warn.Text="检查结束，结果仅覆盖官网已加载的侧栏。";}
        };
        win.Closing+=(s,e)=>{if(batchChats&&!quitting){e.Cancel=true;warn.Text="正在核对，请稍候";}};
        panel.Children.Add(Pad(H(Btn("关闭",win.Close),Pad(Primary("扫描",async()=>await run(true)),8),Pad(Btn("扫描并永久删除",async()=>await run(false),Soft,Red),8)),0,15));
        win.ShowDialog();
    }
    void ChatSchedule(Profile x){
        var p=x.Cleanup;
        var freq=Pick(new[]{"关闭","设置云端任务后","每天","每周"},!p.DeleteChats?0:p.ChatMinute<0?1:p.ChatWeekday<0?2:3);
        var week=Pick(new[]{"周一","周二","周三","周四","周五","周六","周日"},p.ChatWeekday<0?0:(p.ChatWeekday+6)%7);
        var clock=Edit(DateTime.Today.AddMinutes(p.ChatMinute<0?180:p.ChatMinute).ToString("HH:mm"));
        var rule=Pick(new[]{"清理全部匹配","按天数保留","按条数保留"},p.ChatRetention);
        var count=Edit(p.ChatCount.ToString());
        var hint=Txt("无可靠完成时间时从首次发现起计时。永久删除无法恢复。",12,Muted);
        var dayField=Field("执行日",week);var timeField=Field("本机时间 HH:mm",clock);
        var retain=Field("保留方式",rule);var label=Txt("",13,Muted);
        var amount=Pad(V(label,count),0,10);
        var panel=V(Txt(Identity(x),13,Blue),Field("自动清理频率",freq),dayField,timeField,retain,amount,Pad(hint,0,12));
        Action sync=()=>{
            dayField.Visibility=freq.SelectedIndex==3?Visibility.Visible:Visibility.Collapsed;
            timeField.Visibility=freq.SelectedIndex>=2?Visibility.Visible:Visibility.Collapsed;
            retain.Visibility=freq.SelectedIndex>0?Visibility.Visible:Visibility.Collapsed;
            amount.Visibility=freq.SelectedIndex>0&&rule.SelectedIndex>0?Visibility.Visible:Visibility.Collapsed;
            label.Text=rule.SelectedIndex==1?"保留天数（1–365 天）":"保留最近的聊天条数（1–365 条）";
        };
        freq.SelectionChanged+=(s,e)=>sync();rule.SelectionChanged+=(s,e)=>sync();sync();
        var win=Dialog("定时清理激活聊天",panel,460);
        panel.Children.Add(Pad(H(Btn("取消",win.Close),Pad(Primary("保存设置",()=>{
            DateTime time=DateTime.Today;int n=1;
            if(freq.SelectedIndex>=2&&!DateTime.TryParseExact(clock.Text,"HH:mm",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out time)){hint.Text="请输入 24 小时时间，例如 03:00";return;}
            if(amount.Visibility==Visibility.Visible&&(!int.TryParse(count.Text,out n)||n<1||n>365)){hint.Text="请输入 1–365";return;}
            p.DeleteChats=freq.SelectedIndex>0;
            if(p.DeleteChats){p.ChatWeekday=freq.SelectedIndex==3?(week.SelectedIndex+1)%7:-1;p.ChatMinute=freq.SelectedIndex>=2?time.Hour*60+time.Minute:-2;p.ChatRetention=rule.SelectedIndex;p.ChatCount=n;}
            p.ChatPending=false;p.ChatCheck=U.Now;e.Save();win.Close();
        }),8)),0,14));win.ShowDialog();
    }
    async void ChatSweep(Profile a,bool manual){if(!batchChats)await SweepChats(a,!manual);}
    async Task SweepChats(Profile a,bool automatic,bool scan=false){
        bool manual=!automatic;
        if(cleaning!=null||!cfg.Accounts.Contains(a))return;
        cleaning=a;
        var owner=a.Owner;
        Func<bool> valid=()=>!quitting&&cfg.Accounts.Contains(a)&&a.Owner==owner&&(manual||a.Cleanup.DeleteChats)
            &&!a.Cloud.Any(t=>checking.Contains(t)||portalOpen.Contains(t)||submitting.Contains(t));
        try{
            if(automatic)a.Cleanup.ChatPending=false;
            var result=await ProcessChats(a,valid,null,scan,automatic);
            if(!quitting&&cfg.Accounts.Contains(a)){
                if(automatic)a.Cleanup.ChatCheck=U.Now;a.Cleanup.ChatScan=U.Now;a.Cleanup.ChatResult=result;
                try{e.Save();}catch(Exception){Toast("无法保存清理状态");}
                if(manual)Toast(result);
            }
        }finally{cleaning=null;}
    }
    internal static async Task<string> ProcessChats(Profile a,Func<bool> valid,Action<string> trace=null,bool scan=false,bool automatic=false){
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
            bool strict=true;
            Func<string,string,string,Task<string>> step=async(action,tag,id)=>{
                if(!valid()||core.Source!=target)return "skip";
                var arg=U.Json().Serialize(new{action,tag,id,strict});
                return U.Json().Deserialize<string>(await web.ExecuteScriptAsync(script+"("+arg+")"));
            };
            var argScan=U.Json().Serialize(new{action="inventory"});
            Func<Task<CleanPolicy.ChatRow[]>> inventory=async()=>{
                target=site+"/";
                var complete=new TaskCompletionSource<bool>();
                EventHandler<CoreWebView2NavigationCompletedEventArgs> ready=(s,e)=>complete.TrySetResult(e.IsSuccess);
                core.NavigationCompleted+=ready;
                try{
                    if(core.Source==target)core.Reload();else core.Navigate(target);
                    if(await Task.WhenAny(complete.Task,Task.Delay(25000))!=complete.Task||!await complete.Task)return null;
                }finally{core.NavigationCompleted-=ready;}
                string last=null;int stable=0;
                for(int i=0;i<45&&valid();i++){
                    await Task.Delay(700);
                    if(core.Source!=target)continue;
                    var value=U.Json().Deserialize<string>(await web.ExecuteScriptAsync(script+"("+argScan+")"));
                    if(value==null||!value.StartsWith("scan:"))continue;
                    stable=value==last?stable+1:0;last=value;
                    if(stable<3)continue;
                    int who=await RecheckWebOwner(a);
                    if(who==0&&valid())who=await RecheckWebOwner(a);
                    if(who!=1||!valid())return null;
                    return a.Cleanup.Inventory(a,value.Substring(5),U.Now);
                }
                return null;
            };
            var rows=await inventory();
            if(rows==null)return "官网未核实 · 侧栏为空、加载超时或账号变化";
            if(scan)return "官网侧栏匹配 "+rows.Length+" 条";
            var targets=automatic?a.Cleanup.SelectChats(rows,U.Now):rows;
            bool loaded=true;
            foreach(var t in targets){
                if(!valid())break;
                var tag=t.Tag;strict=t.Strict;
                if(!loaded){
                    for(int i=0;i<45&&valid();i++){
                        await Task.Delay(650);
                        if(await step("ready",tag,"")=="ok"){loaded=true;break;}
                    }
                    if(!loaded)return "已提交 "+sent+" 条 · 侧栏未加载或为空";
                    await Task.Delay(1800);
                }
                var id=await step("find",tag,t.Path);if(id!=t.Path)continue;
                if(id==null||!System.Text.RegularExpressions.Regex.IsMatch(id,@"^/c/[0-9a-fA-F-]{36}$"))continue;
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
                    if(!valid()||a.Cloud.Any(c=>c.Tag()==tag&&(c.RepeatDays!=0||c.SubmissionPending||c.PriorDue!=0||c.Due>U.Now)))break;
                    if(action=="confirm"){
                        var match=await RecheckWebOwner(a);
                        if(match==0&&valid())match=await RecheckWebOwner(a);
                        if(match!=1||!valid()||(!strict&&!a.Cloud.Any(c=>c.Tag()==tag&&CleanPolicy.ChatCandidate(a,c)))){if(trace!=null)trace("owner skipped");break;}
                    }
                    if(await step(action,tag,id)!="ok"){if(trace!=null)trace(action+" skipped");break;}
                    if(action=="confirm"){sent++;if(trace!=null)trace("submitted");await Task.Delay(2600);}
                }
                if(!valid())break;
                if(t!=targets.Last()){target=site+"/";core.Navigate(target);}
            }
            var after=sent==0?rows:await inventory();
            note=after==null?"剩余数量未核实":"官网侧栏剩余 "+after.Length+" 条";
        }catch(Exception){note="网页未就绪或状态变化，已停止";}
        finally{web.Dispose();host.Close();}
        return "已提交 "+sent+" 条 · "+note;
    }
}
}
