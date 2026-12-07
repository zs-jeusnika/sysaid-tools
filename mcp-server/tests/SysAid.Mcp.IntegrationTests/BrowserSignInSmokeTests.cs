using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.WebUi;
using SysAid.Mcp.IntegrationTests.Fakes;

namespace SysAid.Mcp.IntegrationTests;

/// <summary>
/// Starts a real browser against the fake server. Opt-in: set SYSAID_MCP_BROWSER_SMOKE=1 on a machine with Chrome or Playwright's Chromium.
/// </summary>
public sealed class BrowserSignInSmokeTests
{
    [BrowserFact]
    public async Task SignInSilently_FakeOrigin_ExpectSessionCookieFromBrowser()
    {
        await using FakeSysAidServer sysAid = await FakeSysAidServer.StartAsync(FakeSysAidServer.WebUiPrefix);
        string profile = Path.Combine(Path.GetTempPath(), $"sysaid-mcp-browser-{Guid.NewGuid():N}");
        var options = new SysAidWebUiOptions { Origin = sysAid.Origin, ProfileDirectory = profile };
        var provider = new PlaywrightWebUiSessionProvider(Options.Create(options), NullLogger<PlaywrightWebUiSessionProvider>.Instance);

        try
        {
            Result<WebUiSession> result = await provider.SignInSilentlyAsync(CancellationToken.None);

            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Contains("SESSION=browser-test", result.Value!.CookieHeader, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(profile, recursive: true);
        }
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
