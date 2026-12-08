using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// One sign-in browser and the profile it holds. Ending it closes the browser within a grace period, then stops the
/// Playwright driver, which ends a browser that did not close, and only then releases the profile.
/// </summary>
internal sealed partial class SignInBrowser
{
    public static readonly TimeSpan DefaultCloseGrace = TimeSpan.FromSeconds(5);

    private readonly Action _releaseProfile;
    private readonly TimeSpan _closeGrace;
    private readonly ILogger _logger;
    private Task<IPlaywright>? _playwright;

    public SignInBrowser(Action releaseProfile, TimeSpan closeGrace, ILogger logger)
    {
        _releaseProfile = releaseProfile;
        _closeGrace = closeGrace;
        _logger = logger;
    }

    public IBrowserContext? Context { get; set; }

    public Task<IPlaywright> StartPlaywright(Func<Task<IPlaywright>> create) => _playwright = create();

    public async Task EndAsync()
    {
        try
        {
            await CloseContextAsync().ConfigureAwait(false);
        }
        finally
        {
            try
            {
                await StopPlaywrightAsync().ConfigureAwait(false);
            }
            finally
            {
                _releaseProfile();
            }
        }
    }

    private async Task CloseContextAsync()
    {
        if (Context is null)
        {
            return;
        }

        try
        {
            await Context.CloseAsync().WaitAsync(_closeGrace).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            LogCloseTimedOut(_closeGrace);
        }
        catch (PlaywrightException)
        {
            // Already gone.
        }
    }

    private async Task StopPlaywrightAsync()
    {
        if (_playwright is null)
        {
            return;
        }

        try
        {
            IPlaywright playwright = await _playwright.WaitAsync(_closeGrace).ConfigureAwait(false);
            playwright.Dispose();
        }
        catch (Exception ex) when (ex is TimeoutException or PlaywrightException)
        {
            LogStopFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The sign-in browser did not close within {Grace}; stopping it.")]
    private partial void LogCloseTimedOut(TimeSpan grace);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not stop the Playwright driver.")]
    private partial void LogStopFailed(Exception exception);
}
