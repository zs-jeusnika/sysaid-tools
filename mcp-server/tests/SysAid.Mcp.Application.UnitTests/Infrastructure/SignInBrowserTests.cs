using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Moq;
using SysAid.Mcp.Infrastructure.WebUi;

namespace SysAid.Mcp.Application.UnitTests.Infrastructure;

public sealed class SignInBrowserTests
{
    private static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(200);

    [Fact]
    public async Task EndAsync_CloseStalls_ExpectDriverStoppedThenProfileReleasedWithinGrace()
    {
        var steps = new List<string>();
        var context = new Mock<IBrowserContext>();
        context.Setup(c => c.CloseAsync(It.IsAny<BrowserContextCloseOptions?>())).Returns(new TaskCompletionSource().Task);
        var playwright = new Mock<IPlaywright>();
        playwright.Setup(p => p.Dispose()).Callback(() => steps.Add("driver stopped"));
        var browser = new SignInBrowser(() => steps.Add("profile released"), Grace, NullLogger.Instance) { Context = context.Object };
        await browser.StartPlaywright(() => Task.FromResult(playwright.Object));

        long started = Stopwatch.GetTimestamp();
        await browser.EndAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.InRange(Stopwatch.GetElapsedTime(started), Grace - TimeSpan.FromMilliseconds(50), Grace + TimeSpan.FromSeconds(2));
        Assert.Equal(["driver stopped", "profile released"], steps);
    }

    [Fact]
    public async Task EndAsync_DriverNeverStarted_ExpectProfileReleased()
    {
        bool released = false;
        var browser = new SignInBrowser(() => released = true, Grace, NullLogger.Instance);
        _ = browser.StartPlaywright(() => new TaskCompletionSource<IPlaywright>().Task);

        await browser.EndAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(released);
    }
}
