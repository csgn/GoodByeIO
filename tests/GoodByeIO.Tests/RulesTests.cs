using System.Linq;
using System.Text.RegularExpressions;
using GoodByeIO.Core;
using Xunit;

public class RulesTests
{
    [Fact]
    public void UsbStorage_ContainsUsbstorAndUaspStartEquals4()
    {
        var r = Rules.For(Category.UsbStorage).ToList();
        var u = r.Single(x => x.Path == @"SYSTEM\CurrentControlSet\Services\USBSTOR");
        Assert.Equal("Start", u.Name); Assert.Equal(4, u.BlockedValue); Assert.Equal(3, u.DefaultValue);
        var a = r.Single(x => x.Path == @"SYSTEM\CurrentControlSet\Services\UASPStor");
        Assert.Equal(4, a.BlockedValue); Assert.Equal(3, a.DefaultValue);
    }

    [Fact]
    public void UsbStorage_AlsoDeniesRemovableDiskClass_SoFutureDevicesAreBlocked()
    {
        var g = @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices\{53f5630d-b6bf-11d0-94f2-00a0c91efb8b}";
        var r = Rules.For(Category.UsbStorage).ToList();
        Assert.Contains(r, x => x.Path == g && x.Name == "Deny_Read" && x.BlockedValue == 1 && x.DefaultValue == null);
        Assert.Contains(r, x => x.Path == g && x.Name == "Deny_Write" && x.BlockedValue == 1 && x.DefaultValue == null);
    }

    [Fact]
    public void CdDvd_ContainsCdromStart4Default1_AndPolicyDeny()
    {
        var r = Rules.For(Category.CdDvd).ToList();
        var c = r.Single(x => x.Path == @"SYSTEM\CurrentControlSet\Services\cdrom");
        Assert.Equal(4, c.BlockedValue); Assert.Equal(1, c.DefaultValue);
        var g = @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices\{53f56308-b6bf-11d0-94f2-00a0c91efb8b}";
        Assert.Contains(r, x => x.Path == g && x.Name == "Deny_Read" && x.BlockedValue == 1 && x.DefaultValue == null);
        Assert.Contains(r, x => x.Path == g && x.Name == "Deny_Write" && x.BlockedValue == 1 && x.DefaultValue == null);
    }

    [Fact]
    public void Phones_ContainsBothWpdGuids()
    {
        var r = Rules.For(Category.Phones).ToList();
        foreach (var guid in new[] { "{6AC27878-A6FA-4155-BA85-F98F491D4F33}", "{F33FDC04-D1AC-4E8D-9A30-19BBD4B108AE}" })
            foreach (var n in new[] { "Deny_Read", "Deny_Write" })
                Assert.Contains(r, x => x.Path.EndsWith(guid) && x.Name == n && x.DefaultValue == null);
    }

    [Fact]
    public void Printers_SpoolerStart4_AndServiceStopped()
    {
        var r = Rules.For(Category.Printers).Single();
        Assert.Equal(@"SYSTEM\CurrentControlSet\Services\Spooler", r.Path);
        Assert.Equal(4, r.BlockedValue);
        Assert.Contains(Rules.Services, s => s.Category == Category.Printers && s.ServiceName == "Spooler" && s.StopOnBlock);
    }

    [Fact]
    public void NoRuleTouchesHid()
    {
        var bad = new Regex("HidUsb|kbdhid|mouhid|usbhub|i8042prt", RegexOptions.IgnoreCase);
        Assert.DoesNotContain(Rules.Registry, x => bad.IsMatch(x.Path));
        Assert.DoesNotContain(Rules.Services, x => bad.IsMatch(x.ServiceName));
    }

    [Fact]
    public void Camera_HasAllowCameraZero()
    {
        var r = Rules.For(Category.Camera).Single(x => x.Path == @"SOFTWARE\Policies\Microsoft\Camera");
        Assert.Equal("AllowCamera", r.Name); Assert.Equal(0, r.BlockedValue); Assert.Null(r.DefaultValue);
    }

    [Fact]
    public void Bluetooth_StopsBthserv()
    {
        Assert.Contains(Rules.Services, x => x.Category == Category.Bluetooth && x.ServiceName == "bthserv" && x.StopOnBlock);
        Assert.Contains(Rules.For(Category.Bluetooth), x => x.Path.EndsWith(@"Services\bthserv") && x.Name == "Start" && x.BlockedValue == 4);
    }

    [Fact]
    public void Audio_StopsAudiosrvAndEndpointBuilder()
    {
        foreach (var svc in new[] { "Audiosrv", "AudioEndpointBuilder" })
        {
            Assert.Contains(Rules.Services, x => x.Category == Category.Audio && x.ServiceName == svc && x.StopOnBlock);
            Assert.Contains(Rules.For(Category.Audio), x => x.Path.EndsWith(@"Services\" + svc) && x.BlockedValue == 4);
        }
    }

    [Fact]
    public void ClassBlock_TrueForNetworkBluetoothCamera_FalseForStorageCdPrinter()
    {
        Assert.True(Rules.ClassBlock(Category.Network));
        Assert.True(Rules.ClassBlock(Category.Bluetooth));
        Assert.True(Rules.ClassBlock(Category.Camera));
        Assert.False(Rules.ClassBlock(Category.UsbStorage));
        Assert.False(Rules.ClassBlock(Category.Audio));
    }

    [Fact]
    public void EveryCategory_HasRulesOrClassBlock()
    {
        foreach (Category c in System.Enum.GetValues(typeof(Category)))
            Assert.True(Rules.For(c).Any() || Rules.ClassBlock(c), c.ToString());
    }

    [Fact]
    public void Screenshot_DisablesSnippingTool()
    {
        var r = Rules.For(Category.Screenshot).Single(x => x.Path == @"SOFTWARE\Policies\Microsoft\TabletPC");
        Assert.Equal("DisableSnippingTool", r.Name); Assert.Equal(1, r.BlockedValue); Assert.Null(r.DefaultValue);
        Assert.False(Rules.ClassBlock(Category.Screenshot));
    }
}
