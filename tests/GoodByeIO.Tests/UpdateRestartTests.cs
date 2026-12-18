using System.IO;
using GoodByeIO.Service;
using GoodByeIO.UI;
using Xunit;

public class UpdateRestartTests
{
    [Fact]
    public void Watch_Done_WhenNewVersionAnswers()
    {
        var w = new UpdateWatch("4.4.0", "4.3.1");
        Assert.Equal(UpdateProgress.Running, w.Observe(true, "4.3.1"));
        Assert.Equal(UpdateProgress.Running, w.Observe(false, null));
        Assert.Equal(UpdateProgress.Done, w.Observe(true, "4.4.0"));
    }

    [Fact]
    public void Watch_Failed_WhenOldVersionComesBack()
    {
        var w = new UpdateWatch("4.4.0", "4.3.1");
        w.Observe(false, null);
        Assert.Equal(UpdateProgress.Running, w.Observe(true, "4.3.1"));
        Assert.Equal(UpdateProgress.Running, w.Observe(true, "4.3.1"));
        Assert.Equal(UpdateProgress.Failed, w.Observe(true, "4.3.1"));
    }

    [Fact]
    public void Watch_Reinstall_NeedsARestartFirst_AndTimesOut()
    {
        var w = new UpdateWatch("4.3.1", "4.3.1");
        Assert.Equal(UpdateProgress.Running, w.Observe(true, "4.3.1"));
        w.Observe(false, null);
        Assert.Equal(UpdateProgress.Done, w.Observe(true, "4.3.1"));

        var stuck = new UpdateWatch("4.4.0", "4.3.1", maxPolls: 2);
        stuck.Observe(false, null);
        Assert.Equal(UpdateProgress.Failed, stuck.Observe(false, null));
    }

    [Fact]
    public void Swap_Works_WhenPreviousOldFileIsStillRunning()
    {
        var src = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "gbio-s-" + System.Guid.NewGuid().ToString("N"))).FullName;
        var dst = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "gbio-d-" + System.Guid.NewGuid().ToString("N"))).FullName;
        var exe = Path.Combine(dst, "GoodByeIO.exe");
        File.WriteAllText(exe, "v2");
        File.WriteAllText(exe + ".old", "v1");
        File.WriteAllText(Path.Combine(src, "GoodByeIO.exe"), "v3");
        // A running exe cannot be deleted but can be renamed (FileShare.Delete does not mimic this; block deletion).
        File.SetAttributes(exe + ".old", FileAttributes.ReadOnly);
        Updater.Swap(src, dst);
        Assert.Equal("v3", File.ReadAllText(exe));
        Assert.Equal("v2", File.ReadAllText(exe + ".old"));
    }
}
