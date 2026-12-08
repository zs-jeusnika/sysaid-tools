using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Moq;
using SysAid.Mcp.Infrastructure.WebUi;

namespace SysAid.Mcp.Application.UnitTests.Infrastructure;

public sealed class SignInBrowserTests : IDisposable
{
    private static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(100);

    private readonly ManualResetEventSlim _driverExited = new();
    private readonly Mock<IPlaywright> _playwright = new();
    private readonly Mock<IBrowserContext> _context = new();
    private volatile bool _browserRunning;

    public SignInBrowserTests()
    {
        // Like Playwright's Dispose, which waits for the driver process to exit.
        _playwright.Setup(p => p.Dispose()).Callback(() => _driverExited.Wait(TimeSpan.FromSeconds(10)));
        _context.Setup(c => c.CloseAsync(It.IsAny<BrowserContextCloseOptions?>())).Returns(new TaskCompletionSource().Task);
    }

    public void Dispose() => _driverExited.Dispose();

    [Fact]
    public async Task EndAsync_DriverStalls_ExpectEndOnlyOnceDriverExited()
    {
        Task ended = (await StartAsync()).EndAsync();

        await Task.Delay(Grace * 5);
        Assert.False(ended.IsCompleted);

        _driverExited.Set();
        await ended.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task EndAsync_BrowserOutlivesDriver_ExpectEndOnlyOnceBrowserExited()
    {
        _driverExited.Set();
        _browserRunning = true;
        Task ended = (await StartAsync()).EndAsync();

        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.False(ended.IsCompleted);

        _browserRunning = false;
        await ended.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private async Task<SignInBrowser> StartAsync()
    {
        var browser = new SignInBrowser(() => _browserRunning, Grace, NullLogger.Instance) { Context = _context.Object };
        await browser.StartPlaywright(() => Task.FromResult(_playwright.Object));
        return browser;
    }
}
