namespace SysAid.Mcp.Infrastructure.SysAid;

public interface ISysAidAccessTokenProvider
{
    /// <summary>Returns a cached access token, or gets a new one when it is missing or about to expire.</summary>
    ValueTask<string> GetTokenAsync(CancellationToken cancellationToken);

    /// <summary>Drops the cached token, e.g. after SysAid rejected it.</summary>
    void Invalidate(string rejectedToken);
}
