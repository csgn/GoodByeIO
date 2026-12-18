using System;
using System.Diagnostics;
using System.IO;
using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

// Gercek surecler uzerinde calisir; yalnizca testin kendi baslattigi surecleri tarar.
public class GuardIntegrationTests
{
    static Process Start(string exe, string args)
    {
        return Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true });
    }

    static RestrictionEnforcer Enforcer(FakeRegistry reg, Role role, Process target)
    {
        var log = new Logger(Path.Combine(Path.GetTempPath(), "gbio-t", "g.log"));
        var roles = new RoleStore(reg); roles.SetRole("S-U", role);
        var store = new ConfigStore(reg); store.Mutate(c => c.Active = true);
        var e = new RestrictionEnforcer(store, new ProfileStore(reg), roles, new FakeUserManager(), reg, new AppCatalogScanner(log), log, null, "self.exe");
        e.SessionSid = s => "S-U";
        e.Processes = () => new[] { Process.GetProcessById(target.Id) };
        return e;
    }

    [Theory]
    [InlineData("cmd.exe")]
    [InlineData("taskmgr.exe")] // gercek Gorev Yoneticisi yukseltme ister; ayni adli zararsiz bir kopya kullanilir
    public void RestrictedUser_ShellToolIsKilled(string name)
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbio-guard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var exe = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        if (name != "cmd.exe") { File.Copy(exe, Path.Combine(dir, name)); exe = Path.Combine(dir, name); }
        using (var p = Start(exe, "/k"))
        {
            try
            {
                Enforcer(new FakeRegistry(), Role.Viewer, p).GuardProcesses();
                Assert.True(p.WaitForExit(5000), name + " was not closed");
            }
            finally { if (!p.HasExited) p.Kill(); }
        }
    }

    [Fact]
    public void Admin_IsLeftAlone()
    {
        using (var p = Start(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/k"))
        {
            try
            {
                Enforcer(new FakeRegistry(), Role.Admin, p).GuardProcesses();
                Assert.False(p.WaitForExit(1000));
            }
            finally { if (!p.HasExited) p.Kill(); }
        }
    }
}
