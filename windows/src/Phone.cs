using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace ShiQi {
sealed class PhoneServer : IDisposable {
    readonly TcpListener listener;
    readonly X509Certificate2 cert;
    readonly string fingerprint;
    readonly Func<Map, Task<object>> handle;
    readonly Func<string,bool> authorize;
    readonly string phoneFile;
    readonly SemaphoreSlim slots=new SemaphoreSlim(3);
    volatile bool closed;
    UdpClient discovery;
    static bool LocalPeer(IPAddress remote){
        if(!Private(remote))return false;
        foreach(var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()){
            if(nic.OperationalStatus!=System.Net.NetworkInformation.OperationalStatus.Up)continue;
            foreach(var u in nic.GetIPProperties().UnicastAddresses){
                if(!Private(u.Address)||u.IPv4Mask==null)continue;
                var mask=u.IPv4Mask.GetAddressBytes();
                var x=u.Address.GetAddressBytes();var y=remote.GetAddressBytes();
                if(mask[0]==255&&Enumerable.Range(0,4).All(i=>(x[i]&mask[i])==(y[i]&mask[i])))return true;
            }
        }
        return false;
    }
    async Task Discover(){
        while(!closed){
            try{
                var packet=await discovery.ReceiveAsync();
                var addr=packet.RemoteEndPoint.Address;
                if(packet.Buffer.Length!=37||packet.RemoteEndPoint.Port<1024)continue;
                string s=Encoding.ASCII.GetString(packet.Buffer);
                if(!System.Text.RegularExpressions.Regex.IsMatch(s,@"\ACQS1:[a-f0-9]{32}\z")||!LocalPeer(addr))continue;
                var data=Encoding.ASCII.GetBytes(s+":"+fingerprint);
                discovery.Send(data,data.Length,packet.RemoteEndPoint);
                await Task.Delay(100);
            }catch(Exception){if(!closed)Thread.Sleep(500);}
        }
    }
    int pairing;
    public DateTime Until;
    public static string Hex(byte[] data){return BitConverter.ToString(data).Replace("-","");}
    public static string Digest(byte[] data){using(var sha=SHA256.Create())return Hex(sha.ComputeHash(data));}
    public static bool Private(IPAddress ip){
        var b=ip.GetAddressBytes();
        return b.Length==4 && (b[0]==10 || b[0]==192 && b[1]==168 || b[0]==172 && b[1]>=16 && b[1]<32);
    }
    static X509Certificate2 Identity(string dir){
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"identity.bin");
        if(File.Exists(path))return new X509Certificate2(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser),(string)null,X509KeyStorageFlags.UserKeySet);
        using(var key=RSA.Create()){
            key.KeySize=2048;
            var req=new CertificateRequest("CN=Quota Companion",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
            using(var created=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddHours(-1),DateTimeOffset.UtcNow.AddYears(3))){
                var bytes=created.Export(X509ContentType.Pfx);
                File.WriteAllBytes(path,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            }
        }
        return Identity(dir);
    }
    public PhoneServer(IPAddress ip,string dir,Func<string,bool> allow,Func<Map,Task<object>> callback){
        handle=callback;authorize=allow;phoneFile=Path.Combine(dir,"device.pub");
        cert=Identity(dir);fingerprint=Digest(cert.RawData);
        listener=new TcpListener(ip,38467);listener.ExclusiveAddressUse=true;listener.Start(4);
        Until=DateTime.UtcNow.AddMinutes(2);
        if(ip.Equals(IPAddress.Any)){
            try{discovery=new UdpClient(38467);Task.Run((Func<Task>)Discover);}
            catch(SocketException){listener.Stop();cert.Dispose();throw;}
        }
        Task.Run((Func<Task>)Loop);
    }
    async Task Loop(){
        while(!closed){
            try{
                var client=await listener.AcceptTcpClientAsync();
                if(!slots.Wait(0)){client.Close();continue;}
                StartClient(client);
            }catch(Exception){if(!closed)Thread.Sleep(500);}
        }
    }
    async void StartClient(TcpClient c){
        try{await Task.Run(()=>Serve(c));}catch(IOException){}catch(AuthenticationException){}catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.GetType().Name);}finally{c.Close();slots.Release();}
    }
    static string ReadLine(Stream s){
        var b=new StringBuilder();
        while(b.Length<65536){int n=s.ReadByte();if(n==10)return b.ToString();if(n<32||n>126)break;b.Append((char)n);}
        throw new IOException();
    }
    void Serve(TcpClient client){
        IPAddress addr=((IPEndPoint)client.Client.RemoteEndPoint).Address;
        
        if(!IPAddress.IsLoopback(addr)&&!LocalPeer(addr))return;
        client.ReceiveTimeout=10000;client.SendTimeout=10000;
        using(var stream=new SslStream(client.GetStream(),false)){
            stream.AuthenticateAsServer(cert,false,SslProtocols.Tls12,false);
            
            byte[] bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
            string nonce=Hex(bytes);
            var challenge=Encoding.ASCII.GetBytes(nonce+"\n");stream.Write(challenge,0,challenge.Length);
            var fields=ReadLine(new BufferedStream(stream)).Split(' ');
            if(fields.Length!=3||fields[0].Length!=344||fields[1].Length!=344||closed)return;
            string modulus=fields[0];
            bool known=File.Exists(phoneFile)&&File.ReadAllText(phoneFile)==modulus;
            if(!known&&DateTime.UtcNow>Until)return;
            using(var rsa=RSA.Create()){
                var key=Convert.FromBase64String(modulus);
                if(key.Length!=256)return;
                rsa.ImportParameters(new RSAParameters{Modulus=key,Exponent=new byte[]{1,0,1}});
                if(!rsa.VerifyData(Encoding.UTF8.GetBytes(fingerprint+nonce+fields[2]),Convert.FromBase64String(fields[1]),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))return;
            }
            var req=U.Json().Deserialize<Map>(Encoding.UTF8.GetString(Convert.FromBase64String(fields[2])));
            if(req.S("op")=="pair"){
                if(DateTime.UtcNow>Until||Interlocked.Exchange(ref pairing,1)!=0)return;
                try{
                    var code=Digest(Encoding.UTF8.GetBytes(fingerprint+modulus+nonce)).Substring(0,10);
                    if(!authorize(code)||closed||DateTime.UtcNow>Until)return;
                    File.WriteAllText(phoneFile,modulus);Until=DateTime.MinValue;
                }finally{Interlocked.Exchange(ref pairing,0);}
            }else if(!known)return;
            if(closed||!File.Exists(phoneFile)||File.ReadAllText(phoneFile)!=modulus)return;
            object result;
            try{result=handle(req).GetAwaiter().GetResult();}
            catch(Exception e){result=new {ok=false,message=U.Err(e)};}
            if(closed)return;
            byte[] data=Encoding.UTF8.GetBytes(U.Json().Serialize(result)+"\n");
            stream.Write(data,0,data.Length);
        }
    }
    public void Dispose(){closed=true;if(discovery!=null)discovery.Close();listener.Stop();cert.Dispose();}
}
partial class MainWin {
    PhoneServer link;
    string lanError="";
    DateTime nextPrompt;
    void StopLan(){if(link!=null)link.Dispose();link=null;}
    void StartLan(){
        if(link!=null||quitting)return;
        try{
            string dir=Path.Combine(U.Root,"mobile");
            link=new PhoneServer(IPAddress.Any,dir,
                code=>Dispatcher.Invoke(()=>{
                    if(quitting||link==null||DateTime.UtcNow<nextPrompt)return false;
                    nextPrompt=DateTime.UtcNow.AddSeconds(10);
                    return MessageBox.Show("仅在你刚请求配对且手机显示相同代码时允许。\n\n"+code+"\n\n允许这台手机查看账号、管理计划和续跑工作区？将替换之前的手机。","核对手机配对码",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
                }),request=>Dispatcher.Invoke(()=>PhoneRequest(request)));
            link.Until=File.Exists(Path.Combine(dir,"device.pub"))?DateTime.MinValue:DateTime.MaxValue;
            lanError="";
        }catch(Exception ex){lanError=U.Err(ex);}
    }
    void PhoneSettings(){
        string dir=Path.Combine(U.Root,"mobile");
        var status=Txt("",13,Muted);
        Action show=()=>status.Text=link==null?"已关闭 "+lanError:
            (File.Exists(Path.Combine(dir,"device.pub"))?"已配对 · 自动连接":"等待手机配对")+"  ·  "+String.Join(" / ",Dns.GetHostAddresses(Dns.GetHostName()).Where(PhoneServer.Private));
        show();
        var form=V(Txt("连接手机",20,Ink,true),Pad(Txt("电脑可用网线或 Wi-Fi。手机打开续跑队列即可搜索本机。仅在可信网络开启，首次请核对配对码。",13,Muted),0,8),Pad(status,0,12));
        var win=Dialog("连接 Android",form,500);
        Action stop=()=>{StopLan();cfg.LanEnabled=false;cfg.Save();show();};
        form.Children.Add(Pad(V(Primary("开启连接并允许新手机配对",()=>{
            cfg.LanEnabled=true;cfg.Save();StartLan();
            if(link!=null){link.Until=DateTime.UtcNow.AddMinutes(2);status.Text="已允许新手机配对 2 分钟";}else show();
        }),Pad(H(Btn("关闭连接",stop),Pad(Btn("撤销配对",()=>{
            stop();File.Delete(Path.Combine(dir,"device.pub"));status.Text="已撤销";
        }),8),Pad(Btn("返回",win.Close),8)),0,10)),0,12));
        win.ShowDialog();
    }
    async Task<object> PhoneRequest(Map req){
        if(link==null||quitting)throw new Rule("连接已关闭");
        return await PhoneActions.Apply(e,req);
    }
}
static class PhoneActions {
    static object Window(WindowData w){return w==null?null:new{left=w.Left,reset=w.Reset*1000};}
    static string Kind(int k){return new[]{"custom","custom","five","week","both"}[k];}
    static object Export(Profile p,Engine engine){
        var s=engine.PlannerView(p);
        return new{
            id=p.Id,name=p.DisplayName(),email=s==null?"":s.Email,plan=s==null?"":s.Plan,online=engine.Online(p),
            at=s==null?0:s.At*1000,five=s==null?null:Window(s.Five),week=s==null?null:Window(s.Week),
            runner=engine.Runner(engine.Selected)==p,queue=p.Queue.Select(j=>new{key=j.Key(),title=j.Title,model=j.Model,updated=j.Updated*1000,ignored=j.Ignored,@checked=j.Checked}).ToArray(),
            fiveDelay=p.ResetDelay(2),weekDelay=p.ResetDelay(3),
            cloud=p.Cloud.Where(c=>!c.Archived&&c.CleanedAt==0).Select(c=>new{
                id="mirror-"+c.Id,title=c.Title,source="mirror",confirmed=c.Confirmed,pending=c.SubmissionPending,
                days=c.RepeatDays,clock=U.Local(c.Due).ToString("HH:mm"),due=c.Next()*1000,tag=c.Tag(),
                detail="电脑登记 · "+(c.Confirmed?"云端已登记":c.SubmissionPending?"等待核验":"草稿")+" · 请在电脑上管理"
            }).ToArray(),
            tasks=p.Plans.Where(r=>!r.Finished).Select(r=>new{
                id=r.Id,title=r.Title,source="pc",paused=!r.Enabled,status=r.Last,kind=Kind(r.Kind),delay=r.Delay,
                repeat=r.Repeat,due=r.Due*1000,days=r.Kind==1?r.Days:0,clock=r.Kind==1?r.Times.Split(',')[0]:U.Local(r.Due).ToString("HH:mm"),
                times=r.Times,weekMask=r.Days,start=r.Start,end=r.End,job=r.Batch!=null?(r.CheckedOnly?"checked":"batch"):r.Thread!=""?p.Queue.Where(j=>j.Thread==r.Thread&&j.Turn==r.Turn).Select(j=>j.Key()).FirstOrDefault()??"missing":r.Action==2?"smart":r.Action==1?"picked":"",
                detail=r.Label()+" · "+r.ActionLabel()+(r.Kind>=2?" · 延迟 "+r.Delay+" 分钟":"")+(r.Kind==1?" · "+r.Times:"")
            }).ToArray(),
            logs=p.Log.Take(300).Select(l=>new{title=l.Title!=""?l.Title:l.What,source="pc",due=l.Due*1000,actual=l.Started*1000,checkedAt=l.At*1000,
                @checked=l.At*1000,activation=Planning.Eligible(p,l),result=l.Outcome()+" · "+l.Detail,model=l.Model,ended=l.Ended*1000}).ToArray()
        };
    }
    static bool True(Map req,string k){return req.Get(k) is bool&&(bool)req.Get(k);}
    static Plan Build(Profile p,Map t,Snapshot snap,Plan old){
        string kind=t.S("kind"),job=t.S("job");
        int days=checked((int)t.L("days"));
        if(days<0||days>127||t.S("title").Length>80)throw new Rule("计划格式无效");
        var plan=new Plan{Title=t.S("title"),Kind=kind=="custom"?(days>0?1:0):kind=="five"?2:kind=="week"?3:kind=="both"?4:-1};
        if(plan.Kind<0)throw new Rule("未知计划类型");
        if(old!=null){plan.Id=old.Id;}
        if(plan.Kind==0){
            plan.Due=t.L("due")/1000;
            if(plan.Due<=U.Now||plan.Due>253402214399L)throw new Rule("请选择未来时间");
        }else if(plan.Kind==1){
            int mins;plan.Days=days;plan.Times=t.S("times")!=""?t.S("times"):t.S("clock");
            if(plan.Times.Length>180||plan.Times.Split(',').Any(v=>!U.Time(v,out mins)))throw new Rule("时间格式无效");
            plan.Repeat=true;
        }else{
            int minutes;
            plan.Delay=checked((int)t.L("delay"));plan.Start=t.S("start");plan.End=t.S("end");plan.Repeat=True(t,"repeat");
            plan.Days=t.Get("weekMask")==null?127:checked((int)t.L("weekMask"));
            if(plan.Delay<0||plan.Delay>1440||plan.Days<1||plan.Days>127||!U.Time(plan.Start,out minutes)||!U.Time(plan.End,out minutes))
                throw new Rule("重置条件无效");
        }
        if(job!=""){
            plan.Action=job=="smart"?2:1;
            if(job=="batch"||job=="checked"){
                plan.CheckedOnly=job=="checked";
                plan.Batch=old!=null&&old.Batch!=null&&old.CheckedOnly==plan.CheckedOnly?new List<string>(old.Batch):p.Queue.Where(j=>!j.Ignored&&(!plan.CheckedOnly||j.Checked)).Select(j=>j.Key()).ToList();
            }else if(job!="smart"&&job!="picked"){
                var item=p.Queue.SingleOrDefault(j=>j.Key()==job&&!j.Ignored);
                if(item==null)throw new Rule("任务已被忽略或不在队列");
                plan.Thread=item.Thread;plan.Turn=item.Turn;
            }
            if(plan.Action==1&&Engine.Pick(p,plan).Count==0)throw new Rule("没有匹配的续跑任务");
        }
        plan.Sync(snap,U.Now);
        if(old!=null)plan.Enabled=old.Enabled;
        if(plan.Due>0&&p.Plans.Any(r=>r!=old&&!r.Finished&&r.Due/60==plan.Due/60))throw new Rule("同一时刻已有本机计划");
        if(plan.Due>0&&p.Cloud.Any(c=>!c.Archived&&c.CleanedAt==0&&c.Next()/60==plan.Due/60))throw new Rule("电脑已登记同一时刻的云端任务");
        return plan;
    }
    static async Task Perform(Engine e,Profile p,Plan r){await e.Run(p,r,true);}
    public static async Task<object> Apply(Engine e,Map req){
        var cfg=e.Data;string op=req.S("op"),key=req.S("key"),message="已同步电脑";
        var p=cfg.Accounts.SingleOrDefault(z=>z.Id==req.S("account"));
        if(op=="pauseAll"){cfg.Paused=!cfg.Paused;e.Save();}
        else if(op=="scan"){await e.ScanLocal();}
        else if(op!="pair"){
            if(new[]{"run","order","choose","ignore"}.Contains(op)){
                p=e.Runner(p??e.Selected);
                if(op=="run")p=await e.RefreshRunner(p);
            }
            if(p==null||p.Owner=="")throw new Rule("账号未连接，请重新配对");
            var job=p.Queue.SingleOrDefault(j=>j.Key()==key);
            var r=p.Plans.SingleOrDefault(x=>x.Id==key&&!x.Finished);
            switch(op){
                case "refresh":if(e.QuotaSync!=null)message=await e.QuotaSync(p);else await e.Refresh(p.Home);break;
                case "ignore":case "choose":
                    if(job==null)throw new Rule("请刷新队列");
                    if(op=="ignore")job.Ignore(!job.Ignored);else if(!job.Ignored)job.Checked=True(req,"value");
                    e.Save();break;
                case "order":
                    var keys=(req.Get("keys") as System.Collections.IEnumerable??new object[0]).Cast<string>().ToList();
                    if(keys.Count!=p.Queue.Count||keys.Distinct().Count()!=keys.Count||p.Queue.Any(j=>!keys.Contains(j.Key())))throw new Rule("队列已变化");
                    p.Queue.Sort((a,b)=>keys.IndexOf(a.Key()).CompareTo(keys.IndexOf(b.Key())));e.Save();break;
                case "verify":case "toggle":case "delete":
                    if(r==null)throw new Rule("计划不存在");
                    if(op=="verify"){
                        var saved=Config.Load().Accounts.Single(a=>a.Id==p.Id).Plans.Single(x=>x.Id==r.Id);
                        if(U.Json().Serialize(saved)!=U.Json().Serialize(r))throw new Rule("本机保存内容不一致");
                        message="已核对电脑保存的计划";
                    }else{
                        if(e.Jobs.ContainsKey(p.Id))throw new Rule("此账号仍有任务在执行");
                        if(op=="delete")p.Plans.Remove(r);else{r.Enabled=!r.Enabled;if(r.Enabled)r.Sync(e.View(p),U.Now);}
                        e.Save();
                    }
                    break;
                case "schedule":
                    var t=req.Obj("task");
                    var old=p.Plans.SingleOrDefault(x=>x.Id==t.S("id"));
                    if(old==null&&t.S("id").Length!=24)throw new Rule("原计划已不存在");
                    if(old!=null&&(old.Finished||e.Jobs.ContainsKey(p.Id)))throw new Rule("原计划不可修改");
                    var plan=Build(p,t,e.View(p),old);
                    if(plan.Kind!=0&&req.L("offset")!=TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes)
                        throw new Rule("电脑和手机时区不同，请先统一时区再安排重复任务");
                    plan.FollowResume=plan.Thread!=""||plan.Batch!=null;
                    if(old==null)p.Plans.Add(plan);else p.Plans[p.Plans.IndexOf(old)]=plan;
                    p.RememberDelay(plan.Kind,plan.Delay);e.Save();message="已保存到电脑";break;
                case "activate":case "run":
                    if(!e.Online(p)||e.Busy(p)||e.Jobs.ContainsKey(p.Id))throw new Rule("电脑需要登录该账号并处于空闲状态");
                    var run=new Plan{Title="手机立即激活"};
                    if(op=="run"){
                        var reason=e.View(p).Block(cfg.Guard);
                        if(reason!="")throw new Rule(reason);
                        if(job==null||job.Ignored)throw new Rule("没有可执行的任务");
                        run.Thread=job.Thread;run.Turn=job.Turn;run.Title="手机继续任务";run.Action=1;
                    }
                    var pending=Perform(e,p,run);
                    await Task.WhenAny(pending,Task.Delay(2500));
                    message="已请求电脑处理，请刷新执行记录";break;
                default:throw new Rule("未支持的指令");
            }
        }
        return new{ok=true,op=op,changedAccount=p==null?"":p.Id,changedKind=op=="schedule"?req.Obj("task").S("kind"):"",message=message,paused=cfg.Paused,accounts=cfg.Accounts.Where(a=>a.Owner!="").Select(a=>Export(a,e)).ToArray()};
    }
}
}
