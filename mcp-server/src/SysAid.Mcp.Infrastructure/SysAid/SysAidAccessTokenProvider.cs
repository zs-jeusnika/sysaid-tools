using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Contracts;

namespace SysAid.Mcp.Infrastructure.SysAid;

/// <summary>
/// Gets access tokens with the user's client id and secret (<c>POST /access-tokens</c>) and caches them until shortly before they expire.
/// </summary>
public sealed partial class SysAidAccessTokenProvider : ISysAidAccessTokenProvider, IDisposable
{
    public const string HttpClientName = "SysAid.AccessTokens";

    private static readonly TimeSpan ExpirySkew = TimeSpan.FromSeconds(60);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<SysAidOptions> _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SysAidAccessTokenProvider> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private string? _token;
    private DateTimeOffset _refreshAt;

    public SysAidAccessTokenProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<SysAidOptions> options,
        TimeProvider timeProvider,
        ILogger<SysAidAccessTokenProvider> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClientFactory = httpClientFactory;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async ValueTask<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        if (TryGetCachedToken(out string? cached))
        {
            return cached;
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (TryGetCachedToken(out cached))
            {
                return cached;
            }

            AccessTokenResponse response = await RequestTokenAsync(cancellationToken).ConfigureAwait(false);
            TimeSpan lifetime = TimeSpan.FromSeconds(Math.Max(response.ExpiresIn, 0));
            _refreshAt = _timeProvider.GetUtcNow() + (lifetime > ExpirySkew * 2 ? lifetime - ExpirySkew : lifetime / 2);
            _token = response.Token;
            LogTokenIssued(response.ExpiresIn);
            return response.Token!;
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Invalidate(string rejectedToken)
    {
        _lock.Wait();
        try
        {
            if (_token == rejectedToken)
            {
                _token = null;
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _lock.Dispose();

    private bool TryGetCachedToken([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? token)
    {
        token = _token;
        return token is not null && _timeProvider.GetUtcNow() < _refreshAt;
    }

    private async Task<AccessTokenResponse> RequestTokenAsync(CancellationToken cancellationToken)
    {
        SysAidOptions options = _options.Value;
        HttpClient client = _httpClientFactory.CreateClient(HttpClientName);

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.ResolveBaseUrl(), "access-tokens"));
        request.Headers.Add("x-sysaid-accountid", options.AccountId);
        request.Content = JsonContent.Create(new { clientId = options.ClientId, clientSecret = options.ClientSecret });

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new SysAidAccessTokenException(ErrorResponseCodes.UpstreamUnavailable, "SysAid could not be reached to get an access token.", ex);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                LogTokenRejected((int)response.StatusCode);
                throw new SysAidAccessTokenException(
                    ErrorResponseCodes.AuthenticationFailed,
                    $"SysAid rejected the API credentials ({(int)response.StatusCode}). Check SysAid:AccountId, SysAid:ClientId and SysAid:ClientSecret.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new SysAidAccessTokenException(
                    ErrorResponseCodes.UpstreamUnavailable,
                    $"SysAid returned {(int)response.StatusCode} when asked for an access token.");
            }

            AccessTokenResponse? body;
            try
            {
                body = await response.Content.ReadFromJsonAsync<AccessTokenResponse>(cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException ex)
            {
                throw new SysAidAccessTokenException(ErrorResponseCodes.UpstreamUnavailable, "SysAid returned an unreadable access token response.", ex);
            }

            if (string.IsNullOrEmpty(body?.Token))
            {
                throw new SysAidAccessTokenException(ErrorResponseCodes.UpstreamUnavailable, "SysAid returned no access token.");
            }

            return body;
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Got a SysAid access token that expires in {ExpiresIn} seconds.")]
    private partial void LogTokenIssued(int expiresIn);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SysAid rejected the API credentials with status {StatusCode}.")]
    private partial void LogTokenRejected(int statusCode);

    private sealed record AccessTokenResponse(string? Token, string? TokenType, int ExpiresIn);
}
