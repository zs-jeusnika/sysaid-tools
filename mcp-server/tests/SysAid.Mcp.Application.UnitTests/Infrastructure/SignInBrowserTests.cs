using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Moq;
using SysAid.Mcp.Infrastructure.WebUi;

namespace SysAid.Mcp.Application.UnitTests.Infrastructure;

public sealed class SignInBrowserTests : IDisposable
{
    private static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(200);

    private readonly ConcurrentQueue<string> _steps = new();
    private readonly ManualResetEventSlim _driverExited = new();
    private readonly Mock<IPlaywright> _playwright = new();
    private readonly FakeDrivers _drivers;

    public SignInBrowserTests()
    {
        _drivers = new FakeDrivers(_steps, _driverExited);
    }

    public void Dispose() => _driverExited.Dispose();

    [Fact]
    public async Task EndAsync_CloseAndDisposeStall_ExpectDriverKilledThenProfileReleasedWithinGraces()
    {
        // Like Playwright's Dispose, which waits for the driver process to exit.
        _playwright.Setup(p => p.Dispose()).Callback(() => _driverExited.Wait(TimeSpan.FromSeconds(10)));
        var context = new Mock<IBrowserContext>();
        context.Setup(c => c.CloseAsync(It.IsAny<BrowserContextCloseOptions?>())).Returns(new TaskCompletionSource().Task);
        SignInBrowser browser = await StartAsync(context.Object);

        long started = Stopwatch.GetTimestamp();
        await browser.EndAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.InRange(Stopwatch.GetElapsedTime(started), (2 * Grace) - TimeSpan.FromMilliseconds(50), (3 * Grace) + TimeSpan.FromSeconds(2));
        Assert.Equal(["driver killed", "profile released"], _steps);
    }

    [Fact]
    public async Task EndAsync_DriverCannotBeKilled_ExpectProfileKept()
    {
        _playwright.Setup(p => p.Dispose()).Callback(() => _driverExited.Wait(TimeSpan.FromSeconds(10)));
        _drivers.Killable = false;
        SignInBrowser browser = await StartAsync(context: null);

        await browser.EndAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(["driver kill failed"], _steps);
    }

    [Fact]
    public async Task EndAsync_DriverStops_ExpectProfileReleasedWithoutKill()
    {
        SignInBrowser browser = await StartAsync(context: null);

        await browser.EndAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(["profile released"], _steps);
    }

    private async Task<SignInBrowser> StartAsync(IBrowserContext? context)
    {
        var browser = new SignInBrowser(() => _steps.Enqueue("profile released"), Grace, _drivers, NullLogger.Instance) { Context = context };
        await browser.StartPlaywright(() => Task.FromResult(_playwright.Object));
        return browser;
    }

    private sealed class FakeDrivers(ConcurrentQueue<string> steps, ManualResetEventSlim exited) : IDriverProcessFinder, IDriverProcess
    {
        public bool Killable { get; set; } = true;

        public Func<IReadOnlyList<IDriverProcess>> Snapshot() => () => [this];

        public Task<bool> KillTreeAsync(TimeSpan wait)
        {
            if (!Killable)
            {
                steps.Enqueue("driver kill failed");
                return Task.FromResult(false);
            }

            steps.Enqueue("driver killed");
            exited.Set();
            return Task.FromResult(true);
        }
    }
}
