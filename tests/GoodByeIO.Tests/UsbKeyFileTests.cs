using GoodByeIO.Service;
using Xunit;

public class UsbKeyFileTests
{
    [Fact]
    public void BuildThenVerify_Ok()
    {
        string hash; var content = UsbKeyFile.Build(out hash);
        Assert.True(UsbKeyFile.Verify(content, hash));
        Assert.StartsWith("GOODBYEIO-KEY v1", content);
    }

    [Fact]
    public void Verify_TamperedOrGarbage_False()
    {
        string hash; var content = UsbKeyFile.Build(out hash);
        var lines = content.Split(new[] { "\r\n" }, System.StringSplitOptions.RemoveEmptyEntries);
        var flipped = lines[1].Substring(0, 1) == "Q" ? "R" + lines[1].Substring(1) : "Q" + lines[1].Substring(1);
        Assert.False(UsbKeyFile.Verify(lines[0] + "\r\n" + flipped + "\r\n", hash));
        Assert.False(UsbKeyFile.Verify("", hash));
        Assert.False(UsbKeyFile.Verify(null, hash));
        Assert.False(UsbKeyFile.Verify(content, null));
    }

    [Fact]
    public void TwoKeys_AreDifferent()
    {
        string h1, h2; UsbKeyFile.Build(out h1); UsbKeyFile.Build(out h2);
        Assert.NotEqual(h1, h2);
    }
}
