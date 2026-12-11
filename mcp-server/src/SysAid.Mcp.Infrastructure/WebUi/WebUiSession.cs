namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// The SysAid cookies of a signed-in browser session, held in memory only. A secret: never log or return it.
/// </summary>
public sealed class WebUiSession
{
    private readonly IReadOnlyList<string> _parts;

    public WebUiSession(string cookieHeader)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cookieHeader);
        CookieHeader = cookieHeader;
        _parts = cookieHeader.Split([';', '='], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Append(cookieHeader.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The <c>Cookie</c> header value.</summary>
    public string CookieHeader { get; }

    /// <summary>
    /// Tells whether <paramref name="text"/> overlaps the cookies: contains the header or any cookie name or value, or is contained in one.
    /// </summary>
    public bool Overlaps(string text)
        => _parts.Any(part => text.Contains(part, StringComparison.Ordinal) || part.Contains(text, StringComparison.Ordinal));

    public override string ToString() => "SysAid web UI session";
}
