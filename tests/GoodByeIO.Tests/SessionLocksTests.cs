using System.Collections.Generic;
using GoodByeIO.Service;
using Xunit;

public class SessionLocksTests
{
    [Fact]
    public void LockAndUnlock_RaisePerSessionEvents()
    {
        var l = new SessionLocks(); var locked = new List<int>(); var unlocked = new List<int>();
        l.Locked += locked.Add; l.Unlocked += unlocked.Add;
        l.Lock(3); l.Lock(3); l.Lock(5); l.Unlock(3); l.Unlock(9);
        Assert.Equal(new[] { 3, 5 }, locked);
        Assert.Equal(new[] { 3 }, unlocked);
    }

    [Fact]
    public void UnlockAll_RaisesUnlockedForEachSession()
    {
        var l = new SessionLocks(); var unlocked = new List<int>();
        l.Unlocked += unlocked.Add;
        l.Lock(1); l.Lock(2); l.UnlockAll();
        unlocked.Sort();
        Assert.Equal(new[] { 1, 2 }, unlocked);
        Assert.False(l.Any);
    }
}
