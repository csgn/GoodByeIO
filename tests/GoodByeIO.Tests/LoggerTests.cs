using System;
using System.IO;
using GoodByeIO.Core;
using Xunit;

public class LoggerTests
{
    static string Tmp() { return Path.Combine(Path.GetTempPath(), "shield-" + Guid.NewGuid().ToString("N"), "t.log"); }

    [Fact]
    public void Info_AddsEntryAndRaisesEvent()
    {
        var log = new Logger(Tmp());
        LogEntry got = null;
        log.Entry += e => got = e;
        log.Info("merhaba");
        Assert.Equal("merhaba", got.Message);
        Assert.Equal("INFO", got.Level);
        Assert.Single(log.Entries);
    }

    [Fact]
    public void Info_WritesLineToFile()
    {
        var p = Tmp();
        var log = new Logger(p);
        log.Warn("x1");
        Assert.Contains("x1", File.ReadAllText(p));
    }

    [Fact]
    public void UnwritableFile_DoesNotThrow_KeepsMemoryEntries()
    {
        var log = new Logger("Z:\\missing\\missing\\a:b?.log");
        log.Error("boom");
        Assert.Contains(log.Entries, e => e.Message == "boom");
    }

    [Fact]
    public void Clear_EmptiesEntriesButNotFile()
    {
        var p = Tmp();
        var log = new Logger(p);
        log.Info("a");
        log.Clear();
        Assert.Empty(log.Entries);
        Assert.Contains("a", File.ReadAllText(p));
    }
}
