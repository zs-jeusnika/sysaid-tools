using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Contracts.Categories;

/// <summary>
/// Read the category hierarchy (<c>GET /categories</c>).
/// </summary>
public sealed record GetCategoriesQuery : IResultRequest<EntityDto>;

/// <summary>
/// Create a category path of up to three levels (<c>POST /categories</c>).
/// </summary>
public sealed record CreateCategoryCommand : IResultRequest<EntityDto>
{
    public string Name { get; init; } = string.Empty;

    public string? Subcategory { get; init; }

    public string? ThirdLevelCategory { get; init; }

    public IReadOnlyList<string>? SrTypes { get; init; }
}
