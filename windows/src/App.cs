using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Threading;
using System.IO;
using System.Reflection;
using System.Globalization;
using Microsoft.Win32;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("Codex 额度调度器")]
[assembly:AssemblyProduct("Codex 额度调度器")]
[assembly:AssemblyVersion("1.19.4.0")]
namespace ShiQi
{
static class Desk
{
    public static string Exe
    {
        get {
            return Assembly.GetExecutingAssembly().Location;
        }
    }
    public static void Open(string path)
    {
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    public static void Startup(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
        {
            if (on)
                k.SetValue("ShiQi", "\"" + Exe + "\" --silent");
            else
                k.DeleteValue("ShiQi", false);
        }
    }
    public static long Registered = -1;
    public static void Wake(Config c, Func<Profile, bool> active, bool validateOnly = false)
    {
        long at = !c.Wake || c.Paused ? 0
                                      : c.Accounts.Where(active)
                                            .SelectMany(x => x.Plans)
                                            .Where(x => x.Enabled && x.Due > U.Now)
                                            .Select(x => x.Due)
                                            .DefaultIfEmpty()
                                            .Min();
        if (Registered == at || Registered < 0 && !c.Wake)
        {
            Registered = at;
            return;
        }
        dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        s.Connect();
        dynamic folder = s.GetFolder(@"\");
        string name = "ShiQi-" + U.Hash(Environment.UserName + U.Root).Substring(0, 10);
        if (at == 0)
        {
            try
            {
                folder.DeleteTask(name, 0);
            }
            catch (System.Runtime.InteropServices.COMException err)
            {
                if (err.ErrorCode != unchecked((int)0x80070002))
                    throw;
            }
        }
        else
        {
            dynamic task = s.NewTask(0);
            task.RegistrationInfo.Description = "Codex 额度调度器 · 登录状态下从睡眠唤醒，核对计划";
            task.Principal.LogonType = 3;
            task.Settings.WakeToRun = true;
            task.Settings.StartWhenAvailable = true;
            task.Settings.DisallowStartIfOnBatteries = false;
            task.Settings.StopIfGoingOnBatteries = false;
            task.Settings.ExecutionTimeLimit = "PT0S";
            dynamic trigger = task.Triggers.Create(1);
            trigger.StartBoundary = U.Local(at).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            dynamic act = task.Actions.Create(0);
            act.Path = Exe;
            act.Arguments = "--silent";
            if (validateOnly)
            {
                folder.RegisterTaskDefinition(name, task, 1, null, null, 3, null);
                return;
            }
            folder.RegisterTaskDefinition(name, task, 6, null, null, 3, null);
        }
        Registered = at;
    }
}
class App : Application
{
    static string[] Commands = { "--show",   "--activate", "--plans",  "--queue",
                                 "--toggle", "--log",      "--silent", "--cloud" };
    [STAThread]
    public static int Main(string[] args)
    {
        // Set before any WPF or tray windows are created, including when launched by a packaged host.
        TaskbarIdentity.Initialize();
        bool preview = false;
#if CHECK_UI
        preview = true;
        U.Root = Path.Combine(Path.GetTempPath(), "ShiQi-Preview-" + Guid.NewGuid().ToString("N"));
#endif
        string name = @"Local\ShiQi_" + U.Hash(U.Root);
        bool created;
        using (var mutex = new Mutex(true, name, out created))
        {
            var cmd = Commands.Contains(args.FirstOrDefault()) ? args[0] : "--show";
            if (!created)
            {
                try
                {
                    using (var ev = EventWaitHandle.OpenExisting(name + cmd)) ev.Set();
                }
                catch
                {
                }
                return 0;
            }
            try
            {
                if(!preview)Storage.Open();
                var app = new App();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += (s, e) =>
                {
                    e.Handled = true;
                    MessageBox.Show(U.Err(e.Exception), "Codex 额度调度器");
                };
                var win = new MainWin(new Engine(Config.Load()), preview);
                var signals = new List<EventWaitHandle>();
                foreach (string c in Commands)
                    signals.Add(new EventWaitHandle(false, EventResetMode.AutoReset, name + c));
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
                timer.Tick += (s, e) =>
                {
                    for (int i = 0; i < signals.Count; i++)
                        if (signals[i].WaitOne(0))
                            win.Command(Commands[i]);
                };
                timer.Start();
                app.Startup += (s, a) => win.Begin(cmd, args);
                int exitCode=app.Run();
                foreach (var e in signals)
                    e.Dispose();
                if(exitCode!=0)return exitCode;
            }
            catch (Exception e)
            {
                if (!preview)
                    MessageBox.Show("无法启动。配置目录 " + U.Root + "\n" + U.Err(e), "Codex 额度调度器");
                else
                    File.WriteAllText(Path.Combine(U.Root, "preview-error.txt"), e.ToString());
                return 1;
            }
        }
        return 0;
    }
}
}
