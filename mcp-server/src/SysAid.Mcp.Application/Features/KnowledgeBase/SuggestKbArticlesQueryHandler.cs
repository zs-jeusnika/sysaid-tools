using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.KnowledgeBase;

public sealed class SuggestKbArticlesQueryHandler : IRequestHandler<SuggestKbArticlesQuery, Result<EntityDto>>
{
    private readonly IKnowledgeBaseApi _api;

    public SuggestKbArticlesQueryHandler(IKnowledgeBaseApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<EntityDto>> Handle(SuggestKbArticlesQuery request, CancellationToken cancellationToken)
    {
        return await _api.SuggestAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
