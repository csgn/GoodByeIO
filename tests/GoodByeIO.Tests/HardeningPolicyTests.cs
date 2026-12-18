using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

public class HardeningPolicyTests
{
    FakeRegistry reg = new FakeRegistry();
    const string Sys = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
    const string Exp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";

    [Fact]
    public void Engage_BlocksMicrosoftAccountsAndHidesOtherUsersPage()
    {
        new HardeningPolicy(reg).Engage();
        Assert.Equal(3, reg.GetDword(Sys, "NoConnectedUser"));
        Assert.Equal("hide:otherusers", reg.GetString(Exp, "SettingsPageVisibility"));
    }

    [Fact]
    public void Release_RemovesValuesThatWereAbsent()
    {
        var p = new HardeningPolicy(reg);
        p.Engage(); p.Release();
        Assert.Null(reg.GetDword(Sys, "NoConnectedUser"));
        Assert.Null(reg.GetString(Exp, "SettingsPageVisibility"));
    }

    [Fact]
    public void Release_RestoresPreviousValues_DwordAndString()
    {
        reg.SetDword(Sys, "NoConnectedUser", 1);
        reg.SetString(Exp, "SettingsPageVisibility", "hide:foo");
        var p = new HardeningPolicy(reg);
        p.Engage(); p.Engage(); p.Release();
        Assert.Equal(1, reg.GetDword(Sys, "NoConnectedUser"));
        Assert.Equal("hide:foo", reg.GetString(Exp, "SettingsPageVisibility"));
    }

    [Fact]
    public void Release_WithoutEngage_DoesNothing()
    {
        reg.SetDword(Sys, "NoConnectedUser", 0);
        new HardeningPolicy(reg).Release();
        Assert.Equal(0, reg.GetDword(Sys, "NoConnectedUser"));
    }

    [Fact]
    public void Release_SurvivesServiceRestart()
    {
        new HardeningPolicy(reg).Engage();
        new HardeningPolicy(reg).Release();
        Assert.Null(reg.GetDword(Sys, "NoConnectedUser"));
    }
}
