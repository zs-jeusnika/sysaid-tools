using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Categories through the Spaces web UI API: the category tree only.
/// </summary>
public sealed class WebUiCategoriesApi : ICategoriesApi
{
    private readonly SysAidWebUiHttpClient _client;

    public WebUiCategoriesApi(SysAidWebUiHttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public async Task<Result<EntityDto>> GetAsync(GetCategoriesQuery query, CancellationToken cancellationToken)
        => WebUiResults.ToEntity(await _client.GetAsync("category/dictionary", query: null, cancellationToken).ConfigureAwait(false));

    public Task<Result<EntityDto>> CreateAsync(CreateCategoryCommand command, CancellationToken cancellationToken)
        => Task.FromResult(WebUiResults.Unsupported<EntityDto>("Creating categories"));
}
