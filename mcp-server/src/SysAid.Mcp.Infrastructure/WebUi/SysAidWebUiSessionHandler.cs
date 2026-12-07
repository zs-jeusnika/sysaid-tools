using Microsoft.Extensions.Options;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Adds the user's session cookie and the origin header the Spaces web UI sends with every call.
/// </summary>
public sealed class SysAidWebUiSessionHandler : DelegatingHandler
{
    private readonly SysAidWebUiOptions _options;

    public SysAidWebUiSessionHandler(IOptions<SysAidWebUiOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Remove("Cookie");
        request.Headers.TryAddWithoutValidation("Cookie", _options.SessionCookie);
        request.Headers.Remove("X-Sysaid-Origin");
        request.Headers.Add("X-Sysaid-Origin", "admin-ui");
        return base.SendAsync(request, cancellationToken);
    }
}
