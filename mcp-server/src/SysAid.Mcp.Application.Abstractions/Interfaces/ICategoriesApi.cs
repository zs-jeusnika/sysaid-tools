using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Abstractions.Interfaces;

/// <summary>
/// SysAid category endpoints, called as the configured SysAid user.
/// </summary>
public interface ICategoriesApi
{
    Task<Result<EntityDto>> GetAsync(GetCategoriesQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> CreateAsync(CreateCategoryCommand command, CancellationToken cancellationToken);
}
