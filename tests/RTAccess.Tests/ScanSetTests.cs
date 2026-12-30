using RTAccess.Screens;
using Xunit;

namespace RTAccess.Tests;

public class ScanSetTests
{
    [Fact]
    public void KnownSystemMayGainARouteAndNewSystemMayLackOne()
    {
        var before = new ScanSet("A", new[] { "A", "B", "C" }, new[] { "B" });
        var after = new ScanSet("A", new[] { "A", "B", "C", "D", "E" }, new[] { "B", "C", "D", "hidden" });
        var delta = after.DiscoveriesSince(before);
        Assert.True(delta.Systems.SetEquals(new[] { "D", "E" }));
        Assert.True(delta.Links.SetEquals(new[] { "C", "D" }));
    }

    [Fact]
    public void DuplicateEventsAndUnchangedContactsAddNothing()
    {
        var before = new ScanSet("A", new[] { "A", "B" }, new[] { "B" });
        var after = new ScanSet("A", new[] { "A", "A", "B" }, new[] { "B", "B" });
        var delta = after.DiscoveriesSince(before);
        Assert.Empty(delta.Systems);
        Assert.Empty(delta.Links);
    }
}
