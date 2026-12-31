using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Markup;
using System.IO;
using System.Reflection;
using System.Globalization;
using Microsoft.Win32;
using F = System.Windows.Forms;
using P = System.Windows.Shapes.Path;
using System.Threading.Tasks;
namespace ShiQi
{
partial class MainWin : Window
{
    string[] Pages = { "额度概览", "任务列表", "续跑队列", "新建激活", "执行记录", "偏好设置" };
    Engine e;
    Config cfg
    {
        get {
            return e.Data;
        }
    }
    Profile p
    {
        get {
            return e.Selected;
        }
    }
    StackPanel body, nav;
    TextBlock sub, header, clock, footer, notice, account;
    ComboBox picker;
    Button refreshAccount;
    bool loadingPicker;
    Action refreshForm;
    ScrollViewer scroll;
    List<Action> live = new List<Action>();
    int page;
    F.NotifyIcon tray;
    bool preview, quitting;
    BitmapFrame logo;
    long toastAt;
    public MainWin(Engine engine, bool previewMode)
    {
        e = engine;
        e.QuotaSync=SyncQuota;
        preview = previewMode;
        Title = U.Title;
        SourceInitialized += (s,args) => {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            TaskbarIdentity.SetWindow(hwnd,false);
        };
        var area = SystemParameters.WorkArea;
        Width = Math.Min(1060, area.Width);
        Height = Math.Min(774, area.Height);
        MinHeight = Math.Min(570, area.Height);
        MinWidth = Math.Min(900, area.Width);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = B(Pale);
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = 14;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico");
        logo = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad)
                   .Frames.OrderByDescending(frame => frame.PixelWidth)
                   .First();
        Icon = logo;
        var side =
            new DockPanel { Width = area.Width < 940 ? 170 : 192, Background = B(Navy), LastChildFill = true };
        var brand = H(new Image { Source = logo, Width = 36, Height = 36 },
                      Pad(V(Txt("Codex", 18, "White", true), Txt("额度调度器", 13, "#91A9CA", true)), 11));
        Pad(brand, 23, 26, 8, 36);
        DockPanel.SetDock(brand, Dock.Top);
        side.Children.Add(brand);
        footer = Txt("", 12, "#B0C1DF");
        account = Txt("", 13, "White", true);
        var acct = Btn("", Accounts, "#1A2F4C");
        acct.Content = V(Txt("账号管理     ⇄", 11, "#ABBFDE"), Pad(account, 0, 7), Pad(footer, 0, 5));
        acct.HorizontalContentAlignment = HorizontalAlignment.Left;
        var bottom = Pad(V(Pad(Btn("连接手机", PhoneSettings, "#1A2F4C", "White"),0,0,0,7), acct, Pad(Txt("Windows   ·   v1.19.4", 11, "#8198BC"), 8, 17)), 14, 0, 14, 19);
        DockPanel.SetDock(bottom, Dock.Bottom);
        side.Children.Add(bottom);
        nav = Pad(V(), 13, 0, 13);
        side.Children.Add(new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                             HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var main = new DockPanel { Margin = area.Width < 1000 ? T(16, 17, 16, 12) : T(29, 23, 29, 16) };
        header = Txt("", 25, Ink, true);
        sub = Txt("", 12, Muted);
        clock = Txt("", 12, Muted);
        picker = Pick(new string[0], -1);
        picker.MinWidth = 165;
        picker.FontWeight = FontWeights.SemiBold;
        picker.FontSize = 14;
        picker.MinHeight = 39;
        picker.SelectionChanged += (s, args) =>
        {
            int i = picker.SelectedIndex;
            if (loadingPicker || i < 0 || i >= cfg.Accounts.Count) return;
            var selected = cfg.Accounts[i];
            if (p == selected) return;
            e.SelectProfile(selected, false);
            Go(page);
        };
        refreshAccount=Btn("刷新",async()=>{
            if(page==2)await ScanLocal();
            else if(page==3&&syncEditor!=null)syncEditor();
            else if(!e.IsTarget(p))Toast(await SyncQuota(p));
            else await e.Refresh(p.Home,true,true);
        });
        var head = Pad(V(Row(Row(picker, Pad(Btn("管理账号", Accounts), 8)),
                             Pad(H(clock, Pad(ProjectButton(),10), Pad(refreshAccount,8)),16)),
                         Pad(Row(header, sub),0,13)),0,0,0,13);
        DockPanel.SetDock(head, Dock.Top);
        main.Children.Add(head);
        notice = Txt("", 12, Muted);
        Pad(notice, 0, 11);
        DockPanel.SetDock(notice, Dock.Bottom);
        main.Children.Add(notice);
        body = V();
        scroll =
            new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                               HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        main.Children.Add(scroll);
        var layout = new DockPanel { Background = B(Pale) };
        DockPanel.SetDock(side, Dock.Left);
        layout.Children.Add(side);
        layout.Children.Add(main);
        // Keep form controls reachable at high DPI on a narrow work area.
        var viewport=new Border{Child=layout,Background=B(Pale)};
        viewport.SizeChanged+=(s,args)=>{
            double scale=Math.Min(1.0,Math.Max(1.0,viewport.ActualWidth)/880.0);
            layout.LayoutTransform=new System.Windows.Media.ScaleTransform(scale,scale);
        };
        Content = viewport;
        e.Changed += () =>
        {
            if (page != 5 && page != 3 || body.Children.Count == 0 || account.Text != p.DisplayName() ||
                (page!=3 && account.ToolTip as string != LoginStatus()) ||
                account.Tag as string != p.Id || picker.Items.Count != cfg.Accounts.Count)
                Render();
            else
            {
                account.ToolTip=LoginStatus();
                Paint();
                if (refreshForm != null) refreshForm();
            }
            if (!preview)
                try
                {
                    Desk.Wake(cfg, e.IsTarget);
                }
                catch
                {
                    cfg.Wake = false;
                    cfg.Save();
                    Toast("无法注册唤醒任务，请检查 Windows 计划任务权限");
                }
        };
        e.Alert += Toast;
        Closing += (s, ev) =>
        {
            if (quitting)
                return;
            ev.Cancel = true;
            if (cfg.CloseExit)
                Quit();
            else
                Hide();
        };
        if (!preview)
        {
            tray = new F.NotifyIcon { Icon = new System.Drawing.Icon(
                                          Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico"), 32,
                                          32),
                                      Text = U.Title, Visible = true };
            tray.DoubleClick += (s, a) => Command("--show");
            var menu = new F.ContextMenuStrip();
            foreach (var pair in new Dictionary<string, string> { { "打开额度调度器", "--show" },
                                                                  { "新建云端激活", "--cloud" }, { "本机立即激活", "--activate" },
                                                                  { "任务列表", "--plans" },
                                                                  { "续跑队列", "--queue" },
                                                                  { "暂停 / 恢复本机计划", "--toggle" },
                                                                  { "执行记录", "--log" } })
            {
                string k = pair.Value;
                menu.Items.Add(pair.Key, null, (s, a) => Command(k));
            }
            menu.Items.Add("退出", null, (s, a) => Quit());
            tray.ContextMenuStrip = menu;
        }
    }
    void Quit()
    {
        if (e.Jobs.Count > 0 && !Ask("仍有任务在执行。停止任务并退出额度调度器？"))
            return;
        foreach (var x in e.Jobs.Values)
            x.Cancel();
        quitting = true;
        StopLan();
        var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if(hwnd!=IntPtr.Zero)
        {
            try { TaskbarIdentity.SetWindow(hwnd,true); }
            catch(System.Runtime.InteropServices.COMException) { }
        }
        cfg.Save();
        if (tray != null)
            tray.Dispose();
        Application.Current.Shutdown();
    }
    void Toast(string t)
    {
        notice.Text = t;
        notice.Foreground = B(Blue);
        toastAt = U.Now;
        if (!IsVisible && tray != null)
            tray.ShowBalloonTip(5000, U.Title, t, F.ToolTipIcon.Info);
    }
    bool Ask(string s)
    {
        return MessageBox.Show(this, s, U.Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) ==
               MessageBoxResult.Yes;
    }
    public async void Begin(string cmd, string[] args)
    {
#if CHECK_UI
        if (preview)
        {
            await Preview(args);
            return;
        }
#endif
        if(cfg.LanEnabled)StartLan();
        UpdateRuntimeWarning();
        Render();
        if (cmd != "--activate" && cmd != "--silent")
            Command(cmd);
        var pulse = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        long lastMinute=U.Now/60;
        pulse.Tick += (s, a) =>
        {
            if(lastMinute!=U.Now/60)
            {
                bool newDay=U.Local(lastMinute*60).Date!=DateTime.Today;
                lastMinute=U.Now/60;
                if(page==3 && refreshForm!=null)refreshForm();
                if((page==1 || page==4) && IsVisible)CheckPending();
                if((page==1 && newDay) || ((page==0 || page==1) && cfg.Accounts.Any(a1=>a1.Cloud.Any(c=>c.RepeatDays!=0))))Render();
            }
            Paint();
            e.Tick();
            CleanupTick();
        };
        pulse.Start();
        long opened=U.Now;
        await e.Refresh(p.Home, false, true);
        starting=false;
        if(cmd!="--activate"&&cmd!="--toggle")SyncAll(true,opened);
        if (cmd == "--activate")
            Command(cmd);
    }
    public void Command(string cmd)
    {
        if (cmd == "--silent")
        {
            e.Tick();
            return;
        }
        if (cmd == "--toggle")
        {
            cfg.Paused = !cfg.Paused;
            e.Save();
            Toast(cfg.Paused ? "已暂停本地计划" : "已恢复本地计划");
            return;
        }
        bool reopened=!starting&&!IsVisible;
        Show();
        WindowState = WindowState.Normal;
        Activate();
        Go(cmd == "--plans" ? 1 : cmd == "--queue" ? 2 : cmd == "--cloud" ? 3 : cmd == "--log" ? 4 : 0);
        if(reopened&&cmd!="--activate")SyncAll(true);
        if (cmd == "--activate")
            Manual();
    }
    async void Manual()
    {
        if (e.Online(p))
            await e.Run(p, new Plan { Title = "立即激活" }, true);
        else
            Toast("请先刷新并确认当前登录");
    }
    CloudTask draft;
    void Go(int n,CloudTask selectedDraft=null)
    {
        draft=selectedDraft;
        page = n;
        scroll.ScrollToHome();
        Render();
        if((n==1 || n==4) && !preview)CheckPending();
    }
    string LoginStatus()
    {
        return e.Online(p) ? "在线 · " + (cfg.FollowLogin ? "跟随登录" : "固定档案") :
            e.Errors.ContainsKey(p.Home) ? e.Errors[p.Home] : "未连接";
    }
    string Identity(Profile profile)
    {
        var q = e.View(profile);
        string hint = q == null ? "" : e.Online(profile) && q.Email != "" ? q.Email : q.Mask;
        string name = profile.DisplayName();
        string id = profile.Owner.Length >= 6 ? profile.Owner.Substring(0,6) : "";
        if (id != "" && !name.Contains(id)) name += "  ·  " + id;
        return (hint == "" || hint == "已登录" ? "" : hint + "   /   ") + name;
    }
    string AccountLabel(Profile a)
    {
        return (e.Online(a) ? "已登录" : a.Owner == "" ? "待识别" : "已保存") + "    " + Identity(a);
    }
    string RuntimeWarning="";
    void UpdateRuntimeWarning()
    {
        RuntimeWarning=!RuntimeReady()?"内置浏览器不可用，请在偏好设置检查 WebView2。":
            !CliReady(cfg.Cli)?"未找到 Codex CLI，请在偏好设置检查路径。":"";
    }
    void Render()
    {
        loadingPicker = true;
        bool hasAccounts=cfg.Accounts.Count!=0;
        refreshAccount.IsEnabled=picker.IsEnabled=hasAccounts;
        picker.ItemsSource = hasAccounts ? cfg.Accounts.Select(AccountLabel).ToArray() : new[]{"暂无已保存的账号"};
        picker.SelectedIndex = hasAccounts ? cfg.Accounts.IndexOf(p) : 0;
        picker.IsEnabled=hasAccounts;
        picker.ToolTip = AccountLabel(p) + " · 选择账号只切换管理视图";
        loadingPicker = false;
        refreshForm = null;
        syncEditor = null;
        nav.Children.Clear();
        body.Children.Clear();
        live.Clear();
        for (int i = 0; i < Pages.Length; i++)
        {
            int k = i;
            bool active = page == i;
            var b = Btn("", () => Go(k), active ? "#284575" : Navy);
            var fg = active ? "#FFFFFF" : "#B1C2DD";
            b.Content = H(Glyph(Icons[i], active ? "#8CB7FF" : fg, 17), Pad(Txt(Pages[i], 14, fg, active), 14));
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Height = 46;
            nav.Children.Add(Pad(b, 0, 0, 0, 5));
        }
        if (draft!=null && !p.Cloud.Contains(draft)) draft=null;
        header.Text = page==3 && draft!=null ? (draft.Confirmed?"编辑云端任务":"修改草稿") : Pages[page];
        sub.Text =
            new[] { "本机时间  ·  切换上方账号查看其他额度",     "仅显示待办与草稿  ·  本机时区",
                    "本机共享队列 · 执行时使用当前登录", "支持单次和重复激活  ·  本机时区",
                    "仅显示实际执行 · 每个账号保留最近 300 条",    "本地调度、额度保护与 Windows 集成" }[page];
        var q = e.View(p);
        account.Tag = p.Id;
        account.ToolTip = LoginStatus();
        account.Text = p.DisplayName();
        footer.Text = (q == null ? "等待同步" : (q.Plan == "" ? "" : q.Plan + "   ·   ") + (e.Online(p) ? "已登录" : "已保存")) +
                      "\n" + (cfg.FollowLogin ? "跟随登录" : "固定查看");
        if(RuntimeWarning!="" && page!=5 && (page==0 || page==3))Add(Box(Txt(RuntimeWarning,13,Red),"#FFF5EC",10));
        if(!String.IsNullOrEmpty(cfg.RecoveryNotice))
            Add(Box(Row(Txt(cfg.RecoveryNotice,13,Ink,true),Btn("知道了",()=>{cfg.RecoveryNotice="";e.Save();Render();})),"#FFF5EC",10));
        if (!hasAccounts)
        {
            footer.Text="点击添加账号";
            sub.Text="账号管理";
            Add(Box(V(Txt("暂无已保存的账号",19,Ink,true),
                Pad(Txt("可以重新连接当前 Codex 登录，也可以在账号管理中添加其他目录。",13,Muted),0,9),
                Pad(H(Primary("连接当前 Codex 账号",()=>Reconnect(Config.DefaultHome())),
                      Pad(Btn("管理账号",Accounts),9)),0,18)),"White",24));
            if(page!=5) { Paint();return; }
        }
        if (e.Errors.ContainsKey(p.Home) && page != 1)
            Add(Box(Txt(e.Errors[p.Home], 13, Red), "#FFF1ED", 12));
        if (!e.Online(p) && p.Owner != "" && page != 1 && page != 2 && page != 3)
            Add(Box(Row(Txt((q == null ? "暂无额度快照" : "上次同步 " + U.Stamp(q.At)) +
                      "。可预设计划，本机执行需登录该账号。", 12, Ink),
                Btn("跟随当前登录",()=> { e.SelectProfile(p, true); Go(0); })), "#FFF5EC", 10));
        if (page == 0)
            Overview();
        if (page == 1)
            Plans();
        if (page == 2)
            QueuePage();
        if (page == 3)
            Cloud();
        if (page == 4)
            Logs();
        if (page == 5)
            Settings();
        Paint();
    }
    void Add(FrameworkElement child, int gap = 14)
    {
        body.Children.Add(Pad(child, 0, 0, 0, gap));
    }
    void Paint()
    {
        clock.Text = DateTime.Now.ToString("MM/dd   HH:mm:ss");
        if(cfg.Accounts.Count==0 && toastAt+9<U.Now)
        {
            notice.Text="未连接账号  ·  无本机计划";
            return;
        }
        foreach (var f in live)
            f();
        if(batchActive&&toastAt+9<U.Now){notice.Foreground=B(Blue);notice.Text=batchStatus;return;}
        if (toastAt + 9 < U.Now)
        {
            notice.Foreground = B(Muted);
            var q = e.View(p);
            notice.Text = (e.Jobs.ContainsKey(p.Id) ? "正在执行"
                           : e.Busy(p)              ? "正在同步账号和会话…"
                           : q == null              ? "等待账号连接"
                           : !e.Online(p)            ? "历史快照 " + U.Stamp(q.At)
                                                    : "同步于 " + U.Stamp(q.At)) +
                          "     ·     " +
                          (cfg.Paused ? "本地计划已暂停" : "本地计划 " + p.Plans.Count(r => r.Enabled) + " 项") +
                          "     ·     " + (cfg.CloseExit ? "关闭窗口将退出" : "关闭窗口后在托盘运行");
        }
    }
}
}
