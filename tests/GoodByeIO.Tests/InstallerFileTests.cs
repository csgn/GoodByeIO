using System;
using System.IO;
using GoodByeIO.Service;
using Xunit;

public class InstallerFileTests
{
    [Fact]
    public void ReplacingAFileThatIsStillInUse_Succeeds()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "gbio-" + Guid.NewGuid().ToString("N"))).FullName;
        var src = Path.Combine(dir, "new.exe");
        var dst = Path.Combine(dir, "GoodByeIO.exe");
        File.WriteAllText(src, "new"); File.WriteAllText(dst, "old");
        // Like a running exe: it may be renamed, but its name stays taken while it is only deleted.
        using (new FileStream(dst, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            Installer.ReplaceFile(src, dst);
        Assert.Equal("new", File.ReadAllText(dst));
        Directory.Delete(dir, true);
    }
}
