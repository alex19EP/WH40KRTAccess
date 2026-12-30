using System;
using System.Collections.Generic;

namespace RTAccess.Screens;

// Costs use the four displayed difficulty tiers only. The chart is small (dozens
// of systems), so a linear minimum avoids a heap dependency on the Mono target.
internal static class WarpRoute
{
    internal static List<string> Find(string start, string end, bool safest,
        Func<string, IEnumerable<(string id, int tier)>> links)
    {
        var path = new List<string>();
        if (start == null || end == null || start == end) return path;
        var previous = new Dictionary<string, string>();
        var best = new Dictionary<string, (int deadly, int dangerous, int unsafeCount, int jumps)>();
        var pending = new List<string> { start };
        best[start] = default;
        while (pending.Count != 0)
        {
            int index = 0;
            for (int i = 1; i < pending.Count; i++)
                if (best[pending[i]].CompareTo(best[pending[index]]) < 0) index = i;
            string here = pending[index];
            pending.RemoveAt(index);
            if (here == end)
            {
                for (var at = end; at != start; at = previous[at]) path.Add(at);
                path.Reverse();
                break;
            }
            foreach (var (id, tier) in links(here))
            {
                var cost = best[here];
                if (safest)
                {
                    if (tier == 3) cost.deadly++;
                    if (tier == 2) cost.dangerous++;
                    if (tier == 1) cost.unsafeCount++;
                }
                cost.jumps++;
                if (best.TryGetValue(id, out var old))
                {
                    if (cost.CompareTo(old) >= 0) continue;
                }
                else pending.Add(id);
                best[id] = cost;
                previous[id] = here;
            }
        }
        return path;
    }
}
