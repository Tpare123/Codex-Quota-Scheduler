using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text.RegularExpressions;
namespace ShiQi
{
    static class Releases
    {
        internal const string Repo = "Tpare123/Codex-Quota-Scheduler";
        internal const string Home = "https://github.com/" + Repo;
        internal const string Latest = Home + "/releases/latest";
        public class Asset { public string name {get;set;} }
        public class Release {
            public string tag_name {get;set;}
            public bool draft {get;set;}
            public bool prerelease {get;set;}
            public Asset[] assets {get;set;}
        }
        internal static Version ReadVersion(string json)
        {
            var r = U.Json().Deserialize<Release>(json);
            if (r == null || r.draft || r.prerelease ||
                !Regex.IsMatch(r.tag_name ?? "", @"\Av(0|[1-9]\d{0,7})\.(0|[1-9]\d{0,7})\.(0|[1-9]\d{0,7})\z") ||
                r.assets == null || !r.assets.Any(a => a != null &&
                    a.name == "CodexQuotaScheduler-" + r.tag_name.Substring(1) + "-Windows.zip"))
                throw new FormatException();
            return Version.Parse(r.tag_name.Substring(1));
        }
        internal static async Task<Version> Check()
        {
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }))
            {
                client.Timeout = TimeSpan.FromSeconds(18);
                client.MaxResponseContentBufferSize = 1024 * 1024;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("CodexQuotaScheduler");
                using(var r = await client.GetAsync("https://api.github.com/repos/" + Repo + "/releases/latest").ConfigureAwait(false))
                {
                    if ((int)r.StatusCode == 403 || (int)r.StatusCode == 429) throw new InvalidOperationException();
                    r.EnsureSuccessStatusCode();
                    return ReadVersion(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
                }
            }
        }
    }
    partial class MainWin
    {
        // GitHub mark, Primer Octicons. See THIRD_PARTY_NOTICES.md.
        const string GitHubMark = "M10.226 17.284c-2.965-.36-5.054-2.493-5.054-5.256 0-1.123.404-2.336 1.078-3.144-.292-.741-.247-2.314.09-2.965.898-.112 2.111.36 2.83 1.01.853-.269 1.752-.404 2.853-.404 1.1 0 1.999.135 2.807.382.696-.629 1.932-1.1 2.83-.988.315.606.36 2.179.067 2.942.72.854 1.101 2 1.101 3.167 0 2.763-2.089 4.852-5.098 5.234.763.494 1.28 1.572 1.28 2.807v2.336c0 .674.561 1.056 1.235.786 4.066-1.55 7.255-5.615 7.255-10.646C23.5 6.188 18.334 1 11.978 1 5.62 1 .5 6.188.5 12.545c0 4.986 3.167 9.12 7.435 10.669.606.225 1.19-.18 1.19-.786V20.63a2.9 2.9 0 0 1-1.078.224c-1.483 0-2.359-.808-2.987-2.313-.247-.607-.517-.966-1.034-1.033-.27-.023-.359-.135-.359-.27 0-.27.45-.471.898-.471.652 0 1.213.404 1.797 1.235.45.651.921.943 1.483.943.561 0 .92-.202 1.437-.719.382-.381.674-.718.944-.943";
        Button ProjectButton()
        {
            var b = Btn("", () => ProjectDialog().ShowDialog());
            b.ToolTip = "GitHub · 关于与检查更新";
            System.Windows.Automation.AutomationProperties.SetName(b, (string)b.ToolTip);
            b.Padding = T(9,8,9,8);
            b.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("F1 " + GitHubMark),
                Fill = B(Ink), Width = 22, Height = 22, Stretch = Stretch.Uniform };
            return b;
        }
        static void ProjectLink(string url)
        {
            try { Desk.Open(url); }
            catch (Exception) { MessageBox.Show("无法打开浏览器，请访问 " + url, "GitHub"); }
        }
        Window ProjectDialog()
        {
            string current = typeof(MainWin).Assembly.GetName().Version.ToString(3);
            var status = Txt("仅在点击时访问 GitHub，更新由你自行安装。",13,Muted);
            var get = Primary("查看新版并下载 ↗", () => ProjectLink(Releases.Latest));
            get.Visibility = Visibility.Collapsed;
            Button check = null;
            check = Primary("检查更新", async () =>
            {
                check.IsEnabled = false;
                get.Visibility = Visibility.Collapsed;
                status.Text = "正在查询 GitHub 正式版…";
                try
                {
                    var latest = await Releases.Check();
                    bool newer = latest > Version.Parse(current);
                    status.Text = newer ? "发现 Windows 新版 v" + latest :
                        "当前已是最新版本 · GitHub 正式版 v" + latest;
                    if(newer) get.Visibility = Visibility.Visible;
                }
                catch (FormatException) { status.Text = "未找到匹配的 Windows 安装包，请查看发布页。"; }
                catch (InvalidOperationException) { status.Text = "GitHub 限制了请求，请稍后重试。"; }
                catch (Exception) { status.Text = "检查失败，请检查网络或直接查看发布页。"; }
                finally { check.IsEnabled = true; }
            });
            var panel = V(Txt("Codex 额度调度器",22,Ink,true),
                Pad(Txt("Windows  ·  v" + current + "     /     MIT License",13,Muted),0,6),
                Pad(Box(V(Row(Txt("版本更新",16,Ink,true),check),Pad(status,0,9),get),Pale,15,12,false),0,18,0,18),
                Txt("制作与维护   Tpare123",15,Ink,true),
                Pad(Txt("大部分代码由 OpenAI Codex 协助完成。独立项目，与 OpenAI 和 GitHub 无官方关联。",13,Muted),0,6,0,16),
                Btn("GitHub  ·  " + Releases.Repo + "  ↗", () => ProjectLink(Releases.Home)),
                Pad(H(Btn("发布与下载 ↗", () => ProjectLink(Releases.Home+"/releases")),
                    Pad(Btn("反馈问题 ↗", () => ProjectLink(Releases.Home+"/issues/new/choose")),8),
                    Pad(Btn("作者主页 ↗", () => ProjectLink("https://github.com/Tpare123")),8)),0,10));
            return Dialog("GitHub · 关于与检查更新",panel,500);
        }
    }
}
