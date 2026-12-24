using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Automation;

namespace ShiQi
{
partial class MainWin
{
    static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");
    static long MinuteCeiling(long stamp) { return (stamp + 59) / 60 * 60; }
    // Keep in-progress input separate until a validated schedule is saved.
    static TextBox DelayField(Profile owner, ComboBox trigger, bool cloud, Plan original = null)
    {
        var values = new[] { "", "", owner.ResetDelay(2).ToString(), owner.ResetDelay(3).ToString(), "5" };
        if (original != null && original.Kind >= 2) values[original.Kind] = original.Delay.ToString();
        Func<int> kind = () => trigger.SelectedIndex + (cloud ? 1 : 0);
        var field = Edit(values[kind()]);
        field.TextChanged += (s, args) => {
            int k = kind();
            if (k >= 2) values[k] = field.Text;
        };
        trigger.SelectionChanged += (s, args) => {
            int k = kind();
            if (k >= 2) field.Text = values[k];
        };
        return field;
    }
    static DateTime SuggestedTime(Snapshot snap, Profile owner)
    {
        long at = Snapshot.Suggest(snap, owner:owner).Due;
        return U.Local(MinuteCeiling(at > U.Now ? at : U.Now + 300));
    }
    // Intermediate values stay in the dialog until the user accepts them.
    internal static DateTime RollValue(DateTime value, int column, int delta)
    {
        Func<int,int,int> wrap = (x,count) => ((x + delta) % count + count) % count;
        int y=value.Year, m=value.Month, d=value.Day, h=value.Hour, min=value.Minute;
        if (column==0) y=Math.Max(1,Math.Min(9999,y+delta));
        if (column==1) m=wrap(m-1,12)+1;
        int days=DateTime.DaysInMonth(y,m);
        d=column==2 ? wrap(d-1,days)+1 : Math.Min(d,days);
        if (column==3) h=wrap(h,24);
        if (column==4) min=wrap(min,60);
        return new DateTime(y,m,d,h,min,0);
    }

    class MomentFields : Grid
    {
        public DateTime Value;
        public event Action Changed = delegate {};
        public readonly Button DateButton,TimeButton;
        readonly TextBlock day,clock;
        public MomentFields(MainWin app, DateTime initial)
        {
            ColumnDefinitions.Add(new ColumnDefinition {Width = new GridLength(1.35,GridUnitType.Star)});
            ColumnDefinitions.Add(new ColumnDefinition());
            day=Txt("",14,Ink,true);
            clock=Txt("",15,Ink,true);
            DateButton=Face("日期",Icons[1],day,()=>app.ShowWheel(this,true));
            TimeButton=Face("时间","M12,2 A10,10 0 1 1 11.99,2 M12,6 L12,12 L16,14",clock,()=>app.ShowWheel(this,false));
            SetColumn(TimeButton,1);
            Children.Add(Pad(DateButton,0,0,6));
            Children.Add(Pad(TimeButton,6));
            Set(initial);
        }
        static Button Face(string name,string icon,TextBlock value,Action action)
        {
            var button=Btn("",action);
            button.Height=46;
            button.Padding=T(12,0,13,0);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Content=Row(H(Glyph(icon,Blue,16),Pad(value,10)),Glyph("M3,2 L9,8 L3,14",Muted,9));
            button.ToolTip="选择"+name;
            return button;
        }
        public void Set(DateTime value)
        {
            Value=DateTime.SpecifyKind(value,DateTimeKind.Unspecified);
            day.Text=Value.ToString("yyyy年M月d日  ddd",Chinese);
            clock.Text=Value.ToString("HH:mm",CultureInfo.InvariantCulture);
            AutomationProperties.SetName(DateButton,"日期 "+day.Text);
            AutomationProperties.SetName(TimeButton,"时间 "+clock.Text);
            Changed();
        }
    }

    sealed class Dial : Grid
    {
        const int Step=40;
        readonly TextBlock[] numbers=new TextBlock[5];
        readonly TranslateTransform slide=new TranslateTransform();
        readonly int unit;
        readonly Action<int,int> move;
        double start, offset;
        bool dragged;
        int wheel;
        public Dial(int index,Action<int,int> change)
        {
            unit=index; move=change;
            Focusable=true;
            Height=5*Step;
            Cursor=Cursors.Hand;
            Background=Brushes.Transparent;
            ClipToBounds=true;
            AutomationProperties.SetName(this,new[]{"年","月","日","小时","分钟"}[unit]);
            var rows=V(); rows.RenderTransform=slide;
            for (int i=0;i<5;i++)
            {
                int depth=Math.Abs(i-2);
                var t=Txt("",depth==0?22:depth==1?17:14,depth==0?Blue:depth==1?Ink:"#97A6BC",depth==0);
                t.TextAlignment=TextAlignment.Center;
                numbers[i]=t;
                var holder=new Grid { Height=Step };
                holder.Children.Add(t);
                rows.Children.Add(holder);
            }
            var outline=Box(null,"Transparent",0,9,false);
            outline.Height=40;
            outline.Margin=T(2);
            outline.IsHitTestVisible=false;
            outline.BorderThickness=new Thickness(1);
            outline.BorderBrush=Brushes.Transparent;
            Action highlight=()=>{
                outline.BorderBrush=B(IsKeyboardFocused?Blue:IsMouseOver?"#8FAFFA":"Transparent");
                outline.Background=B(IsKeyboardFocused?"#DCE8FF":IsMouseOver?"#E2EBFF":"Transparent");
            };
            GotKeyboardFocus+=(s,args)=>highlight();
            LostKeyboardFocus+=(s,args)=>highlight();
            MouseEnter+=(s,args)=>highlight();
            MouseLeave+=(s,args)=>highlight();
            Children.Add(outline);
            Children.Add(rows);
            PreviewMouseWheel+=(s,a)=>{
                a.Handled=true;
                Focus();
                if(Math.Sign(wheel)!=Math.Sign(a.Delta)) wheel=0;
                wheel+=a.Delta;
                int turns=wheel/120;
                wheel%=120;
                if(turns!=0) Shift(-turns*((Keyboard.Modifiers&ModifierKeys.Shift)!=0?5:1));
            };
            MouseLeftButtonDown+=(s,a)=>{
                Focus(); CaptureMouse(); start=a.GetPosition(this).Y; offset=0; dragged=false; a.Handled=true;
            };
            MouseMove+=(s,a)=>{
                if(!IsMouseCaptured || a.LeftButton!=MouseButtonState.Pressed) return;
                double distance=start-a.GetPosition(this).Y;
                if(Math.Abs(distance)>4) dragged=true;
                int ticks=(int)Math.Round((distance-offset)/Step);
                if(ticks!=0) { offset+=ticks*Step; Shift(ticks); }
            };
            MouseLeftButtonUp+=(s,a)=>{
                if(!IsMouseCaptured) return;
                ReleaseMouseCapture();
                if(!dragged) Shift(Math.Max(-2,Math.Min(2,(int)(a.GetPosition(this).Y/Step)-2)));
                a.Handled=true;
            };
            KeyDown+=(s,a)=>{
                if(a.Key==Key.Left || a.Key==Key.Right)
                {
                    var all=((Panel)Parent).Children;
                    int k=all.IndexOf(this);
                    all[(k+(a.Key==Key.Left?-1:1)+all.Count)%all.Count].Focus();
                    a.Handled=true;
                    return;
                }
                int n=a.Key==Key.Up?-1:a.Key==Key.Down?1:a.Key==Key.PageUp?-5:a.Key==Key.PageDown?5:0;
                if(n!=0) {Shift(n);a.Handled=true;}
            };
        }
        void Shift(int n)
        {
            if(n==0) return;
            move(unit,n);
            if(SystemParameters.ClientAreaAnimation)
                slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(Math.Sign(n)*12,0,TimeSpan.FromMilliseconds(105))
                    { EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut} });
        }
        public void Draw(DateTime dt)
        {
            string format=new[]{"yyyy年","MM月","dd日","HH","mm"}[unit];
            for(int i=0;i<5;i++)
                numbers[i].Text=unit==0 && (dt.Year+i-2<1 || dt.Year+i-2>9999) ? "" :
                    RollValue(dt,unit,i-2).ToString(format,CultureInfo.InvariantCulture);
            AutomationProperties.SetHelpText(this,numbers[2].Text+"，按上下方向键调整");
        }
    }

    void ShowWheel(MomentFields target,bool date)
    {
        var value=target.Value;
        var title=Txt("",19,Ink,true);
        var grid=new Grid {Height=200};
        var labels=new UniformGrid { Rows=1,Columns=date?3:2 };
        foreach(var caption in date?new[]{"年","月","日"}:new[]{"小时","分钟"})
        {
            var t=Txt(caption,12,Muted);
            t.TextAlignment=TextAlignment.Center;
            labels.Children.Add(t);
        }
        var band=Box(null,Soft,0,11,false);
        band.Height=40;
        grid.Children.Add(band);
        var cols=new UniformGrid { Rows=1, Columns=date?3:2 };
        grid.Children.Add(cols);
        Action paint=delegate {
            title.Text=date?value.ToString("yyyy年M月d日  dddd",Chinese):
                value.ToString(target.DateButton.Visibility==Visibility.Collapsed?"HH:mm":"M月d日  ddd    HH:mm",Chinese);
            foreach(Dial d in cols.Children) d.Draw(value);
        };
        for(int i=date?0:3;i<(date?3:5);i++)
            cols.Children.Add(new Dial(i,(unit,delta)=>{value=RollValue(value,unit,delta);paint();}));
        var quick=new UniformGrid{Rows=1,Columns=3};
        for(int i=0;i<3;i++)
        {
            int index=i;
            string label=date?new[]{"今天","明天","后天"}[i]:new[]{"−5 分钟","＋5 分钟","＋30 分钟"}[i];
            var step=Btn(label,()=>{
                if(date) value=DateTime.Today.AddDays(index).Add(value.TimeOfDay);
                else
                {
                    double delta=new[]{-5,5,30}[index];
                    if((delta>0 && value>DateTime.MaxValue.AddMinutes(-delta)) ||
                       (delta<0 && value<DateTime.MinValue.AddMinutes(-delta))) return;
                    value=value.AddMinutes(delta);
                }
                paint();
                cols.Children[date?2:1].Focus();
            },Pale,Blue);
            step.Padding=T(6,7,6,7);
            quick.Children.Add(Pad(step,3,0,3));
        }
        var wheels=V(quick,Pad(labels,0,14),Pad(grid,0,1));
        var input=Edit("");
        input.Visibility=Visibility.Collapsed;
        input.FontSize=18;
        string format=date?"yyyy-MM-dd":"HH:mm";
        var info=Txt("滚轮或 ↑ ↓ 调整　← → 切列　Shift + 滚轮快调",12,Muted);
        Button toggle=null;
        toggle=Btn("键盘输入",()=>{
            bool manual=wheels.Visibility==Visibility.Visible;
            input.Visibility=manual?Visibility.Visible:Visibility.Collapsed;
            wheels.Visibility=manual?Visibility.Collapsed:Visibility.Visible;
            info.Foreground=B(Muted);
            toggle.Content=manual?"使用滚轮":"键盘输入";
            info.Text=manual?(date?"例如 2027-03-08 或 20270308":"24 小时制，例如 09:30 或 0930"):"滚轮或 ↑ ↓ 调整　← → 切列　Shift + 滚轮快调";
            if(manual) { input.Text=value.ToString(format,CultureInfo.InvariantCulture);input.Focus();input.SelectAll(); }
            else cols.Children[0].Focus();
        },Pale,Blue);
        var panel=V(Row(title,toggle),Pad(wheels,0,15),Pad(input,0,18),Pad(info,0,5));
        var win=Dialog(date?"选择日期":"选择时间",panel,450);
        if(!preview) win.Owner=Window.GetWindow(target)??this;
        win.ShowInTaskbar=false;
        var cancel=Btn("取消",win.Close,Pale,Ink);
        cancel.IsCancel=true;
        var confirm=Primary("确定",()=>{
            if(input.Visibility==Visibility.Visible)
            {
                DateTime parsed;
                if(!DateTime.TryParseExact(input.Text.Trim(),date?new[]{"yyyy-MM-dd","yyyy-M-d","yyyyMMdd"}:new[]{"HH:mm","H:mm","HHmm"},
                    CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed))
                { info.Text="请输入有效值，格式为 "+format; info.Foreground=B(Red);return; }
                value=date?parsed.Date.Add(value.TimeOfDay):value.Date.Add(parsed.TimeOfDay);
            }
            target.Set(value);
            win.Close();
        });
        confirm.IsDefault=true;
        win.PreviewKeyDown+=(s,a)=>{
            if(a.Key==Key.Escape) { a.Handled=true;win.Close();return; }
            if(a.Key==Key.Enter && !(Keyboard.FocusedElement is Button))
            { a.Handled=true;confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return; }
            if(a.Key==Key.F2)
            { a.Handled=true;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return; }
            if(wheels.Visibility==Visibility.Visible && ((a.Key>=Key.D0 && a.Key<=Key.D9) ||
               (a.Key>=Key.NumPad0 && a.Key<=Key.NumPad9)))
            {
                int digit=(int)a.Key-(int)(a.Key>=Key.NumPad0?Key.NumPad0:Key.D0);
                a.Handled=true;
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                input.Text=digit.ToString();
                input.CaretIndex=1;
            }
        };
        panel.Children.Add(Pad(Split(Pad(cancel,0,0,6),Pad(confirm,6)),0,17));
        paint();
        win.ContentRendered+=(s,a)=>cols.Children[date?2:1].Focus();
#if CHECK_UI
        if(preview)
        {
            CaptureDialog(win,date?"date-wheel":"time-wheel");
            var original=target.Value;
            var handle=new WindowInteropHelper(win).EnsureHandle();
            var source=HwndSource.FromHwnd(handle);
            Action<UIElement,Key,RoutedEvent> key=(control,k,routed)=>{
                var args=new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,k);
                args.RoutedEvent=routed;
                control.RaiseEvent(args);
                if(!args.Handled) throw new Exception("Unhandled "+k);
            };
            var dial=(Dial)cols.Children[date?2:1];
            var scrollEvent=new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,-120);
            scrollEvent.RoutedEvent=Mouse.PreviewMouseWheelEvent;
            dial.RaiseEvent(scrollEvent);
            if(!scrollEvent.Handled || value!=RollValue(original,date?2:4,1)) throw new Exception("mouse wheel");
            key(dial,Key.Up,Keyboard.KeyDownEvent);
            if(value!=original) throw new Exception("up arrow");
            key(dial,Key.Down,Keyboard.KeyDownEvent);
            key(dial,Key.Left,Keyboard.KeyDownEvent);
            key(dial,Key.Right,Keyboard.KeyDownEvent);
            if(value!=RollValue(original,date?2:4,1)) throw new Exception("down arrow");
            if(date)
            {
                Click((Button)quick.Children[1]);
                if(value.Date!=DateTime.Today.AddDays(1)) throw new Exception("tomorrow");
                key(win,Key.Escape,Keyboard.PreviewKeyDownEvent);
                if(target.Value!=original) throw new Exception("escape mutated value");
            }
            else
            {
                value=new DateTime(2028,2,28,23,59,0);
                Click((Button)quick.Children[1]);
                if(value!=new DateTime(2028,2,29,0,4,0)) throw new Exception("midnight adjustment");
                Click(toggle);
                input.Text="0930";
                key(win,Key.Enter,Keyboard.PreviewKeyDownEvent);
                if(target.Value!=new DateTime(2028,2,29,9,30,0)) throw new Exception("keyboard commit");
                target.Set(original);
            }
            return;
        }
#endif
        win.ShowDialog();
    }
}
}
