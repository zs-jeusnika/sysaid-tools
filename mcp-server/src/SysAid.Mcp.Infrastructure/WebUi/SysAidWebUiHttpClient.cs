using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Sends requests to the SysAid Spaces web UI API with the signed-in session and turns responses into results.
/// A rejected session is renewed once. Error details are limited to the status and SysAid's reference id;
/// free-form SysAid messages are never returned, and a reference id that overlaps the session cookies is left out.
/// </summary>
public sealed partial class SysAidWebUiHttpClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly WebUiSessionManager _sessions;
    private readonly ILogger<SysAidWebUiHttpClient> _logger;

    public SysAidWebUiHttpClient(HttpClient httpClient, WebUiSessionManager sessions, ILogger<SysAidWebUiHttpClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(logger);
        _httpClient = httpClient;
        _sessions = sessions;
        _logger = logger;
    }

    /// <summary>
    /// Tells whether <paramref name="text"/> overlaps the session cookies: contains any cookie name or value, or is contained in one.
    /// </summary>
    public bool OverlapsSessionCookie(string text) => _sessions.OverlapsSession(text);

    public Task<Result<JsonElement>> GetAsync(string path, QueryString? query, CancellationToken cancellationToken)
        => SendAsync(HttpMethod.Get, query?.AppendTo(path) ?? path, body: null, cancellationToken);

    public async Task<Result<JsonElement>> SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(method);
        string? json = body is null ? null : JsonSerializer.Serialize(body, SerializerOptions);
        for (int attempt = 1; ; attempt++)
        {
            Result<WebUiSession> session = await _sessions.GetSessionAsync(cancellationToken).ConfigureAwait(false);
            if (session.IsFailed)
            {
                return Result<JsonElement>.Failure(session.Error);
            }

            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", session.Value.CookieHeader);
            if (json is not null)
            {
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            try
            {
                using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
                string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                LogResponse(method.Method, path, (int)response.StatusCode);

                if (IsSignedOut(response))
                {
                    _sessions.Invalidate(session.Value);
                    if (attempt == 1)
                    {
                        LogSessionRejected();
                        continue;
                    }

                    return Result.Failure<JsonElement>(
                        ErrorResponseCodes.SignInRequired,
                        "SysAid did not accept the web UI session, even after signing in again. Call the tool again to sign in.");
                }

                if (!response.IsSuccessStatusCode)
                {
                    return Result<JsonElement>.Failure(MapError(response.StatusCode, content, session.Value));
                }

                using JsonDocument document = JsonDocument.Parse(string.IsNullOrWhiteSpace(content) ? "null" : content);
                return Result.Success(document.RootElement.Clone());
            }
            catch (JsonException)
            {
                return Result.Failure<JsonElement>(ErrorResponseCodes.UpstreamUnavailable, "The SysAid web UI API returned a response that is not valid JSON.");
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                LogUnreachable(ex, method.Method, path);
                return Result.Failure<JsonElement>(ErrorResponseCodes.UpstreamUnavailable, "SysAid could not be reached or did not answer in time.");
            }
        }
    }

    // A redirect, a 401 or a web page (the login) instead of data means the session is no longer valid.
    private static bool IsSignedOut(HttpResponseMessage response)
        => (int)response.StatusCode is >= 300 and < 400
            || response.StatusCode == HttpStatusCode.Unauthorized
            || (response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType is "text/html");

    private static Error MapError(HttpStatusCode statusCode, string content, WebUiSession session)
    {
        int status = (int)statusCode;
        string? message = ReadMessage(content);
        string? reference = message is null ? null : ReferenceId().Match(message) is { Success: true } match ? match.Groups[1].Value : null;
        if (reference is not null && session.Overlaps(reference))
        {
            reference = null;
        }

        string detail = reference is null ? $"SysAid returned {status}." : $"SysAid returned {status} (reference {reference}).";

        return statusCode switch
        {
            HttpStatusCode.Forbidden => new Error(
                ErrorResponseCodes.PermissionDenied,
                "The signed-in SysAid user is not allowed to do this, or the session is no longer valid.",
                detail),
            HttpStatusCode.NotFound => new Error(ErrorResponseCodes.ResourceNotFound, "SysAid did not find the resource.", detail),
            HttpStatusCode.Conflict => new Error(ErrorResponseCodes.ResourceConflict, "SysAid reported a conflict. Read the record again and retry.", detail),
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => new Error(
                ErrorResponseCodes.RequestRejected,
                "SysAid rejected the request content. Its message is not passed on, as it may echo request headers; check the tool's WebUi notes for the supported fields.",
                detail),
            _ when status >= 500 => new Error(
                ErrorResponseCodes.UpstreamUnavailable,
                "SysAid failed to handle the request. The web UI API answers this way to server errors, to request content it cannot use, and possibly to an expired session.",
                detail),
            _ => new Error(ErrorResponseCodes.RequestRejected, "SysAid rejected the request.", detail),
        };
    }

    private static string? ReadMessage(string content)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(content);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("message", out JsonElement message)
                && message.ValueKind == JsonValueKind.String
                ? message.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"reference ([0-9A-Fa-f-]{8,64})")]
    private static partial Regex ReferenceId();

    [LoggerMessage(Level = LogLevel.Debug, Message = "SysAid web UI {Method} {Path} returned {StatusCode}.")]
    private partial void LogResponse(string method, string path, int statusCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "SysAid rejected the web UI session; signing in again.")]
    private partial void LogSessionRejected();

    [LoggerMessage(Level = LogLevel.Warning, Message = "SysAid web UI {Method} {Path} could not be completed.")]
    private partial void LogUnreachable(Exception exception, string method, string path);
}
