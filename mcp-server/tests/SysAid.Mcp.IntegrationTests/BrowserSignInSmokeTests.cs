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
        _provider = CreateProvider(_sysAid, _profile, SilentTimeout);
    }

    public async Task DisposeAsync()
    {
        await _sysAid.DisposeAsync();

        // The browser is closed in the background, so its files may still be in use for a moment.
        for (int attempt = 0; Directory.Exists(_profile); attempt++)
        {
            try
            {
                Directory.Delete(_profile, recursive: true);
            }
            catch (IOException) when (attempt < 20)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500));
            }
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
    public async Task SignInSilently_StaysOnIdentityProviderPage_ExpectSignInRequiredBeforeTimeout()
    {
        _sysAid.SignInPageSetsCookie = false;
        _sysAid.SignInPage = Redirect("/idp/mfa");
        _sysAid.ServePage("/idp/mfa", "<html><body>Approve the sign-in on your phone.</body></html>");
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false");

        (Result<WebUiSession> result, TimeSpan elapsed) = await SignInSilentlyAsync();

        Assert.Equal(ErrorResponseCodes.SignInRequired, result.Error?.Code);
        Assert.True(elapsed < SilentTimeout, $"took {elapsed}");
    }

    [BrowserFact]
    public async Task SignInSilently_IdentityProviderReturnsError_ExpectUnavailableAtTimeoutWithoutWindow()
    {
        _sysAid.SignInPageSetsCookie = false;
        _sysAid.SignInPage = Redirect("/idp/login");
        _sysAid.ServePage("/idp/login", "<html><body>Service unavailable</body></html>", status: 503);
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false");

        (Result<WebUiSession> result, TimeSpan elapsed) = await SignInSilentlyAsync();

        Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, result.Error?.Code);
        Assert.InRange(elapsed, SilentTimeout - TimeSpan.FromSeconds(0.5), SilentTimeout + TimeSpan.FromSeconds(2));
    }

    [BrowserFact]
    public async Task SignInSilently_PassesThroughIdentityProvider_ExpectSession()
    {
        _sysAid.SignInPageSetsCookie = false;
        _sysAid.SignInPage = Redirect("/idp/sso");
        _sysAid.ServePage("/idp/sso", Redirect("/home"));
        _sysAid.ServePage("/home", "<html><body>Signed in</body></html>", setsCookie: true);
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false").Respond("GET", "authentication/isAuthenticated", 200, "true");

        Result<WebUiSession> result = await _provider.SignInSilentlyAsync(CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailed ? result.Error.Message : null);
        Assert.Contains("SESSION=browser-test", result.Value.CookieHeader, StringComparison.Ordinal);
    }

    [BrowserFact]
    public async Task SignInSilently_ErrorPageWithRetryButton_ExpectUnavailableAtTimeoutWithoutWindow()
    {
        _sysAid.SignInPageSetsCookie = false;
        _sysAid.SignInPage = """<html><body><h1>Something went wrong</h1><button type="button">Retry</button></body></html>""";
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false");

        (Result<WebUiSession> result, TimeSpan elapsed) = await SignInSilentlyAsync();

        Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, result.Error?.Code);
        Assert.InRange(elapsed, SilentTimeout - TimeSpan.FromSeconds(0.5), SilentTimeout + TimeSpan.FromSeconds(2));
    }

    [BrowserFact]
    public async Task SignInSilently_BrowserKilled_ExpectBrowserUnavailableWithoutWindow()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        _sysAid.SignInPageSetsCookie = false;
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false");

        Task<(Result<WebUiSession> Result, TimeSpan Elapsed)> signIn = SignInSilentlyAsync();
        while (_sysAid.RequestsTo("GET", "authentication/isAuthenticated").Length == 0 && !signIn.IsCompleted)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        Assert.False(signIn.IsCompleted, signIn.IsCompleted ? (await signIn).Result.Error?.Message : null);

        KillBrowsersUsing(_profile);
        (Result<WebUiSession> result, TimeSpan elapsed) = await signIn;

        Assert.Equal(ErrorResponseCodes.BrowserUnavailable, result.Error?.Code);
        Assert.True(elapsed < SilentTimeout, $"took {elapsed}");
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

    [BrowserFact]
    public async Task SignInSilently_BrowserStillRunningAfterResult_ExpectProfileHeldUntilItExits()
    {
        bool browserRunning = true;
        PlaywrightWebUiSessionProvider provider = CreateProvider(_sysAid, _profile, SilentTimeout, _ => Volatile.Read(ref browserRunning));

        Assert.True((await provider.SignInSilentlyAsync(CancellationToken.None)).IsSuccess);
        Result<WebUiSession> second = await provider.SignInSilentlyAsync(CancellationToken.None);

        Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, second.Error?.Code);
        Assert.Contains("still closing", second.Error?.Message, StringComparison.Ordinal);
        Assert.Null(WebUiProfile.TryLock(_profile));

        Volatile.Write(ref browserRunning, false);
        await WaitForProfileReleasedAsync(_profile);
    }

    [BrowserFact]
    public async Task SignInSilently_OverlappingSignInsOnSeparateProfiles_ExpectStalledOneLeavesTheOtherRunning()
    {
        string otherProfile = _profile + "-other";
        await using FakeSysAidServer other = await FakeSysAidServer.StartAsync(FakeSysAidServer.WebUiPrefix);
        PlaywrightWebUiSessionProvider otherProvider = CreateProvider(other, otherProfile, TimeSpan.FromSeconds(30));
        _sysAid.Respond("GET", "authentication/isAuthenticated", 200, "false");
        other.Respond("GET", "authentication/isAuthenticated", 200, "false");
        try
        {
            Task<Result<WebUiSession>> otherSignIn = otherProvider.SignInSilentlyAsync(CancellationToken.None);

            Result<WebUiSession> stalled = await _provider.SignInSilentlyAsync(CancellationToken.None);
            await WaitForProfileReleasedAsync(_profile);
            other.Respond("GET", "authentication/isAuthenticated", 200, "true");
            Result<WebUiSession> signedIn = await otherSignIn;

            Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, stalled.Error?.Code);
            Assert.True(signedIn.IsSuccess, signedIn.IsFailed ? signedIn.Error.Message : null);
        }
        finally
        {
            await WaitForProfileReleasedAsync(otherProfile);
            Directory.Delete(otherProfile, recursive: true);
        }
    }

    private static PlaywrightWebUiSessionProvider CreateProvider(
        FakeSysAidServer server,
        string profile,
        TimeSpan silentTimeout,
        Func<string, bool>? isBrowserRunning = null)
    {
        var options = new SysAidWebUiOptions
        {
            Origin = server.Origin,
            ProfileDirectory = profile,
            SilentSignInTimeout = silentTimeout,
            SignInPages = [new Uri(server.Origin, "/idp/")],
        };
        return new PlaywrightWebUiSessionProvider(
            Options.Create(options),
            NullLogger<PlaywrightWebUiSessionProvider>.Instance,
            isBrowserRunning ?? WebUiProfile.IsBrowserRunning);
    }

    private static async Task WaitForProfileReleasedAsync(string profile)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            using FileStream? profileLock = WebUiProfile.TryLock(profile);
            if (profileLock is not null)
            {
                return;
            }

            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "The profile was not released.");
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }
    }

    private static string Redirect(string path) => $"""<html><head><meta http-equiv="refresh" content="0;url={path}"></head></html>""";

    private static void KillBrowsersUsing(string profile)
    {
        foreach (int pid in BrowsersUsing(profile))
        {
            try
            {
                Process.GetProcessById(pid).Kill();
            }
            catch (ArgumentException)
            {
                // Already exited.
            }
        }
    }

    // Linux only: the browser processes whose command line names the profile.
    private static int[] BrowsersUsing(string profile) => Directory.GetDirectories("/proc")
        .Select(dir => (Dir: dir, Pid: int.TryParse(Path.GetFileName(dir), out int pid) ? pid : 0))
        .Where(process => process.Pid > 0 && ReadCommandLine(process.Dir).Contains(profile, StringComparison.Ordinal))
        .Select(process => process.Pid)
        .ToArray();

    private static string ReadCommandLine(string processDir)
    {
        try
        {
            return File.ReadAllText(Path.Combine(processDir, "cmdline"));
        }
        catch (IOException)
        {
            return string.Empty;
        }
        catch (UnauthorizedAccessException)
        {
            return string.Empty;
        }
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
