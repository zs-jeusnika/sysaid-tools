using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// The knowledge base has no known web UI API calls, so every operation is unsupported.
/// </summary>
public sealed class WebUiKnowledgeBaseApi : IKnowledgeBaseApi
{
    private const string KnowledgeBase = "The knowledge base";

    public Task<Result<PageDto>> ListAsync(ListKbArticlesQuery query, CancellationToken cancellationToken)
        => Task.FromResult(WebUiResults.Unsupported<PageDto>(KnowledgeBase));

    public Task<Result<EntityDto>> GetAsync(GetKbArticleQuery query, CancellationToken cancellationToken)
        => Task.FromResult(WebUiResults.Unsupported<EntityDto>(KnowledgeBase));

    public Task<Result<EntityDto>> SuggestAsync(SuggestKbArticlesQuery query, CancellationToken cancellationToken)
        => Task.FromResult(WebUiResults.Unsupported<EntityDto>(KnowledgeBase));

    public Task<Result<EntityDto>> CreateAsync(CreateKbArticleCommand command, CancellationToken cancellationToken)
        => Task.FromResult(WebUiResults.Unsupported<EntityDto>(KnowledgeBase));
}
