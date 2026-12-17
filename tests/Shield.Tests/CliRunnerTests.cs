using Shield;
using System;
using System.IO;
using System.Linq;
using Shield.Core;
using Xunit;

public class CliRunnerTests
{
    FakeRegistry reg = new FakeRegistry(); FakeServices svc = new FakeServices(); FakeDevices dev = new FakeDevices();
    Logger log = new Logger(Path.Combine(Path.GetTempPath(), "shield-t", "c.log"));
    ShieldEngine e; PasswordGate g; StringWriter o = new StringWriter();

    public CliRunnerTests()
    {
        e = new ShieldEngine(reg, svc, dev, log);
        g = new PasswordGate(reg, log, () => DateTime.Now);
    }
    int Run(string input, params string[] args) { return CliRunner.Run(args, e, g, log, new StringReader(input), o); }

    [Fact]
    public void On_AppliesAllCategories_Returns0()
    {
        Assert.Equal(0, Run("", "/on"));
        Assert.True(e.IsActive);
        Assert.All(e.Check(Enum.GetValues(typeof(Category)).Cast<Category>()), r => Assert.True(r.Ok));
    }

    [Fact]
    public void On_DoesNotAskPassword()
    {
        g.Set("p");
        Assert.Equal(0, Run("", "/on"));
    }

    [Fact]
    public void Off_WrongPassword_Returns1_AndDoesNotRestore()
    {
        g.Set("p"); Run("", "/on");
        Assert.Equal(1, Run("yanlis\n", "/off"));
        Assert.True(e.IsActive);
    }

    [Fact]
    public void Off_CorrectPassword_Restores_Returns0()
    {
        g.Set("p"); Run("", "/on");
        Assert.Equal(0, Run("p\n", "/off"));
        Assert.False(e.IsActive);
    }

    [Fact]
    public void Status_PrintsRowsWithOkMarks()
    {
        Run("", "/on"); o.GetStringBuilder().Clear();
        Assert.Equal(0, Run("", "/status"));
        Assert.Contains("OK", o.ToString());
        Assert.Contains("USBSTOR", o.ToString());
    }

    [Fact]
    public void Unknown_Returns2() { Assert.Equal(2, Run("", "/bilinmeyen")); }

    [Fact]
    public void PartialFailure_Returns1()
    {
        reg.ThrowOnPath.Add(@"SYSTEM\CurrentControlSet\Services\USBSTOR");
        Assert.Equal(1, Run("", "/on"));
    }

    [Fact]
    public void ResetPassword_RequiresCurrent_ThenSetsNew()
    {
        g.Set("eski");
        Assert.Equal(1, Run("yanlis\nyeni\nyeni\n", "/resetpassword"));
        Assert.Equal(VerifyResult.Ok, g.Verify("eski"));
        Assert.Equal(0, Run("eski\nyeni\nyeni\n", "/resetpassword"));
        Assert.Equal(VerifyResult.Ok, g.Verify("yeni"));
    }
}
