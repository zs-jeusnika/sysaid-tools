using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Sends requests to the SysAid Spaces web UI API and turns responses into results.
/// Error details are limited to the status, SysAid's reference id and validation messages that do not contain the session cookie.
/// </summary>
public sealed partial class SysAidWebUiHttpClient
{
    // Cookie values this long are session tokens; shorter ones (e.g. a language) are no secret.
    private const int MinSecretLength = 8;

    private const string SessionHint = "The web UI session may have expired: sign in to SysAid in a browser and supply a fresh session cookie.";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger<SysAidWebUiHttpClient> _logger;
    private readonly IReadOnlyList<string> _secrets;

    public SysAidWebUiHttpClient(HttpClient httpClient, IOptions<SysAidWebUiOptions> options, ILogger<SysAidWebUiHttpClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _httpClient = httpClient;
        _logger = logger;
        _secrets = SecretsOf(options.Value.SessionCookie);
    }

    public Task<Result<JsonElement>> GetAsync(string path, QueryString? query, CancellationToken cancellationToken)
        => SendAsync(HttpMethod.Get, query?.AppendTo(path) ?? path, body: null, cancellationToken);

    public async Task<Result<JsonElement>> SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(method);
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(JsonSerializer.Serialize(body, SerializerOptions), Encoding.UTF8, "application/json");
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            LogResponse(method.Method, path, (int)response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                return Result<JsonElement>.Failure(MapError(response.StatusCode, content, _secrets));
            }

            // A login page instead of JSON means the session is no longer valid.
            if (response.Content.Headers.ContentType?.MediaType is "text/html")
            {
                return Result.Failure<JsonElement>(ErrorResponseCodes.AuthenticationFailed, "SysAid answered with a web page instead of data. " + SessionHint);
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

    private static IReadOnlyList<string> SecretsOf(string cookie)
        => cookie.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair[(pair.IndexOf('=', StringComparison.Ordinal) + 1)..].Trim())
            .Where(value => value.Length >= MinSecretLength)
            .Append(cookie)
            .Where(secret => secret.Length > 0)
            .ToList();

    private static Error MapError(HttpStatusCode statusCode, string content, IReadOnlyList<string> secrets)
    {
        int status = (int)statusCode;
        string? message = ReadMessage(content);
        string? reference = message is null ? null : ReferenceId().Match(message) is { Success: true } match ? match.Groups[1].Value : null;
        if (message is not null && secrets.Any(secret => message.Contains(secret, StringComparison.Ordinal)))
        {
            message = "[message withheld: it contains the session cookie]";
        }

        string detail = reference is null ? $"SysAid returned {status}." : $"SysAid returned {status} (reference {reference}).";

        return statusCode switch
        {
            _ when status is >= 300 and < 400 => new Error(ErrorResponseCodes.AuthenticationFailed, "SysAid redirected the request, probably to its login. " + SessionHint, detail),
            HttpStatusCode.Unauthorized => new Error(ErrorResponseCodes.AuthenticationFailed, "SysAid did not accept the web UI session. " + SessionHint, detail),
            HttpStatusCode.Forbidden => new Error(
                ErrorResponseCodes.PermissionDenied,
                "The signed-in SysAid user is not allowed to do this, or the session is no longer valid.",
                detail),
            HttpStatusCode.NotFound => new Error(ErrorResponseCodes.ResourceNotFound, "SysAid did not find the resource.", detail),
            HttpStatusCode.Conflict => new Error(ErrorResponseCodes.ResourceConflict, "SysAid reported a conflict. Read the record again and retry.", detail),

            // Spring validation messages name the rejected field; messages echoing the cookie were withheld above.
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => new Error(
                ErrorResponseCodes.RequestRejected,
                "SysAid rejected the request.",
                message is null ? detail : $"{detail} {message}"),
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "SysAid web UI {Method} {Path} could not be completed.")]
    private partial void LogUnreachable(Exception exception, string method, string path);
}
