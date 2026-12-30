using RTAccess.Combat;
using Xunit;

namespace RTAccess.Tests;

public class AimChoiceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LatestPickOwnsBothKeysOnlyForThisStep(bool firstTile)
    {
        var aim = new AimChoice();
        var step = new object();
        Assert.True(aim.UsesTile(step, true));
        Assert.False(aim.UsesTile(step, false));
        aim.Select(step, firstTile);
        Assert.Equal(firstTile, aim.UsesTile(step, true));
        Assert.Equal(firstTile, aim.UsesTile(step, false));
        aim.Select(step, !firstTile);
        Assert.Equal(!firstTile, aim.UsesTile(step, true));
        Assert.Equal(!firstTile, aim.UsesTile(step, false));
        Assert.Equal(firstTile, aim.UsesTile(new object(), firstTile));
        aim.Clear();
        Assert.Equal(firstTile, aim.UsesTile(step, firstTile));
    }

    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(true, 2, false)]
    [InlineData(true, 100, true)]
    [InlineData(false, 0, false)]
    [InlineData(false, 100, false)]
    public void IconReplacesOnlyTheNumbersSuppressedByTheOvertip(bool always, int chance, bool expected)
        => Assert.Equal(expected, AimChoice.IconOnly(always, chance));
}
