using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.Users;

public sealed class SearchUsersQueryHandler : IRequestHandler<SearchUsersQuery, Result<PageDto>>
{
    private readonly IUsersApi _api;

    public SearchUsersQueryHandler(IUsersApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<PageDto>> Handle(SearchUsersQuery request, CancellationToken cancellationToken)
    {
        return await _api.SearchAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
