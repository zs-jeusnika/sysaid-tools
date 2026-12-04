using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.SysAid;

/// <summary>
/// Sends requests to the SysAid API and turns responses into results, with SysAid's error message kept.
/// </summary>
public sealed partial class SysAidHttpClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger<SysAidHttpClient> _logger;

    public SysAidHttpClient(HttpClient httpClient, ILogger<SysAidHttpClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(logger);
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<Result<EntityDto>> GetEntityAsync(string path, QueryString? query, CancellationToken cancellationToken)
    {
        Result<JsonElement> result = await SendAsync(HttpMethod.Get, path, query, body: null, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Result.Success(new EntityDto(result.Value)) : Result<EntityDto>.Failure(result.Error);
    }

    public async Task<Result<EntityDto>> SendEntityAsync(HttpMethod method, string path, QueryString? query, object body, CancellationToken cancellationToken)
    {
        Result<JsonElement> result = await SendAsync(method, path, query, body, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Result.Success(new EntityDto(result.Value)) : Result<EntityDto>.Failure(result.Error);
    }

    /// <summary>
    /// Reads one page. SysAid returns either <c>{limit, offset, total, data}</c> or a bare array without a total.
    /// </summary>
    public async Task<Result<PageDto>> GetPageAsync(string path, QueryString query, int offset, int limit, CancellationToken cancellationToken)
    {
        Result<JsonElement> result = await SendAsync(HttpMethod.Get, path, query, body: null, cancellationToken).ConfigureAwait(false);
        if (result.IsFailed)
        {
            return Result<PageDto>.Failure(result.Error);
        }

        JsonElement body = result.Value;
        if (body.ValueKind == JsonValueKind.Array)
        {
            return Result.Success(PageDto.Create(body, offset, limit, total: null));
        }

        if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("data", out JsonElement items))
        {
            int? total = body.TryGetProperty("total", out JsonElement totalElement) && totalElement.TryGetInt32(out int value) ? value : null;
            return Result.Success(PageDto.Create(items, offset, limit, total));
        }

        return Result.Failure<PageDto>(ErrorResponseCodes.UpstreamUnavailable, "SysAid returned a list response in an unexpected format.");
    }

    private static JsonElement ParseBody(string content)
    {
        using JsonDocument document = JsonDocument.Parse(string.IsNullOrWhiteSpace(content) ? "{}" : content);
        return document.RootElement.Clone();
    }

    private static Error MapError(HttpStatusCode statusCode, string content)
    {
        int status = (int)statusCode;
        string? sysAidMessage = ReadErrorMessage(content);
        string detail = sysAidMessage is null ? $"SysAid returned {status}." : $"SysAid returned {status}: {sysAidMessage}";

        return statusCode switch
        {
            HttpStatusCode.Unauthorized => new Error(
                ErrorResponseCodes.AuthenticationFailed,
                "SysAid rejected the request as unauthorized even with a fresh token. The credentials may be revoked, or the user may lack access (SysAid answers knowledge base list requests from non-administrators with 401).",
                detail),
            HttpStatusCode.Forbidden => new Error(
                ErrorResponseCodes.PermissionDenied,
                "The SysAid user of these API credentials is not allowed to do this.",
                detail),
            HttpStatusCode.NotFound => new Error(ErrorResponseCodes.ResourceNotFound, "SysAid did not find the resource.", detail),
            HttpStatusCode.Conflict => new Error(
                ErrorResponseCodes.ResourceConflict,
                "SysAid reported a conflict. If the entity changed since it was read, read it again and retry with its current version.",
                detail),
            HttpStatusCode.TooManyRequests => new Error(
                ErrorResponseCodes.LimitReached,
                "SysAid rate limit reached (1000 requests per 5 minutes). Wait before retrying.",
                detail),
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => new Error(ErrorResponseCodes.RequestRejected, "SysAid rejected the request.", detail),
            _ when status >= 500 => new Error(ErrorResponseCodes.UpstreamUnavailable, "SysAid failed to handle the request.", detail),
            _ => new Error(ErrorResponseCodes.RequestRejected, "SysAid rejected the request.", detail),
        };
    }

    private static string? ReadErrorMessage(string content)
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

    private async Task<Result<JsonElement>> SendAsync(HttpMethod method, string path, QueryString? query, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, query?.AppendTo(path) ?? path);
        if (body is not null)
        {
            // StringContent can be sent again when the authorization handler retries after a 401.
            request.Content = new StringContent(JsonSerializer.Serialize(body, SerializerOptions), Encoding.UTF8, "application/json");
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            LogResponse(method.Method, path, (int)response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                return Result<JsonElement>.Failure(MapError(response.StatusCode, content));
            }

            return Result.Success(ParseBody(content));
        }
        catch (SysAidAccessTokenException ex)
        {
            return Result.Failure<JsonElement>(ex.Code, ex.Message);
        }
        catch (JsonException)
        {
            return Result.Failure<JsonElement>(ErrorResponseCodes.UpstreamUnavailable, "SysAid returned a response that is not valid JSON.");
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnreachable(ex, method.Method, path);
            return Result.Failure<JsonElement>(ErrorResponseCodes.UpstreamUnavailable, "SysAid could not be reached or did not answer in time.");
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "SysAid {Method} {Path} returned {StatusCode}.")]
    private partial void LogResponse(string method, string path, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SysAid {Method} {Path} could not be completed.")]
    private partial void LogUnreachable(Exception exception, string method, string path);
}
