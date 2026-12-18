using GoodByeIO.Service;
using Xunit;

public class RoleStoreTests
{
    FakeRegistry reg = new FakeRegistry();
    RoleStore S() { return new RoleStore(reg); }

    [Fact]
    public void Empty_IsNotConfigured_GetRoleReturnsAdmin()
    {
        var s = S();
        Assert.False(s.IsConfigured);
        Assert.Equal(Role.Admin, s.GetRole("S-1-5-21-1"));
    }

    [Fact]
    public void AfterSetRole_IsConfigured_UnknownSidIsRestricted()
    {
        var s = S();
        s.SetRole("S-1-5-21-1", Role.Admin);
        Assert.True(s.IsConfigured);
        Assert.Equal(Role.Admin, s.GetRole("S-1-5-21-1"));
        Assert.Equal(Role.Viewer, s.GetRole("S-1-5-21-999"));
    }

    [Fact]
    public void SetThenGet_RoundTrips()
    {
        var s = S();
        s.SetRole("A", Role.Admin); s.SetRole("V", Role.Viewer); s.SetRole("B", Role.Blocked);
        Assert.Equal(Role.Admin, s.GetRole("A"));
        Assert.Equal(Role.Viewer, s.GetRole("V"));
        Assert.Equal(Role.Blocked, s.GetRole("B"));
    }

    [Fact]
    public void Remove_ClearsSid_FallsBackToRestrictedWhenConfigured()
    {
        var s = S();
        s.SetRole("A", Role.Admin); s.SetRole("V", Role.Viewer);
        s.Remove("V");
        Assert.Equal(Role.Viewer, s.GetRole("V"));
    }

    [Fact]
    public void List_ReturnsAll()
    {
        var s = S();
        s.SetRole("A", Role.Admin); s.SetRole("V", Role.Viewer);
        Assert.Equal(2, s.List().Count);
    }
}
