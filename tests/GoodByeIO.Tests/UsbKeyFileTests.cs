using System;
using System.IO;
using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

public class UsbKeyFileTests
{
    const string Stick = @"USB\VID_1&PID_2\SER";

    [Fact]
    public void BuildThenVerify_Ok_AndSecretIsNotInPlainText()
    {
        string hash; var content = UsbKeyFile.Build(out hash, Stick);
        Assert.True(UsbKeyFile.Verify(content, hash, Stick.ToLowerInvariant()));
        Assert.StartsWith("GOODBYEIO-KEY v2", content);
        // v1'de ikinci satir 32 baytlik gizli degerin kendisiydi.
        Assert.NotEqual(32, Convert.FromBase64String(content.Split('\n')[1].Trim()).Length);
    }

    [Fact]
    public void Key_CopiedToAnotherStick_DoesNotOpen()
    {
        string hash; var content = UsbKeyFile.Build(out hash, Stick);
        Assert.False(UsbKeyFile.Verify(content, hash, @"USB\VID_1&PID_2\OTHER"));
    }

    [Fact]
    public void Verify_TamperedOrGarbage_False()
    {
        string hash; var content = UsbKeyFile.Build(out hash, Stick);
        var lines = content.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        var flipped = lines[1].Substring(0, 30) + (lines[1][30] == 'Q' ? "R" : "Q") + lines[1].Substring(31);
        Assert.False(UsbKeyFile.Verify(lines[0] + "\r\n" + flipped + "\r\n", hash, Stick));
        Assert.False(UsbKeyFile.Verify("", hash, Stick));
        Assert.False(UsbKeyFile.Verify(null, hash, Stick));
        Assert.False(UsbKeyFile.Verify(content, null, Stick));
    }

    [Fact]
    public void OldPlainKey_StillOpens()
    {
        var secret = Convert.ToBase64String(new byte[32]);
        string hash;
        using (var sha = System.Security.Cryptography.SHA256.Create()) hash = Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.ASCII.GetBytes(secret)));
        Assert.True(UsbKeyFile.Verify("GOODBYEIO-KEY v1\r\n" + secret + "\r\n", hash, Stick));
    }

    [Fact]
    public void TwoKeys_AreDifferent()
    {
        string h1, h2; UsbKeyFile.Build(out h1, Stick); UsbKeyFile.Build(out h2, Stick);
        Assert.NotEqual(h1, h2);
    }
}

public class UsbKeyLocationTests
{
    [Fact]
    public void Key_LivesInHiddenStyleFolder_OldRootKeyStillRead()
    {
        var paths = UsbKeyFile.Paths("E:\\");
        Assert.Equal("E:\\.goodbyeio\\GoodByeIO.key", paths[0]);
        Assert.Equal("E:\\GoodByeIO.key", paths[1]);
    }
}

public class SealedTests
{
    [Fact]
    public void SealThenOpen_RoundTrips_AndHidesContent()
    {
        var sealedText = Sealed.Seal("{\"Hash\":\"secret-hash\"}", "pw");
        Assert.DoesNotContain("secret-hash", sealedText);
        Assert.Equal("{\"Hash\":\"secret-hash\"}", Sealed.Open(sealedText, "pw"));
    }

    [Fact]
    public void Open_WrongPasswordTamperedOrPlain_ReturnsNull()
    {
        var s = Sealed.Seal("data", "pw");
        Assert.Null(Sealed.Open(s, "other"));
        int i = s.Length - 10;
        Assert.Null(Sealed.Open(s.Substring(0, i) + (s[i] == 'A' ? "B" : "A") + s.Substring(i + 1), "pw"));
        Assert.Null(Sealed.Open("{}", "pw"));
        Assert.Null(Sealed.Open(s, null));
    }

    [Fact]
    public void SameInput_GivesDifferentOutput() { Assert.NotEqual(Sealed.Seal("x", "pw"), Sealed.Seal("x", "pw")); }
}
