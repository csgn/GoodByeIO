using System.IO;
using System.IO.Compression;
using GoodByeIO.Service;
using Xunit;

public class UpdaterTests
{
    static string MakeZip(bool withExe)
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-upd-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var zip = Path.Combine(dir, "pkg.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            if (withExe) { var e = z.CreateEntry("GoodByeIO.exe"); using (var w = new StreamWriter(e.Open())) w.Write("MZ fake"); }
            var r = z.CreateEntry("README.txt"); using (var w = new StreamWriter(r.Open())) w.Write("x");
        }
        return zip;
    }

    [Fact]
    public void ValidateZip_WithExeAtRoot_Ok()
    {
        string v; Assert.True(Updater.ValidateZip(MakeZip(true), out v));
    }

    [Fact]
    public void ValidateZip_Missing_Fails()
    {
        string v;
        Assert.False(Updater.ValidateZip(MakeZip(false), out v));
        Assert.False(Updater.ValidateZip(@"C:\nope\no.zip", out v));
        Assert.False(Updater.ValidateZip(null, out v));
    }
}
