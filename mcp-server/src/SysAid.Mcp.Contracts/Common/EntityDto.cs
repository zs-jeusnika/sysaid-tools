using System.Text.Json;

namespace SysAid.Mcp.Contracts.Common;

/// <summary>
/// A SysAid response body, passed on as returned by the SysAid API.
/// </summary>
public sealed record EntityDto(JsonElement Data);
