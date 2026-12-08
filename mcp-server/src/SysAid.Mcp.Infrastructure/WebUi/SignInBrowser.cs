using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// One sign-in browser and the profile it holds. Ending it closes the browser, then stops the Playwright driver,
/// and kills the driver with its browser when either step overruns its grace period. The profile is released only
/// once nothing started for the sign-in runs any more; if that cannot be confirmed, it stays held.
/// </summary>
internal sealed partial class SignInBrowser
{
    public static readonly TimeSpan DefaultGrace = TimeSpan.FromSeconds(5);

    private readonly Action _releaseProfile;
    private readonly TimeSpan _grace;
    private readonly IDriverProcessFinder _drivers;
    private readonly ILogger _logger;
    private Task<IPlaywright>? _playwright;
    private Func<IReadOnlyList<IDriverProcess>>? _findStarted;
    private IReadOnlyList<IDriverProcess>? _started;

    public SignInBrowser(Action releaseProfile, TimeSpan grace, IDriverProcessFinder drivers, ILogger logger)
    {
        _releaseProfile = releaseProfile;
        _grace = grace;
        _drivers = drivers;
        _logger = logger;
    }

    public IBrowserContext? Context { get; set; }

    public Task<IPlaywright> StartPlaywright(Func<Task<IPlaywright>> create)
    {
        _findStarted = _drivers.Snapshot();
        _playwright = StartAsync();
        return _playwright;

        // The driver is identified right after it started, before other processes could start one.
        async Task<IPlaywright> StartAsync()
        {
            IPlaywright playwright = await create().ConfigureAwait(false);
            _started = _findStarted();
            return playwright;
        }
    }

    /// <summary>Ends the browser within about three grace periods.</summary>
    public async Task EndAsync()
    {
        await CloseContextAsync().ConfigureAwait(false);
        if (await StopDriverAsync().ConfigureAwait(false))
        {
            _releaseProfile();
        }
        else
        {
            LogProfileKept();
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
            LogCloseTimedOut(_grace);
        }
        catch (PlaywrightException)
        {
            // Already gone.
        }
    }

    // True once the driver, and with it the browser, has stopped.
    private async Task<bool> StopDriverAsync()
    {
        if (_playwright is null)
        {
            return true;
        }

        // Dispose blocks until the driver exits, so it runs on its own thread.
        Task<IPlaywright> playwright = _playwright;
        Task stopped = Task.Run(async () => (await playwright.ConfigureAwait(false)).Dispose());
        try
        {
            await stopped.WaitAsync(_grace).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or PlaywrightException or IOException or InvalidOperationException)
        {
            LogStopFailed(ex, _grace);
        }

        IReadOnlyList<IDriverProcess> started = _started ?? _findStarted!();
        bool[] killed = await Task.WhenAll(started.Select(driver => driver.KillTreeAsync(_grace))).ConfigureAwait(false);
        return killed.All(exited => exited);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The sign-in browser did not close within {Grace}; stopping the driver.")]
    private partial void LogCloseTimedOut(TimeSpan grace);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The Playwright driver did not stop within {Grace}; killing it and its browser.")]
    private partial void LogStopFailed(Exception exception, TimeSpan grace);

    [LoggerMessage(Level = LogLevel.Error, Message = "The sign-in browser could not be stopped; the browser profile stays locked until this server exits.")]
    private partial void LogProfileKept();
}
