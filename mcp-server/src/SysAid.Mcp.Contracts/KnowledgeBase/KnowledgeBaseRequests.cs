using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Contracts.KnowledgeBase;

/// <summary>
/// List knowledge base articles (<c>GET /kb-articles</c>).
/// </summary>
public sealed record ListKbArticlesQuery : IResultRequest<PageDto>
{
    public string? Query { get; init; }

    public bool? Publish { get; init; }

    public string? Category { get; init; }

    public string? SubCategory { get; init; }

    public string? ThirdLevelCategory { get; init; }

    public int Limit { get; init; } = PagingLimits.DefaultLimit;

    public int Offset { get; init; }
}

/// <summary>
/// Read one knowledge base article (<c>GET /kb-articles/{id}</c>).
/// </summary>
public sealed record GetKbArticleQuery : IResultRequest<EntityDto>
{
    public long Id { get; init; }
}

/// <summary>
/// Suggest knowledge base articles by title or category (<c>GET /kb-articles/suggest</c>).
/// </summary>
public sealed record SuggestKbArticlesQuery : IResultRequest<EntityDto>
{
    public string Query { get; init; } = string.Empty;

    public string? Category { get; init; }

    public int? Limit { get; init; }
}

/// <summary>
/// Create a knowledge base article (<c>POST /kb-articles</c>).
/// </summary>
public sealed record CreateKbArticleCommand : IResultRequest<EntityDto>
{
    public string Title { get; init; } = string.Empty;

    public string? Question { get; init; }

    public string Answer { get; init; } = string.Empty;

    public string? Category { get; init; }

    public string? SubCategory { get; init; }

    public string? ThirdLevelCategory { get; init; }

    public IReadOnlyList<string>? Keywords { get; init; }

    public bool? Publish { get; init; }

    public bool? EnableExpire { get; init; }

    public DateTimeOffset? ExpireDate { get; init; }
}
