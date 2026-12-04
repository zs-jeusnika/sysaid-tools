using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.Users;

public sealed class GetUserQueryHandler : IRequestHandler<GetUserQuery, Result<EntityDto>>
{
    private readonly IUsersApi _api;

    public GetUserQueryHandler(IUsersApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<EntityDto>> Handle(GetUserQuery request, CancellationToken cancellationToken)
    {
        return await _api.GetAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
