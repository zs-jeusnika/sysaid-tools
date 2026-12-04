using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.Users;

public sealed class ListUsersQueryHandler : IRequestHandler<ListUsersQuery, Result<PageDto>>
{
    private readonly IUsersApi _api;

    public ListUsersQueryHandler(IUsersApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<PageDto>> Handle(ListUsersQuery request, CancellationToken cancellationToken)
    {
        return await _api.ListAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
