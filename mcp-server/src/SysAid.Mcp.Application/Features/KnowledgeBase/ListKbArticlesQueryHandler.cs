using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.KnowledgeBase;

public sealed class ListKbArticlesQueryHandler : IRequestHandler<ListKbArticlesQuery, Result<PageDto>>
{
    private readonly IKnowledgeBaseApi _api;

    public ListKbArticlesQueryHandler(IKnowledgeBaseApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<PageDto>> Handle(ListKbArticlesQuery request, CancellationToken cancellationToken)
    {
        return await _api.ListAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
