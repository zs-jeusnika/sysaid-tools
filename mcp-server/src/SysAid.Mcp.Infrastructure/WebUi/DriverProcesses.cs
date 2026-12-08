using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Playwright;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>A Playwright driver process; killing its process tree also ends the browser it started.</summary>
internal interface IDriverProcess
{
    /// <summary>Kills the driver and its children; true once the driver has exited within <paramref name="wait"/>.</summary>
    Task<bool> KillTreeAsync(TimeSpan wait);
}

internal interface IDriverProcessFinder
{
    /// <summary>Remembers the running drivers; the returned function finds the drivers started since.</summary>
    Func<IReadOnlyList<IDriverProcess>> Snapshot();
}

/// <summary>Finds the Node.js driver processes started from this installation's bundled Playwright driver.</summary>
internal sealed class PlaywrightDriverProcesses : IDriverProcessFinder
{
    private static readonly string DriverDirectory = Path.Combine(Path.GetDirectoryName(typeof(IPlaywright).Assembly.Location)!, ".playwright");

    public Func<IReadOnlyList<IDriverProcess>> Snapshot()
    {
        HashSet<int> before = RunningDriverIds().ToHashSet();
        return () => RunningDriverIds()
            .Where(id => !before.Contains(id))
            .Select(id => (IDriverProcess)new DriverProcess(id))
            .ToList();
    }

    private static List<int> RunningDriverIds()
    {
        var ids = new List<int>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                // On Linux Node.js renames its process to "node-MainThread".
                if (process.ProcessName.StartsWith("node", StringComparison.OrdinalIgnoreCase) && IsBundledDriver(process))
                {
                    ids.Add(process.Id);
                }
            }
        }

        return ids;
    }

    private static bool IsBundledDriver(Process process)
    {
        try
        {
            return process.MainModule?.FileName.StartsWith(DriverDirectory, StringComparison.OrdinalIgnoreCase) == true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }

    private sealed class DriverProcess(int id) : IDriverProcess
    {
        public async Task<bool> KillTreeAsync(TimeSpan wait)
        {
            try
            {
                using Process process = Process.GetProcessById(id);
                process.Kill(entireProcessTree: true);
                using var timeout = new CancellationTokenSource(wait);
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                return true;
            }
            catch (ArgumentException)
            {
                // Already exited.
                return true;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
            catch (Exception ex) when (ex is Win32Exception or OperationCanceledException)
            {
                return false;
            }
        }
    }
}
