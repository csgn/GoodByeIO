using System;
using GoodByeIO.Service;
using Xunit;

public class ViolationFeedTests
{
    DateTime now = new DateTime(2026, 12, 18, 12, 0, 0);

    [Fact]
    public void OnlyTheOffendingSessionIsTold()
    {
        var f = new ViolationFeed(() => now);
        f.Report("app", 2);
        Assert.Equal(1, f.Id(2)); Assert.Equal("app", f.Kind(2));
        Assert.Equal(0, f.Id(1)); Assert.Null(f.Kind(1)); // the administrator session is not warned
    }

    [Fact]
    public void RepeatsWithinAMinute_CountOnce()
    {
        var f = new ViolationFeed(() => now);
        f.Report("tamper", 1); f.Report("device", 1);
        Assert.Equal(1, f.Id(1)); Assert.Equal("device", f.Kind(1));
        now = now.AddSeconds(61);
        f.Report("tamper", 1);
        Assert.Equal(2, f.Id(1));
    }

    [Fact]
    public void OneSessionDoesNotSilenceAnother()
    {
        var f = new ViolationFeed(() => now);
        f.Report("app", 2); f.Report("app", 3);
        Assert.Equal(1, f.Id(2)); Assert.Equal(1, f.Id(3));
    }
}
