using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Keeps the web UI session in memory and shares one sign-in between concurrent tool calls.
/// An unused profile opens the browser window right away; later sign-ins run hidden and open the window only when the
/// hidden browser saw a sign-in page waiting for the user. Each call waits a bounded time and returns meanwhile
/// <c>authentication.sign.in.required</c> (window open) or <c>upstream.unavailable</c> (hidden sign-in still running).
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
    private readonly Lock _sync = new();
    private readonly CancellationTokenSource _shutdown = new();
    private WebUiSession? _session;
    private Task<Result<WebUiSession>>? _silentSignIn;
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
        Task<Result<WebUiSession>>? silent;
        lock (_sync)
        {
            if (_session is not null)
            {
                return Result.Success(_session);
            }

            if (_silentSignIn is null && _interactiveSignIn is null)
            {
                if (_provider.IsFirstUse)
                {
                    LogFirstSignIn();
                    StartInteractiveSignIn();
                }
                else
                {
                    _silentSignIn = Task.Run(SignInSilentlyAsync, CancellationToken.None);
                }
            }

            silent = _silentSignIn;
        }

        if (silent is not null)
        {
            Result<WebUiSession>? result = await WaitAsync(silent, _options.SilentSignInTimeout, cancellationToken).ConfigureAwait(false);
            if (result is null)
            {
                return Result.Failure<WebUiSession>(
                    ErrorResponseCodes.UpstreamUnavailable,
                    "Signing in to SysAid in the background is taking longer than expected; SysAid or the sign-in service may be slow or unreachable. Call the tool again.");
            }

            if (result.IsSuccess || result.Error.Code != ErrorResponseCodes.SignInRequired)
            {
                return result;
            }
        }

        Task<Result<WebUiSession>>? interactive;
        lock (_sync)
        {
            if (_session is not null)
            {
                return Result.Success(_session);
            }

            interactive = _interactiveSignIn;
        }

        if (interactive is null)
        {
            return Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, "The SysAid sign-in did not complete. Call the tool again to sign in.");
        }

        Result<WebUiSession>? completed = await WaitAsync(interactive, _options.SignInWait, cancellationToken).ConfigureAwait(false);
        if (completed is null)
        {
            return Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, CompleteSignIn);
        }

        // The first call to see the outcome clears it, so a failed sign-in is reported once and the next call starts over.
        lock (_sync)
        {
            if (ReferenceEquals(_interactiveSignIn, interactive))
            {
                _interactiveSignIn = null;
            }
        }

        return completed;
    }

    /// <summary>
    /// Drops <paramref name="session"/> after SysAid rejected it, so the next call signs in again.
    /// </summary>
    public void Invalidate(WebUiSession session)
    {
        lock (_sync)
        {
            if (ReferenceEquals(_session, session))
            {
                _session = null;
            }
        }
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    private async Task<Result<WebUiSession>?> WaitAsync(Task<Result<WebUiSession>> signIn, TimeSpan wait, CancellationToken cancellationToken)
    {
        try
        {
            return await signIn.WaitAsync(wait, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    // Runs on its own task, so _silentSignIn is set before this clears it.
    private async Task<Result<WebUiSession>> SignInSilentlyAsync()
    {
        Result<WebUiSession> result = Result.Failure<WebUiSession>(ErrorResponseCodes.UpstreamUnavailable, "The SysAid sign-in failed.");
        try
        {
            result = await _provider.SignInSilentlyAsync(_shutdown.Token).ConfigureAwait(false);
            return result.IsSuccess ? await AcceptAsync(result.Value, _shutdown.Token).ConfigureAwait(false) : result;
        }
        finally
        {
            lock (_sync)
            {
                _silentSignIn = null;
                if (result.IsFailed && result.Error.Code == ErrorResponseCodes.SignInRequired)
                {
                    LogInteractiveSignIn();
                    StartInteractiveSignIn();
                }
            }
        }
    }

    private async Task<Result<WebUiSession>> SignInInteractivelyAsync()
    {
        Result<WebUiSession> result = await _provider.SignInInteractivelyAsync(_shutdown.Token).ConfigureAwait(false);
        return result.IsSuccess ? await AcceptAsync(result.Value, _shutdown.Token).ConfigureAwait(false) : result;
    }

    private void StartInteractiveSignIn() => _interactiveSignIn = Task.Run(SignInInteractivelyAsync, CancellationToken.None);

    // The session is used only after SysAid confirms it.
    private async Task<Result<WebUiSession>> AcceptAsync(WebUiSession session, CancellationToken cancellationToken)
    {
        Result<bool> authenticated = await IsAuthenticatedAsync(session, cancellationToken).ConfigureAwait(false);
        if (authenticated.IsFailed)
        {
            return Result<WebUiSession>.Failure(authenticated.Error);
        }

        if (!authenticated.Value)
        {
            return Result.Failure<WebUiSession>(ErrorResponseCodes.AuthenticationFailed, "SysAid did not accept the session from the browser. Call the tool again.");
        }

        lock (_sync)
        {
            _session = session;
        }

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

    [LoggerMessage(Level = LogLevel.Information, Message = "No SysAid sign-in saved in the browser profile yet; opening a browser window.")]
    private partial void LogFirstSignIn();

    [LoggerMessage(Level = LogLevel.Information, Message = "SysAid web UI needs an interactive sign-in; opening a browser window.")]
    private partial void LogInteractiveSignIn();
}
