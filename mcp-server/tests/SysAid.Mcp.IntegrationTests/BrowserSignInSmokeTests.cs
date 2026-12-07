using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.WebUi;
using SysAid.Mcp.IntegrationTests.Fakes;

namespace SysAid.Mcp.IntegrationTests;

/// <summary>
/// Starts a real headless browser against the fake server. Opt-in: set SYSAID_MCP_BROWSER_SMOKE=1 on a machine with Chrome or Playwright's Chromium.
/// </summary>
public sealed class BrowserSignInSmokeTests : IAsyncLifetime
{
    private static readonly TimeSpan SilentTimeout = TimeSpan.FromSeconds(4);

    private readonly string _profile = Path.Combine(Path.GetTempPath(), $"sysaid-mcp-browser-{Guid.NewGuid():N}");
    private FakeSysAidServer _sysAid = null!;
    private PlaywrightWebUiSessionProvider _provider = null!;

    public async Task InitializeAsync()
    {
        _sysAid = await FakeSysAidServer.StartAsync(FakeSysAidServer.WebUiPrefix);
        var options = new SysAidWebUiOptions { Origin = _sysAid.Origin, ProfileDirectory = _profile, SilentSignInTimeout = SilentTimeout };
        _provider = new PlaywrightWebUiSessionProvider(Options.Create(options), NullLogger<PlaywrightWebUiSessionProvider>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _sysAid.DisposeAsync();
        if (Directory.Exists(_profile))
        {
            Directory.Delete(_profile, recursive: true);
        }
    }

    [BrowserFact]
    public async Task SignInSilently_SignedIn_ExpectSessionCookieAndProfileMarkedUsed()
    {
        Assert.True(_provider.IsFirstUse);

        Result<WebUiSession> result = await _provider.SignInSilentlyAsync(CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailed ? result.Error.Message : null);
        Assert.Contains("SESSION=browser-test", result.Value.CookieHeader, StringComparison.Ordinal);
        Assert.False(_provider.IsFirstUse);
    }

    [BrowserFact]
    public async Task SignInSilently_PageAsksForInput_ExpectSignInRequiredBeforeTimeout()
    {
        _sysAid.SignInPageSetsCookie = false;
        _sysAid.SignInPage = """<html><body><form><input type="email" name="login"><button type="submit">Next</button></form></body></html>""";
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false");

        (Result<WebUiSession> result, TimeSpan elapsed) = await SignInSilentlyAsync();

        Assert.Equal(ErrorResponseCodes.SignInRequired, result.Error?.Code);
        Assert.True(elapsed < SilentTimeout, $"took {elapsed}");
    }

    [BrowserFact]
    public async Task SignInSilently_NoInputAndNotSignedIn_ExpectUnavailableAtTimeout()
    {
        _sysAid.SignInPageSetsCookie = false;
        _sysAid.SignInPage = "<html><body>Loading...</body></html>";
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false");

        (Result<WebUiSession> result, TimeSpan elapsed) = await SignInSilentlyAsync();

        Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, result.Error?.Code);
        Assert.InRange(elapsed, SilentTimeout - TimeSpan.FromSeconds(0.5), SilentTimeout + TimeSpan.FromSeconds(2));
    }

    [BrowserFact]
    public async Task SignInSilently_NavigationStalls_ExpectUnavailableAtTimeout()
    {
        _sysAid.StallSignInPage = true;

        (Result<WebUiSession> result, TimeSpan elapsed) = await SignInSilentlyAsync();

        Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, result.Error?.Code);
        Assert.InRange(elapsed, SilentTimeout - TimeSpan.FromSeconds(0.5), SilentTimeout + TimeSpan.FromSeconds(2));
    }

    [BrowserFact]
    public async Task SignInSilently_VerificationStalls_ExpectUnavailableAtTimeout()
    {
        _sysAid.Stall("GET", "authentication/isAuthenticated");

        (Result<WebUiSession> result, TimeSpan elapsed) = await SignInSilentlyAsync();

        Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, result.Error?.Code);
        Assert.InRange(elapsed, SilentTimeout - TimeSpan.FromSeconds(0.5), SilentTimeout + TimeSpan.FromSeconds(2));
    }

    private async Task<(Result<WebUiSession> Result, TimeSpan Elapsed)> SignInSilentlyAsync()
    {
        var elapsed = Stopwatch.StartNew();
        Result<WebUiSession> result = await _provider.SignInSilentlyAsync(CancellationToken.None);
        return (result, elapsed.Elapsed);
    }

    private sealed class BrowserFactAttribute : FactAttribute
    {
        public BrowserFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SYSAID_MCP_BROWSER_SMOKE") != "1")
            {
                Skip = "Opt-in: set SYSAID_MCP_BROWSER_SMOKE=1 to run against a real browser.";
            }
        }
    }
}
