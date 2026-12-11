using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Contracts.ServiceRecords;

/// <summary>
/// Search service records (<c>GET /service-records/search</c>).
/// </summary>
public sealed record ListServiceRecordsQuery : IResultRequest<PageDto>
{
    public string? Query { get; init; }

    public IReadOnlyList<string>? Fields { get; init; }

    public IReadOnlyList<string>? SrTypes { get; init; }

    /// <summary><c>open</c>, <c>closed</c> or <c>ignore</c>.</summary>
    public string? StatusClass { get; init; }

    /// <summary>Field id to value id(s), e.g. <c>status</c> to <c>4,5</c>.</summary>
    public IReadOnlyDictionary<string, string>? Filters { get; init; }

    public IReadOnlyList<string>? SortBy { get; init; }

    /// <summary><c>asc</c> or <c>desc</c>.</summary>
    public string? SortDirection { get; init; }

    public IReadOnlyList<string>? Expand { get; init; }

    public int Limit { get; init; } = PagingLimits.DefaultLimit;

    public int Offset { get; init; }
}

/// <summary>
/// Read one service record (<c>GET /service-records/{id}</c>).
/// </summary>
public sealed record GetServiceRecordQuery : IResultRequest<EntityDto>
{
    public long Id { get; init; }

    public IReadOnlyList<string>? Fields { get; init; }

    public IReadOnlyList<string>? Expand { get; init; }
}

/// <summary>
/// Read the notes of a service record (<c>GET /service-records/{id}/notes</c>).
/// </summary>
public sealed record ListServiceRecordNotesQuery : IResultRequest<PageDto>
{
    public long Id { get; init; }

    public int Limit { get; init; } = PagingLimits.DefaultLimit;

    public int Offset { get; init; }
}
