using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using GoodByeIO.Service;
using GoodByeIO.UI;
using Xunit;

public class AppGuardTests
{
    const string Word = @"C:\Program Files\Office\WINWORD.EXE";
    const string PowerPoint = @"C:\Program Files\Office\POWERPNT.EXE";
    const string Cmd = @"C:\Windows\System32\cmd.exe";
    static readonly HashSet<string> Catalog = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Word, PowerPoint, @"C:\Windows\System32\mspaint.exe", @"C:\Windows\explorer.exe" };
    static readonly AppGuard.Env Env = new AppGuard.Env { WindowsDir = @"C:\Windows", ProgramDirs = new[] { @"C:\Program Files", @"C:\ProgramData" }, Self = @"C:\Program Files\GoodByeIO\GoodByeIO.exe" };
    static Profile Only(params string[] apps) { return new Profile(null, null, apps); }
    static bool Kill(string exe, Profile p) { return AppGuard.ShouldKill(exe, p, Catalog, Env); }

    [Fact]
    public void ShellTools_BlockedEvenWithoutAppList_UnlessAllowed()
    {
        Assert.True(Kill(Cmd, Only()));
        Assert.True(Kill(@"C:\Users\a\Desktop\powershell.exe", Only()));
        Assert.False(Kill(Cmd, new Profile(null, null, allowShell: true)));
        Assert.False(Kill(Cmd, Only(Cmd)));
    }

    [Fact]
    public void NoAppList_AllowsOtherPrograms()
    {
        Assert.False(Kill(PowerPoint, Only()));
        Assert.False(Kill(@"C:\Users\a\Downloads\game.exe", Only()));
    }

    [Fact]
    public void AppList_WordOnly_BlocksPowerPointInSameFolder()
    {
        var p = Only(Word);
        Assert.False(Kill(Word, p));
        Assert.True(Kill(PowerPoint, p));
        Assert.False(Kill(@"C:\Program Files\Office\splwow64.exe", p));
    }

    [Fact]
    public void AppList_BlocksListedWindowsTools_PortableExes_KeepsSystem()
    {
        var p = Only(Word);
        Assert.True(Kill(@"C:\Windows\System32\mspaint.exe", p));
        Assert.True(Kill(@"C:\Users\a\Desktop\portable.exe", p));
        Assert.True(Kill(@"D:\tools\x.exe", p));
        Assert.False(Kill(@"C:\Windows\explorer.exe", p));
        Assert.False(AppGuard.ShouldKill(@"C:\Windows\System32\rundll32.exe", p, new[] { @"C:\Windows\System32\rundll32.exe" }, Env));
        Assert.False(Kill(@"C:\Windows\System32\svchost.exe", p));
        Assert.False(Kill(@"C:\Program Files\Vendor\driver-tray.exe", p));
        Assert.False(Kill(Env.Self, p));
    }

    [Fact]
    public void PortableAllowedApp_DoesNotOpenItsWholeFolder()
    {
        var p = Only(@"C:\Users\a\Desktop\ok.exe");
        Assert.True(Kill(@"C:\Users\a\Desktop\other.exe", p));
    }
}

public class FolderPlanTests
{
    static readonly Dictionary<string, string[]> Tree = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        { @"C:\", new[] { @"C:\Windows", @"C:\Users", @"C:\Data" } },
        { @"C:\Users\a", new[] { @"C:\Users\a\Desktop", @"C:\Users\a\Documents", @"C:\Users\a\AppData" } },
        { @"D:\", new[] { @"D:\Photos" } }
    };

    static List<string> Plan(Profile p)
    {
        return FolderPlan.Denied(p, new FolderPlan.Input
        {
            UserProfile = @"C:\Users\a", FixedRoots = new[] { @"C:\", @"D:\" }, Protected = new[] { @"C:\Windows", @"C:\Users\a\AppData" },
            Children = d => { string[] c; return Tree.TryGetValue(d, out c) ? c : new string[0]; }
        });
    }

    [Fact]
    public void NoFolderList_DeniesNothing() { Assert.Empty(Plan(new Profile(null, null))); }

    [Fact]
    public void DesktopOnly_DeniesEverythingElse_ButNotSystemFolders()
    {
        var d = Plan(new Profile(null, null, null, new[] { @"C:\Users\a\Desktop" }));
        Assert.Equal(new[] { @"C:\Data", @"C:\Users\Public", @"C:\Users\a\Documents", @"D:\Photos" }.OrderBy(x => x), d.OrderBy(x => x));
    }

    [Fact]
    public void Desktop_StaysReadable_SoFolderShortcutsCanBeSeen()
    {
        var d = Plan(new Profile(null, null, null, new[] { @"C:\Data" }));
        Assert.DoesNotContain(@"C:\Users\a\Desktop", d);
        Assert.Contains(@"C:\Users\a\Documents", d);
    }

    [Fact]
    public void HiddenDisk_DeniesRoot_SystemDiskIgnored()
    {
        Assert.Equal(new[] { @"D:\" }, Plan(new Profile(null, null, drives: new[] { "C", "D" })).ToArray());
    }

    [Fact]
    public void AllowedProgramFolder_StaysOpen()
    {
        var d = Plan(new Profile(null, null, new[] { @"C:\Data\app.exe" }, new[] { @"C:\Users\a\Desktop" }));
        Assert.DoesNotContain(@"C:\Data", d);
    }
}

public class SmallLogicTests
{
    [Fact]
    public void UaspStick_ReportedAsScsi_IsStillUsb()
    {
        Assert.True(UsbDisk.IsUsb("SCSI", @"SCSI\DISK&VEN_X\1", @"USB\VID_1&PID_2\SER"));
        Assert.True(UsbDisk.IsUsb("USB", null, null));
        Assert.False(UsbDisk.IsUsb("SCSI", @"SCSI\DISK&VEN_NVME\1", @"PCI\VEN_144D\1"));
    }

    [Fact]
    public void PathTokens_RoundTripToAnotherUser()
    {
        var t = PathTokens.Collapse(@"C:\Users\ali\Desktop", @"C:\Users");
        Assert.Equal(@"%USERPROFILE%\Desktop", t);
        Assert.Equal(@"C:\Users\bob\Desktop", PathTokens.Expand(t, @"C:\Users\bob"));
        Assert.Equal(@"C:\Users\Public\x", PathTokens.Collapse(@"C:\Users\Public\x", @"C:\Users"));
        Assert.Null(PathTokens.Expand(t, null));
    }

    [Fact]
    public void Draft_CountsChanges()
    {
        var saved = ProfileDraft.From(new ProfileDto { Apps = new[] { "a" } });
        var d = ProfileDraft.From(saved.ToDto());
        Assert.Equal(0, d.Changes(saved));
        d.Apps.Add("b"); d.AllowShell = true;
        Assert.Equal(2, d.Changes(saved));
    }

    [Fact]
    public void Profile_RoundTripsThroughStore()
    {
        var s = new ProfileStore(new FakeRegistry());
        var p = new Profile(new[] { Category.Microphone }, null, new[] { "a.exe" }, new[] { @"%USERPROFILE%\Desktop" }, new[] { "D" }, true);
        s.Set("S-1", p);
        Assert.True(p.SameAs(s.Get("S-1")));
    }

    [Fact]
    public void Microphone_IsCaptureEndpointOnly()
    {
        bool hid;
        Assert.Equal(Category.Microphone, DeviceClassifier.Classify("AudioEndpoint", @"SWD\MMDEVAPI\{0.0.1.00000000}.{x}", out hid));
        Assert.Null(DeviceClassifier.Classify("AudioEndpoint", @"SWD\MMDEVAPI\{0.0.0.00000000}.{x}", out hid));
    }
}

public class MasterUsbTests
{
    class Pc
    {
        public FakeRegistry Reg = new FakeRegistry(); public FakeUsb Usb = new FakeUsb(); public FakeUserManager Users = new FakeUserManager();
        public ConfigStore Store; public ProfileStore Profiles; public RoleStore Roles; public PasswordGate Gate; public CommandHandler Handler;
        public Pc(string dir)
        {
            var log = new Logger(Path.Combine(Path.GetTempPath(), "gbio-t", "m.log"));
            Store = new ConfigStore(Reg); Profiles = new ProfileStore(Reg); Roles = new RoleStore(Reg);
            var dev = new FakeDevices();
            var engine = new ShieldEngine(Reg, new FakeServices(), dev, log);
            Gate = new PasswordGate(Reg, log, () => DateTime.Now);
            Handler = new CommandHandler(engine, Gate, Store, dev, log, new SessionLocks(), Usb, Roles, s => "S-" + s, Users, new ViolationFeed(() => DateTime.Now), Profiles, () => "S-1", () => DateTime.Now);
            Handler.Master = new MasterUsb(Reg, Usb, Store, Profiles, Roles, Users, log, "missing.exe") { RootOf = d => dir };
        }
        public Response Call(Request r) { return Handler.Handle(r, 1, null); }
    }

    [Fact]
    public void CreateThenImportOnNewPc_RestoresPasswordKeyUsersAndProfiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-t", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var a = new Pc(dir);
        var token = a.Call(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }).Token;
        a.Users.Users.Add(new UserDto { Name = "repairer", Sid = "S-T" });
        a.Profiles.Set("S-T", new Profile(new[] { Category.Camera }, null, new[] { "word.exe" }));
        Assert.True(a.Call(new Request { Cmd = Cmd.CreateMaster, Token = token, Drive = "E:", Password = "pw" }).Ok);
        var folder = Path.Combine(dir, ".goodbyeio");
        var config = Path.Combine(folder, MasterUsb.ConfigName);
        Assert.True(File.Exists(Path.Combine(folder, "install.bat")));
        Assert.Equal(new[] { ".goodbyeio" }, new DirectoryInfo(dir).GetFileSystemInfos().Select(x => x.Name).ToArray()); // no other file in the root
        var raw = File.ReadAllText(config);
        Assert.DoesNotContain("repairer", raw); Assert.DoesNotContain("word.exe", raw); Assert.DoesNotContain("UsbKeyHash", raw);

        var b = new Pc(dir);
        Assert.Equal(Err.Wrong, b.Call(new Request { Cmd = Cmd.InspectConfig, Name = config, MasterPassword = "nope" }).Error);
        Assert.Null(b.Call(new Request { Cmd = Cmd.InspectConfig, Name = config, MasterPassword = "pw" }).Users.Single().Sid);
        var r = b.Call(new Request { Cmd = Cmd.ImportConfig, Name = config, MasterPassword = "pw", NewUsers = new[] { new NewUserDto { Name = "repairer", Password = "x1" } } });
        Assert.True(r.Ok); Assert.Empty(r.Users);
        Assert.Equal(VerifyResult.Ok, b.Gate.Verify("pw"));
        Assert.Equal(a.Store.Current.UsbKeyHash, b.Store.Current.UsbKeyHash);
        Assert.Equal(Role.Admin, b.Roles.GetRole("S-1"));
        Assert.Equal(Role.Viewer, b.Roles.GetRole("S-NEW-repairer"));
        Assert.Contains("word.exe", b.Profiles.Get("S-NEW-repairer").Apps);
    }

    [Fact]
    public void CreateMaster_NeedsPassword_AndRemoveMasterCleansTheDrive()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-t", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "my-photos.txt"), "keep");
        var a = new Pc(dir);
        var token = a.Call(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }).Token;
        Assert.Equal(Err.Wrong, a.Call(new Request { Cmd = Cmd.CreateMaster, Token = token, Drive = "E:", Password = "bad" }).Error);
        a.Call(new Request { Cmd = Cmd.CreateMaster, Token = token, Drive = "E:", Password = "pw" });
        Assert.True(a.Call(new Request { Cmd = Cmd.Drives, Token = token }).Drives.Single().HasMaster);

        Assert.True(a.Call(new Request { Cmd = Cmd.RemoveMaster, Token = token, Drive = "E:" }).Ok);

        Assert.Equal(new[] { "my-photos.txt" }, new DirectoryInfo(dir).GetFileSystemInfos().Select(x => x.Name).ToArray());
        Assert.Null(a.Store.Current.UsbKeyHash);
        Assert.False(a.Call(new Request { Cmd = Cmd.Drives, Token = token }).Drives.Single().HasMaster);
        Assert.Equal(Err.Usb, a.Call(new Request { Cmd = Cmd.RemoveMaster, Token = token, Drive = "Z:" }).Error);
    }

    [Theory]
    [InlineData("default", Category.UsbStorage)]
    [InlineData("S-T", Category.Camera)]
    public void SingleProfileMaster_CarriesNoAccounts_AndReplacesPerAccountSettings(string source, Category expected)
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-t", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var a = new Pc(dir);
        var token = a.Call(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }).Token;
        a.Users.Users.Add(new UserDto { Name = "repairer", Sid = "S-T" });
        a.Profiles.Default = new Profile(new[] { Category.UsbStorage }, null);
        a.Profiles.Set("S-T", new Profile(new[] { Category.Camera }, null));
        Assert.True(a.Call(new Request { Cmd = Cmd.CreateMaster, Token = token, Drive = "E:", Password = "pw", Source = source }).Ok);
        var config = Path.Combine(dir, MasterUsb.Folder, MasterUsb.ConfigName);

        var b = new Pc(dir);
        b.Profiles.Set("S-OLD", new Profile(new[] { Category.Printers }, null));
        var info = b.Call(new Request { Cmd = Cmd.InspectConfig, Name = config, MasterPassword = "pw" });
        Assert.Empty(info.Users); Assert.True(info.ReplaceAll);
        Assert.True(b.Call(new Request { Cmd = Cmd.ImportConfig, Name = config, MasterPassword = "pw" }).Ok);

        Assert.Equal(new[] { expected }, b.Profiles.Default.Categories.ToArray());
        Assert.Equal(new[] { expected }, b.Profiles.Get("S-OLD").Categories.ToArray());
    }

    [Fact]
    public void CreateMaster_UnknownSource_Refused()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-t", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var a = new Pc(dir);
        var token = a.Call(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }).Token;
        Assert.Equal(Err.Empty, a.Call(new Request { Cmd = Cmd.CreateMaster, Token = token, Drive = "E:", Password = "pw", Source = "S-NOBODY" }).Error);
    }

    [Fact]
    public void ImportOnConfiguredPc_NeedsItsPassword()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-t", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var a = new Pc(dir);
        var token = a.Call(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }).Token;
        a.Call(new Request { Cmd = Cmd.CreateMaster, Token = token, Drive = "E:", Password = "pw" });
        var b = new Pc(dir);
        b.Call(new Request { Cmd = Cmd.Setup, NewPassword = "other" });
        var config = Path.Combine(dir, MasterUsb.Folder, MasterUsb.ConfigName);
        Assert.Equal(Err.Wrong, b.Call(new Request { Cmd = Cmd.ImportConfig, Name = config, MasterPassword = "pw", Password = "pw" }).Error);
        Assert.True(b.Call(new Request { Cmd = Cmd.ImportConfig, Name = config, MasterPassword = "pw", Password = "other" }).Ok);
    }
}

public class ScreenshotAndSystemDriveTests
{
    static readonly AppGuard.Env Env = new AppGuard.Env { WindowsDir = @"C:\Windows", ProgramDirs = new[] { @"C:\Program Files" }, Self = "self.exe" };
    const string Snip = @"C:\Program Files\WindowsApps\Microsoft.ScreenSketch_11\SnippingTool\SnippingTool.exe";

    [Fact]
    public void ScreenshotBlock_KillsStoreSnippingTool_EvenWithoutAppList()
    {
        var blocked = new Profile(new[] { Category.Screenshot }, null);
        var none = new string[0];
        Assert.True(AppGuard.ShouldKill(Snip, blocked, none, Env));
        Assert.True(AppGuard.ShouldKill(@"C:\Windows\SystemApps\x\ScreenClippingHost.exe", blocked, none, Env));
        Assert.False(AppGuard.ShouldKill(Snip, new Profile(null, null), none, Env));
    }

    [Fact]
    public void FolderRestriction_AlsoBlocksBrowsingSystemDrive()
    {
        int hide, noView;
        FolderPlan.DriveMasks(new Profile(null, null, null, new[] { @"C:\Users\a\Desktop" }), 'C', out hide, out noView);
        Assert.Equal(4, hide); Assert.Equal(4, noView);
    }

    [Fact]
    public void DriveMasks_HiddenDisks_AndNothingWhenUnrestricted()
    {
        int hide, noView;
        FolderPlan.DriveMasks(new Profile(null, null, drives: new[] { "C", "D" }), 'C', out hide, out noView);
        Assert.Equal(12, hide); Assert.Equal(12, noView);
        FolderPlan.DriveMasks(new Profile(null, null), 'C', out hide, out noView);
        Assert.Equal(0, hide); Assert.Equal(0, noView);
    }
}

public class DriveMaskChangeTests
{
    [Theory]
    [InlineData(null, null, 0, 0, false)]  // no hidden disk at all: Explorer is not refreshed
    [InlineData(4, 4, 4, 4, false)]
    [InlineData(null, null, 4, 4, true)]
    [InlineData(10, 10, 1, 1, true)]
    [InlineData(4, 4, 0, 0, true)]
    public void MasksChanged_ComparesNumbers(int? oldHide, int? oldNoView, int hide, int noView, bool changed)
    {
        Assert.Equal(changed, FolderPlan.MasksChanged(oldHide, oldNoView, hide, noView));
    }
}
