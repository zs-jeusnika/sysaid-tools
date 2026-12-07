using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Keeps the web UI session in memory. Signs in silently first; when the user has to sign in, a browser window opens
/// and tool calls wait for it a limited time, returning <c>authentication.sign.in.required</c> meanwhile.
/// </summary>
public sealed partial class WebUiSessionManager : IDisposable
{
    public const string SessionCheckClientName = "SysAidWebUiSessionCheck";

    private const string CompleteSignIn = "Sign-in required: complete the SysAid sign-in in the browser window that was opened, then call the tool again.";

    private readonly IWebUiSessionProvider _provider;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SysAidWebUiOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<WebUiSessionManager> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private WebUiSession? _session;
    private WebUiSession? _lastSession;
    private Task<Result<WebUiSession>>? _interactiveSignIn;

    public WebUiSessionManager(
        IWebUiSessionProvider provider,
        IHttpClientFactory httpClientFactory,
        IOptions<SysAidWebUiOptions> options,
        TimeProvider timeProvider,
        ILogger<WebUiSessionManager> logger)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        _provider = provider;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Returns the current session, signing in first when there is none.
    /// </summary>
    public async Task<Result<WebUiSession>> GetSessionAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_session is not null)
            {
                return Result.Success(_session);
            }

            if (_interactiveSignIn is null)
            {
                Result<WebUiSession> silent = await _provider.SignInSilentlyAsync(cancellationToken).ConfigureAwait(false);
                if (silent.IsFailed && silent.Error.Code != ErrorResponseCodes.SignInRequired)
                {
                    return silent;
                }

                if (silent.IsSuccess)
                {
                    Result<WebUiSession> accepted = await AcceptAsync(silent.Value, cancellationToken).ConfigureAwait(false);
                    if (accepted.IsSuccess || accepted.Error.Code != ErrorResponseCodes.SignInRequired)
                    {
                        return accepted;
                    }
                }

                LogInteractiveSignIn();
                _interactiveSignIn = _provider.SignInInteractivelyAsync(_shutdown.Token);
            }

            return await AwaitInteractiveSignInAsync(_interactiveSignIn, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Drops <paramref name="session"/> after SysAid rejected it, so the next call signs in again.
    /// </summary>
    public void Invalidate(WebUiSession session) => Interlocked.CompareExchange(ref _session, null, session);

    /// <summary>
    /// Tells whether <paramref name="text"/> overlaps the cookies of the latest session.
    /// </summary>
    public bool OverlapsSession(string text) => Volatile.Read(ref _lastSession)?.Overlaps(text) ?? false;

    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _gate.Dispose();
    }

    private async Task<Result<WebUiSession>> AwaitInteractiveSignInAsync(Task<Result<WebUiSession>> signIn, CancellationToken cancellationToken)
    {
        try
        {
            await signIn.WaitAsync(_options.SignInWait, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, CompleteSignIn);
        }

        _interactiveSignIn = null;
        Result<WebUiSession> result = await signIn.ConfigureAwait(false);
        return result.IsSuccess ? await AcceptAsync(result.Value, cancellationToken).ConfigureAwait(false) : result;
    }

    // The session is used only after SysAid confirms it.
    private async Task<Result<WebUiSession>> AcceptAsync(WebUiSession session, CancellationToken cancellationToken)
    {
        Volatile.Write(ref _lastSession, session);
        Result<bool> authenticated = await IsAuthenticatedAsync(session, cancellationToken).ConfigureAwait(false);
        if (authenticated.IsFailed)
        {
            return Result<WebUiSession>.Failure(authenticated.Error);
        }

        if (!authenticated.Value)
        {
            return Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, "SysAid did not accept the browser session. Call the tool again to sign in.");
        }

        _session = session;
        return Result.Success(session);
    }

    private async Task<Result<bool>> IsAuthenticatedAsync(WebUiSession session, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "authentication/isAuthenticated");
        request.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        try
        {
            using HttpResponseMessage response = await _httpClientFactory.CreateClient(SessionCheckClientName)
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType is "text/html")
            {
                return Result.Success(false);
            }

            string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument document = JsonDocument.Parse(string.IsNullOrWhiteSpace(content) ? "null" : content);
            return Result.Success(document.RootElement.ValueKind == JsonValueKind.True);
        }
        catch (JsonException)
        {
            return Result.Success(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return Result.Failure<bool>(ErrorResponseCodes.UpstreamUnavailable, "SysAid could not be reached or did not answer in time.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SysAid web UI needs an interactive sign-in; opening a browser window.")]
    private partial void LogInteractiveSignIn();
}
