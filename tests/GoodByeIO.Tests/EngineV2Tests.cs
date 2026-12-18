using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Core;
using Xunit;

public class EngineV2Tests
{
    const string Usb = @"SYSTEM\CurrentControlSet\Services\USBSTOR";
    const string Cd = @"SYSTEM\CurrentControlSet\Services\cdrom";
    FakeRegistry reg = new FakeRegistry(); FakeServices svc = new FakeServices(); FakeDevices dev = new FakeDevices();
    Logger log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gbio-t", "e2.log"));
    ShieldEngine E() { return new ShieldEngine(reg, svc, dev, log); }
    static Profile P(params Category[] c) { return new Profile(c, new string[0]); }

    [Fact]
    public void Apply_ReportsProgressPerCategoryInOrder()
    {
        var steps = new List<string>();
        E().Apply(new[] { Category.Printers, Category.UsbStorage }, steps.Add);
        Assert.Equal(new[] { "apply.UsbStorage", "apply.Printers" }, steps);
    }

    [Fact]
    public void Restore_ReportsProgress_IncludingDevices()
    {
        var steps = new List<string>();
        E().Restore(steps.Add);
        Assert.Contains("restore.UsbStorage", steps);
        Assert.Equal("restore.devices", steps.Last());
    }

    [Fact]
    public void IsCategoryApplied_TracksBackup()
    {
        var e = E();
        Assert.False(e.IsCategoryApplied(Category.CdDvd));
        e.Apply(new[] { Category.CdDvd });
        Assert.True(e.IsCategoryApplied(Category.CdDvd));
        e.Restore(new[] { Category.CdDvd });
        Assert.False(e.IsCategoryApplied(Category.CdDvd));
    }

    [Fact]
    public void Sync_RemovesCategoriesNoLongerInProfile_AndAddsNew()
    {
        reg.SetDword(Usb, "Start", 3); reg.SetDword(Cd, "Start", 1);
        var e = E();
        e.Apply(new[] { Category.UsbStorage });
        e.Sync(P(Category.CdDvd));
        Assert.Equal(3, reg.GetDword(Usb, "Start"));
        Assert.Equal(4, reg.GetDword(Cd, "Start"));
    }

    [Fact]
    public void Sync_BlocksAndUnblocksDevicesPerProfile()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "A", Category = Category.Phones });
        dev.Devices.Add(new DeviceInfo { InstanceId = "B", Category = Category.Phones });
        var e = E();
        e.Sync(new Profile(new Category[0], new[] { "A" }));
        Assert.True(dev.Devices[0].Disabled);
        e.Sync(new Profile(new Category[0], new[] { "B" }));
        Assert.False(dev.Devices[0].Disabled);
        Assert.True(dev.Devices[1].Disabled);
    }

    [Fact]
    public void Sync_ProfileDeviceNotPresent_IsNotAFailure()
    {
        var r = E().Sync(new Profile(new Category[0], new[] { "GONE" }));
        Assert.True(r.Success);
    }

    [Fact]
    public void Enforce_RevertsExternalRegistryChange()
    {
        var e = E(); var p = P(Category.UsbStorage);
        e.Sync(p);
        reg.SetDword(Usb, "Start", 3); // regedit ile disaridan degisiklik
        Assert.True(e.Enforce(p) > 0);
        Assert.Equal(4, reg.GetDword(Usb, "Start"));
    }

    [Fact]
    public void Enforce_KeepsOriginalBackup()
    {
        reg.SetDword(Usb, "Start", 3);
        var e = E(); var p = P(Category.UsbStorage);
        e.Sync(p); reg.SetDword(Usb, "Start", 3); e.Enforce(p);
        e.Restore();
        Assert.Equal(3, reg.GetDword(Usb, "Start"));
    }

    [Fact]
    public void Enforce_RestopsSpooler()
    {
        var e = E(); var p = P(Category.Printers);
        e.Sync(p); svc.Start("Spooler");
        e.Enforce(p);
        Assert.False(svc.IsRunning("Spooler"));
    }

    [Fact]
    public void Enforce_NothingChanged_ReturnsZero()
    {
        var e = E(); var p = P(Category.UsbStorage, Category.CdDvd);
        e.Sync(p);
        Assert.Equal(0, e.Enforce(p));
    }

    [Fact]
    public void Enforce_ReDisablesProfileDeviceThatWasReEnabled()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "A", Category = Category.Phones });
        var e = E(); var p = new Profile(new Category[0], new[] { "A" });
        e.Sync(p); dev.Devices[0].Disabled = false;
        Assert.True(e.Enforce(p) > 0);
        Assert.True(dev.Devices[0].Disabled);
    }

    [Fact]
    public void Enforce_RulesFalse_OnlyFixesDevices()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "A", Category = Category.Phones });
        var e = E(); var p = new Profile(new[] { Category.UsbStorage }, new[] { "A" });
        e.Sync(p); reg.SetDword(Usb, "Start", 3); dev.Devices[0].Disabled = false;
        e.Enforce(p, false);
        Assert.Equal(3, reg.GetDword(Usb, "Start"));
        Assert.True(dev.Devices[0].Disabled);
    }

    [Fact]
    public void Apply_Network_DisablesAllNetDevices_AndRecords()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "N1", Category = Category.Network });
        dev.Devices.Add(new DeviceInfo { InstanceId = "N2", Category = Category.Network });
        dev.Devices.Add(new DeviceInfo { InstanceId = "U1", Category = Category.UsbStorage });
        var e = E(); e.Apply(new[] { Category.Network });
        Assert.True(dev.Devices[0].Disabled);
        Assert.True(dev.Devices[1].Disabled);
        Assert.False(dev.Devices[2].Disabled);
        Assert.True(e.IsCategoryApplied(Category.Network));
    }

    [Fact]
    public void Restore_Network_ReEnablesThem()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "N1", Category = Category.Network });
        var e = E(); e.Apply(new[] { Category.Network }); e.Restore(new[] { Category.Network });
        Assert.False(dev.Devices[0].Disabled);
        Assert.False(e.IsCategoryApplied(Category.Network));
    }

    [Fact]
    public void Enforce_Network_DisablesNewlyAppearedDevice()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "N1", Category = Category.Network });
        var e = E(); var p = new Profile(new[] { Category.Network }, new string[0]);
        e.Sync(p);
        dev.Devices.Add(new DeviceInfo { InstanceId = "N2", Category = Category.Network }); // sonradan takildi
        Assert.True(e.Enforce(p) > 0);
        Assert.True(dev.Devices[1].Disabled);
    }

    [Fact]
    public void ClassBlock_SkipsHidDevices()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "BK", Category = null, IsHid = true }); // BT klavye
        var e = E(); e.Apply(new[] { Category.Bluetooth });
        Assert.False(dev.Devices[0].Disabled);
    }

    [Fact]
    public void Sync_DropNetwork_ReEnables()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "N1", Category = Category.Network });
        var e = E(); e.Sync(new Profile(new[] { Category.Network }, new string[0]));
        Assert.True(dev.Devices[0].Disabled);
        e.Sync(new Profile(new[] { Category.CdDvd }, new string[0]));
        Assert.False(dev.Devices[0].Disabled);
    }

    [Fact]
    public void Camera_AppliesPolicyAndClassBlockTogether()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "C1", Category = Category.Camera });
        var e = E(); e.Apply(new[] { Category.Camera });
        Assert.Equal(0, reg.GetDword(@"SOFTWARE\Policies\Microsoft\Camera", "AllowCamera"));
        Assert.True(dev.Devices[0].Disabled);
    }
}
