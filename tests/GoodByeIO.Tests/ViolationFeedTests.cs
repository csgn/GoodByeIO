using System;
using GoodByeIO.Service;
using Xunit;

public class ViolationFeedTests
{
    DateTime now = new DateTime(2026, 12, 18, 12, 0, 0);

    [Fact]
    public void FirstReport_BumpsId()
    {
        var f = new ViolationFeed(() => now);
        Assert.Equal(0, f.Id);
        f.Report("tamper");
        Assert.Equal(1, f.Id); Assert.Equal("tamper", f.Kind);
    }

    [Fact]
    public void Report_WithinWindow_DoesNotBumpId_ButUpdatesKind()
    {
        var f = new ViolationFeed(() => now);
        f.Report("tamper"); f.Report("device");
        Assert.Equal(1, f.Id); Assert.Equal("device", f.Kind);
    }

    [Fact]
    public void Report_AfterWindow_BumpsAgain()
    {
        var f = new ViolationFeed(() => now);
        f.Report("tamper");
        now = now.AddSeconds(61);
        f.Report("tamper");
        Assert.Equal(2, f.Id);
    }
}
