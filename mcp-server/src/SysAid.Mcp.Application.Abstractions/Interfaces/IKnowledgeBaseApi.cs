using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Abstractions.Interfaces;

/// <summary>
/// SysAid knowledge base endpoints, called as the configured SysAid user.
/// </summary>
public interface IKnowledgeBaseApi
{
    Task<Result<PageDto>> ListAsync(ListKbArticlesQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> GetAsync(GetKbArticleQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> SuggestAsync(SuggestKbArticlesQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> CreateAsync(CreateKbArticleCommand command, CancellationToken cancellationToken);
}
