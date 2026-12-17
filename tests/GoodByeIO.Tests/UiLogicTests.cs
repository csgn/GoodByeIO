using System.Drawing;
using System.Linq;
using GoodByeIO.UI;
using Xunit;

public class StringsTests
{
    [Fact]
    public void EnglishAndTurkish_HaveSameKeys()
    {
        var en = Strings.Keys("en").OrderBy(x => x).ToArray();
        var tr = Strings.Keys("tr").OrderBy(x => x).ToArray();
        Assert.Equal(en, tr);
        Assert.True(en.Length > 50);
    }

    [Theory]
    [InlineData("auto", "tr-TR", "tr")]
    [InlineData("auto", "en-US", "en")]
    [InlineData("auto", "de-DE", "en")]
    [InlineData("tr", "en-US", "tr")]
    [InlineData("en", "tr-TR", "en")]
    [InlineData(null, "tr-TR", "tr")]
    [InlineData("xx", "fr-FR", "en")]
    public void Resolve_PicksLanguage(string setting, string culture, string expected)
    {
        Assert.Equal(expected, Strings.Resolve(setting, culture));
    }

    [Fact]
    public void T_UnknownKey_ReturnsKey()
    {
        Strings.Use("en");
        Assert.Equal("no.such.key", Strings.T("no.such.key"));
    }

    [Fact]
    public void T_UsesSelectedLanguage()
    {
        Strings.Use("tr"); var tr = Strings.T("app.exit");
        Strings.Use("en"); var en = Strings.T("app.exit");
        Assert.NotEqual(tr, en);
    }
}

public class PlacementTests
{
    static readonly Rectangle Screen = new Rectangle(0, 0, 1920, 1080);
    static readonly Size Win = new Size(400, 600);

    [Fact]
    public void Bottom_AboveTaskbarAtRight()
    {
        var p = Placement.Compute(Screen, new Rectangle(0, 1032, 1920, 48), TaskbarEdge.Bottom, Win, 12);
        Assert.Equal(new Point(1920 - 400 - 12, 1032 - 600 - 12), p);
    }

    [Fact]
    public void Top_BelowTaskbarAtRight()
    {
        var p = Placement.Compute(Screen, new Rectangle(0, 0, 1920, 48), TaskbarEdge.Top, Win, 12);
        Assert.Equal(new Point(1920 - 400 - 12, 48 + 12), p);
    }

    [Fact]
    public void Left_RightOfVerticalTaskbarAtBottom()
    {
        var p = Placement.Compute(Screen, new Rectangle(0, 0, 62, 1080), TaskbarEdge.Left, Win, 12);
        Assert.Equal(new Point(62 + 12, 1080 - 600 - 12), p);
    }

    [Fact]
    public void Right_LeftOfVerticalTaskbarAtBottom()
    {
        var p = Placement.Compute(Screen, new Rectangle(1858, 0, 62, 1080), TaskbarEdge.Right, Win, 12);
        Assert.Equal(new Point(1858 - 400 - 12, 1080 - 600 - 12), p);
    }

    [Fact]
    public void Unknown_FallsBackToBottomRightOfWorkArea()
    {
        var p = Placement.Compute(Screen, Rectangle.Empty, TaskbarEdge.Unknown, Win, 12);
        Assert.Equal(new Point(1920 - 400 - 12, 1080 - 600 - 12), p);
    }

    [Fact]
    public void SecondaryMonitor_UsesItsOrigin()
    {
        var scr = new Rectangle(1920, 0, 1280, 1024);
        var p = Placement.Compute(scr, new Rectangle(1920, 976, 1280, 48), TaskbarEdge.Bottom, Win, 12);
        Assert.Equal(new Point(1920 + 1280 - 400 - 12, 976 - 600 - 12), p);
    }

    [Fact]
    public void WindowTallerThanScreen_ClampedInside()
    {
        var p = Placement.Compute(new Rectangle(0, 0, 800, 500), new Rectangle(0, 452, 800, 48), TaskbarEdge.Bottom, Win, 12);
        Assert.True(p.Y >= 0);
    }
}
