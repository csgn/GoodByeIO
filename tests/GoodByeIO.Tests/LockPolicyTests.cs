using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

public class LockPolicyTests
{
    FakeRegistry reg = new FakeRegistry();
    const string Sys = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
    const string Exp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
    const string Cmd = @"SOFTWARE\Policies\Microsoft\Windows\System";

    [Fact]
    public void Engage_SetsAllKioskPolicies()
    {
        new LockPolicy(reg).Engage();
        Assert.Equal(1, reg.GetDword(Sys, "DisableTaskMgr"));
        Assert.Equal(1, reg.GetDword(Sys, "DisableRegistryTools"));
        Assert.Equal(1, reg.GetDword(Exp, "NoRun"));
        Assert.Equal(1, reg.GetDword(Cmd, "DisableCMD"));
    }

    [Fact]
    public void Release_RemovesPoliciesThatWereAbsent()
    {
        var p = new LockPolicy(reg);
        p.Engage(); p.Release();
        Assert.Null(reg.GetDword(Sys, "DisableTaskMgr"));
        Assert.Null(reg.GetDword(Sys, "DisableRegistryTools"));
        Assert.Null(reg.GetDword(Exp, "NoRun"));
        Assert.Null(reg.GetDword(Cmd, "DisableCMD"));
    }

    [Fact]
    public void Release_RestoresPreviousValues_EvenAfterDoubleEngage()
    {
        reg.SetDword(Sys, "DisableTaskMgr", 0);
        reg.SetDword(Cmd, "DisableCMD", 2);
        var p = new LockPolicy(reg);
        p.Engage(); p.Engage(); p.Release();
        Assert.Equal(0, reg.GetDword(Sys, "DisableTaskMgr"));
        Assert.Equal(2, reg.GetDword(Cmd, "DisableCMD"));
        Assert.Null(reg.GetDword(Exp, "NoRun"));
    }

    [Fact]
    public void Release_WithoutEngage_DoesNothing()
    {
        reg.SetDword(Sys, "DisableTaskMgr", 1);
        new LockPolicy(reg).Release();
        Assert.Equal(1, reg.GetDword(Sys, "DisableTaskMgr"));
    }

    [Fact]
    public void Release_SurvivesServiceRestart()
    {
        new LockPolicy(reg).Engage();
        new LockPolicy(reg).Release(); // new instance: the backup is in the registry
        Assert.Null(reg.GetDword(Exp, "NoRun"));
    }
}
