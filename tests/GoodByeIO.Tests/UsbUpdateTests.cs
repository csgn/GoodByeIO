using System;
using System.IO;
using System.IO.Compression;
using GoodByeIO.Service;
using Xunit;

public class UsbUpdateTests
{
    static string Folder(params string[] zips)
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "gbio-usbu-" + Guid.NewGuid().ToString("N"))).FullName;
        foreach (var name in zips)
            using (var z = ZipFile.Open(Path.Combine(dir, name), ZipArchiveMode.Create))
                z.CreateEntryFromFile(typeof(Updater).Assembly.Location, "GoodByeIO.exe");
        return dir;
    }

    [Fact]
    public void NewerZip_IsOffered()
    {
        var u = Updater.FindNewer(Folder("GoodByeIO-9.zip"), "0.0.1");
        Assert.Equal(Updater.CurrentVersion, u.Version); // the version is read from the exe inside, not from the file name
        Assert.EndsWith("GoodByeIO-9.zip", u.Path);
    }

    [Fact]
    public void SameOrOlder_Junk_AndMissingFolder_AreIgnored()
    {
        Assert.Null(Updater.FindNewer(Folder("a.zip"), Updater.CurrentVersion));
        var junk = Folder();
        File.WriteAllText(Path.Combine(junk, "broken.zip"), "not a zip");
        Assert.Null(Updater.FindNewer(junk, "0.0.1"));
        Assert.Null(Updater.FindNewer(@"Z:\nope", "0.0.1"));
    }
}
