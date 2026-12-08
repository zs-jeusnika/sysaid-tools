using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Signs in through a real browser with a persistent profile, so the identity provider's stay-signed-in cookies are reused.
/// The server never sees or types a password; it only reads the SysAid cookies once SysAid reports the session as signed in.
/// </summary>
public sealed partial class PlaywrightWebUiSessionProvider : IWebUiSessionProvider
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    // A sign-in page that stays put this long waits for the user; single sign-on passes through it sooner.
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(2);

    private readonly SysAidWebUiOptions _options;
    private readonly ILogger<PlaywrightWebUiSessionProvider> _logger;

    private readonly Func<string, bool> _isBrowserRunning;

    // One browser per profile at a time: the hidden and the visible browser never share it.
    // Both are held from the start of a sign-in until its browser has exited; the file lock also excludes other processes.
    private readonly SemaphoreSlim _profileGate = new(1, 1);
    private FileStream? _profileLock;

    public PlaywrightWebUiSessionProvider(IOptions<SysAidWebUiOptions> options, ILogger<PlaywrightWebUiSessionProvider> logger)
        : this(options, logger, WebUiProfile.IsBrowserRunning)
    {
    }

    internal PlaywrightWebUiSessionProvider(IOptions<SysAidWebUiOptions> options, ILogger<PlaywrightWebUiSessionProvider> logger, Func<string, bool> isBrowserRunning)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _options = options.Value;
        _logger = logger;
        _isBrowserRunning = isBrowserRunning;
    }

    public bool IsFirstUse => !WebUiProfile.HasSignedIn(_options.ProfileDirectory);

    public Task<Result<WebUiSession>> SignInSilentlyAsync(CancellationToken cancellationToken)
        => SignInAsync(headless: true, _options.SilentSignInTimeout, cancellationToken);

    public Task<Result<WebUiSession>> SignInInteractivelyAsync(CancellationToken cancellationToken)
        => SignInAsync(headless: false, _options.SignInTimeout, cancellationToken);

    private static float RemainingMilliseconds(long started, TimeSpan timeout)
        => (float)Math.Max(1, (timeout - Stopwatch.GetElapsedTime(started)).TotalMilliseconds);

    private static WebUiSession ToSession(IEnumerable<BrowserContextCookiesResult> cookies)
        => new(string.Join("; ", cookies.Select(cookie => $"{cookie.Name}={cookie.Value}")));

    private static Result<WebUiSession> TimedOut(bool headless, TimeSpan timeout) => headless
        ? Result.Failure<WebUiSession>(
            ErrorResponseCodes.UpstreamUnavailable,
            $"Signing in to SysAid in the background did not finish within {timeout}; SysAid or the sign-in service may be slow or unreachable. Call the tool again.")
        : Result.Failure<WebUiSession>(
            ErrorResponseCodes.SignInRequired,
            $"The SysAid sign-in was not completed within {timeout}. Call the tool again to open a new sign-in window.");

    // The deadline covers every step: waiting for the profile, starting the browser, opening the page and checking the session.
    // Playwright's own timeouts (TimeoutException) stop each step; the deadline token cuts off anything that still hangs.
    // The browser is ended in the background; the profile stays held until it has exited.
    private async Task<Result<WebUiSession>> SignInAsync(bool headless, TimeSpan timeout, CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var budget = new Budget(() => RemainingMilliseconds(started, timeout), deadline.Token);
        try
        {
            await _profileGate.WaitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<WebUiSession>(
                ErrorResponseCodes.UpstreamUnavailable,
                "The previous SysAid sign-in browser is still closing. Call the tool again shortly.");
        }

        var browser = new SignInBrowser(() => _isBrowserRunning(_options.ProfileDirectory), SignInBrowser.DefaultGrace, _logger);
        try
        {
            WebUiProfile.Prepare(_options.ProfileDirectory);
            _profileLock = WebUiProfile.TryLock(_options.ProfileDirectory);
            if (_profileLock is null)
            {
                return Result.Failure<WebUiSession>(
                    ErrorResponseCodes.BrowserUnavailable,
                    "The browser profile is in use by another sysaid-mcp process. Stop it or set a different SysAid:WebUi:ProfileDirectory.");
            }

            IPlaywright playwright = await browser.StartPlaywright(Playwright.CreateAsync).WaitAsync(budget.Deadline).ConfigureAwait(false);
            browser.Context = await LaunchAsync(playwright, headless, budget).ConfigureAwait(false);
            if (browser.Context is null)
            {
                string noBrowser = $"No browser could be started (channel '{_options.BrowserChannel}', then Playwright's Chromium). Install Google Chrome "
                    + "or set SysAid:WebUi:BrowserChannel. WebUi mode must run on your desktop, not in a container, as it shows a sign-in window.";
                return Result.Failure<WebUiSession>(ErrorResponseCodes.BrowserUnavailable, noBrowser);
            }

            Result<WebUiSession> result = await WaitForSignInAsync(browser.Context, headless, budget).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                WebUiProfile.MarkSignedIn(_options.ProfileDirectory);
            }

            return result;
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException && !cancellationToken.IsCancellationRequested)
        {
            return TimedOut(headless, timeout);
        }
        finally
        {
            _ = EndAsync(browser);
        }
    }

    // Releases the profile only once the browser has exited; if ending fails, the profile stays held until this process exits.
    private async Task EndAsync(SignInBrowser browser)
    {
        await browser.EndAsync().ConfigureAwait(false);
        _profileLock?.Dispose();
        _profileLock = null;
        _profileGate.Release();
    }

    private async Task<IBrowserContext?> LaunchAsync(IPlaywright playwright, bool headless, Budget budget)
    {
        foreach (string? channel in new[] { _options.BrowserChannel, null }.Distinct())
        {
            try
            {
                var launch = new BrowserTypeLaunchPersistentContextOptions { Headless = headless, Channel = channel, Timeout = budget.Remaining() };
                return await playwright.Chromium.LaunchPersistentContextAsync(_options.ProfileDirectory, launch)
                    .WaitAsync(budget.Deadline)
                    .ConfigureAwait(false);
            }
            catch (PlaywrightException ex)
            {
                LogLaunchFailed(ex, channel ?? "chromium");
            }
        }

        return null;
    }

    private async Task<Result<WebUiSession>> WaitForSignInAsync(IBrowserContext context, bool headless, Budget budget)
    {
        var closed = new TaskCompletionSource();
        context.Close += (_, _) => closed.TrySetResult();
        IPage page = context.Pages.FirstOrDefault() ?? await context.NewPageAsync().WaitAsync(budget.Deadline).ConfigureAwait(false);
        long lastNavigation = Stopwatch.GetTimestamp();
        page.FrameNavigated += (_, frame) =>
        {
            if (frame == page.MainFrame)
            {
                Interlocked.Exchange(ref lastNavigation, Stopwatch.GetTimestamp());
            }
        };

        // An identity provider that is down still serves its error at the sign-in URL; only a page it served successfully asks for the user.
        int pageStatus = 0;
        page.Response += (_, response) =>
        {
            if (response.Request.IsNavigationRequest && response.Frame == page.MainFrame)
            {
                Interlocked.Exchange(ref pageStatus, response.Status);
            }
        };

        // Opening the tenant starts its single sign-on; the identity provider answers silently when the profile is remembered.
        try
        {
            var navigation = new PageGotoOptions { WaitUntil = WaitUntilState.Commit, Timeout = budget.Remaining() };
            await page.GotoAsync(_options.Origin!.ToString(), navigation).WaitAsync(budget.Deadline).ConfigureAwait(false);
        }
        catch (PlaywrightException)
        {
            // Redirect URLs can carry sign-in data, so only the fact is logged; the loop below still checks the session.
            LogNavigationFailed();
        }

        while (!closed.Task.IsCompleted)
        {
            budget.Deadline.ThrowIfCancellationRequested();
            if (await IsSignedInAsync(context, budget).ConfigureAwait(false))
            {
                Uri apiUrl = _options.ResolveBaseUrl();
                IReadOnlyList<BrowserContextCookiesResult> cookies = await context.CookiesAsync([apiUrl.ToString()]).WaitAsync(budget.Deadline).ConfigureAwait(false);
                return Result.Success(ToSession(cookies));
            }

            bool settled = Stopwatch.GetElapsedTime(Interlocked.Read(ref lastNavigation)) >= SettleTime;
            bool served = Volatile.Read(ref pageStatus) is >= 200 and < 400;
            if (headless && settled && served && IsOnSignInPage(page))
            {
                return Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, "SysAid needs an interactive sign-in.");
            }

            await Task.WhenAny(Task.Delay(PollInterval, budget.Deadline), closed.Task).ConfigureAwait(false);
        }

        return headless
            ? Result.Failure<WebUiSession>(ErrorResponseCodes.BrowserUnavailable, "The hidden sign-in browser closed unexpectedly. Call the tool again.")
            : Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, "The SysAid sign-in window was closed. Call the tool again to sign in.");
    }

    private bool IsOnSignInPage(IPage page) => Uri.TryCreate(page.Url, UriKind.Absolute, out Uri? url) && _options.IsSignInPage(url);

    private async Task<bool> IsSignedInAsync(IBrowserContext context, Budget budget)
    {
        try
        {
            var request = new APIRequestContextOptions
            {
                Headers = new Dictionary<string, string> { ["X-Sysaid-Origin"] = "admin-ui" },
                MaxRedirects = 0,
                FailOnStatusCode = false,
                Timeout = budget.Remaining(),
            };
            IAPIResponse response = await context.APIRequest.GetAsync(new Uri(_options.ResolveBaseUrl(), "authentication/isAuthenticated").ToString(), request)
                .WaitAsync(budget.Deadline)
                .ConfigureAwait(false);
            return response.Status == 200 && (await response.TextAsync().WaitAsync(budget.Deadline).ConfigureAwait(false)).Trim() == "true";
        }
        catch (PlaywrightException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not start the browser (channel {Channel}).")]
    private partial void LogLaunchFailed(Exception exception, string channel);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not open the SysAid sign-in page.")]
    private partial void LogNavigationFailed();

    private sealed record Budget(Func<float> Remaining, CancellationToken Deadline);
}
