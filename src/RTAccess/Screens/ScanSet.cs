using System.Collections.Generic;

namespace RTAccess.Screens;

// IDs only. Results are intersected with the current chart again when reviewed.
internal sealed class ScanSet
{
    internal readonly string Origin;
    internal readonly HashSet<string> Systems;
    internal readonly HashSet<string> Links;

    internal ScanSet(string origin, IEnumerable<string> systems, IEnumerable<string> links)
    {
        Origin = origin;
        Systems = new HashSet<string>(systems);
        Links = new HashSet<string>(links);
        Links.IntersectWith(Systems);
    }

    internal ScanSet DiscoveriesSince(ScanSet before)
    {
        var result = new ScanSet(Origin, Systems, Links);
        result.Systems.ExceptWith(before.Systems);
        result.Links.ExceptWith(before.Links);
        return result;
    }
}
