using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
namespace ShiQi
{
partial class Engine
{
    public static bool Live(Snapshot q, long now, int kind = 0)
    {
        if (kind == 3) return q.Week != null && q.Week.Active(now, 10080);
        if (kind == 4 && q.Week != null && !q.Week.Active(now, 10080)) return false;
        var w = q.Five ?? q.Week;
        return w != null && w.Active(now, q.Five != null ? 300 : 10080);
    }
}
}
