using Microsoft.Web.WebView2.Core;

namespace TwinCord.Tests;

public class NavigationRetryTests
{
    [Theory]
    [InlineData(CoreWebView2WebErrorStatus.ServerUnreachable)]
    [InlineData(CoreWebView2WebErrorStatus.Timeout)]
    [InlineData(CoreWebView2WebErrorStatus.ConnectionAborted)]
    [InlineData(CoreWebView2WebErrorStatus.ConnectionReset)]
    [InlineData(CoreWebView2WebErrorStatus.Disconnected)]
    [InlineData(CoreWebView2WebErrorStatus.CannotConnect)]
    [InlineData(CoreWebView2WebErrorStatus.HostNameNotResolved)]
    public void ShouldRetryNavigation_RetriesNetworkFailures(CoreWebView2WebErrorStatus status)
    {
        Assert.True(MainWindow.ShouldRetryNavigation(status));
    }

    [Theory]
    [InlineData(CoreWebView2WebErrorStatus.Unknown)]
    [InlineData(CoreWebView2WebErrorStatus.OperationCanceled)]
    [InlineData(CoreWebView2WebErrorStatus.CertificateIsInvalid)]
    [InlineData(CoreWebView2WebErrorStatus.RedirectFailed)]
    public void ShouldRetryNavigation_DoesNotRetryOtherFailures(CoreWebView2WebErrorStatus status)
    {
        // 外部遷移のブロックや証明書エラーで再読み込みを繰り返さない
        Assert.False(MainWindow.ShouldRetryNavigation(status));
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(4, 40)]
    [InlineData(5, 60)]
    [InlineData(20, 60)]
    public void NavigationRetryDelay_BacksOffUpToOneMinute(int attempt, int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), MainWindow.NavigationRetryDelay(attempt));
    }
}
