using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// One sign-in browser. Ending it closes the browser, stops the Playwright driver and waits until the browser process
/// has exited. Nothing is killed, so ending takes as long as the browser does; the profile stays held until then.
/// </summary>
internal sealed partial class SignInBrowser
{
    public static readonly TimeSpan DefaultGrace = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly Func<bool> _isBrowserRunning;
    private readonly TimeSpan _grace;
    private readonly ILogger _logger;
    private Task<IPlaywright>? _playwright;

    public SignInBrowser(Func<bool> isBrowserRunning, TimeSpan grace, ILogger logger)
    {
        _isBrowserRunning = isBrowserRunning;
        _grace = grace;
        _logger = logger;
    }

    public IBrowserContext? Context { get; set; }

    public Task<IPlaywright> StartPlaywright(Func<Task<IPlaywright>> create) => _playwright = create();

    public async Task EndAsync()
    {
        await CloseContextAsync().ConfigureAwait(false);
        await StopDriverAsync().ConfigureAwait(false);
        while (_isBrowserRunning())
        {
            await Task.Delay(PollInterval).ConfigureAwait(false);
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
            await Context.CloseAsync().WaitAsync(_grace).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            LogStillClosing(_grace);
        }
        catch (PlaywrightException)
        {
            // Already gone.
        }
    }

    // Dispose blocks until the driver has exited, which also ends the browsers it started.
    private async Task StopDriverAsync()
    {
        if (_playwright is null)
        {
            return;
        }

        try
        {
            IPlaywright playwright = await _playwright.ConfigureAwait(false);
            await Task.Run(playwright.Dispose).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is PlaywrightException or IOException or InvalidOperationException)
        {
            LogStopFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The sign-in browser did not close within {Grace}; waiting for the Playwright driver to end it.")]
    private partial void LogStillClosing(TimeSpan grace);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stopping the Playwright driver failed.")]
    private partial void LogStopFailed(Exception exception);
}
