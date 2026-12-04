using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.KnowledgeBase;

public sealed class GetKbArticleQueryHandler : IRequestHandler<GetKbArticleQuery, Result<EntityDto>>
{
    private readonly IKnowledgeBaseApi _api;

    public GetKbArticleQueryHandler(IKnowledgeBaseApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<EntityDto>> Handle(GetKbArticleQuery request, CancellationToken cancellationToken)
    {
        return await _api.GetAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
