using System;
using System.IO;
using System.Threading;
using System.Linq;
namespace ShiQi
{
class Probe
{
    public static void Main()
    {
        U.Root = Path.GetFullPath(@"work\probe");
        using (var w = new Wire(Client.Find(""), Config.Load().Accounts.First().Home, CancellationToken.None))
        {
            var q = w.Read();
            Console.WriteLine("Account hash present {0} plan {1} five {2} week {3} ordinary {4} effort {5}",
                              q.Owner.Length > 0, q.Plan, q.Five != null, q.Week != null, q.Allowed, w.Effort());
            var li = w.Call("thread/list", new { limit = 3, currentAccountOnly = true });
            foreach (var t in li.Rows("data"))
            {
                Console.WriteLine("thread source=" + t.S("source") + " provider=" + t.S("modelProvider") +
                                  " model=" + t.S("model") + " status=" + t.Obj("status").S("type") +
                                  " last=" + w.Latest(t.S("id")).S("status"));
            }
            var matches = w.Scan();
            Console.WriteLine("Quota-stopped threads " + matches.Count);
            foreach (var job in matches)
            {
                var l = w.Latest(job.Thread);
                Console.WriteLine("failed=" + l.S("status") + " reason=" + l.Obj("error").S("codexErrorInfo") +
                                  " time=" + U.Stamp(job.Updated) +
                                  " same=" + job.Same(w.Scan(job.Thread).FirstOrDefault()));
            }
            var p = new Profile { Owner = q.Owner };
            try
            {
                w.Execute(p, null, 0, delegate { throw new Rule("Dry run complete"); });
            }
            catch (Rule e)
            {
                Console.WriteLine("Read-only preflight: " + e.Message);
            }
        }
    }
}
}
