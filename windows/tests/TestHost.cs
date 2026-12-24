using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
namespace ShiQi {
class TestHost {
    static void Assert(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
    static void Check(Engine engine,Profile p){
        int offset=(int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes;
        Func<object,string> send=data=>U.Json().Serialize(PhoneActions.Apply(engine,(Dictionary<string,object>)U.Json().DeserializeObject(U.Json().Serialize(data))).GetAwaiter().GetResult());
        string a=p.Id;var keys=p.Queue.Select(z=>z.Key()).Reverse().ToArray();
        send(new{op="order",account=a,keys=keys});Assert(p.Queue.First().Key()==keys.First(),"reorder");
        send(new{op="ignore",account=a,key=keys[0]});Assert(p.Queue[0].Ignored,"ignore");
        send(new{op="choose",account=a,key=keys[1],value=true});Assert(p.Queue[1].Checked,"choose");
        send(new{op="schedule",offset=offset,account=a,task=new{id=new string('c',24),kind="custom",days=31,times="01:00,13:30",title="demo",job="batch"}});
        var plan=p.Plans.Single();Assert(plan.Days==31&&plan.Batch.Count==2&&plan.Times=="01:00,13:30","workdays + multiple times + ignored job");
        send(new{op="verify",account=a,key=plan.Id});Assert(plan.Enabled,"read back from disk");
        send(new{op="toggle",account=a,key=plan.Id});Assert(!plan.Enabled,"disable");
        send(new{op="ignore",account=a,key=keys[0]});
        send(new{op="schedule",offset=offset,account=a,task=new{id=plan.Id,kind="custom",days=127,times="05:00,15:00",title="changed",job="batch"}});
        plan=p.Plans.Single();Assert(!plan.Enabled&&plan.Batch.Count==2&&plan.Days==127,"edit preserves disabled state and original selection");
        send(new{op="delete",account=a,key=plan.Id});Assert(p.Plans.Count==0,"delete");
        foreach(string k in new[]{"five","week","both"}){
            send(new{op="schedule",offset=offset,account=a,task=new{id=new string('b',24),kind=k,title=k,delay=17,weekMask=63,start="07:00",end="21:00",repeat=true,job="smart"}});
            plan=p.Plans.Single();Assert(plan.Repeat&&plan.Days==63&&plan.Delay==17&&plan.Action==2,k+" restricted window + smart mode");
            send(new{op="delete",account=a,key=plan.Id});
        }
        Assert(p.ResetDelay(2)==17&&p.ResetDelay(3)==17,"delays persisted");
        var task=new CloudTask{Title="testcloud",Due=U.Now+1800,Confirmed=true};p.Cloud.Add(task);
        Assert(send(new{op="pair"}).Contains("mirror-"+task.Id),"desktop cloud mirror");
        bool rejected=false;
        try{send(new{op="schedule",account=a,task=new{id=new string('d',24),kind="custom",due=task.Due*1000}});}catch(Rule){rejected=true;}
        Assert(rejected&&p.Plans.Count==0,"colliding local plan rejected");
        task.Archived=true;Assert(!send(new{op="pair"}).Contains("mirror-"+task.Id),"archived task hidden");
    }
    public static void Main(string[] args) {
        if(args.Length!=1||(args[0]!="--isolated"&&args[0]!="--checks"))return;
        U.Root=Path.Combine(Path.GetTempPath(),"QuotaDemo-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(U.Root);
        var c=new Config{Paused=true};
        var p=new Profile{Owner="ExampleTestKey",Name="演示账号",Home=U.Root};
        p.Cached=new Snapshot{Owner=p.Owner,Email="demo@example.org",Plan="Plus",At=U.Now,
            Five=new WindowData{Used=32,Reset=U.Now+9600},Week=new WindowData{Used=9,Reset=U.Now+275200}};
        c.Accounts.Add(p);
        foreach(var title in new[]{"整理移动端组件","补充边界用例","测试排期"})p.Queue.Add(new Pending{Title=title,Thread=title,Turn="1",Updated=U.Now-180,Model="sample"});
        c.Save();
        var e=new Engine(c);
        try {
            if(args[0]=="--checks"){Check(e,p);return;}
            using(var server=new PhoneServer(IPAddress.Loopback,U.Root,code=>{Console.WriteLine("TEST PAIR "+code);return true;},async req=>{
                string op=req.S("op");Console.WriteLine("request "+op);
                if(new[]{"run","activate","scan","refresh"}.Contains(op))throw new Rule("Test mode");
                return await PhoneActions.Apply(e,req);
            })){
                Console.WriteLine("READY");
                for(int i=0;i<900&&!File.Exists("stop.test");i++)Thread.Sleep(1000);
            }
        }finally{
            if(Directory.GetParent(U.Root).FullName.TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\')&&Path.GetFileName(U.Root).StartsWith("QuotaDemo-"))
                Directory.Delete(U.Root,true);
        }
    }
}
}
