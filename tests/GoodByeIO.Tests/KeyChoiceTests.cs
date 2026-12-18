using System;
using System.IO;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using GoodByeIO.Service;
using Xunit;

public class KeyChoiceTests
{
    readonly FakeRegistry reg = new FakeRegistry(); readonly FakeUsb usb = new FakeUsb(); readonly FakeDevices dev = new FakeDevices();
    readonly ShieldEngine engine; readonly PasswordGate gate; readonly ConfigStore store; readonly CommandHandler h;
    int signals;

    public KeyChoiceTests()
    {
        var log = new Logger(Path.Combine(Path.GetTempPath(), "gbio-t", "k.log"));
        engine = new ShieldEngine(reg, new FakeServices(), dev, log);
        gate = new PasswordGate(reg, log, () => DateTime.Now);
        store = new ConfigStore(reg);
        var roles = new RoleStore(reg);
        h = new CommandHandler(engine, gate, store, dev, log, new SessionLocks(), usb, roles, s => "S-" + s, new FakeUserManager(),
            new ViolationFeed(() => DateTime.Now), new ProfileStore(reg), () => "S-9", () => DateTime.Now);
        h.RestrictionsChanged += () => signals++;
        gate.Set("pw"); roles.SetRole("S-1", Role.Admin); roles.SetRole("S-9", Role.Viewer);
        var token = Call(new Request { Cmd = Cmd.Auth, Password = "pw" }, 1).Token;
        Call(new Request { Cmd = Cmd.Activate, Token = token }, 1);
        usb.KeyReady = true;
    }

    Response Call(Request r, int session = 9) { return h.Handle(r, session, null); }
    Response Use(string choice) { return Call(new Request { Cmd = Cmd.UseKey, Source = choice }); }
    StatusDto Status() { return Call(new Request { Cmd = Cmd.Status }).Status; }

    [Fact]
    public void Pause_LiftsEverything_KeepsPassword_AndResumesWhenRemoved()
    {
        Assert.True(Use("pause").Ok);
        Assert.False(store.Current.Active); Assert.False(engine.IsActive);
        Assert.True(Status().Paused); Assert.True(gate.IsSet);
        var before = Status().ResumeId; signals = 0;

        h.OnUsbKeyRemoved();

        Assert.True(store.Current.Active); Assert.True(engine.IsActive);
        Assert.False(Status().Paused); Assert.Equal(before + 1, Status().ResumeId); Assert.Equal(1, signals);
    }

    [Fact]
    public void Stop_StaysOffAfterRemoval_AndKeepsPassword()
    {
        Assert.True(Use("stop").Ok);
        h.OnUsbKeyRemoved();
        Assert.False(store.Current.Active); Assert.False(Status().Paused); Assert.True(gate.IsSet);
    }

    [Fact]
    public void Reset_ClearsPassword_OnlyWhenAskedFor()
    {
        Assert.True(Use("reset").Ok);
        Assert.False(store.Current.Active); Assert.False(gate.IsSet);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nonsense")]
    public void UnknownChoice_ChangesNothing(string choice)
    {
        Assert.False(Use(choice).Ok);
        Assert.True(store.Current.Active); Assert.True(gate.IsSet);
    }

    [Fact]
    public void ManualToggle_CancelsThePause()
    {
        Use("pause");
        Call(new Request { Cmd = Cmd.Deactivate, Password = "pw" }, 1);
        h.OnUsbKeyRemoved();
        Assert.False(store.Current.Active);
    }

    [Theory]
    // kisitli kullanici: koruma acikken ya da anahtarla duraklatilmisken bellek kapali
    [InlineData(true, true, false, false, true)]
    [InlineData(true, false, true, false, true)]
    [InlineData(true, false, false, false, false)] // koruma kapali: serbest
    [InlineData(false, true, false, false, false)] // yonetici okuyabilir
    [InlineData(true, false, false, true, true)]   // giris ekraninda
    public void KeyDrive_IsClosedToRestrictedUsers(bool restricted, bool active, bool paused, bool locked, bool closed)
    {
        Assert.Equal(closed, KeyPolicy.ShouldClose(restricted, active, paused, locked));
    }
}
