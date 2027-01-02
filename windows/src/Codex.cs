using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace ShiQi
{
static class Client
{
    public static string Find(string user)
    {
        if (!string.IsNullOrWhiteSpace(user))
        {
#if SHIQI_TESTS
            if(user==Desk.Exe)return user;
#endif
            if (Path.IsPathRooted(user) && File.Exists(user) &&
                Path.GetFileName(user).Equals("codex.exe", StringComparison.OrdinalIgnoreCase))
            {
                if(!TrustedClient.Valid(user))throw new Rule("无法验证 OpenAI 签名，请选择官方 codex.exe");
                return Path.GetFullPath(user);
            }
            throw new Rule("请重新选择有效的 codex.exe");
        }
        var paths = new List<string>();
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string b = Path.Combine(local, @"OpenAI\Codex\bin");
        if (Directory.Exists(b))
            paths.AddRange(Directory.GetDirectories(b)
                               .Select(d => Path.Combine(d, "codex.exe"))
                               .Where(File.Exists)
                               .OrderByDescending(File.GetLastWriteTimeUtc));
        foreach (string v in new[] { "CODEX_CLI_PATH", "CODEX_APP_RUNTIME_CLI_PATH" })
            paths.Add(Environment.GetEnvironmentVariable(v));
        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            string t = dir.Trim().Trim('"');
            if (t.Length < 3 || !Path.IsPathRooted(t) || t.StartsWith(@"\\"))
                continue;
            try
            {
                paths.Add(Path.Combine(t, "codex.exe"));
            }
            catch (ArgumentException)
            {
            }
        }
        var npm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                               @"npm\node_modules\@openai\codex");
        if (Directory.Exists(npm))
            paths.AddRange(Directory.GetFiles(npm, "codex.exe", SearchOption.AllDirectories)
                               .Where(f => f.Contains("windows")));
        var path = paths.Distinct(StringComparer.OrdinalIgnoreCase).FirstOrDefault(TrustedClient.Valid);
        if (path == null)
            throw new Rule("未找到签名有效的 OpenAI Codex CLI，请在设置中选择官方 codex.exe");
        return path;
    }
    public static ProcessStartInfo Start(string exe, string home, string args, bool visible)
    {
        string empty = Path.Combine(U.Root, "empty");
        Directory.CreateDirectory(empty);
        var p =
            new ProcessStartInfo(exe, args) { UseShellExecute = false,           CreateNoWindow = !visible,
                                              WorkingDirectory = empty,          RedirectStandardInput = !visible,
                                              RedirectStandardOutput = !visible, RedirectStandardError = !visible };
        if (!visible)
        {
            p.StandardOutputEncoding = new UTF8Encoding(false);
            p.StandardErrorEncoding = new UTF8Encoding(false);
        }
        foreach (string key in new[] { "OPENAI_API_KEY", "CODEX_API_KEY", "OPENAI_BASE_URL", "CODEX_THREAD_ID",
                                       "CODEX_SESSION_ID", "CODEX_MCP_PARENT_BINDING", "CODEX_APP_TOOLS_PIPE_PATH",
                                       "CODEX_INTERNAL_ORIGINATOR_OVERRIDE", "CODEX_PERMISSION_PROFILE",
                                       "CODEX_MCP_PARENT_PID" })
            p.EnvironmentVariables.Remove(key);
        p.EnvironmentVariables["CODEX_HOME"] = home;
        return p;
    }
    public static long AuthVersion(string home)
    {
        return File.GetLastWriteTimeUtc(Path.Combine(home, "auth.json")).Ticks;
    }
}
class Wire : IDisposable
{
    Process proc;
    StreamWriter writer;
    int seq;
    long auth;
    string home;
    public CancellationToken Stop;
    public long TokensIn, TokensOut;
    public Wire(string exe, string folder, CancellationToken cancel)
    {
        home = folder;
        Stop = cancel;
        if (!Directory.Exists(home))
            throw new Rule("账号目录不存在，请先登录 Codex");
        proc = new Process { StartInfo = Client.Start(exe, home, "app-server --listen stdio://", false) };
        try
        {
            proc.ErrorDataReceived += (s, e) =>
            {};
            TrustedClient.Launch(proc);
            proc.BeginErrorReadLine();
            writer = new StreamWriter(proc.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true };
            Call("initialize", new { clientInfo = new { name = "shiqi", title = U.Title, version = "1.19.5" } });
   Send(new{method="initialized",@params=new{}});
                auth = Client.AuthVersion(home);
  }catch{
                Dispose();
                throw;}
        }
        public void Dispose()
        {
            if (proc != null)
            {
                try
                {
                    if (writer != null)
                        writer.Close();
                    if (!proc.WaitForExit(800))
                        proc.Kill();
                }
                catch
                {
                }
                proc.Dispose();
                proc = null;
            }
        }
        void Send(object o)
        {
            Stop.ThrowIfCancellationRequested();
            writer.WriteLine(U.Json().Serialize(o));
        }
        Map Next(long deadline)
        {
            while (true)
            {
                Stop.ThrowIfCancellationRequested();
                if (U.Now >= deadline)
                    throw new Rule("Codex 等待超时，未自动重发");
                var t = proc.StandardOutput.ReadLineAsync();
                if (!t.Wait((int)Math.Min(3600000, Math.Max(1, (deadline - U.Now) * 1000)), Stop))
                    throw new Rule("Codex 等待超时，未自动重发");
                if (t.Result == null)
                    throw new Rule("Codex 已退出，请检查版本和登录状态");
                Map msg = U.Json().DeserializeObject(t.Result) as Map;
                if (msg == null)
                    continue;
                var name = msg.S("method");
                var data = msg.Obj("params");
                if (name != "" && msg.Get("id") != null)
                {
                    Send(new { id = msg.Get("id"),
                               error = new { code = -32601, message = "Interactive approval required" } });
                    throw new Rule("任务需要交互或授权，请回到 Codex 手动处理");
                }
                if (name == "thread/tokenUsage/updated")
                {
                    var used = data.Obj("tokenUsage").Obj("last");
                    TokensIn = used.L("inputTokens");
                    TokensOut = used.L("outputTokens");
                }
                return msg;
            }
        }
        public Map Call(string method, object args, Action onSent=null)
        {
            int id = ++seq;
            long until = U.Now + 35;
            Send(new { id = id, method = method, @params = args });
            if(onSent!=null) onSent();
            while (true)
            {
                var m = Next(until);
                if (m.L("id") != id)
                    continue;
                if (m.Get("error") != null && Pending.Quota(new Map {{"status","failed"},{"error",m.Obj("error")}}))
                    throw new Rule("服务端拒绝请求，额度已耗尽");
                if (m.Get("error") != null)
                    throw new Rule("Codex 未完成 " + method + "（" + m.Obj("error").S("code") +
                                   "），请检查登录与 CLI 版本");
                return m.Obj("result") ?? new Map();
            }
        }
        public Snapshot Read()
        {
            var i = Call("account/read", new { refreshToken = false });
            var a = i.Obj("account");
            if (a.S("type") != "chatgpt")
                throw new Rule("请通过 ChatGPT 登录 Codex，暂不使用 API 密钥");
            var q = Call("account/rateLimits/read", new {});
            var s = Snapshot.Parse(q, i.S("userId"), a.S("email"));
            if (Client.AuthVersion(home) != auth)
                throw new Rule("登录信息正在变化，请刷新后重试");
            return s;
        }
        public string Effort()
        {
            var data = Call("model/list", new { limit = 100 }).Rows("data");
            var m = data.FirstOrDefault(x => (x.S("model") == U.Luna || x.S("id") == U.Luna) &&
                                             !object.Equals(x.Get("hidden"), true));
            foreach (string e in new[] { "none", "minimal", "low" })
                if (m.Rows("supportedReasoningEfforts").Any(x => x.S("reasoningEffort") == e))
                    return e;
            throw new Rule("账号未提供 Luna 低推理档，已停止，未切换昂贵模型");
        }
        public Map Latest(string id)
        {
            return Call("thread/turns/list",
                        new { threadId = id, limit = 1, sortDirection = "desc", itemsView = "notLoaded" })
                .Rows("data")
                .FirstOrDefault();
        }
        public List<Pending> Scan(string target = null)
        {
            List<Pending> jobs = new List<Pending>();
            string cursor = null;
            int errors = 0;
            do
            {
                var req = new Map { { "limit", 80 },
                                    { "archived", false },
                                    { "currentAccountOnly", false },
                                    { "sourceKinds", new[] { "cli", "vscode", "exec", "appServer" } },
                                    { "cursor", cursor } };
                if (target != null)
                    req["includedThreadIds"] = new[] { target };
                var list = Call("thread/list", req);
                foreach (var t in list.Rows("data"))
                {
                    if (target != null && t.S("id") != target)
                        continue;
                    if (t.Obj("status").S("type") == "active" || t.S("modelProvider") != "openai" ||
                        t.Get("parentThreadId") != null)
                        continue;
                    Map last;
                    try
                    {
                        last = Latest(t.S("id"));
                    }
                    catch (Rule)
                    {
                        if (++errors >= 3 || target != null)
                            throw;
                        continue;
                    }
                    if (!Pending.Quota(last))
                        continue;
                    var title = U.Safe(t.S("name"));
                    if (title == "")
                        title = Path.GetFileName(t.S("cwd")) + " · " + t.S("id").Substring(0, 8);
                    jobs.Add(new Pending { Thread = t.S("id"), Turn = last.S("id"), Cwd = t.S("cwd"),
                                           Updated = t.L("updatedAt"), Model = t.S("model"), Title = title,
                                           Code = "额度耗尽" });
                }
                cursor = list.S("nextCursor");
            } while (!String.IsNullOrEmpty(cursor) && target == null);
            if (errors > 0)
                throw new Rule("部分会话读取失败，已保留原队列。请更新 Codex 后重试");
            return jobs;
        }
        public void Execute(Profile p, Pending job, int guard, Action beforeSend, int kind = 0, bool scheduled = false, Action onSent=null)
        {
            string thread, effort = null, model = null;
            var start = new Map { { "approvalPolicy", "on-request" },
                                  { "modelProvider", "openai" },
                                  { "config", new Map { { "service_tier", null } } } };
            if (job == null)
            {
                effort = Effort();
                model = U.Luna;
                start["model"] = model;
                start["ephemeral"] = true;
                start["sandbox"] = "read-only";
                start["cwd"] = proc.StartInfo.WorkingDirectory;
                start["config"] = new Map { { "features.apps", false },       { "features.plugins", false },
                                            { "features.shell_tool", false }, { "web_search", "disabled" },
                                            { "project_doc_max_bytes", 0 },   { "model_reasoning_effort", effort },
                                            { "service_tier", null },         { "mcp_servers", new Map() } };
                var res = Call("thread/start", start);
                thread = res.Obj("thread").S("id");
                if (res.S("model") != model || res.S("modelProvider") != "openai" ||
                    res.Obj("sandbox").S("type") != "readOnly" ||
                    new[] { "fast", "priority", "ultrafast" }.Contains(res.S("serviceTier")))
                    throw new Rule("未能确认只读、标准速度及 Luna 模型，已停止");
            }
            else
            {
                var actual = Scan(job.Thread).FirstOrDefault();
                if (job.Model == "" || !job.Same(actual) || !Directory.Exists(job.Cwd))
                    throw new Rule("原会话已变化、正在运行或目录不可用，已停止");
                start["threadId"] = job.Thread;
                start["sandbox"] = "workspace-write";
                start["excludeTurns"] = true;
                start["cwd"] = job.Cwd;
                if (job.Model != "")
                    start["model"] = job.Model;
                var res = Call("thread/resume", start);
                thread = res.Obj("thread").S("id");
                if (thread != job.Thread || res.S("modelProvider") != "openai" || job.Model == "" ||
                    job.Model != res.S("model") || res.Obj("sandbox").S("type") != "workspaceWrite" ||
                    res.S("approvalPolicy") != "on-request")
                    throw new Rule("原模型、目录权限或审批策略无法核实，已停止");
                var last = Latest(thread);
                if (!Pending.Quota(last) || last.S("id") != job.Turn)
                    throw new Rule("会话已被继续，跳过");
            }
            var q = Read();
            if (q.Owner != p.Owner)
                throw new Rule("账号已切换，已停止");
            bool zero = q.ZeroAttempt(scheduled && job == null);
            string block = zero ? "" : q.Block(guard);
            if (block != "")
                throw new Rule(block);
            if (!zero && job == null && Engine.Live(q, U.Now, kind))
                throw new Rule("窗口已经激活，未重复发送");
            var param = new Map {
                { "threadId", thread },
                { "input",
                  new[] { new { type = "text",
                                text = job == null ? "Reply only: 1. No tools."
                                                   : "请从刚才因额度耗尽中断的位置继续完成原任务。先确认已有进度" +
                                                     "，不要重复执行已经完成的操作。需授权时停止并告知我。",
                                text_elements = new object[0] } } }
            };
            if (job == null)
            {
                param["model"] = model;
                param["effort"] = effort;
            }
            beforeSend();
            if (Client.AuthVersion(home) != auth)
                throw new Rule("登录信息刚刚变动，已取消发送");
            string turn = Call("turn/start", param, onSent).Obj("turn").S("id");
            long timeout = U.Now + (job == null ? 90 : 3600);
            try
            {
                while (U.Now < timeout)
                {
                    var msg = Next(timeout);
                    var data = msg.Obj("params");
                    if (msg.S("method") == "turn/completed" && data.Obj("turn").S("id") == turn)
                    {
                        var result = data.Obj("turn");
                        if (result.S("status") != "completed")
                            throw new Rule(Pending.Quota(result) ? "本次额度耗尽，等待后续计划"
                                                                 : "任务未正常完成，请在 Codex 中检查");
                        return;
                    }
                    if (msg.S("method") == "model/rerouted")
                        throw new Rule("服务端变更了模型，已中止");
                }
                throw new Rule("运行超时，请检查原会话");
            }
            catch
            {
                try
                {
                    writer.WriteLine(U.Json().Serialize(new { id = ++seq, method = "turn/interrupt",
                        @params = new { threadId = thread, turnId = turn } }));
                }
                catch (IOException) { }
                throw;
                }
            }
        }
    }
