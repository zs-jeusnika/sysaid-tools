using System.Net;
using System.Net.Http.Headers;

namespace SysAid.Mcp.Infrastructure.SysAid;

/// <summary>
/// Adds the bearer token to SysAid requests. On a 401 it gets a fresh token and retries once.
/// </summary>
public sealed class SysAidAuthorizationHandler : DelegatingHandler
{
    private readonly ISysAidAccessTokenProvider _tokenProvider;

    public SysAidAuthorizationHandler(ISysAidAccessTokenProvider tokenProvider)
    {
        ArgumentNullException.ThrowIfNull(tokenProvider);
        _tokenProvider = tokenProvider;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        string token = await _tokenProvider.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        response.Dispose();
        _tokenProvider.Invalidate(token);
        string freshToken = await _tokenProvider.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", freshToken);
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
