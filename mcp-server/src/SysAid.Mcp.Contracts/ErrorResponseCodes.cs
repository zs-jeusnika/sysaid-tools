namespace SysAid.Mcp.Contracts;

public static class ErrorResponseCodes
{
    /// <summary>
    /// The request has validation errors.
    /// </summary>
    public const string ValidationFailed = "validation.failed";

    /// <summary>
    /// SysAid did not accept the credentials or the access token (HTTP 401).
    /// </summary>
    public const string AuthenticationFailed = "authentication.failed";

    /// <summary>
    /// WebUi mode: the user has to complete the SysAid sign-in in the browser window.
    /// </summary>
    public const string SignInRequired = "authentication.sign.in.required";

    /// <summary>
    /// WebUi mode: no browser could be started for the sign-in.
    /// </summary>
    public const string BrowserUnavailable = "browser.unavailable";

    /// <summary>
    /// The SysAid user is not allowed to do this (HTTP 403).
    /// </summary>
    public const string PermissionDenied = "permission.denied";

    /// <summary>
    /// Resource not found (HTTP 404).
    /// </summary>
    public const string ResourceNotFound = "resource.not.found";

    /// <summary>
    /// The entity changed since it was read, or it is locked (HTTP 409).
    /// </summary>
    public const string ResourceConflict = "resource.conflict";

    /// <summary>
    /// SysAid refused the request content (HTTP 400 or 422).
    /// </summary>
    public const string RequestRejected = "request.rejected";

    /// <summary>
    /// Rate limit reached (HTTP 429).
    /// </summary>
    public const string LimitReached = "limit.reached";

    /// <summary>
    /// SysAid could not be reached or answered with a server error.
    /// </summary>
    public const string UpstreamUnavailable = "upstream.unavailable";

    /// <summary>
    /// The selected SysAid mode cannot do this.
    /// </summary>
    public const string NotSupported = "operation.not.supported";

    /// <summary>
    /// Unexpected error inside the MCP server.
    /// </summary>
    public const string InternalError = "internal.error";
}
