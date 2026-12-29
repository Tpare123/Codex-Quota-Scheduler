using System;
using System.Collections.Generic;
using System.Linq;
namespace ShiQi
{
public class AfterCreate
{
    public string Owner, Id, Title;
    public long Original, Due;
    public int Days, OriginalDays;
    public bool Delete, LocalOnly;

    public bool Matches(Profile a,CloudTask t)
    {
        return a.Cloud.Contains(t)&&!t.Archived&&t.Tagged&&t.Id==Id&&a.Owner==Owner&&
            Original==t.Due&&OriginalDays==t.RepeatDays&&t.PriorDue==0&&t.Result==""&&t.CleanedAt==0;
    }
    public bool Ready(Profile a,CloudTask t)
    {
        return Matches(a,t)&&t.Confirmed&&!t.SubmissionPending&&(t.Verdict=="found"||t.Verdict=="paused");
    }
}

partial class MainWin
{
    readonly Dictionary<CloudTask,Action> creatingNow=new Dictionary<CloudTask,Action>();
    bool StopUnsent(CloudTask c)
    {
        Action stop;
        if(!c.CanSubmit()||!creatingNow.TryGetValue(c,out stop))return false;
        stop();
        return true;
    }
    void AfterSubmission(Profile a,CloudTask t,bool delete,long due=0,int days=0,string title="",bool local=false)
    {
        t.Then=new AfterCreate{Owner=a.Owner,Id=t.Id,Original=t.Due,OriginalDays=t.RepeatDays,
            Delete=delete,Due=due,Days=days,Title=title,LocalOnly=local};
        e.Save();
        if(!checking.Contains(t)&&!portalOpen.Contains(t)&&!submitting.Contains(t))VerifyCloud(a,t);
    }
    void ApplyAfterCreate(Profile a,CloudTask t)
    {
        var next=t.Then;
        if(quitting||next==null||!next.Ready(a,t)||cleaning==a||!RuntimeReady()||
            a.Cloud.Any(c=>checking.Contains(c)||portalOpen.Contains(c)||submitting.Contains(c)))return;
        if(!next.Delete){
            if(CloudGuard.Existing(cfg,a,next.Due,next.Days,t)!=null){Toast("改期与其他任务冲突，请重新编辑");return;}
            try{a.Reschedule(t,next.Due,next.Title,next.Days);}
            catch(Rule ex){Toast(ex.Message);return;}
        }
        t.Then=null;
        e.Save();
        if(next.Delete||(!next.LocalOnly&&t.PriorDue>0))ChangeCloud(a,t,next.Delete);
        else Toast("已保存修改");
    }
}
}
