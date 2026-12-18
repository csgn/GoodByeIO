using System;
using GoodByeIO.Core;
using Xunit;

public class PasswordGateTests
{
    FakeRegistry reg = new FakeRegistry();
    Logger log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shield-t", "p.log"));
    DateTime now = new DateTime(2026, 12, 18, 12, 0, 0);
    PasswordGate G() { return new PasswordGate(reg, log, () => now); }

    [Fact]
    public void Set_Then_Verify_Ok()
    {
        var g = G(); Assert.False(g.IsSet);
        g.Set("secret123");
        Assert.True(g.IsSet);
        Assert.Equal(VerifyResult.Ok, g.Verify("secret123"));
    }

    [Fact]
    public void Verify_Wrong_ReturnsWrong()
    {
        var g = G(); g.Set("a1");
        Assert.Equal(VerifyResult.Wrong, g.Verify("b2"));
        Assert.Equal(VerifyResult.Wrong, g.Verify(""));
        Assert.Equal(VerifyResult.Wrong, g.Verify(null));
    }

    [Fact]
    public void Set_EmptyPassword_Throws()
    {
        Assert.Throws<ArgumentException>(() => G().Set(""));
        Assert.Throws<ArgumentException>(() => G().Set(null));
    }

    [Fact]
    public void StoredValue_IsNotPlaintext()
    {
        G().Set("gizliParola");
        foreach (var n in reg.ValueNames(PasswordGate.AuthPath))
            Assert.DoesNotContain("gizliParola", reg.GetString(PasswordGate.AuthPath, n) ?? "");
    }

    [Fact]
    public void ThreeWrong_ThenCorrectDuringLock_ReturnsLockedOut()
    {
        var g = G(); g.Set("dogru");
        g.Verify("x"); g.Verify("x"); g.Verify("x");
        Assert.Equal(VerifyResult.LockedOut, g.Verify("dogru"));
        Assert.True(g.LockRemaining > TimeSpan.Zero);
    }

    [Fact]
    public void AfterLockExpires_CorrectPassword_Ok()
    {
        var g = G(); g.Set("dogru");
        g.Verify("x"); g.Verify("x"); g.Verify("x");
        now = now.AddSeconds(31);
        Assert.Equal(VerifyResult.Ok, g.Verify("dogru"));
        Assert.Equal(TimeSpan.Zero, g.LockRemaining);
    }

    [Fact]
    public void Verify_VeryLongPassword_NoCrash()
    {
        var g = G(); g.Set("dogru");
        Assert.Equal(VerifyResult.Wrong, g.Verify(new string('a', 100000)));
    }

    [Fact]
    public void Verify_WhenNotSet_ReturnsWrong()
    {
        Assert.Equal(VerifyResult.Wrong, G().Verify("x"));
    }

    [Fact]
    public void Reset_ClearsHash()
    {
        var g = G(); g.Set("a"); g.Reset();
        Assert.False(g.IsSet);
    }
}
