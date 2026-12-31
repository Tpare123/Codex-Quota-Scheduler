using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace ShiQi
{
partial class MainWin
{
    void ReportCloud(Profile owner,CloudTask item)
    {
        var outcome=Pick(new[]{"请选择官网执行结果","执行成功","执行失败"},0);
        var known=Check("我知道官网显示的实际执行时间",false);
        var time=new MomentFields(this,U.Local(item.Due));
        time.Visibility=Visibility.Collapsed;
        known.Click+=(s,a)=>time.Visibility=known.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
        var error=Txt("",13,Red);
        var panel=V(Txt("登记已执行的云端任务",18,Ink,true),Pad(Txt(Identity(owner),13,Muted),0,7),
            Pad(Txt("计划时间    "+ExactTime(item.Due),13,Ink),0,8),
            Field("仅按官网实际执行结果登记。没有执行记录时请取消。",outcome),
            Pad(known,0,10),Pad(time,0,6),error);
        var win=Dialog("登记执行结果",panel,530);
        var cancel=Btn("取消",win.Close);cancel.IsCancel=true;
        var ok=Primary("确认登记",()=>{
            if(outcome.SelectedIndex<1){error.Text="请先选择执行结果。";return;}
            if(known.IsChecked==true && (time.Value>DateTime.Now || TimeZoneInfo.Local.IsInvalidTime(time.Value) ||
                TimeZoneInfo.Local.IsAmbiguousTime(time.Value))){error.Text="请核对实际时间。";return;}
            owner.FinishCloud(item,outcome.SelectedIndex==2,known.IsChecked==true?U.Unix(time.Value):0);
            e.Save();win.Close();
        });
        panel.Children.Add(Pad(Split(Pad(cancel,0,0,6),Pad(ok,6)),0,14));
        win.ShowDialog();
    }

    static string WebHome(Profile a)
    {
        return Path.Combine(U.Root,"web-profiles",U.Hash(a.Id+"|"+a.Owner));
    }
    static bool SchedulePage(string source)
    {
        Uri url;
        return Uri.TryCreate(source,UriKind.Absolute,out url) && url.Scheme=="https" &&
            url.Host=="chatgpt.com" && url.IsDefaultPort && url.AbsolutePath.TrimEnd('/')=="/scheduled";
    }
    static string EmbeddedScript(long due,string tag="",bool submit=false,int days=0)
    {
        using(var sr=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("schedule.js")))
            return "(()=>{const SHIQI_REPEAT="+days+";const SHIQI_DESKTOP_TASK="+due+";const SHIQI_TAG="+U.Json().Serialize(tag)+";const SHIQI_COMMIT="+(submit?"true":"false")+";"+sr.ReadToEnd()+"\n})();";
    }
    static string AddressScript=@"(()=>{
        if(location.origin!=='https://chatgpt.com'|| !/^\/scheduled\/?$/.test(location.pathname))return '';
        const elements=document.querySelectorAll('[data-testid*=profile-button],[data-testid*=account-button],[data-testid*=user-menu],[data-testid*=accounts-profile],[role=menu] [data-testid*=profile],[role=menu] [data-testid*=account-info],[data-testid=profile-menu] [data-testid*=email]');
        const addresses=new Set();
        for(const el of elements){
            if(!el.getClientRects().length)continue;
            const addr=(el.innerText+' '+(el.getAttribute('aria-label')||'')).match(/[a-z0-9_.+%-]+@[a-z0-9.-]+\.[a-z]{2,}/ig);
            if(addr)addr.forEach(v=>addresses.add(v.toLowerCase()));
        }
        return addresses.size==1?[...addresses][0]:'';
    })()";
    // Compare only an address displayed by the web UI, never read browser storage.
    static int CompareAddress(Profile a,string address)
    {
        var q=a.Cached;
        if(q==null || String.IsNullOrWhiteSpace(address)) return 0;
        if(!String.IsNullOrEmpty(q.LoginHash)) return U.Hash(address.Trim().ToLowerInvariant())==q.LoginHash?1:-1;
        if(q.Mask.Contains("@") && !String.Equals(q.Mask,Snapshot.Masked(address)+address.Substring(address.IndexOf('@')),
            StringComparison.OrdinalIgnoreCase)) return -1;
        return 0;
    }
    // Reopen the visible account page in the same WebView2 profile before committing.
    // A login can change while the scheduled task form is open.
    static async Task<int> RecheckWebOwner(Profile a,Func<WebView2,Task> readQuota=null)
    {
        var web=new WebView2();
        var host=new Window{Content=web,Width=1024,Height=780,Opacity=0,ShowInTaskbar=false,
            ShowActivated=false,WindowStyle=WindowStyle.None,IsHitTestVisible=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=-20000};
        try
        {
            host.Show();
            var env=await CoreWebView2Environment.CreateAsync(null,WebHome(a),null);
            await web.EnsureCoreWebView2Async(env);
            var core=web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsWebMessageEnabled=false;
            core.Settings.AreDefaultScriptDialogsEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.NewWindowRequested+=(s,args)=>args.Handled=true;
            core.PermissionRequested+=(s,args)=>args.State=CoreWebView2PermissionState.Deny;
            core.NavigationStarting+=(s,args)=>{if(!AccountPage(args.Uri)&&(readQuota==null||!UsagePage(args.Uri)))args.Cancel=true;};
            core.Navigate(AccountUrl);
            for(int i=0;i<24;i++)
            {
                await Task.Delay(450);
                if(!AccountPage(core.Source))continue;
                var value=U.Json().Deserialize<string>(await web.ExecuteScriptAsync(SettingsAddress));
                if(!AccountPage(core.Source)||value=="login")return 0;
                if(!String.IsNullOrEmpty(value))
                {
                    int match=CompareAddress(a,value);
                    if(match==1&&readQuota!=null)await readQuota(web);
                    return match;
                }
            }
            return 0;
        }
        finally {web.Dispose();host.Close();}
    }
    readonly System.Collections.Generic.HashSet<CloudTask> submitting=new System.Collections.Generic.HashSet<CloudTask>();
    void OpenCloud(Profile owner,CloudTask item,bool manage=false)
    {
        try {
            if(cleaning==owner){Toast("此账号正在检查已完成任务，请稍后再试");return;}
            if(checking.Contains(item)||portalOpen.Contains(item)||submitting.Contains(item)||!owner.Cloud.Contains(item))return;
            if(owner.Cloud.Any(x=>portalOpen.Contains(x)) || cfg.Accounts.Any(a=>CloudGuard.SameOwner(owner,a)&&a.Cloud.Any(x=>submitting.Contains(x))))
            {Toast("该账号正在处理一条云端任务，请稍后再试。");return;}
            if(!RuntimeReady()) {Toast("内置浏览器不可用。请在偏好设置检查 WebView2。");return;}
            if(!manage && !item.CanSubmit()){VerifyCloud(owner,item);return;}
            Portal(owner,item,manage||item.SubmissionPending);
        }
        catch(Exception){Toast("无法加载内置窗口，请解压完整发布包并检查 WebView2 运行时。草稿仍在本机。");}
    }
    void Portal(Profile owner,CloudTask item,bool manage)
    {
        var window=new Window{ Owner=this,Icon=logo,Title="ChatGPT 定时任务  ·  "+owner.DisplayName(),
            Width=Math.Min(1120,SystemParameters.WorkArea.Width),Height=Math.Min(840,SystemParameters.WorkArea.Height),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,Background=B("White"),
            ShowInTaskbar=false};
        var web=new WebView2();
        var state=Txt("正在加载该账号独立的 ChatGPT 窗口…",13,Blue,true);
        var address=Txt("",12,Muted);
        if(!manage && !item.Confirmed && item.RepeatDays!=0)item.Due=item.Next();
        bool creating=!manage && !item.Confirmed && item.Due>U.Now;
        bool disposed=false,waiting=false,started=false,polling=false,attempted=false,verified=false;
        bool background=creating;
        string requestedOwner=owner.Owner;
        long requestedDue=item.Due;
        int requestedDays=item.RepeatDays;
        string requestedLogin=owner.Cached==null?"":owner.Cached.LoginHash;
        int clearCount=0;
        string lastClear="";
        bool followUp=true;
        Action<string> stop=code=>{
            followUp=false;
            if(owner.Cloud.Contains(item) && cfg.Accounts.Contains(owner)){item.RecordCheck(code);e.Save();}
            Toast(DescribeCheck(code)+"，未再次提交。");
            window.Close();
        };
        Action reveal=()=>{
            if(!background||disposed)return;
            background=false;
            window.Left=SystemParameters.WorkArea.Left+(SystemParameters.WorkArea.Width-window.Width)/2;
            window.Top=SystemParameters.WorkArea.Top+(SystemParameters.WorkArea.Height-window.Height)/2;
            window.Opacity=1;window.Activate();
        };
        if(creating)
        {
            if(!item.Tagged){item.Tagged=true;item.Verdict="";e.Save();}
            window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=-20000;window.Top=-20000;
            window.Opacity=0;window.ShowActivated=false;
        }
        var deadline=new DispatcherTimer{Interval=TimeSpan.FromSeconds(90)};
        deadline.Tick+=(s,a)=>{deadline.Stop();reveal();};
        bool wrongAccount=false,located=false;
        int navigation=0;
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(900)};
        var home=Btn("重新识别账号",()=>{if(web.CoreWebView2!=null)web.CoreWebView2.Navigate(AccountUrl);});
        var bind=Btn("补充邮箱",()=>{
            var input=Edit("");
            var note=Txt("仅保存在本机的邮箱校验值，用于自动核对登录账号。",12,Muted);
            var panel=V(Txt("补充旧档案的完整邮箱",18,Ink,true),Pad(Txt(Identity(owner),13,Muted),0,8),
                Field("此账号的登录邮箱",input),Pad(note,0,6));
            var dialog=Dialog("邮箱校验",panel,460);
            dialog.Owner=window;
            var cancel=Btn("取消",dialog.Close);cancel.IsCancel=true;
            panel.Children.Add(Pad(H(cancel,Pad(Primary("保存",()=>{
                string value=input.Text.Trim().ToLowerInvariant();
                var q=owner.Cached;
                if(q==null || !String.IsNullOrEmpty(q.LoginHash)) {dialog.Close();return;}
                if(!Regex.IsMatch(value,@"^[^@\s]+@[^@\s]+\.[^@\s]+$")||!q.Mask.Contains("@")||CompareAddress(owner,value)<0)
                {note.Text="此邮箱与账号提示不符，请检查。";note.Foreground=B(Red);return;}
                q.LoginHash=U.Hash(value);e.Save();dialog.Close();
            }),8)),0,12));
            dialog.ShowDialog();
        });
        bind.Visibility=owner.Cached!=null && String.IsNullOrEmpty(owner.Cached.LoginHash)?Visibility.Visible:Visibility.Collapsed;
        var copy=Btn("复制创建指令",()=>{Clipboard.SetText(CloudInstruction(U.Local(item.Next()),item.Tagged?item.Tag():"",item.RepeatDays));state.Text="已复制，可粘贴到对应账号的 ChatGPT App。";});
        copy.Visibility=Visibility.Collapsed; // Manual fallback is offered only outside an active submission.
        var controls=new WrapPanel();
        foreach(var b in new[]{home,copy,bind,Btn("关闭",window.Close)}) controls.Children.Add(Pad(b,0,3,8,0));
        var head=Pad(V(Row(Txt("目标账号   "+Identity(owner),14,Ink,true),Txt(item.Schedule()+"   ·   本机时间",13,Ink)),
            Pad(address,0,5),Pad(state,0,7),Pad(controls,0,6)),18,12,18,12);
        var layout=new DockPanel(); DockPanel.SetDock(head,Dock.Top);layout.Children.Add(head);layout.Children.Add(web);window.Content=layout;
        portalOpen.Add(item);
        if(creating)creatingNow[item]=()=>{followUp=false;window.Close();};
        window.Closed+=(s,a)=>{
            creatingNow.Remove(item);
            portalOpen.Remove(item);
            disposed=true;timer.Stop();deadline.Stop();web.Dispose();
            submitting.Remove(item);
            if(cfg.Accounts.Contains(owner)&&owner.Cloud.Contains(item)&&!Application.Current.Dispatcher.HasShutdownStarted){
                if(followUp)VerifyCloud(owner,item);
                else if(page==1)Render();
            }
        };
        timer.Tick+=async (s,a)=>{
            if(disposed || polling || waiting)return;
            if(!owner.Cloud.Contains(item)||!cfg.Accounts.Contains(owner)){window.Close();return;}
            polling=true;
            int seq=navigation;
            try
            {
                if(AccountPage(web.CoreWebView2.Source))
                {
                    var addr=U.Json().Deserialize<string>(await web.ExecuteScriptAsync(SettingsAddress));
                    if(disposed||seq!=navigation||waiting||String.IsNullOrEmpty(addr))return;
                    if(addr=="login"){reveal();state.Text="请登录目标账号，登录后将自动识别。";return;}
                    int cmp=CompareAddress(owner,addr);
                    if(cmp!=1)
                    {
                        verified=false;reveal();state.Foreground=B(Red);
                        state.Text=DescribeCheck(cmp<0?"wrong":"legacy");return;
                    }
                    verified=true;bind.Visibility=Visibility.Collapsed;
                    if(String.IsNullOrEmpty(requestedLogin))requestedLogin=owner.Cached.LoginHash;
                    if(creating&&!attempted&&!background){
                        window.Opacity=0;window.Left=-20000;window.Top=-20000;background=true;deadline.Start();
                    }
                    web.CoreWebView2.Navigate(U.Site);return;
                }
                if(!SchedulePage(web.CoreWebView2.Source))return;
                if(creating && (item.Due<=U.Now || !owner.Cloud.Contains(item) || item.Confirmed))
                {timer.Stop();reveal();state.Text="计划时间已过或状态已改变，请核对官网。";return;}
                if(!started && attempted && item.SubmissionPending){window.Close();return;}
                if(!started)
                {
                    var result=await web.ExecuteScriptAsync(AddressScript);
                    if(disposed || seq!=navigation || waiting)return;
                    var email=U.Json().Deserialize<string>(result);
                    int match=CompareAddress(owner,email);
                    wrongAccount=match<0;
                    if(wrongAccount){verified=false;reveal();state.Foreground=B(Red);state.Text="网页账号不匹配，已停止填写。请在网页切换到目标账号。";return;}
                    if(!verified && match!=1){reveal();state.Text="请在网页登录目标账号，然后点「重新识别账号」。";return;}
                    if(!creating)
                    {

                        if(located)return;
                        string code=await Inspect(web,item,"locate",item.PriorDue>0?item.PriorDue:item.Next());
                        if(disposed || seq!=navigation || waiting)return;
                        if(code=="ambiguous"){located=true;state.Text="同一编号对应多条任务，无法自动选择。请核对官网记录，勿重复创建。";return;}
                        located=code=="found"||code=="done"||code=="paused"||code=="tag"||code=="rule"||code=="partial"||code=="completedNoTime"||code=="pausedNoTime"||code=="time";
                        state.Foreground=B(Blue);
                        state.Text=located?"已标出匹配的任务。请在网页中完成修改或删除，关闭后自动检验。":
                            "正在定位 "+item.Tag()+" · "+U.Stamp(item.PriorDue>0?item.PriorDue:item.Next())+"，关闭窗口会自动检验。";
                        return;
                    }
                    if(attempted||item.SubmissionPending)return;
                    var existing=await Inspect(web,item,"preflight",item.Due);
                    if(disposed||seq!=navigation||waiting)return;
                    if(existing=="loading"){
                        clearCount=0;
                        if(!background){state.Text="官网列表尚未确认，未提交。请关闭后重新检验。";timer.Stop();}
                        return;
                    }
                    if(existing=="login"){reveal();state.Text="请登录后重新识别账号。";return;}
                    if(!CloudGuard.Clear(existing)){stop(existing);return;}
                    clearCount=existing==lastClear?clearCount+1:1;lastClear=existing;
                    if(clearCount<3)return;
                    if(!background){stop("timeout");return;}
                    state.Foreground=B(Blue);
                    started=attempted=true;
                    state.Text="正在校验并创建，请勿重复提交。";
                    await web.ExecuteScriptAsync(EmbeddedScript(item.Due,item.Tag(),true,item.RepeatDays));
                    return;
                }
                var status=await web.ExecuteScriptAsync(@"(()=>{const n=document.getElementById('sq-active');return n?[n.dataset.message||'',n.dataset.ack||'',!!n.sqCommit?'ready':'']:['','','']})()");
                if(disposed || seq!=navigation || waiting)return;
                var data=U.Json().Deserialize<string[]>(status);
                if(data==null || data.Length!=3)return;
                if(data[2]=="ready" && !item.SubmissionPending && verified && background)
                {
                    if(!owner.Cloud.Contains(item)||!cfg.Accounts.Contains(owner)||item.Due<=U.Now||!SchedulePage(web.CoreWebView2.Source)){window.Close();return;}
                    state.Text="正在复核登录账号…";
                    string audit=await CloudGuard.ReadPreflight(()=>BackgroundCheck(owner,item,true),
                        ()=>!disposed && seq==navigation && !waiting && background && !quitting && !item.SubmissionPending &&
                            owner.Owner==requestedOwner && owner.Cloud.Contains(item) && item.Due==requestedDue && item.Due>U.Now);
                    if(disposed||seq!=navigation||waiting)return;
                    if(!CloudGuard.Clear(audit)){stop(audit);return;}
                    int recheck=await RecheckWebOwner(owner);
                    if(disposed||seq!=navigation||waiting||!background)return;
                    if(recheck!=1 || !verified || owner.Owner!=requestedOwner || owner.Cached==null || owner.Cached.LoginHash!=requestedLogin ||
                        owner.Cached.Owner!=requestedOwner || !cfg.Accounts.Contains(owner) || !owner.Cloud.Contains(item)
                        || item.Confirmed || item.RepeatDays!=requestedDays || item.Due!=requestedDue || item.Due<=U.Now || !SchedulePage(web.CoreWebView2.Source))
                    {
                        timer.Stop();verified=false;state.Foreground=B(Red);
                        state.Text="未提交 · "+DescribeCheck(recheck<0?"wrong":"identity");
                        reveal();return;
                    }
                    if(!CloudGuard.Reserve(cfg,owner,item)){stop("reserved");return;}
                    copy.Visibility=Visibility.Collapsed;
                    home.IsEnabled=false;
                    var sent=await web.ExecuteScriptAsync(@"(()=>{const node=document.getElementById('sq-active');return typeof node?.sqCommit==='function'?node.sqCommit():null;})()");
                    if(disposed)return;
                    if(sent=="true"){item.MarkSubmitted(owner);e.Save();}
                    if(sent=="false"){
                        CloudGuard.NotSent(cfg,owner,item);
                        var next=item.Then;
                        if(next!=null&&next.Matches(owner,item)&&item.CanSubmit()){
                            followUp=false;window.Close();item.Then=null;
                            if(next.Delete)owner.Cloud.Remove(item);
                            else try{owner.SaveDraft(item,next.Due,next.Title,next.Days);}
                                catch(Rule ex){Toast(ex.Message);e.Save();return;}
                            e.Save();
                            if(!next.Delete&&!next.LocalOnly)OpenCloud(owner,item);
                            return;
                        }
                        window.Close();return;
                    }
                    if(sent!="true"){window.Close();return;}
                    return;
                }
                if(data[2]=="ready"&&!background){stop("timeout");return;}
                if(data[0].StartsWith("未识别到创建回执")){window.Close();return;}
                if(data[0]!="")state.Text=data[0];
                if(data[1]=="yes")
                {
                    timer.Stop();
                    item.WebAcknowledged=true;item.SubmissionPending=false;owner.ConfirmCloud(item);
                    item.Verdict="";item.CheckedAt=0;owner.Cleanup.OnCloudSaved();nextSweep=0;e.Save();
                    window.Close();
                }
                else if(data[0].StartsWith("未提交"))
                {
                    if(background && !item.SubmissionPending && Regex.IsMatch(data[0],@"^未提交 · (月份|日历月份未更新|请核对日期|日期未更新|请手动选择日期|请手动选择月份)"))
                    {stop("calendar");return;}
                    reveal();state.Foreground=B(Red);state.Text="未提交 · 表单核验未通过。请关闭并检查计划，避免重复创建。";
                }
            }
            catch(Exception){if(!disposed){
                timer.Stop();
                if(item.SubmissionPending){window.Close();return;}
                reveal();state.Text="未能确认网页或保存提交记录，已停止。请关闭后复查。";
            }}
            finally{polling=false;}
        };
        window.Loaded+=async(s,a)=>{
            try
            {
                var env=await CoreWebView2Environment.CreateAsync(null,WebHome(owner),null);
                if(disposed)return;
                await web.EnsureCoreWebView2Async(env);
                if(disposed)return;
                var core=web.CoreWebView2;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.Settings.IsWebMessageEnabled=false;
                core.PermissionRequested+=(sender,eventArgs)=>eventArgs.State=CoreWebView2PermissionState.Deny;
                core.NavigationStarting+=(sender,args)=>{
                    navigation++;clearCount=0;located=false;waiting=true;started=false;wrongAccount=false;if(!SchedulePage(args.Uri))verified=false;
                    Uri u;
                    if(!Uri.TryCreate(args.Uri,UriKind.Absolute,out u)||u.Scheme!="https"){args.Cancel=true;return;}
                    address.Text="正在访问   "+u.GetLeftPart(UriPartial.Authority);
                };
                core.NavigationCompleted+=(sender,args)=>{
                    waiting=false;
                    if(disposed)return;
                    if(!args.IsSuccess){reveal();state.Text="网页加载失败。可返回重试，或将创建指令粘贴到 ChatGPT App。";return;}
                    var uri=new Uri(core.Source);address.Text="当前网站   "+uri.GetLeftPart(UriPartial.Authority);
                    state.Foreground=B(Blue);
                    state.Text=AccountPage(core.Source)?"正在自动识别账号…":!SchedulePage(core.Source)?"请登录目标账号，再点「重新识别账号」。":
                        !creating?"仅核对官网记录，过期任务不会自动补发。":attempted?"请核对是否已经创建。需要重试时请重新确认账号。":"请核对目标账号。";
                    timer.Start();
                };
                core.Navigate(AccountUrl);
            }
            catch(Exception){if(!disposed){reveal();state.Text="内置浏览器不可用，请检查 WebView2 运行时。";}}
        };
        if(creating)
        {
            submitting.Add(item);
            if(page==1)Render();
            deadline.Start();
            window.Show();
        }
        else window.ShowDialog();
    }
#if CHECK_UI
    async Task TestWeb(string dir)
    {
        var a=new Profile{Owner="123456",Cached=new Snapshot{LoginHash=U.Hash("demo@example.com")}};
        if(WebHome(a)==WebHome(new Profile{Id=a.Id,Owner="OTHER"}) || WebHome(a)==WebHome(new Profile{Owner=a.Owner}) || CompareAddress(a,"wrong@example.com")!=-1 ||
            CompareAddress(a,"demo@example.com")!=1 || CompareAddress(a,"")!=0 ||
            SchedulePage("https://chatgpt.com.example.com/scheduled") || !SchedulePage(U.Site))
            throw new Exception("identity isolation");
        var web=new WebView2();
        var test=new Window{Content=web,Width=850,Height=660,Opacity=0,ShowInTaskbar=false,ShowActivated=false};
        test.Show();
        try
        {
            var env=await CoreWebView2Environment.CreateAsync(null,WebHome(a),null);
            await web.EnsureCoreWebView2Async(env);
            var fixture=Path.Combine(U.Root,"offline");
            Directory.CreateDirectory(fixture);
            File.WriteAllText(Path.Combine(fixture,"index.html"),@"<!doctype html><meta charset='utf-8'>
            <button data-testid='profile-button'>demo@example.com</button><main><button onclick='document.querySelector(""dialog"").show()'>添加任务</button></main>
            <dialog role='dialog'><textarea></textarea><button role='switch' aria-checked='false'>重复</button>
            <button id='date'></button><input type='time'><button aria-label='模型'>GPT-6 Luna</button><button aria-label='推理'>轻度</button>
            <button onclick='window.sent=true'>创建</button></dialog>");
            var core=web.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping("test.invalid",fixture,CoreWebView2HostResourceAccessKind.DenyCors);
            var loaded=new TaskCompletionSource<bool>();
            core.NavigationCompleted+=(s,args)=>loaded.TrySetResult(args.IsSuccess);
            core.Navigate("https://test.invalid/index.html");
            if(!await loaded.Task)throw new Exception("fixture");
            var due=MinuteCeiling(U.Now+86400);
            await web.ExecuteScriptAsync("document.getElementById('date').textContent=new Date("+due+"000).toLocaleDateString('en-US',{month:'short',day:'numeric',year:'numeric'})");
            var addr=await web.ExecuteScriptAsync(AddressScript.Replace("https://chatgpt.com","https://test.invalid").Replace("scheduled","index.html"));
            if(CompareAddress(a,U.Json().Deserialize<string>(addr))!=1)throw new Exception("visible account");
            await web.ExecuteScriptAsync(EmbeddedScript(due).Replace("https://chatgpt.com","https://test.invalid").Replace("scheduled","index.html"));
            string check="";
            for(int i=0;i<45;i++)
            {
                await Task.Delay(200);
                check=await web.ExecuteScriptAsync("document.getElementById('sq-active')?.dataset.message");
                if(check.Contains("尚未提交。请确认账号") || check.Contains("未提交 · "))break;
            }
            if(!check.Contains("尚未提交。请确认账号") ||
                await web.ExecuteScriptAsync("!window.sent && document.querySelector('textarea').value.includes('数字 1') && document.querySelector('input').value==='"+
                    U.Local(due).ToString("HH:mm")+"'")!="true")
                throw new Exception("web form "+check);
            var demo=new CloudTask{Due=due,Tagged=true};
            await web.ExecuteScriptAsync(@"document.body.innerHTML='<main><div role=row><div role=cell>只回复数字 1。不要调用工具。 ["+demo.Tag()+@"]</div><time datetime='+new Date("+due+@"000).toISOString()+'>时间</time></div></main>'");
            string probe=ProbeScript(demo,"check",due).Replace("https://chatgpt.com","https://test.invalid").Replace("scheduled","index.html");
            var matched=await web.ExecuteScriptAsync(probe);
            if(U.Json().Deserialize<string>(matched)!="found")throw new Exception("embedded task verification "+matched);
            string cleanup;
            using(var sr=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("cleanup.js")))
                cleanup=sr.ReadToEnd().Trim().Replace("https://chatgpt.com","https://test.invalid").Replace("scheduled","index.html");
            string sample="只回复数字 1。不要调用工具。 ["+demo.Tag()+"]";
            await web.ExecuteScriptAsync("document.body.innerHTML="+U.Json().Serialize(
                "<main><div role='row'><div role='cell'><button aria-label='"+sample+"'>"+sample+"</button></div>"+
                "<div role='cell'>已完成</div><div role='cell'>一次</div></div></main>"));
            string scan=await web.ExecuteScriptAsync(cleanup+"("+U.Json().Serialize(new{action="scan",tags=new[]{demo.Tag()}})+")");
            var data=U.Json().Deserialize<ScanResult>(scan);
            if(data==null||data.state!="ok"||data.records.Single().tag!=demo.Tag())throw new Exception("cleanup WebView2 scan "+scan);
            File.WriteAllText(Path.Combine(dir,"web.txt"),"PASS WebView2 independent profile, visible owner, mismatch, time, prompt, task match, completed task recognition, no submit");
        }
        finally { web.Dispose();test.Close(); }
    }
#endif
}
}
