using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Core;
using Xunit;

public class FolderShortcutTests
{
    const string Desk = @"C:\Users\a\Desktop";
    static readonly string[] Folders = { Desk, @"C:\Users\a\Documents", @"C:\Data\", @"D:\Photos", @"C:\" };

    [Fact]
    public void Wanted_OnlyFoldersOnTheClosedSystemDrive_NotDesktopOrWholeDrive()
    {
        var w = FolderShortcuts.Wanted(Folders, true, "Viewer", 'C', Desk);
        Assert.Equal(new[] { @"C:\Data", @"C:\Users\a\Documents" }, w.ToArray());
    }

    [Theory]
    [InlineData(false, "Viewer")] // off or paused
    [InlineData(true, "Admin")]
    public void Wanted_NothingWhenNotRestricted(bool active, string role)
    {
        Assert.Empty(FolderShortcuts.Wanted(Folders, active, role, 'C', Desk));
    }

    [Fact]
    public void Letters_AreReused_AndNewOnesAvoidTakenLetters()
    {
        var ours = new Dictionary<char, string> { { 'X', @"C:\Data" } };
        var map = FolderShortcuts.Assign(new[] { @"C:\Data", @"C:\Users\a\Documents" }, ours, new[] { 'C', 'D', 'Z' });
        Assert.Equal('X', map[@"C:\Data"]);
        Assert.Equal('Y', map[@"C:\Users\a\Documents"]);
    }

    [Fact]
    public void Names_AreFolderNames_AndNeverCollide()
    {
        var n = FolderShortcuts.Names(new[] { @"C:\a\Work", @"C:\b\Work" });
        Assert.Equal("Work", n[@"C:\a\Work"]);
        Assert.Equal("Work (2)", n[@"C:\b\Work"]);
    }
}
