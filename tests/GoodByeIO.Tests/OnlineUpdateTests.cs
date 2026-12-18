using System.IO;
using System.Net;
using GoodByeIO.Service;
using Xunit;

public class OnlineUpdateTests
{
    const string Base = "https://github.com/csgn/GoodByeIO/releases/download/";

    static string Release(string v, bool draft = false, string url = null, string digest = "sha256:ab")
    {
        return "{\"tag_name\":\"v" + v + "\",\"draft\":" + (draft ? "true" : "false") + ",\"prerelease\":true,\"assets\":[{\"name\":\"GoodByeIO-" + v + ".zip\",\"size\":10,"
            + "\"browser_download_url\":\"" + (url ?? Base + "v" + v + "/GoodByeIO-" + v + ".zip") + "\"" + (digest == null ? "" : ",\"digest\":\"" + digest + "\"") + "}]}";
    }

    [Fact]
    public void Newest_PicksHighestVersion_IncludingPrereleases()
    {
        var r = OnlineUpdate.Newest("[" + Release("4.2.0") + "," + Release("4.10.0") + "," + Release("4.3.0") + "]");
        Assert.Equal("4.10.0", r.Version);
        Assert.Equal("ab", r.Sha256);
    }

    [Fact]
    public void Newest_IgnoresDrafts_ForeignUrls_AndUnsignedAssets()
    {
        var json = "[" + Release("9.0.0", draft: true) + "," + Release("8.0.0", url: "https://evil.example/x.zip") + "," + Release("7.0.0", digest: null) + "," + Release("4.0.0") + "]";
        Assert.Equal("4.0.0", OnlineUpdate.Newest(json).Version);
        Assert.Null(OnlineUpdate.Newest("[]"));
    }

    [Fact]
    public void Check_ReportsOffline_UpToDate_Available_AndFailure()
    {
        Assert.Equal(UpdateState.Offline, OnlineUpdate.Check("4.0.0", u => { throw new WebException("dns", WebExceptionStatus.NameResolutionFailure); }).State);
        Assert.Equal(UpdateState.Offline, OnlineUpdate.Check("4.0.0", u => { throw new WebException("x", WebExceptionStatus.Timeout); }).State);
        Assert.Equal(UpdateState.Failed, OnlineUpdate.Check("4.0.0", u => { throw new WebException("403", WebExceptionStatus.ProtocolError); }).State);
        Assert.Equal(UpdateState.Failed, OnlineUpdate.Check("4.0.0", u => "not json").State);
        Assert.Equal(UpdateState.UpToDate, OnlineUpdate.Check("4.0.0", u => "[" + Release("4.0.0") + "]").State);
        var r = OnlineUpdate.Check("4.0.0", u => "[" + Release("4.1.0") + "]");
        Assert.Equal(UpdateState.Available, r.State);
        Assert.Equal("4.1.0", r.Release.Version);
    }

    [Fact]
    public void HashMatches_ChecksFileContent()
    {
        var f = Path.GetTempFileName();
        File.WriteAllText(f, "abc");
        Assert.True(OnlineUpdate.HashMatches(f, "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD"));
        Assert.False(OnlineUpdate.HashMatches(f, "00"));
    }
}
