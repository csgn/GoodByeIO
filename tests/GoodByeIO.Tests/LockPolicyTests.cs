using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

public class LockPolicyTests
{
    FakeRegistry reg = new FakeRegistry();

    [Fact]
    public void Engage_DisablesTaskManager_ReleaseRemovesIfAbsentBefore()
    {
        var p = new LockPolicy(reg);
        p.Engage();
        Assert.Equal(1, reg.GetDword(LockPolicy.PolicyPath, "DisableTaskMgr"));
        p.Release();
        Assert.Null(reg.GetDword(LockPolicy.PolicyPath, "DisableTaskMgr"));
    }

    [Fact]
    public void Release_RestoresPreviousValue_EvenAfterDoubleEngage()
    {
        reg.SetDword(LockPolicy.PolicyPath, "DisableTaskMgr", 0);
        var p = new LockPolicy(reg);
        p.Engage(); p.Engage(); p.Release();
        Assert.Equal(0, reg.GetDword(LockPolicy.PolicyPath, "DisableTaskMgr"));
    }

    [Fact]
    public void Release_WithoutEngage_DoesNothing()
    {
        reg.SetDword(LockPolicy.PolicyPath, "DisableTaskMgr", 1);
        new LockPolicy(reg).Release();
        Assert.Equal(1, reg.GetDword(LockPolicy.PolicyPath, "DisableTaskMgr"));
    }
}
