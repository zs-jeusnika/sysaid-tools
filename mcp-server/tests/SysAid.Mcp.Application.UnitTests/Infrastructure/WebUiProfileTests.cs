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
}
