using System.Net;
using System.Text.Json;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Helpers shared by the web UI API implementations.
/// </summary>
internal static class WebUiResults
{
    public static Result<T> Unsupported<T>(string what)
        => Result.Failure<T>(ErrorResponseCodes.NotSupported, $"{what} is not supported in WebUi mode.");

    public static Result<EntityDto> ToEntity(Result<JsonElement> result)
        => result.IsSuccess ? Result.Success(new EntityDto(result.Value)) : Result<EntityDto>.Failure(result.Error);

    /// <summary>
    /// The property of a successful response, or an upstream error when the response has another shape.
    /// </summary>
    public static Result<JsonElement> Property(Result<JsonElement> result, string name)
    {
        if (result.IsFailed)
        {
            return result;
        }

        return result.Value.ValueKind == JsonValueKind.Object && result.Value.TryGetProperty(name, out JsonElement value)
            ? Result.Success(value)
            : UnexpectedResponse<JsonElement>();
    }

    public static Result<T> UnexpectedResponse<T>()
        => Result.Failure<T>(ErrorResponseCodes.UpstreamUnavailable, "The SysAid web UI API returned a response in an unexpected format.");

    /// <summary>
    /// Plain text as the HTML paragraph the web UI editor sends.
    /// </summary>
    public static string Html(string text)
        => $"<p dir=\"ltr\">{WebUtility.HtmlEncode(text.ReplaceLineEndings("\n")).Replace("\n", "<br>", StringComparison.Ordinal)}</p>";

    /// <summary>
    /// A page of items that the web UI returns all at once.
    /// </summary>
    public static PageDto Slice(IReadOnlyList<JsonElement> all, int offset, int limit)
        => PageDto.Create(JsonSerializer.SerializeToElement(all.Skip(offset).Take(limit)), offset, limit, all.Count);
}
