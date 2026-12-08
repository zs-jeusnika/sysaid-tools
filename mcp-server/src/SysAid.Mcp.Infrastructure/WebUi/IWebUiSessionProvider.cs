using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Signs the user in to the SysAid web UI and hands over the session cookies.
/// </summary>
public interface IWebUiSessionProvider
{
    /// <summary>
    /// True until a sign-in has completed with this browser profile.
    /// </summary>
    bool IsFirstUse { get; }

    /// <summary>
    /// Signs in without showing anything, using what the browser profile remembers. Fails with
    /// <c>authentication.sign.in.required</c> only when it stayed on a known sign-in page,
    /// with <c>upstream.unavailable</c> when the sign-in did not finish in time,
    /// and with <c>browser.unavailable</c> when the browser could not start or closed unexpectedly.
    /// </summary>
    Task<Result<WebUiSession>> SignInSilentlyAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Shows a browser window and completes once the user has signed in, closed the window, or the sign-in timed out.
    /// </summary>
    Task<Result<WebUiSession>> SignInInteractivelyAsync(CancellationToken cancellationToken);
}
