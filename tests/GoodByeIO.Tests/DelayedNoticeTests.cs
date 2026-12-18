using System;
using GoodByeIO.Core;
using Xunit;

public class DelayedNoticeTests
{
    static readonly DateTime T = new DateTime(2026, 1, 1, 12, 0, 0);

    [Fact]
    public void WaitsForTheShellToRestart_ThenFiresOnce()
    {
        var n = new DelayedNotice(TimeSpan.FromSeconds(8));
        Assert.False(n.Due(T, true));
        n.Schedule(T);
        Assert.False(n.Due(T.AddSeconds(3), true));   // Explorer may not have restarted yet
        Assert.False(n.Due(T.AddSeconds(9), false));  // no taskbar
        Assert.True(n.Due(T.AddSeconds(12), true));
        Assert.False(n.Due(T.AddSeconds(15), true));
    }
}
