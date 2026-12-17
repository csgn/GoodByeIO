using System.Linq;
using GoodByeIO.Core;
using Xunit;

public class ConfigTests
{
    FakeRegistry reg = new FakeRegistry();

    [Fact]
    public void Load_Empty_GivesRecommendedDefaults()
    {
        var c = Config.Load(reg);
        Assert.False(c.Active);
        Assert.Equal(4, c.Profile.Categories.Count);
        Assert.Empty(c.Profile.Devices);
        Assert.True(c.StartWithWindows);
        Assert.Equal(LogonLock.WhenActive, c.LogonLock);
        Assert.True(c.Tamper);
        Assert.Null(c.UsbKeyDevice);
    }

    [Fact]
    public void SaveLoad_RoundTrips()
    {
        var c = Config.Load(reg);
        c.Active = true; c.Profile = new Profile(new[] { Category.CdDvd }, new[] { @"USB\VID_1&PID_2\X", "Y" });
        c.StartWithWindows = false; c.LogonLock = LogonLock.Always; c.Tamper = false;
        c.UsbKeyDevice = @"USB\VID_9\S"; c.UsbKeyHash = "h";
        c.Save(reg);
        var d = Config.Load(reg);
        Assert.True(d.Active);
        Assert.Equal(new[] { Category.CdDvd }, d.Profile.Categories.ToArray());
        Assert.Equal(2, d.Profile.Devices.Count);
        Assert.False(d.StartWithWindows); Assert.Equal(LogonLock.Always, d.LogonLock); Assert.False(d.Tamper);
        Assert.Equal(@"USB\VID_9\S", d.UsbKeyDevice); Assert.Equal("h", d.UsbKeyHash);
        Assert.True(c.SameAs(d));
    }

    [Fact]
    public void EmptyCategories_IsNotDefaultAll()
    {
        var c = Config.Load(reg); c.Profile = new Profile(new Category[0], new string[0]); c.Save(reg);
        Assert.Empty(Config.Load(reg).Profile.Categories);
    }

    [Fact]
    public void SameAs_DetectsExternalChange()
    {
        var c = Config.Load(reg); c.Active = true; c.Save(reg);
        reg.SetDword(Config.KeyPath, "Active", 0);
        Assert.False(c.SameAs(Config.Load(reg)));
    }

    [Fact]
    public void LockRequired_FollowsSetting()
    {
        var c = Config.Load(reg);
        c.LogonLock = LogonLock.WhenActive; c.Active = false; Assert.False(c.LockRequired);
        c.Active = true; Assert.True(c.LockRequired);
        c.LogonLock = LogonLock.Off; Assert.False(c.LockRequired);
        c.LogonLock = LogonLock.Always; c.Active = false; Assert.True(c.LockRequired);
    }
}

public class ConfigStoreTests
{
    [Fact]
    public void RepairIfTampered_RewritesRegistryFromMemory()
    {
        var reg = new FakeRegistry();
        var s = new GoodByeIO.Service.ConfigStore(reg);
        s.Mutate(c => c.Active = true);
        Assert.False(s.RepairIfTampered());
        reg.SetDword(Config.KeyPath, "Active", 0);
        Assert.True(s.RepairIfTampered());
        Assert.Equal(1, reg.GetDword(Config.KeyPath, "Active"));
    }

    [Fact]
    public void Mutate_RaisesChanged()
    {
        var s = new GoodByeIO.Service.ConfigStore(new FakeRegistry()); int n = 0;
        s.Changed += () => n++;
        s.Mutate(c => c.Tamper = false);
        Assert.Equal(1, n);
    }
}
