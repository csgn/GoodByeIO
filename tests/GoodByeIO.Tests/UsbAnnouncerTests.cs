using GoodByeIO.UI;
using Xunit;

public class UsbAnnouncerTests
{
    const string Config = @"D:\.goodbyeio\config.json";
    static readonly string[] None = new string[0];

    [Fact]
    public void InsertedDrive_IsAnnouncedOnce_AndAgainAfterReinsert()
    {
        var a = new UsbAnnouncer();
        Assert.Equal(Config, a.Fresh(new[] { Config }, new[] { @"D:\" }));
        Assert.Null(a.Fresh(new[] { Config }, new[] { @"D:\" }));
        Assert.Null(a.Fresh(None, None));
        Assert.Equal(Config, a.Fresh(new[] { Config }, new[] { @"D:\" }));
    }

    [Fact]
    public void DriveWeJustWrote_IsNotAnnounced_UntilItIsReinserted()
    {
        var a = new UsbAnnouncer();
        a.Created("D:");
        // a scan happens while the password window is open; no file yet but the drive is plugged in
        Assert.Null(a.Fresh(None, new[] { @"D:\" }));
        Assert.Null(a.Fresh(new[] { Config }, new[] { @"D:\" }));
        Assert.Null(a.Fresh(None, None)); // removed
        Assert.Equal(Config, a.Fresh(new[] { Config }, new[] { @"D:\" }));
    }
}
