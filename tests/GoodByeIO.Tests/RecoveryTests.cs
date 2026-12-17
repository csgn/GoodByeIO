using System;
using System.Text.RegularExpressions;
using GoodByeIO.Core;
using Xunit;

public class RecoveryTests
{
    FakeRegistry reg = new FakeRegistry();
    Logger log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gbio-t", "r.log"));
    DateTime now = new DateTime(2026, 12, 18, 12, 0, 0);
    PasswordGate G() { return new PasswordGate(reg, log, () => now); }

    [Fact]
    public void CreateRecoveryKey_HasReadableFormat()
    {
        var k = G().CreateRecoveryKey();
        Assert.Matches(new Regex("^([A-HJ-NP-Z2-9]{5}-){5}[A-HJ-NP-Z2-9]{5}$"), k);
    }

    [Fact]
    public void VerifyRecovery_AcceptsKeyIgnoringCaseSpacesAndDashes()
    {
        var g = G(); var k = g.CreateRecoveryKey();
        Assert.True(g.HasRecoveryKey);
        Assert.Equal(VerifyResult.Ok, g.VerifyRecovery(" " + k.ToLowerInvariant().Replace("-", " ") + " "));
    }

    [Fact]
    public void VerifyRecovery_Wrong_ThenLockout()
    {
        var g = G(); var k = g.CreateRecoveryKey();
        g.VerifyRecovery("x"); g.VerifyRecovery("y"); g.VerifyRecovery("z");
        Assert.Equal(VerifyResult.LockedOut, g.VerifyRecovery(k));
    }

    [Fact]
    public void RecoveryKey_NotStoredInPlaintext()
    {
        var g = G(); var k = g.CreateRecoveryKey().Replace("-", "");
        foreach (var n in reg.ValueNames(PasswordGate.AuthPath))
            Assert.DoesNotContain(k, reg.GetString(PasswordGate.AuthPath, n) ?? "");
    }

    [Fact]
    public void NewRecoveryKey_InvalidatesOld()
    {
        var g = G(); var a = g.CreateRecoveryKey(); var b = g.CreateRecoveryKey();
        Assert.Equal(VerifyResult.Wrong, g.VerifyRecovery(a));
        Assert.Equal(VerifyResult.Ok, g.VerifyRecovery(b));
    }

    [Fact]
    public void Reset_ClearsPasswordAndRecovery()
    {
        var g = G(); g.Set("p"); g.CreateRecoveryKey(); g.Reset();
        Assert.False(g.IsSet); Assert.False(g.HasRecoveryKey);
    }
}
