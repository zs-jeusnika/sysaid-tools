using System.Text.Json;
using ModelContextProtocol.Protocol;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Tools.Common;

/// <summary>
/// Turns a <see cref="Result{T}"/> into an MCP tool result: the value as JSON, or an error result with the error code and message.
/// </summary>
public static class ToolResults
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static CallToolResult ToToolResult<T>(this Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailed)
        {
            Error error = result.Error;
            string text = error.MoreInformation is null
                ? $"{error.Code}: {error.Message}"
                : $"{error.Code}: {error.Message} {error.MoreInformation}";
            return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = text }] };
        }

        return new CallToolResult { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(result.Value, SerializerOptions) }] };
    }
}
