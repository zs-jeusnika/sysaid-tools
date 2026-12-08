namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// The browser profile directory: private to the user and used by one browser at a time.
/// </summary>
public static class WebUiProfile
{
    private const string LockFileName = "sysaid-mcp.lock";

    private const string SignedInFileName = "sysaid-mcp.signed-in";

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

    /// <summary>
    /// Tells whether a browser still runs on the profile, from the lock Chromium keeps in it. When in doubt, it is running.
    /// </summary>
    public static bool IsBrowserRunning(string directory)
    {
        if (OperatingSystem.IsWindows())
        {
            // Chromium keeps "lockfile" open without sharing while it runs.
            try
            {
                using var lockFile = new FileStream(Path.Combine(directory, "lockfile"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                return false;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return true;
            }
        }

        // Elsewhere "SingletonLock" is a symbolic link to "<host>-<pid>", left behind when the browser is killed.
        string? owner = new FileInfo(Path.Combine(directory, "SingletonLock")).LinkTarget;
        if (owner is null)
        {
            return false;
        }

        int separator = owner.LastIndexOf('-');
        if (separator < 0 || !int.TryParse(owner.AsSpan(separator + 1), out int pid))
        {
            return true;
        }

        return !IsThisHost(owner[..separator]) || IsRunning(pid);
    }

    /// <summary>
    /// Tells whether a sign-in has completed with this profile.
    /// </summary>
    public static bool HasSignedIn(string directory) => File.Exists(Path.Combine(directory, SignedInFileName));

    /// <summary>
    /// Records that a sign-in has completed with this profile.
    /// </summary>
    public static void MarkSignedIn(string directory) => File.WriteAllText(Path.Combine(directory, SignedInFileName), string.Empty);

    // .NET shortens the host name at the first dot; Chromium writes it in full.
    private static bool IsThisHost(string host)
        => string.Equals(host.Split('.')[0], Environment.MachineName.Split('.')[0], StringComparison.OrdinalIgnoreCase);

    private static bool IsRunning(int pid)
    {
        if (OperatingSystem.IsLinux())
        {
            // A killed browser can linger as a zombie until its parent reaps it; it no longer uses the profile.
            string stat = Path.Combine("/proc", pid.ToString(System.Globalization.CultureInfo.InvariantCulture), "stat");
            try
            {
                string fields = File.ReadAllText(stat);
                return !fields[(fields.LastIndexOf(')') + 2)..].StartsWith('Z');
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return File.Exists(stat);
            }
        }

        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
