using System;
using System.Threading;
using GoodByeIO.Core;
using Xunit;

public class TrayInstanceTests
{
    // Each "process" is on its own thread: mutex ownership belongs to the thread.
    class Proc
    {
        readonly ManualResetEvent _exit = new ManualResetEvent(false);
        public readonly ManualResetEvent Decided = new ManualResetEvent(false);
        public bool Runs;
        readonly Thread _t;

        public Proc(string name, string version, bool installed = false, Action stopStale = null)
        {
            _t = new Thread(() =>
            {
                using (var i = TrayInstance.Acquire(name, version, installed, stopStale ?? (() => { })))
                {
                    Runs = i != null;
                    Decided.Set();
                    if (Runs) _exit.WaitOne(10000);
                }
            }) { IsBackground = true };
            _t.Start();
            Assert.True(Decided.WaitOne(8000)); // no copy ever stays waiting
        }

        public void Exit() { _exit.Set(); _t.Join(5000); }
    }

    static string Name() { return "gbio-test-" + Guid.NewGuid().ToString("N"); }

    [Fact]
    public void SecondCopyOfSameVersion_ExitsAtOnce_AndStopsNothing()
    {
        var name = Name();
        var first = new Proc(name, "2", true);
        int stops = 0;
        var second = new Proc(name, "2", true, () => stops++);
        Assert.True(first.Runs); Assert.False(second.Runs); Assert.Equal(0, stops);
        first.Exit();
    }

    [Fact]
    public void InstalledNewVersion_ReplacesTheOldOne()
    {
        var name = Name();
        var old = new Proc(name, "1", true);
        var fresh = new Proc(name, "2", true, () => old.Exit());
        Assert.True(fresh.Runs);
        fresh.Exit();
    }

    [Fact]
    public void CopyRunFromElsewhere_NeverReplaces()
    {
        var name = Name();
        var old = new Proc(name, "1", true);
        int stops = 0;
        var other = new Proc(name, "2", false, () => stops++);
        Assert.False(other.Runs); Assert.Equal(0, stops);
        old.Exit();
    }

    [Fact]
    public void AfterExit_TheNextCopyRuns()
    {
        var name = Name();
        new Proc(name, "2", true).Exit();
        var next = new Proc(name, "2", true);
        Assert.True(next.Runs);
        next.Exit();
    }

    [Theory]
    [InlineData(@"C:\Program Files\GoodByeIO\GoodByeIO.exe", true)]
    [InlineData(@"C:\Program Files\GoodByeIO\GoodByeIO.exe.old", true)] // old copy renamed during an update
    [InlineData(@"C:\Users\a\Downloads\GoodByeIO.exe", false)]
    [InlineData(null, false)]
    public void OnlyCopiesFromTheInstallFolderCount(string path, bool expected)
    {
        Assert.Equal(expected, TrayInstance.IsInstalledCopy(path, @"C:\Program Files\GoodByeIO"));
    }
}
