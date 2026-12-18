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

    [Theory]
    [InlineData("pause")]
    [InlineData("stop")]
    public void LiftingProtection_ReconnectsTheDrive_SoItShowsUp(string choice)
    {
        Use(choice);
        Assert.Equal(1, usb.Reconnects);
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("stop")]
    [InlineData("ignore")]
    public void AnyChoice_AnswersTheQuestionOnce_ForEveryScreen(string choice)
    {
        usb.KeyOfferId = 7;
        Assert.True(Status().KeyOffer);
        Assert.True(Use(choice).Ok);
        Assert.False(Status().KeyOffer); Assert.Equal(7, Status().KeyAnsweredId);
        Assert.False(Use("reset").Ok);   // an answered question cannot be used a second time

        usb.KeyOfferId = 8;              // new insertion: asked again
        Assert.True(Status().KeyOffer);
    }

    [Fact]
    public void Ignore_ChangesNothing()
    {
        Assert.True(Use("ignore").Ok);
        Assert.True(store.Current.Active); Assert.True(engine.IsActive); Assert.False(Status().Paused); Assert.True(gate.IsSet);
    }

    [Fact]
    public void ProtectionComingBack_AsksSessionsToShowTheKioskAgain()
    {
        // true: restricted accounts see the kiosk again. false: only accounts that cannot sign in are locked.
        var seen = new System.Collections.Generic.List<bool>(); h.ProtectionResumed += restricted => seen.Add(restricted);
        Use("pause");
        h.OnUsbKeyRemoved();
        Assert.Equal(new[] { false }, seen); // USB removed: restricted stays on the desktop

        var token = Call(new Request { Cmd = Cmd.Auth, Password = "pw" }, 1).Token;
        Call(new Request { Cmd = Cmd.Deactivate, Password = "pw" }, 1);
        Call(new Request { Cmd = Cmd.Activate, Token = token }, 1);
        Assert.Equal(new[] { false, true }, seen); // turned on by hand: notice as before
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
    // restricted user: drive closed while protection is on or paused by the key
    [InlineData(true, true, false, false, true)]
    [InlineData(true, false, true, false, true)]
    [InlineData(true, false, false, false, false)] // protection off: free
    [InlineData(false, true, false, false, false)] // an administrator can read it
    [InlineData(true, false, false, true, true)]   // on the sign-in screen
    public void KeyDrive_IsClosedToRestrictedUsers(bool restricted, bool active, bool paused, bool locked, bool closed)
    {
        Assert.Equal(closed, KeyPolicy.ShouldClose(restricted, active, paused, locked));
    }
}
