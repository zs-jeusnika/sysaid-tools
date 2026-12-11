using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Contracts.Users;

/// <summary>
/// Search Agents and End Users together (<c>GET /users/search</c>).
/// </summary>
public sealed record SearchUsersQuery : IResultRequest<PageDto>
{
    public string Query { get; init; } = string.Empty;

    /// <summary><c>agent</c> or <c>end-user</c>; both when null.</summary>
    public string? UserType { get; init; }

    public int Limit { get; init; } = PagingLimits.DefaultLimit;

    public int Offset { get; init; }
}

/// <summary>
/// List End Users or Agents (<c>GET /end-users</c>, <c>GET /agents</c>).
/// </summary>
public sealed record ListUsersQuery : IResultRequest<PageDto>
{
    public UserKind Kind { get; init; }

    public string? Query { get; init; }

    public bool? IsDisabled { get; init; }

    public IReadOnlyList<string>? Expand { get; init; }

    public int Limit { get; init; } = PagingLimits.DefaultLimit;

    public int Offset { get; init; }
}

/// <summary>
/// Read one End User or Agent (<c>GET /end-users/{id}</c>, <c>GET /agents/{id}</c>).
/// </summary>
public sealed record GetUserQuery : IResultRequest<EntityDto>
{
    public UserKind Kind { get; init; }

    public long Id { get; init; }

    public IReadOnlyList<string>? Expand { get; init; }
}
