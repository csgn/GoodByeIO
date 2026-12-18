using System;
using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using GoodByeIO.Service;
using Xunit;

public class CommandHandlerTests
{
    FakeRegistry reg = new FakeRegistry(); FakeServices svc = new FakeServices(); FakeDevices dev = new FakeDevices(); FakeUsb usb = new FakeUsb();
    Logger log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gbio-t", "h.log"));
    DateTime now = new DateTime(2026, 12, 18, 12, 0, 0);
    SessionLocks locks = new SessionLocks();
    RoleStore roles; FakeUserManager users = new FakeUserManager();
    ProfileStore profiles;
    ShieldEngine engine; PasswordGate gate; ConfigStore store; CommandHandler h;
    static string Sid(int session) { return "S-1-5-21-" + session; }
    List<string> steps = new List<string>();

    public CommandHandlerTests()
    {
        engine = new ShieldEngine(reg, svc, dev, log);
        gate = new PasswordGate(reg, log, () => now);
        store = new ConfigStore(reg);
        roles = new RoleStore(reg);
        profiles = new ProfileStore(reg);
        h = new CommandHandler(engine, gate, store, dev, log, locks, usb, roles, Sid, users, new ViolationFeed(() => now), profiles, () => Sid(9), () => now);
    }

    Response Call(Request r, int session = 1) { return h.Handle(r, session, p => steps.Add(p.Progress)); }
    string Token(int session = 1)
    {
        if (!gate.IsSet) gate.Set("pw");
        return Call(new Request { Cmd = Cmd.Auth, Password = "pw" }, session).Token;
    }

    [Fact]
    public void Status_NoAuthNeeded()
    {
        var r = Call(new Request { Cmd = Cmd.Status });
        Assert.True(r.Ok); Assert.False(r.Status.PasswordSet); Assert.False(r.Status.Active);
        Assert.Equal(10, r.Status.Profile.Categories.Length);
    }

    [Fact]
    public void Setup_SetsPassword_ReturnsRecoveryKeyAndToken()
    {
        var r = Call(new Request { Cmd = Cmd.Setup, NewPassword = "new-secret" });
        Assert.True(r.Ok); Assert.NotNull(r.RecoveryKey); Assert.NotNull(r.Token);
        Assert.Equal(VerifyResult.Ok, gate.Verify("new-secret"));
    }

    [Fact]
    public void Setup_WhenAlreadySet_Fails()
    {
        gate.Set("a");
        Assert.Equal(Err.Already, Call(new Request { Cmd = Cmd.Setup, NewPassword = "b" }).Error);
    }

    [Fact]
    public void Setup_Empty_Fails() { Assert.Equal(Err.Empty, Call(new Request { Cmd = Cmd.Setup, NewPassword = "" }).Error); }

    [Fact]
    public void Auth_Wrong_ReturnsWrong()
    {
        gate.Set("pw");
        Assert.Equal(Err.Wrong, Call(new Request { Cmd = Cmd.Auth, Password = "x" }).Error);
    }

    [Fact]
    public void Activate_WithoutToken_Fails()
    {
        Assert.Equal(Err.Auth, Call(new Request { Cmd = Cmd.Activate }).Error);
        Assert.False(engine.IsActive);
    }

    [Fact]
    public void Token_FromOtherSession_Rejected()
    {
        var t = Token(1);
        Assert.Equal(Err.Auth, Call(new Request { Cmd = Cmd.Activate, Token = t }, 2).Error);
    }

    [Fact]
    public void Token_Expires()
    {
        var t = Token();
        now = now.AddMinutes(16);
        Assert.Equal(Err.Auth, Call(new Request { Cmd = Cmd.Devices, Token = t }).Error);
    }

    [Fact]
    public void Activate_AppliesProfile_StreamsProgress_SetsActive()
    {
        profiles.Default = new Profile(new[] { Category.UsbStorage, Category.Printers }, null);
        var r = Call(new Request { Cmd = Cmd.Activate, Token = Token() });
        Assert.True(r.Ok);
        Assert.True(store.Current.Active);
        Assert.True(engine.IsCategoryApplied(Category.UsbStorage));
        Assert.False(engine.IsCategoryApplied(Category.CdDvd));
        Assert.Equal("step.prepare", steps.First());
        Assert.Contains("apply.UsbStorage", steps);
        Assert.Equal("step.done", steps.Last());
    }

    [Fact]
    public void Deactivate_TokenAloneIsNotEnough()
    {
        var t = Token();
        Call(new Request { Cmd = Cmd.Activate, Token = t });
        Assert.Equal(Err.Wrong, Call(new Request { Cmd = Cmd.Deactivate, Token = t }).Error);
        Assert.True(store.Current.Active);
    }

    [Fact]
    public void Deactivate_WithPassword_Restores()
    {
        var t = Token();
        Call(new Request { Cmd = Cmd.Activate, Token = t }); steps.Clear();
        var r = Call(new Request { Cmd = Cmd.Deactivate, Password = "pw" });
        Assert.True(r.Ok); Assert.False(store.Current.Active); Assert.False(engine.IsActive);
        Assert.Contains("restore.UsbStorage", steps);
    }

    static ProfileDto Dto(string[] cats, params string[] devices) { return new ProfileDto { Categories = cats, Devices = devices }; }

    [Fact]
    public void Apply_WhilePassive_OnlySavesProfile()
    {
        var r = Call(new Request { Cmd = Cmd.Apply, Token = Token(), Profile = Dto(new[] { "CdDvd" }, "X") });
        Assert.True(r.Ok);
        Assert.False(engine.IsActive);
        Assert.Equal(new[] { Category.CdDvd }, profiles.Default.Categories.ToArray());
        Assert.Contains("X", profiles.Default.Devices);
    }

    [Fact]
    public void Apply_WhileActive_Syncs_AndSignalsRestrictions()
    {
        var t = Token(); int signals = 0; h.RestrictionsChanged += () => signals++;
        Call(new Request { Cmd = Cmd.Activate, Token = t });
        Call(new Request { Cmd = Cmd.Apply, Token = t, Profile = Dto(new[] { "CdDvd" }) });
        Assert.False(engine.IsCategoryApplied(Category.UsbStorage));
        Assert.True(engine.IsCategoryApplied(Category.CdDvd));
        Assert.Equal(2, signals);
    }

    [Fact]
    public void Apply_UnknownCategoryName_Ignored()
    {
        var r = Call(new Request { Cmd = Cmd.Apply, Token = Token(), Profile = Dto(new[] { "Nope", "Phones" }) });
        Assert.True(r.Ok);
        Assert.Equal(new[] { Category.Phones }, profiles.Default.Categories.ToArray());
    }

    [Fact]
    public void AfterPasswordReset_RestrictedUserCannotTakeOver()
    {
        roles.SetRole(Sid(1), Role.Admin);
        Assert.Equal(Err.Forbidden, Call(new Request { Cmd = Cmd.Setup, NewPassword = "x" }, 2).Error);
        Assert.False(gate.IsSet);
        Assert.True(Call(new Request { Cmd = Cmd.Setup, NewPassword = "x" }, 1).Ok);
    }

    [Fact]
    public void ActiveAdmin_IsExempt()
    {
        roles.SetRole(Sid(9), Role.Admin);
        Call(new Request { Cmd = Cmd.Activate, Token = Token(9) }, 9);
        Assert.True(store.Current.Active);
        Assert.False(engine.IsActive);
        Assert.Empty(Call(new Request { Cmd = Cmd.Status }, 9).Status.Profile.Categories);
    }

    [Fact]
    public void RestrictedUser_ContinuesWithoutPassword_AdminDoesNot()
    {
        gate.Set("pw"); roles.SetRole(Sid(1), Role.Admin); roles.SetRole(Sid(3), Role.Blocked);
        locks.Lock(1); locks.Lock(2); locks.Lock(3);
        Assert.True(Call(new Request { Cmd = Cmd.Unlock }, 2).Ok);
        Assert.False(Call(new Request { Cmd = Cmd.Unlock }, 1).Ok);
        Assert.Equal(Err.Forbidden, Call(new Request { Cmd = Cmd.Unlock }, 3).Error);
        Assert.False(locks.IsLocked(2)); Assert.True(locks.IsLocked(1)); Assert.True(locks.IsLocked(3));
    }

    [Fact]
    public void Unlock_UnlocksOnlyCallerSession()
    {
        gate.Set("pw"); locks.Lock(1); locks.Lock(2);
        Assert.True(Call(new Request { Cmd = Cmd.Status }, 1).Status.SessionLocked);
        Assert.Equal(Err.Wrong, Call(new Request { Cmd = Cmd.Unlock, Password = "x" }, 1).Error);
        Assert.True(Call(new Request { Cmd = Cmd.Unlock, Password = "pw" }, 1).Ok);
        Assert.False(locks.IsLocked(1)); Assert.True(locks.IsLocked(2));
    }

    [Fact]
    public void Recover_WithRecoveryKey_SetsNewPasswordAndUnlocks()
    {
        var key = Call(new Request { Cmd = Cmd.Setup, NewPassword = "old-secret" }).RecoveryKey;
        locks.Lock(1);
        Assert.Equal(Err.Wrong, Call(new Request { Cmd = Cmd.Recover, RecoveryKey = "AAAAA", NewPassword = "new-secret" }).Error);
        var r = Call(new Request { Cmd = Cmd.Recover, RecoveryKey = key, NewPassword = "new-secret" });
        Assert.True(r.Ok); Assert.NotNull(r.Token);
        Assert.Equal(VerifyResult.Ok, gate.Verify("new-secret"));
        Assert.False(locks.IsLocked(1));
    }

    [Fact]
    public void RegenRecovery_RequiresPassword()
    {
        gate.Set("pw");
        Assert.Equal(Err.Wrong, Call(new Request { Cmd = Cmd.RegenRecovery, Password = "x" }).Error);
        Assert.NotNull(Call(new Request { Cmd = Cmd.RegenRecovery, Password = "pw" }).RecoveryKey);
    }

    [Fact]
    public void ChangePassword_RequiresCurrent()
    {
        gate.Set("pw");
        Assert.Equal(Err.Wrong, Call(new Request { Cmd = Cmd.ChangePassword, Password = "x", NewPassword = "n" }).Error);
        Assert.True(Call(new Request { Cmd = Cmd.ChangePassword, Password = "pw", NewPassword = "n" }).Ok);
        Assert.Equal(VerifyResult.Ok, gate.Verify("n"));
    }

    [Fact]
    public void PrepareKey_AllowedForAdmin_SavesKey()
    {
        var t = Token();
        Call(new Request { Cmd = Cmd.Activate, Token = t });
        Assert.True(Call(new Request { Cmd = Cmd.PrepareKey, Token = t, Drive = "E:" }).Ok);
        Assert.Equal(@"USB\VID_1&PID_2\SER", store.Current.UsbKeyDevice);
        Assert.True(Call(new Request { Cmd = Cmd.Status }).Status.UsbKeyConfigured);
    }

    [Fact]
    public void UsbKeyVerified_DeactivatesClearsPasswordUnlocksAll()
    {
        var t = Token();
        Call(new Request { Cmd = Cmd.Activate, Token = t });
        locks.Lock(1); locks.Lock(5);
        h.OnUsbKeyVerified();
        Assert.False(store.Current.Active); Assert.False(engine.IsActive);
        Assert.False(gate.IsSet);
        Assert.False(locks.Any);
    }

    [Fact]
    public void InsertedKey_IsOffered_NothingChangesUntilUserAccepts()
    {
        var t = Token(); roles.SetRole(Sid(1), Role.Admin); roles.SetRole(Sid(9), Role.Viewer);
        Call(new Request { Cmd = Cmd.Activate, Token = t });
        Assert.False(Call(new Request { Cmd = Cmd.Status }).Status.KeyOffer);
        Assert.Equal(Err.Usb, Call(new Request { Cmd = Cmd.UseKey, Source = "reset" }, 2).Error);

        usb.KeyReady = true; usb.KeyOfferId = 3;
        var st = Call(new Request { Cmd = Cmd.Status }, 2).Status;
        Assert.True(st.KeyOffer); Assert.Equal(3, st.KeyOfferId);
        Assert.True(store.Current.Active); Assert.True(gate.IsSet);

        Assert.True(Call(new Request { Cmd = Cmd.UseKey, Source = "reset" }, 2).Ok); // no password needed: the key itself is the authority
        Assert.False(store.Current.Active); Assert.False(gate.IsSet);
    }

    [Fact]
    public void Settings_SavedAndReturnedInStatus()
    {
        Call(new Request { Cmd = Cmd.Settings, Token = Token(), Settings = new SettingsDto { StartWithWindows = false, Tamper = false } });
        var s = Call(new Request { Cmd = Cmd.Status }).Status.Settings;
        Assert.False(s.StartWithWindows); Assert.False(s.Tamper);
    }

    [Fact]
    public void Uninstall_RequiresPassword_RestoresAndRaisesEvent()
    {
        var t = Token(); bool raised = false; h.UninstallApproved += () => raised = true;
        Call(new Request { Cmd = Cmd.Activate, Token = t });
        Assert.Equal(Err.Wrong, Call(new Request { Cmd = Cmd.Uninstall, Password = "x" }).Error);
        Assert.True(Call(new Request { Cmd = Cmd.Uninstall, Password = "pw" }).Ok);
        Assert.True(raised); Assert.False(engine.IsActive); Assert.False(store.Current.Active);
    }

    [Fact]
    public void Devices_ReturnsClassifiedList()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "A", Name = "Flash", Category = Category.UsbStorage });
        dev.Devices.Add(new DeviceInfo { InstanceId = "K", Name = "Kbd", IsHid = true });
        var r = Call(new Request { Cmd = Cmd.Devices, Token = Token() });
        Assert.Equal(2, r.Devices.Length);
        Assert.Equal("UsbStorage", r.Devices.Single(x => x.Id == "A").Category);
        Assert.True(r.Devices.Single(x => x.Id == "K").IsHid);
    }

    [Fact]
    public void UnknownCommand_Fails() { Assert.Equal(Err.Unknown, Call(new Request { Cmd = "nope" }).Error); }

    [Fact]
    public void Json_RoundTripsRequest()
    {
        var r = Json.Read<Request>(Json.Write(new Request { Cmd = Cmd.Apply, Profile = Dto(new[] { "CdDvd" }, @"USB\A&B") }));
        Assert.Equal(Cmd.Apply, r.Cmd); Assert.Equal(@"USB\A&B", r.Profile.Devices[0]);
    }

    [Fact]
    public void UsbKeyVerified_RaisesUsbUnlocked()
    {
        bool raised = false; h.UsbUnlocked += () => raised = true;
        h.OnUsbKeyVerified();
        Assert.True(raised);
    }

    [Fact]
    public void Setup_SeedsCallerAsAdmin()
    {
        Call(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }, 1);
        Assert.True(roles.IsConfigured);
        Assert.Equal(Role.Admin, roles.GetRole(Sid(1)));
    }

    [Fact]
    public void Viewer_Activate_Forbidden_NoChange()
    {
        var t = Token();                 // session 1 = admin (seeded by Token via gate? no) 
        roles.SetRole(Sid(1), Role.Admin);
        roles.SetRole(Sid(2), Role.Viewer);
        var tv = Call(new Request { Cmd = Cmd.Auth, Password = "pw" }, 2).Token;
        var r = Call(new Request { Cmd = Cmd.Activate, Token = tv }, 2);
        Assert.Equal(Err.Forbidden, r.Error);
        Assert.False(engine.IsActive);
    }

    [Fact]
    public void Viewer_Status_AllowedWithRole()
    {
        gate.Set("pw"); roles.SetRole(Sid(2), Role.Viewer); roles.SetRole(Sid(1), Role.Admin);
        var r = Call(new Request { Cmd = Cmd.Status }, 2);
        Assert.True(r.Ok); Assert.Equal("Viewer", r.Status.Role);
    }

    [Fact]
    public void Viewer_CanReadDevices_ButNotClearLog()
    {
        gate.Set("pw"); roles.SetRole(Sid(1), Role.Admin); roles.SetRole(Sid(2), Role.Viewer);
        var tv = Call(new Request { Cmd = Cmd.Auth, Password = "pw" }, 2).Token;
        Assert.True(Call(new Request { Cmd = Cmd.Devices, Token = tv }, 2).Ok);
        Assert.Equal(Err.Forbidden, Call(new Request { Cmd = Cmd.ClearLog, Token = tv }, 2).Error);
    }

    [Fact]
    public void Blocked_Auth_Forbidden()
    {
        gate.Set("pw"); roles.SetRole(Sid(1), Role.Admin); roles.SetRole(Sid(3), Role.Blocked);
        Assert.Equal(Err.Forbidden, Call(new Request { Cmd = Cmd.Auth, Password = "pw" }, 3).Error);
    }

    [Fact]
    public void Legacy_NoRoles_PasswordHolderIsAdmin()
    {
        gate.Set("pw"); // no roles -> legacy -> admin
        var t = Call(new Request { Cmd = Cmd.Auth, Password = "pw" }, 7).Token;
        Assert.True(Call(new Request { Cmd = Cmd.Activate, Token = t }, 7).Ok);
    }

    [Fact]
    public void CreateUser_CreatesAndAssignsRole_MarksManaged()
    {
        var t = Token(); roles.SetRole(Sid(1), Role.Admin);
        var r = Call(new Request { Cmd = Cmd.CreateUser, Token = t, Name = "tech", NewPassword = "p1", RoleName = "Viewer" });
        Assert.True(r.Ok);
        Assert.Equal(Role.Viewer, roles.GetRole(r.Sid));
        Assert.True(users.IsManaged(r.Sid));
    }

    [Fact]
    public void DeleteUser_Managed_Deletes()
    {
        var t = Token(); roles.SetRole(Sid(1), Role.Admin);
        var sid = Call(new Request { Cmd = Cmd.CreateUser, Token = t, Name = "tech", NewPassword = "p", RoleName = "Blocked" }).Sid;
        Assert.True(Call(new Request { Cmd = Cmd.DeleteUser, Token = t, Sid = sid }).Ok);
        Assert.Empty(users.Users);
    }

    [Fact]
    public void DeleteUser_NotManaged_Refused()
    {
        var t = Token(); roles.SetRole(Sid(1), Role.Admin);
        users.Users.Add(new GoodByeIO.Ipc.UserDto { Name = "owner", Sid = "S-REAL" }); // not managed
        Assert.Equal(Err.Forbidden, Call(new Request { Cmd = Cmd.DeleteUser, Token = t, Sid = "S-REAL" }).Error);
        Assert.Single(users.Users);
    }

    [Fact]
    public void Users_ListsWithRoles()
    {
        var t = Token(); roles.SetRole(Sid(1), Role.Admin);
        users.Users.Add(new GoodByeIO.Ipc.UserDto { Name = "a", Sid = "S-A" });
        roles.SetRole("S-A", Role.Viewer);
        var r = Call(new Request { Cmd = Cmd.Users, Token = t });
        Assert.Contains(r.Users, u => u.Sid == "S-A" && u.Role == "Viewer");
    }
}

// The order that avoids a clash with the watcher (TamperWatcher) when turning off: Active=false first, then Restore.
public class DeactivateOrderingTests
{
    // Wrapper that captures the Active dword when the backup key is first deleted.
    class ProbeRegistry : GoodByeIO.Core.IRegistry
    {
        readonly FakeRegistry _inner;
        public int? ActiveWhenFirstBackupDeleted;
        public ProbeRegistry(FakeRegistry inner) { _inner = inner; }
        public int? GetDword(string p, string n) { return _inner.GetDword(p, n); }
        public void SetDword(string p, string n, int v) { _inner.SetDword(p, n, v); }
        public string GetString(string p, string n) { return _inner.GetString(p, n); }
        public void SetString(string p, string n, string v) { _inner.SetString(p, n, v); }
        public System.Collections.Generic.IReadOnlyList<string> ValueNames(string p) { return _inner.ValueNames(p); }
        public void Delete(string p, string n)
        {
            if (p == GoodByeIO.Core.ShieldEngine.BackupPath && ActiveWhenFirstBackupDeleted == null)
                ActiveWhenFirstBackupDeleted = _inner.GetDword(GoodByeIO.Core.Config.KeyPath, "Active");
            _inner.Delete(p, n);
        }
    }

    [Fact]
    public void Deactivate_SetsActiveFalse_BeforeRemovingBlocks()
    {
        var inner = new FakeRegistry();
        var probe = new ProbeRegistry(inner);
        var log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gbio-t", "o.log"));
        var engine = new ShieldEngine(probe, new FakeServices(), new FakeDevices(), log);
        var gate = new PasswordGate(probe, log, () => System.DateTime.Now);
        var store = new ConfigStore(probe);
        var h = new CommandHandler(engine, gate, store, new FakeDevices(), log, new SessionLocks(), new FakeUsb(), new RoleStore(inner), s => "S-1-5-21-" + s, new FakeUserManager(), new ViolationFeed(() => System.DateTime.Now), new ProfileStore(inner), () => "S-1-5-21-9", () => System.DateTime.Now);
        var token = h.Handle(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }, 1, null).Token;
        h.Handle(new Request { Cmd = Cmd.Activate, Token = token }, 1, null);
        Assert.True(engine.IsActive);

        var r = h.Handle(new Request { Cmd = Cmd.Deactivate, Password = "pw" }, 1, null);

        Assert.True(r.Ok);
        Assert.False(engine.IsActive);
        Assert.Equal(0, probe.ActiveWhenFirstBackupDeleted); // Active must be 0 before the blocks are removed
    }
}

public class UserListTests
{
    [Fact]
    public void Users_CurrentAdminFirst_ThenOtherAdmins_AndSelfIsMarked()
    {
        var reg = new FakeRegistry(); var users = new FakeUserManager();
        var log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gbio-t", "u.log"));
        var roles = new RoleStore(reg); var gate = new PasswordGate(reg, log, () => System.DateTime.Now);
        var h = new CommandHandler(new ShieldEngine(reg, new FakeServices(), new FakeDevices(), log), gate, new ConfigStore(reg), new FakeDevices(), log,
            new SessionLocks(), new FakeUsb(), roles, s => "S-ME", users, new ViolationFeed(() => System.DateTime.Now), new ProfileStore(reg), () => "S-ME", () => System.DateTime.Now);
        users.Users.Add(new UserDto { Name = "aaa", Sid = "S-A" });
        users.Users.Add(new UserDto { Name = "boss2", Sid = "S-B" });
        users.Users.Add(new UserDto { Name = "zed", Sid = "S-ME" });
        var token = h.Handle(new Request { Cmd = Cmd.Setup, NewPassword = "pw" }, 1, null).Token;
        roles.SetRole("S-B", Role.Admin);

        var list = h.Handle(new Request { Cmd = Cmd.Users, Token = token }, 1, null).Users;

        Assert.Equal(new[] { "zed", "boss2", "aaa" }, list.Select(u => u.Name).ToArray());
        Assert.Equal(new[] { true, false, false }, list.Select(u => u.IsCurrent).ToArray());
        Assert.Equal(Err.Forbidden, h.Handle(new Request { Cmd = Cmd.DeleteUser, Token = token, Sid = "S-ME" }, 1, null).Error);
    }
}
