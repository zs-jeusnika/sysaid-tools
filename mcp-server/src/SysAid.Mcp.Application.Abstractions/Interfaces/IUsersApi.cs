using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.Users;

namespace SysAid.Mcp.Application.Abstractions.Interfaces;

/// <summary>
/// SysAid End User, Agent and user search endpoints, called as the configured SysAid user.
/// </summary>
public interface IUsersApi
{
    Task<Result<PageDto>> SearchAsync(SearchUsersQuery query, CancellationToken cancellationToken);

    Task<Result<PageDto>> ListAsync(ListUsersQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> GetAsync(GetUserQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> CreateAsync(CreateUserCommand command, CancellationToken cancellationToken);

    Task<Result<EntityDto>> UpdateAsync(UpdateUserCommand command, CancellationToken cancellationToken);
}
