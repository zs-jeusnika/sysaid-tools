namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// The browser profile directory: private to the user and used by one browser at a time.
/// </summary>
public static class WebUiProfile
{
    private const string LockFileName = "sysaid-mcp.lock";

    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>
    /// Creates the directory and, where the OS allows, limits it to the current user (it holds live session cookies).
    /// On Windows the default location under the user's local app data is already private to the user.
    /// </summary>
    public static void Prepare(string directory)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(directory);
            return;
        }

        Directory.CreateDirectory(directory, OwnerOnly);
        File.SetUnixFileMode(directory, OwnerOnly);
    }

    /// <summary>
    /// Takes the profile lock, or returns null when another sysaid-mcp process holds it.
    /// </summary>
    public static FileStream? TryLock(string directory)
    {
        try
        {
            return new FileStream(Path.Combine(directory, LockFileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }
}
