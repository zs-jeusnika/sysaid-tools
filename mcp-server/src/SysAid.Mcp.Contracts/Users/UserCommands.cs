using System.Text.Json;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Contracts.Users;

/// <summary>
/// Create an End User or Agent (<c>POST /end-users</c>, <c>POST /agents</c>).
/// </summary>
public sealed record CreateUserCommand : IResultRequest<EntityDto>
{
    public UserKind Kind { get; init; }

    public IReadOnlyDictionary<string, JsonElement> Fields { get; init; } = new Dictionary<string, JsonElement>();

    public bool? SendPasswordNotification { get; init; }
}

/// <summary>
/// Update an End User or Agent (<c>PATCH /end-users/{id}</c>, <c>PATCH /agents/{id}</c>) at the version last read.
/// </summary>
public sealed record UpdateUserCommand : IResultRequest<EntityDto>
{
    public UserKind Kind { get; init; }

    public long Id { get; init; }

    public int Version { get; init; }

    public IReadOnlyDictionary<string, JsonElement> Fields { get; init; } = new Dictionary<string, JsonElement>();
}
