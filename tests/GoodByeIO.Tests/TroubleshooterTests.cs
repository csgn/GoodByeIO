using System.Linq;
using GoodByeIO.UI;
using Xunit;

public class TroubleshooterTests
{
    static Facts Healthy()
    {
        return new Facts { Installed = true, ServiceRunning = true, Reachable = true, Active = true, Role = "Admin", ServiceVersion = "4.5.0", AppVersion = "4.5.0" };
    }

    static Finding Find(Facts f, string key) { return Troubleshooter.Evaluate(f).FirstOrDefault(x => x.Key == key); }

    [Fact]
    public void Healthy_HasNoProblems()
    {
        Assert.DoesNotContain(Troubleshooter.Evaluate(Healthy()), x => x.Level == Level.Problem);
    }

    [Fact]
    public void StoppedService_IsAProblem_WithStartFix_AndListedFirst()
    {
        var f = Healthy(); f.ServiceRunning = false; f.Reachable = false;
        var first = Troubleshooter.Evaluate(f).First();
        Assert.Equal("check.service.stopped", first.Key);
        Assert.Equal(Level.Problem, first.Level);
        Assert.True(first.CanStartService);
    }

    [Fact]
    public void NotInstalled_DoesNotOfferStart()
    {
        var f = Healthy(); f.Installed = false; f.ServiceRunning = false; f.Reachable = false;
        Assert.False(Find(f, "check.notinstalled").CanStartService);
    }

    [Fact]
    public void ProtectionOff_AndVersionMismatch_AreWarnings()
    {
        var f = Healthy(); f.Active = false; f.ServiceVersion = "4.4.0";
        Assert.Equal(Level.Warning, Find(f, "check.protection.off").Level);
        Assert.Equal(Level.Warning, Find(f, "check.version.mismatch").Level);
    }

    [Fact]
    public void RecentErrors_AreReportedWithCount()
    {
        var f = Healthy(); f.Log = new[] { "x [INFO] a", "x [ERROR] b", "x [ERROR] c" };
        Assert.Equal(2, Find(f, "check.errors").Count);
    }

    [Fact]
    public void Report_ContainsFactsFindingsAndLog()
    {
        var f = Healthy(); f.Log = new[] { "x [ERROR] boom" };
        var report = Troubleshooter.Report(f);
        Assert.Contains("4.5.0", report); Assert.Contains("boom", report); Assert.Contains("Service running: True", report);
    }
}
