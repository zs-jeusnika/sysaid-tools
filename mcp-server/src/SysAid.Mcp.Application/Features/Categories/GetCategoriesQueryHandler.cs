using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.Categories;

public sealed class GetCategoriesQueryHandler : IRequestHandler<GetCategoriesQuery, Result<EntityDto>>
{
    private readonly ICategoriesApi _api;

    public GetCategoriesQueryHandler(ICategoriesApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<EntityDto>> Handle(GetCategoriesQuery request, CancellationToken cancellationToken)
    {
        return await _api.GetAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
