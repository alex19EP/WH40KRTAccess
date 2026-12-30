using System.Collections.Generic;
using RTAccess.Screens;
using Xunit;

namespace RTAccess.Tests;

public class WarpRouteTests
{
    private readonly Dictionary<string, List<(string, int)>> _links = new();

    private void Connect(string a, string b, int tier)
    {
        if (!_links.ContainsKey(a)) _links[a] = new();
        if (!_links.ContainsKey(b)) _links[b] = new();
        _links[a].Add((b, tier));
        _links[b].Add((a, tier));
    }

    private List<string> Find(bool safest, string start = "A") =>
        WarpRoute.Find(start, "D", safest, id => _links[id]);

    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void SafestAvoidsOneWorseLegEvenForSeveralLesserOnes(int worse, int lesser)
    {
        Connect("A", "D", worse);
        Connect("A", "B", lesser);
        Connect("B", "C", lesser);
        Connect("C", "D", lesser);
        Assert.Equal(new[] { "D" }, Find(false));
        Assert.Equal(new[] { "B", "C", "D" }, Find(true));
        Assert.Equal(new[] { "C", "D" }, Find(true, "B"));
        Assert.Empty(Find(true, "D"));
    }

    [Fact]
    public void SafestComparesCountsWithinTheWorstTier()
    {
        Connect("A", "B", 3);
        Connect("B", "D", 3);
        Connect("A", "C", 3);
        Connect("C", "E", 2);
        Connect("E", "D", 2);
        Assert.Equal(new[] { "C", "E", "D" }, Find(true));
    }

    [Fact]
    public void EqualDangerPrefersFewerJumps()
    {
        Connect("A", "B", 0);
        Connect("B", "C", 1);
        Connect("C", "D", 2);
        Connect("A", "E", 2);
        Connect("E", "D", 1);
        Assert.Equal(new[] { "E", "D" }, Find(true));
    }

    [Fact]
    public void ReplansAsTheVisibleChartChanges()
    {
        Connect("A", "B", 0);
        Connect("C", "D", 0);
        Assert.Empty(Find(true));
        Assert.Empty(Find(false));
        Connect("B", "C", 0);
        Assert.Equal(new[] { "B", "C", "D" }, Find(false));
        _links["B"].Clear();
        Assert.Empty(Find(true));
    }
}
