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

    private readonly SysAidWebUiOptions _options;
    private readonly ILogger<PlaywrightWebUiSessionProvider> _logger;

    // One browser per profile at a time: the hidden and the visible browser never share it.
    private readonly SemaphoreSlim _profileGate = new(1, 1);

    public PlaywrightWebUiSessionProvider(IOptions<SysAidWebUiOptions> options, ILogger<PlaywrightWebUiSessionProvider> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _options = options.Value;
        _logger = logger;
    }

    public Task<Result<WebUiSession>> SignInSilentlyAsync(CancellationToken cancellationToken)
        => SignInAsync(
            headless: true,
            _options.SilentSignInTimeout,
            "SysAid needs an interactive sign-in.",
            cancellationToken);

    public Task<Result<WebUiSession>> SignInInteractivelyAsync(CancellationToken cancellationToken)
        => SignInAsync(
            headless: false,
            _options.SignInTimeout,
            $"The SysAid sign-in was not completed within {_options.SignInTimeout}. Call the tool again to open a new sign-in window.",
            cancellationToken);

    private async Task<Result<WebUiSession>> SignInAsync(bool headless, TimeSpan timeout, string timeoutMessage, CancellationToken cancellationToken)
    {
        await _profileGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            WebUiProfile.Prepare(_options.ProfileDirectory);
            using FileStream? profileLock = WebUiProfile.TryLock(_options.ProfileDirectory);
            if (profileLock is null)
            {
                return Result.Failure<WebUiSession>(
                    ErrorResponseCodes.BrowserUnavailable,
                    "The browser profile is in use by another sysaid-mcp process. Stop it or set a different SysAid:WebUi:ProfileDirectory.");
            }

            using IPlaywright playwright = await Playwright.CreateAsync().ConfigureAwait(false);
            IBrowserContext? context = await LaunchAsync(playwright, headless).ConfigureAwait(false);
            if (context is null)
            {
                string noBrowser = $"No browser could be started (channel '{_options.BrowserChannel}', then Playwright's Chromium). Install Google Chrome "
                    + "or set SysAid:WebUi:BrowserChannel. WebUi mode must run on your desktop, not in a container, as it shows a sign-in window.";
                return Result.Failure<WebUiSession>(ErrorResponseCodes.BrowserUnavailable, noBrowser);
            }

            await using (context.ConfigureAwait(false))
            {
                return await WaitForSignInAsync(context, timeout, timeoutMessage, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _profileGate.Release();
        }
    }

    private async Task<IBrowserContext?> LaunchAsync(IPlaywright playwright, bool headless)
    {
        foreach (string? channel in new[] { _options.BrowserChannel, null }.Distinct())
        {
            try
            {
                return await playwright.Chromium.LaunchPersistentContextAsync(
                    _options.ProfileDirectory,
                    new BrowserTypeLaunchPersistentContextOptions { Headless = headless, Channel = channel })
                    .ConfigureAwait(false);
            }
            catch (PlaywrightException ex)
            {
                LogLaunchFailed(ex, channel ?? "chromium");
            }
        }

        return null;
    }

    private async Task<Result<WebUiSession>> WaitForSignInAsync(IBrowserContext context, TimeSpan timeout, string timeoutMessage, CancellationToken cancellationToken)
    {
        var closed = new TaskCompletionSource();
        context.Close += (_, _) => closed.TrySetResult();
        IPage page = context.Pages.FirstOrDefault() ?? await context.NewPageAsync().ConfigureAwait(false);
        Uri origin = _options.Origin!;

        // Opening the tenant starts its single sign-on; the identity provider answers silently when the profile is remembered.
        try
        {
            await page.GotoAsync(origin.ToString(), new PageGotoOptions { WaitUntil = WaitUntilState.Commit }).ConfigureAwait(false);
        }
        catch (PlaywrightException)
        {
            // Redirect URLs can carry sign-in data, so only the fact is logged; the loop below still waits for the user.
            LogNavigationFailed();
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        while (!deadline.IsCancellationRequested && !closed.Task.IsCompleted)
        {
            if (await IsSignedInAsync(context).ConfigureAwait(false))
            {
                IReadOnlyList<BrowserContextCookiesResult> cookies = await context.CookiesAsync([_options.ResolveBaseUrl().ToString()]).ConfigureAwait(false);
                return Result.Success(new WebUiSession(string.Join("; ", cookies.Select(cookie => $"{cookie.Name}={cookie.Value}"))));
            }

            await Task.WhenAny(Task.Delay(PollInterval, deadline.Token), closed.Task).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return closed.Task.IsCompleted
            ? Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, "The SysAid sign-in window was closed. Call the tool again to sign in.")
            : Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, timeoutMessage);
    }

    private async Task<bool> IsSignedInAsync(IBrowserContext context)
    {
        try
        {
            IAPIResponse response = await context.APIRequest.GetAsync(
                new Uri(_options.ResolveBaseUrl(), "authentication/isAuthenticated").ToString(),
                new APIRequestContextOptions
                {
                    Headers = new Dictionary<string, string> { ["X-Sysaid-Origin"] = "admin-ui" },
                    MaxRedirects = 0,
                    FailOnStatusCode = false,
                })
                .ConfigureAwait(false);
            return response.Status == 200 && (await response.TextAsync().ConfigureAwait(false)).Trim() == "true";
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
}
