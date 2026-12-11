namespace SysAid.Mcp.Contracts.Common;

/// <summary>
/// The SysAid API the server talks to (configuration <c>SysAid:Mode</c>).
/// </summary>
public enum SysAidMode
{
    /// <summary>The official SysAid REST API, with the user's application key.</summary>
    OfficialApi,

    /// <summary>The undocumented API of the SysAid Spaces web UI, with the user's session cookie. Experimental.</summary>
    WebUi,
}
