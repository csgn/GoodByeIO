using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

public class ProfileStoreTests
{
    FakeRegistry reg = new FakeRegistry();
    ProfileStore S() { return new ProfileStore(reg); }

    [Fact]
    public void UnsetSid_FallsBackToDefault()
    {
        var s = S();
        s.Default = new Profile(new[] { Category.CdDvd }, new string[0]);
        Assert.Equal(new[] { Category.CdDvd }, s.Get("S-1").Categories.ToArray());
    }

    [Fact]
    public void SetGet_PerSid_RoundTrips()
    {
        var s = S();
        s.Set("S-1", new Profile(new[] { Category.UsbStorage }, new[] { "DEV1" }));
        s.Set("S-2", new Profile(new[] { Category.Camera }, new string[0]));
        Assert.Equal(new[] { Category.UsbStorage }, s.Get("S-1").Categories.ToArray());
        Assert.Contains("DEV1", s.Get("S-1").Devices);
        Assert.Equal(new[] { Category.Camera }, s.Get("S-2").Categories.ToArray());
    }

    [Fact]
    public void DefaultUnset_IsAllCategories()
    {
        Assert.Equal(Profile.AllCategories.Length, S().Get("whatever").Categories.Count);
    }

    [Fact]
    public void Sids_ListsConfiguredUsers_ExcludingDefault()
    {
        var s = S();
        s.Set("S-1", new Profile(new Category[0], new string[0]));
        s.Set("S-2", new Profile(new[] { Category.CdDvd }, new string[0]));
        s.Default = new Profile(new Category[0], new string[0]);
        var sids = s.Sids().ToList();
        Assert.Contains("S-1", sids); Assert.Contains("S-2", sids);
        Assert.DoesNotContain("default", sids);
    }

    [Fact]
    public void EmptyCategories_PerSid_IsRespectedNotFallback()
    {
        var s = S();
        s.Default = new Profile(new[] { Category.UsbStorage }, new string[0]);
        s.Set("S-1", new Profile(new Category[0], new string[0]));
        Assert.Empty(s.Get("S-1").Categories);
    }
}
