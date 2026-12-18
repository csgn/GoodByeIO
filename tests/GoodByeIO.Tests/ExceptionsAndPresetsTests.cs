using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

public class DeviceExceptionTests
{
    readonly FakeRegistry reg = new FakeRegistry();
    readonly FakeServices svc = new FakeServices();
    readonly FakeDevices dev = new FakeDevices();
    readonly Logger log = new Logger(null);
    ShieldEngine E() { return new ShieldEngine(reg, svc, dev, log); }

    DeviceInfo Stick(string id)
    {
        var d = new DeviceInfo { InstanceId = id, Name = id, Category = Category.UsbStorage };
        dev.Devices.Add(d);
        return d;
    }

    static Profile Blocked(params string[] allowed)
    {
        return new Profile(new[] { Category.UsbStorage }, null, allowedDevices: allowed);
    }

    [Fact]
    public void AllowedDevice_StaysOn_OthersInTheGroupAreDisabled()
    {
        var mine = Stick("USBSTOR\\A"); var other = Stick("USBSTOR\\B");
        var e = E();
        e.Sync(Blocked("UsbStorage=USBSTOR\\A"));
        Assert.False(mine.Disabled); Assert.True(other.Disabled);
        Assert.All(Rules.For(Category.UsbStorage), r => Assert.NotEqual(r.BlockedValue, reg.GetDword(r.Path, r.Name)));

        var late = Stick("USBSTOR\\C");
        e.Enforce(Blocked("UsbStorage=USBSTOR\\A"));
        Assert.True(late.Disabled); Assert.False(mine.Disabled);
    }

    [Fact]
    public void RemovingTheException_BlocksTheWholeGroupAgain_AndRestoreUndoesEverything()
    {
        var mine = Stick("USBSTOR\\A"); var other = Stick("USBSTOR\\B");
        var e = E();
        e.Sync(Blocked("UsbStorage=USBSTOR\\A"));
        e.Sync(Blocked());
        Assert.All(Rules.For(Category.UsbStorage), r => Assert.Equal(r.BlockedValue, reg.GetDword(r.Path, r.Name)));
        e.Restore();
        Assert.False(mine.Disabled); Assert.False(other.Disabled);
    }

    [Fact]
    public void Profile_KeepsExceptionsAndTools_ThroughStoreAndDto()
    {
        var s = new ProfileStore(new FakeRegistry());
        var p = new Profile(new[] { Category.Camera }, null, allowedDevices: new[] { "Camera=USB\\X&1" }, allowedTools: new[] { "taskmgr" });
        s.Set("S-1", p);
        Assert.True(p.SameAs(s.Get("S-1")));
        Assert.True(p.SameAs(CommandHandler.FromDto(CommandHandler.ToDto(p))));
    }
}

public class ToolPermissionTests
{
    static readonly AppGuard.Env Env = new AppGuard.Env { WindowsDir = @"C:\Windows", ProgramDirs = new[] { @"C:\Program Files" }, Self = "self.exe" };
    static bool Killed(string exe, params string[] tools)
    {
        return AppGuard.ShouldKill(exe, new Profile(null, null, allowedTools: tools), new[] { exe }, Env);
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\Taskmgr.exe", "taskmgr", false)]
    [InlineData(@"C:\Windows\System32\cmd.exe", "taskmgr", true)]
    [InlineData(@"C:\Windows\System32\cmd.exe", "cmd", false)]
    [InlineData(@"C:\Program Files\WindowsApps\t\WindowsTerminal.exe", "cmd", false)] // hosts the allowed console
    [InlineData(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", "cmd", true)]
    [InlineData(@"C:\Windows\regedit.exe", "registry", false)]
    [InlineData(@"C:\Windows\System32\mmc.exe", "scripts", false)]
    public void EachToolCanBeAllowedOnItsOwn(string exe, string tool, bool killed)
    {
        Assert.Equal(killed, Killed(exe, tool));
    }
}

public class PresetTests
{
    [Fact]
    public void EveryPreset_IsRecognised()
    {
        foreach (var k in new[] { PresetKind.Open, PresetKind.Repair, PresetKind.Strict })
            Assert.Equal(k, Presets.Match(Presets.Make(k)));
    }

    [Fact]
    public void RepairShop_KeepsSpeakersAndDesktopOnly()
    {
        var p = Presets.Make(PresetKind.Repair);
        Assert.DoesNotContain(Category.Audio, p.Categories);
        Assert.Contains(Category.UsbStorage, p.Categories);
        Assert.False(p.AllowShell);
        Assert.Equal(new[] { PathTokens.Token + "\\Desktop" }, p.Folders.ToArray());
    }

    [Fact]
    public void ChoosingPrograms_KeepsStrict_ButAnyOtherChangeIsCustom()
    {
        var p = Presets.Make(PresetKind.Strict);
        var withApps = new Profile(p.Categories, null, new[] { "a.exe" }, p.Folders);
        Assert.Equal(PresetKind.Strict, Presets.Match(withApps));
        var changed = new Profile(p.Categories, null, null, p.Folders, new[] { "D" });
        Assert.Equal(PresetKind.Custom, Presets.Match(changed));
    }
}
