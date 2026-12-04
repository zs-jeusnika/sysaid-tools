using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.Features;

public sealed class CategoriesApi : ICategoriesApi
{
    private readonly SysAidHttpClient _client;

    public CategoriesApi(SysAidHttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public Task<Result<EntityDto>> GetAsync(GetCategoriesQuery query, CancellationToken cancellationToken)
        => _client.GetEntityAsync("categories", query: null, cancellationToken);

    public Task<Result<EntityDto>> CreateAsync(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var body = new
        {
            name = command.Name,
            subcategory = command.Subcategory,
            thirdLevelCategory = command.ThirdLevelCategory,
            srTypes = command.SrTypes,
        };
        return _client.SendEntityAsync(HttpMethod.Post, "categories", query: null, body, cancellationToken);
    }
}
