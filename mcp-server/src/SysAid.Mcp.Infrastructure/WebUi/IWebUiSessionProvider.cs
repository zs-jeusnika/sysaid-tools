using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Signs the user in to the SysAid web UI and hands over the session cookies.
/// </summary>
public interface IWebUiSessionProvider
{
    /// <summary>
    /// Signs in without showing anything, using what the browser profile remembers.
    /// Fails with <c>authentication.sign.in.required</c> when the user has to sign in.
    /// </summary>
    Task<Result<WebUiSession>> SignInSilentlyAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Shows a browser window and completes once the user has signed in, closed the window, or the sign-in timed out.
    /// </summary>
    Task<Result<WebUiSession>> SignInInteractivelyAsync(CancellationToken cancellationToken);
}
