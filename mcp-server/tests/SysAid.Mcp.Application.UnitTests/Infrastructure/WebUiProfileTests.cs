using SysAid.Mcp.Infrastructure.WebUi;

namespace SysAid.Mcp.Application.UnitTests.Infrastructure;

public sealed class WebUiProfileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"sysaid-mcp-test-{Guid.NewGuid():N}", "profile");

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_directory)!, recursive: true);

    [Fact]
    public void Prepare_ExpectDirectoryOnlyForTheUser()
    {
        WebUiProfile.Prepare(_directory);

        Assert.True(Directory.Exists(_directory));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(_directory));
        }
    }

    [Fact]
    public void TryLock_WhileHeld_ExpectNullUntilReleased()
    {
        WebUiProfile.Prepare(_directory);

        using (FileStream? first = WebUiProfile.TryLock(_directory))
        {
            Assert.NotNull(first);
            Assert.Null(WebUiProfile.TryLock(_directory));
        }

        using FileStream? again = WebUiProfile.TryLock(_directory);
        Assert.NotNull(again);
    }

    [Fact]
    public void IsBrowserRunning_NoBrowserLock_ExpectFalse()
    {
        WebUiProfile.Prepare(_directory);

        Assert.False(WebUiProfile.IsBrowserRunning(_directory));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void IsBrowserRunning_BrowserLockOfThisHost_ExpectWhetherItsProcessRuns(bool processRuns, bool expected)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        WebUiProfile.Prepare(_directory);
        int pid = processRuns ? Environment.ProcessId : int.MaxValue;
        File.CreateSymbolicLink(Path.Combine(_directory, "SingletonLock"), $"{Environment.MachineName}.example-{pid}");

        Assert.Equal(expected, WebUiProfile.IsBrowserRunning(_directory));
    }

    [Fact]
    public void IsBrowserRunning_BrowserLockOfAnotherHost_ExpectTrue()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        WebUiProfile.Prepare(_directory);
        File.CreateSymbolicLink(Path.Combine(_directory, "SingletonLock"), $"other-host-{int.MaxValue}");

        Assert.True(WebUiProfile.IsBrowserRunning(_directory));
    }
}
