namespace SysAid.Mcp.Infrastructure.SysAid;

/// <summary>
/// SysAid did not issue an access token. The message never contains credentials.
/// </summary>
public sealed class SysAidAccessTokenException : Exception
{
    public SysAidAccessTokenException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }

    public string Code { get; }
}
