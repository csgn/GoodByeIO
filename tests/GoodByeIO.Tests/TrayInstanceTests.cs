using System;
using System.Threading;
using GoodByeIO.Core;
using Xunit;

public class TrayInstanceTests
{
    // Her "surec" kendi is parcaciginda: mutex sahipligi is parcacigina baglidir.
    class Proc
    {
        readonly ManualResetEvent _exit = new ManualResetEvent(false);
        public readonly ManualResetEvent Decided = new ManualResetEvent(false);
        public bool Runs;
        readonly Thread _t;

        public Proc(string name, bool background)
        {
            _t = new Thread(() =>
            {
                using (var i = TrayInstance.Acquire(name, background))
                {
                    Runs = i != null;
                    Decided.Set();
                    if (Runs) _exit.WaitOne(10000);
                }
            }) { IsBackground = true };
            _t.Start();
        }

        public void Exit() { _exit.Set(); _t.Join(5000); }
    }

    static string Name() { return "gbio-test-" + Guid.NewGuid().ToString("N"); }

    [Fact]
    public void ServiceStartedTray_WaitsForTheOldOne_ThenTakesOver()
    {
        var name = Name();
        var old = new Proc(name, false);
        Assert.True(old.Decided.WaitOne(3000)); Assert.True(old.Runs);
        var fresh = new Proc(name, true);
        Assert.False(fresh.Decided.WaitOne(500)); // cikmiyor, bekliyor

        old.Exit();

        Assert.True(fresh.Decided.WaitOne(3000));
        Assert.True(fresh.Runs);
        fresh.Exit();
    }

    [Fact]
    public void OnlyOneStandby_AndUserLaunchNeverWaits()
    {
        var name = Name();
        var running = new Proc(name, false);
        running.Decided.WaitOne(3000);
        var standby = new Proc(name, true);
        Thread.Sleep(300);
        var second = new Proc(name, true);
        var user = new Proc(name, false);
        Assert.True(second.Decided.WaitOne(3000)); Assert.False(second.Runs);
        Assert.True(user.Decided.WaitOne(3000)); Assert.False(user.Runs);
        running.Exit();
        Assert.True(standby.Decided.WaitOne(3000));
        standby.Exit();
    }
}
