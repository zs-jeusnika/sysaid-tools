using System.Text.Json;

namespace SysAid.Mcp.Contracts.Common;

/// <summary>
/// One page of a SysAid list. <see cref="NextOffset"/> is the offset of the next page, or null on the last page.
/// </summary>
public sealed record PageDto(JsonElement Items, int Offset, int Limit, int? Total, bool HasMore, int? NextOffset)
{
    /// <summary>
    /// Builds a page from the returned items. An empty page is the last one; without a total, a full page means there may be more.
    /// </summary>
    public static PageDto Create(JsonElement items, int offset, int limit, int? total)
    {
        int count = items.ValueKind == JsonValueKind.Array ? items.GetArrayLength() : 0;
        bool hasMore = count > 0 && (total is { } knownTotal ? offset + count < knownTotal : count >= limit);
        return new PageDto(items, offset, limit, total, hasMore, hasMore ? offset + count : null);
    }
}
