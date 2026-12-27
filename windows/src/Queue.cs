using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace ShiQi
{
partial class MainWin
{
    static readonly ControlTemplate gripTemplate=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
           TargetType='Thumb'>
          <Border Name='handle' Background='#EFF3FA' BorderBrush='Transparent' BorderThickness='1' CornerRadius='8'>
           <Path Name='dots' Stroke='#647898' StrokeThickness='3.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
             HorizontalAlignment='Center' VerticalAlignment='Center'
             Data='M2,2 h0.15 M10,2 h0.15 M2,10 h0.15 M10,10 h0.15 M2,18 h0.15 M10,18 h0.15'/>
          </Border>
          <ControlTemplate.Triggers>
           <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='handle' Property='Background' Value='#DDE8FF'/></Trigger>
           <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='handle' Property='BorderBrush' Value='#285BE2'/></Trigger>
           <Trigger Property='IsDragging' Value='True'><Setter TargetName='handle' Property='Background' Value='#285BE2'/>
             <Setter TargetName='dots' Property='Stroke' Value='White'/></Trigger>
          </ControlTemplate.Triggers>
         </ControlTemplate>");

    static Plan QueuePlan(Profile owner,Snapshot snap,bool? checkedOnly=null)
    {
        var picked=owner.Queue.Where(x=>!x.Ignored).ToList();
        bool only=checkedOnly??picked.Any(x=>x.Checked);
        if(only)picked.RemoveAll(x=>!x.Checked);
        var plan=Snapshot.Suggest(snap,1,owner);
        plan.Batch=picked.Select(x=>x.Key()).ToList();
        plan.CheckedOnly=only;
        return plan;
    }
    async System.Threading.Tasks.Task ScanLocal(){
        try {await e.ScanLocal();}
        catch(Exception ex){Toast(U.Err(ex));}
    }
    void QueuePage()
    {
        var owner=e.Runner(p);
        int selected=owner.Queue.Count(x=>x.Checked && !x.Ignored);
        int allowed=owner.Queue.Count(x=>!x.Ignored);
        var schedule=Primary("按顺序安排续跑",()=>{
            var plan=QueuePlan(owner,e.View(owner));
            if(plan.Batch.Count>0)EditPlan(plan,null,owner);
        });
        schedule.IsEnabled=allowed>0;
        var scan=Btn("重新扫描",async()=>await ScanLocal());
        scan.IsEnabled=!e.Busy(owner);
        Add(Row(V(Txt(selected>0?"已勾选 "+selected+" 项":"可续跑 "+allowed+" 项    ·    已忽略 "+(owner.Queue.Count-allowed)+" 项",14,Ink,true),
                  Pad(Txt(selected>0?"默认只安排勾选项，可在排程窗口改为全部。":"未勾选时安排全部未忽略的任务。",12,Muted),0,4)),
                H(scan,Pad(schedule,8))),10);
        long lastCheck=0;
        var client=Txt("",13,Teal,true);
        live.Add(()=>{
            if(lastCheck+5>U.Now)return;
            lastCheck=U.Now;
            bool running=e.DesktopRunning();
            client.Text=running?"Codex 桌面端已运行":"Codex 桌面端未运行";
            client.Foreground=B(running?Teal:Ink);
        });
        Add(Box(V(client,
            Pad(Txt("扫描本机 Codex · 执行时使用当前登录 "+(e.Online(owner)?owner.DisplayName():"（执行前核验）")+"　额度不足即停止。客户端未启动时仅尝试轻量激活。",12,Muted),0,4)),Soft,12,10,false),12);
        if(owner.Queue.Count==0)
        {
            Add(Box(Txt(e.Busy(owner)?"正在扫描…":"没有因额度耗尽而中断的任务。",14,Muted),"White",24));
            return;
        }
        var cards=new List<Border>();
        int priority=0;
        foreach(var pending in owner.Queue)
        {
            var j=pending;
            bool ignore=j.Ignored;
            string number=ignore?"—":(++priority).ToString("00");
            var rank=Box(Txt(number,13,ignore?Muted:Blue,true),ignore?"#E6EBF1":Soft,6,8,false);
            rank.VerticalAlignment=VerticalAlignment.Center;
            var check=Check("",j.Checked && !ignore);
            check.IsEnabled=!ignore;
            check.ToolTip="只为勾选的任务排程";
            check.Click+=(s,args)=>{
                if(j.Ignored||!owner.Queue.Contains(j))return;
                j.Checked=check.IsChecked==true;
                e.Save();
            };
            var name=Txt(j.Title,14,ignore?Muted:Ink,true);
            name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=j.Title;
            var cwd=Txt(j.Cwd,12,Muted);cwd.TextWrapping=TextWrapping.NoWrap;cwd.TextTrimming=TextTrimming.CharacterEllipsis;cwd.ToolTip=j.Cwd;
            var info=V(name,Pad(cwd,0,3),Pad(Txt((ignore?"已忽略 · 跳过续跑":j.Code)+"   ·   "+U.Stamp(j.Updated)+"   ·   "+j.Model,12,
                ignore?Muted:Teal,ignore),0,4));
            var left=new DockPanel();
            left.Children.Add(Pad(H(rank,Pad(check,10)),0,0,8));left.Children.Add(info);
            var toggle=TaskButton(ignore?"恢复":"忽略",()=>{
                if(!owner.Queue.Contains(j))return;
                j.Ignore(!j.Ignored);e.Save();
            },ignore?Blue:Ink);
            toggle.ToolTip=ignore?"恢复到队列原位置":"跳过所有尚未提交的续跑，包括单独定时";
            var timed=TaskButton("定时",()=>{
                var plan=Snapshot.Suggest(e.View(owner),1,owner);
                plan.Thread=j.Thread;plan.Turn=j.Turn;
                EditPlan(plan,j,owner);
            });
            timed.IsEnabled=!ignore;
            var start=TaskButton("继续",async()=>{
                if(j.Ignored)return;
                if(Ask("在原目录继续“"+j.Title+"”？将使用当前登录的额度和原模型，允许工作区写入。\n若桌面端未启动，仅尝试普通激活。"))
                    {
                        var runner=await e.RefreshRunner(owner);
                        if(runner==null || !runner.Queue.Any(x=>x.Same(j)&&!x.Ignored)){
                            Toast("当前登录或会话已变化，请刷新队列");return;
                        }
                        await e.Run(runner,new Plan{Action=1,Thread=j.Thread,Turn=j.Turn},true);
                    }
            },Blue,Soft);
            start.IsEnabled=!ignore && e.Online(owner) && !e.Busy(owner);
            var grip=new Thumb{Template=gripTemplate,Width=32,Height=44,Focusable=true,Cursor=Cursors.SizeNS,
                ToolTip="上下拖动排序，或聚焦后按 ↑ ↓、Home、End。Esc 取消拖动"};
            System.Windows.Automation.AutomationProperties.SetName(grip,"调整顺序 "+j.Title);
            var card=Box(Row(left,H(toggle,timed,start,Pad(grip,12))),ignore?"#EDF0F4":"White",14,12);
            cards.Add(card);Add(card,10);
            BindGrip(grip,card,cards,owner,j);
        }
    }
    static bool MoveQueue(Profile owner,Pending item,int to)
    {
        int from=owner.Queue.IndexOf(item);
        if(from<0 || to<0 || to>=owner.Queue.Count || from==to)return false;
        owner.Queue.RemoveAt(from);owner.Queue.Insert(to,item);return true;
    }
    static int DropPosition(IList<Border> cards,int from,double y)
    {
        int pos=0;
        for(int i=0;i<cards.Count;i++)
        {
            if(i==from)continue;
            var rect=LayoutInformation.GetLayoutSlot(cards[i]);
            if(y>=rect.Top+cards[i].ActualHeight/2)pos++;
        }
        return pos;
    }
#if CHECK_UI
    double? previewDragY;
#endif
    double DragY()
    {
#if CHECK_UI
        if(preview && previewDragY.HasValue)return previewDragY.Value;
#endif
        return Mouse.GetPosition(body).Y;
    }
    void BindGrip(Thumb grip,Border card,List<Border> cards,Profile owner,Pending item)
    {
        int from=-1,to=-1;
        double initial=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(32)};
        Action update=()=>{
            if(from<0)return;
            double y=DragY();
            to=DropPosition(cards,from,y);
            var rect=LayoutInformation.GetLayoutSlot(card);
            double top=LayoutInformation.GetLayoutSlot(cards.First()).Top;
            double bottom=LayoutInformation.GetLayoutSlot(cards.Last()).Bottom-rect.Height;
            card.RenderTransform=new TranslateTransform(0,Math.Max(top,Math.Min(bottom,rect.Top+y-initial))-rect.Top);
            for(int i=0;i<cards.Count;i++)
            {
                if(i==from)continue;
                double shift=i>from && i<=to?-rect.Height:i<from && i>=to?rect.Height:0;
                cards[i].RenderTransform=shift==0?Transform.Identity:new TranslateTransform(0,shift);
            }
        };
        timer.Tick+=(s,a)=>{
            if(!grip.IsDragging|| !grip.IsLoaded){timer.Stop();return;}
            double y=Mouse.GetPosition(scroll).Y;
            int step=y<36?-14:y>scroll.ActualHeight-36?14:0;
            if(step!=0){scroll.ScrollToVerticalOffset(scroll.VerticalOffset+step);update();}
        };
        grip.DragStarted+=(s,a)=>{
            grip.Focus();
            from=to=cards.IndexOf(card);
            initial=DragY();
            card.BorderBrush=B(Blue);card.Background=B(Soft);
            Panel.SetZIndex(card,5);timer.Start();
        };
        grip.DragDelta+=(s,a)=>update();
        grip.Unloaded+=(s,a)=>{timer.Stop();if(grip.IsDragging)grip.CancelDrag();};
        grip.DragCompleted+=(s,a)=>{
            timer.Stop();
            foreach(var c in cards)c.RenderTransform=Transform.Identity;
            Panel.SetZIndex(card,0);card.BorderBrush=B(Line);card.Background=B(item.Ignored?"#EDF0F4":"White");
            if(!a.Canceled && e.Runner(p)==owner && page==2 && body.Children.Contains(card) &&
                owner.Queue.IndexOf(item)==from && MoveQueue(owner,item,to))e.Save();
            from=-1;
        };
        grip.PreviewKeyDown+=(s,a)=>{
            if(grip.IsDragging){if(a.Key==Key.Escape){grip.CancelDrag();a.Handled=true;}return;}
            int index=owner.Queue.IndexOf(item);
            int dest=a.Key==Key.Up?index-1:a.Key==Key.Down?index+1:a.Key==Key.Home?0:a.Key==Key.End?owner.Queue.Count-1:index;
            if(!MoveQueue(owner,item,dest))return;
            a.Handled=true;e.Save();
            Dispatcher.BeginInvoke(new Action(()=>{
                if(page!=2 || e.Runner(p)!=owner)return;
                var next=body.Children.OfType<Border>().SelectMany(c=>FindGrips(c)).ElementAtOrDefault(dest);
                if(next!=null){next.Focus();next.BringIntoView();}
            }),DispatcherPriority.Loaded);
        };
    }
    static IEnumerable<Thumb> FindGrips(DependencyObject obj)
    {
        var node=obj as Thumb;
        if(node!=null){yield return node;yield break;}
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++)
            foreach(var t in FindGrips(VisualTreeHelper.GetChild(obj,i)))yield return t;
    }
}
}
