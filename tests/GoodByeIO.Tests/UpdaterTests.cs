using System.IO;
using System.IO.Compression;
using GoodByeIO.Service;
using Xunit;

public class UpdaterTests
{
    static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-upd-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static string MakeZip(string exeSource)
    {
        var zip = Path.Combine(TempDir(), "pkg.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            if (exeSource != null) z.CreateEntryFromFile(exeSource, "GoodByeIO.exe");
            var r = z.CreateEntry("README.txt"); using (var w = new StreamWriter(r.Open())) w.Write("x");
        }
        return zip;
    }

    [Fact]
    public void ValidateZip_RealExe_ReturnsVersion()
    {
        string v;
        Assert.True(Updater.ValidateZip(MakeZip(typeof(Updater).Assembly.Location), out v));
        Assert.Equal(Updater.CurrentVersion, v);
    }

    [Fact]
    public void ValidateZip_MissingOrForeignExe_Fails()
    {
        var fake = Path.Combine(TempDir(), "fake.exe");
        File.WriteAllText(fake, "MZ fake");
        string v;
        Assert.False(Updater.ValidateZip(MakeZip(null), out v));
        Assert.False(Updater.ValidateZip(MakeZip(fake), out v));
        Assert.False(Updater.ValidateZip(@"C:\nope\no.zip", out v));
        Assert.False(Updater.ValidateZip(null, out v));
    }

    [Fact]
    public void Swap_WorksWhileOldExeIsInUse_AndRollbackRestores()
    {
        var src = TempDir(); var dst = TempDir();
        var installed = Path.Combine(dst, "GoodByeIO.exe");
        File.WriteAllText(installed, "old");
        File.WriteAllText(Path.Combine(src, "GoodByeIO.exe"), "new");
        using (new FileStream(installed, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            Updater.Swap(src, dst);
        Assert.Equal("new", File.ReadAllText(installed));
        Updater.Rollback(dst);
        Assert.Equal("old", File.ReadAllText(installed));
    }

    [Theory]
    [InlineData("4.1.0", "4.0.0", 1)]
    [InlineData("4.0.0", "4.0.0", 0)]
    [InlineData("3.9.0", "4.0.0", -1)]
    public void Compare_Versions(string a, string b, int sign)
    {
        Assert.Equal(sign, System.Math.Sign(Updater.Compare(a, b)));
    }
}
