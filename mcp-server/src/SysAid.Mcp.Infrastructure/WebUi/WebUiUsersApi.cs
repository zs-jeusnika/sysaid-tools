using System.Globalization;
using System.Text.Json;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// User reads through the Spaces web UI API. The web UI user object marks agents with <c>isAdmin = "Y"</c>.
/// </summary>
public sealed class WebUiUsersApi : IUsersApi
{
    /// <summary>The web UI user search returns fixed pages of this size.</summary>
    public const int SearchPageSize = 50;

    private readonly SysAidWebUiHttpClient _client;

    public WebUiUsersApi(SysAidWebUiHttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public Task<Result<PageDto>> SearchAsync(SearchUsersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        string? isAdmin = query.UserType switch
        {
            "agent" => "Y",
            "end-user" => "N",
            _ => null,
        };
        return SearchPageAsync(query.Query, isAdmin, query.Offset, query.Limit, cancellationToken);
    }

    public Task<Result<PageDto>> ListAsync(ListUsersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Expand is { Count: > 0 })
        {
            return Task.FromResult(WebUiResults.Unsupported<PageDto>("'expand'"));
        }

        if (query.IsDisabled is not null)
        {
            return Task.FromResult(WebUiResults.Unsupported<PageDto>("'isDisabled'"));
        }

        return SearchPageAsync(query.Query, IsAdmin(query.Kind), query.Offset, query.Limit, cancellationToken);
    }

    public async Task<Result<EntityDto>> GetAsync(GetUserQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Expand is { Count: > 0 })
        {
            return WebUiResults.Unsupported<EntityDto>("'expand'");
        }

        string id = query.Id.ToString(CultureInfo.InvariantCulture);
        Result<JsonElement> result = await _client.GetAsync($"users/getUserById/{id}", query: null, cancellationToken).ConfigureAwait(false);
        if (result.IsFailed)
        {
            return Result<EntityDto>.Failure(result.Error);
        }

        if (result.Value.ValueKind != JsonValueKind.Object)
        {
            return Result.Failure<EntityDto>(ErrorResponseCodes.ResourceNotFound, $"SysAid did not find user {id}.");
        }

        bool isAgent = result.Value.TryGetProperty("isAdmin", out JsonElement isAdmin) && isAdmin.GetString() == "Y";
        return isAgent == (query.Kind == UserKind.Agent)
            ? Result.Success(new EntityDto(result.Value))
            : Result.Failure<EntityDto>(ErrorResponseCodes.ResourceNotFound, $"User {id} is not {(query.Kind == UserKind.Agent ? "an agent" : "an end user")}.");
    }

    public Task<Result<EntityDto>> CreateAsync(CreateUserCommand command, CancellationToken cancellationToken)
        => Task.FromResult(WebUiResults.Unsupported<EntityDto>("Creating users"));

    public Task<Result<EntityDto>> UpdateAsync(UpdateUserCommand command, CancellationToken cancellationToken)
        => Task.FromResult(WebUiResults.Unsupported<EntityDto>("Updating users"));

    private static string IsAdmin(UserKind kind) => kind == UserKind.Agent ? "Y" : "N";

    /// <summary>
    /// Reads the one web UI page that holds <paramref name="offset"/>, so a call returns at most the rest of that page.
    /// </summary>
    private async Task<Result<PageDto>> SearchPageAsync(string? text, string? isAdmin, int offset, int limit, CancellationToken cancellationToken)
    {
        int pageNumber = offset / SearchPageSize;
        QueryString query = new QueryString()
            .Add("calculatedUserName", text)
            .Add("isAdmin", isAdmin)
            .Add("resultPageNumber", pageNumber);
        Result<JsonElement> result = await _client.GetAsync("users/search", query, cancellationToken).ConfigureAwait(false);
        Result<JsonElement> results = WebUiResults.Property(result, "searchResults");
        if (results.IsFailed)
        {
            return Result<PageDto>.Failure(results.Error);
        }

        if (results.Value.ValueKind != JsonValueKind.Array)
        {
            return WebUiResults.UnexpectedResponse<PageDto>();
        }

        List<JsonElement> onPage = results.Value.EnumerateArray().ToList();
        List<JsonElement> items = onPage.Skip(offset % SearchPageSize).Take(limit).ToList();
        bool lastPage = result.Value.TryGetProperty("lastPage", out JsonElement last)
            ? last.ValueKind == JsonValueKind.True
            : !(result.Value.TryGetProperty("totalPages", out JsonElement totalPages) && totalPages.TryGetInt32(out int pages) && pageNumber + 1 < pages);
        bool hasMore = items.Count > 0 && ((offset % SearchPageSize) + items.Count < onPage.Count || !lastPage);
        return Result.Success(new PageDto(JsonSerializer.SerializeToElement(items), offset, limit, null, hasMore, hasMore ? offset + items.Count : null));
    }
}
