using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.UI;
using Xunit;

public class DraftTogglesTests
{
    const Category Usb = Category.UsbStorage;

    [Fact]
    public void OneDevice_CanBeOpenedInsideAClosedGroup_AndGroupSwitchResetsIt()
    {
        var d = new ProfileDraft();
        d.SetGroup(Usb, false, new[] { "A", "B" });
        d.SetDevice(Usb, "A", true);
        Assert.True(d.DeviceUsable(Usb, "A")); Assert.False(d.DeviceUsable(Usb, "B")); Assert.True(d.Mixed(Usb, new[] { "A", "B" }));
        d.SetGroup(Usb, false, new[] { "A", "B" });
        Assert.False(d.DeviceUsable(Usb, "A")); Assert.False(d.Mixed(Usb, new[] { "A", "B" }));
    }

    [Fact]
    public void OneDevice_CanBeClosedInsideAnOpenGroup()
    {
        var d = new ProfileDraft();
        d.SetDevice(Usb, "A", false);
        Assert.False(d.DeviceUsable(Usb, "A")); Assert.True(d.Mixed(Usb, new[] { "A", "B" }));
        d.SetGroup(Usb, true, new[] { "A", "B" });
        Assert.True(d.DeviceUsable(Usb, "A"));
    }

    [Fact]
    public void Tools_AreSwitchedOneByOne()
    {
        var d = new ProfileDraft { AllowShell = true };
        d.SetTool(SystemTools.Cmd, false);
        Assert.False(d.AllowShell); Assert.False(d.ToolUsable(SystemTools.Cmd)); Assert.True(d.ToolUsable(SystemTools.TaskManager));
        d.SetTool(SystemTools.Cmd, true);
        Assert.True(d.AllowShell); Assert.Empty(d.AllowedTools);
    }

    [Fact]
    public void ClosingOneFolder_WhenAllAreOpen_KeepsTheOthers_AndTheLastOneCannotBeClosed()
    {
        var known = new[] { "d", "doc", "dl" };
        var d = new ProfileDraft();
        d.SetFolder("doc", false, known);
        Assert.Equal(new[] { "d", "dl" }, d.Folders.OrderBy(x => x).ToArray());
        d.SetFolder("dl", false, known);
        d.SetFolder("d", false, known); // an empty list would open everything
        Assert.Equal(new[] { "d" }, d.Folders.ToArray());
    }

    [Fact]
    public void SwitchingAFolderOffAndOnAgain_IsNotAChange()
    {
        var known = new[] { "d", "doc", "dl" };
        var saved = new ProfileDraft(); var d = new ProfileDraft();
        d.SetFolder("d", false, known);
        d.SetFolder("d", true, known);
        Assert.Equal(0, d.Changes(saved));
        d.SetFolder("d", false, known); d.SetFolder("doc", false, known);
        d.SetFolder("doc", true, known); d.SetFolder("d", true, known);
        Assert.Equal(0, d.Changes(saved));
    }

    [Fact]
    public void Preset_ReplacesTheDraft_ButStrictKeepsChosenPrograms()
    {
        var d = new ProfileDraft();
        d.Apps.Add("a.exe"); d.Drives.Add("D");
        d.Use(PresetKind.Strict);
        Assert.Equal(PresetKind.Strict, d.Preset); Assert.Single(d.Apps); Assert.Empty(d.Drives);
        d.Use(PresetKind.Open);
        Assert.Equal(PresetKind.Open, d.Preset); Assert.Empty(d.Apps);
    }
}
