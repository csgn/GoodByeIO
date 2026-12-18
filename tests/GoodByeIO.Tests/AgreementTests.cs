using GoodByeIO.Core;
using Xunit;

public class AgreementTests
{
    [Fact]
    public void InstallIsRefused_UnlessTheAgreementWasAccepted()
    {
        Assert.False(Agreement.Accepted(new[] { "--install" }));
        Assert.True(Agreement.Accepted(new[] { "--install", "--accept-license" }));
        Assert.Contains(Agreement.AcceptFlag, Agreement.InstallArguments);
    }
}
