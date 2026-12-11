using System.Globalization;
using System.Text.Json;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.Features;

public sealed class UsersApi : IUsersApi
{
    private readonly SysAidHttpClient _client;

    public UsersApi(SysAidHttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public Task<Result<PageDto>> SearchAsync(SearchUsersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryString queryString = new QueryString()
            .Add("query", query.Query)
            .Add("userType", query.UserType)
            .Add("limit", query.Limit)
            .Add("offset", query.Offset);
        return _client.GetPageAsync("users/search", queryString, query.Offset, query.Limit, cancellationToken);
    }

    public Task<Result<PageDto>> ListAsync(ListUsersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryString queryString = new QueryString()
            .Add("query", query.Query)
            .Add("isDisabled", query.IsDisabled)
            .Add("expand", query.Expand)
            .Add("limit", query.Limit)
            .Add("offset", query.Offset);
        return _client.GetPageAsync(CollectionPath(query.Kind), queryString, query.Offset, query.Limit, cancellationToken);
    }

    public Task<Result<EntityDto>> GetAsync(GetUserQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _client.GetEntityAsync(UserPath(query.Kind, query.Id), new QueryString().Add("expand", query.Expand), cancellationToken);
    }

    public Task<Result<EntityDto>> CreateAsync(CreateUserCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        QueryString queryString = new QueryString().Add("sendPasswordNotification", command.SendPasswordNotification);
        return _client.SendEntityAsync(HttpMethod.Post, CollectionPath(command.Kind), queryString, command.Fields, cancellationToken);
    }

    public Task<Result<EntityDto>> UpdateAsync(UpdateUserCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Dictionary<string, JsonElement> body = new(command.Fields)
        {
            ["version"] = JsonSerializer.SerializeToElement(command.Version),
        };
        return _client.SendEntityAsync(HttpMethod.Patch, UserPath(command.Kind, command.Id), query: null, body, cancellationToken);
    }

    private static string CollectionPath(UserKind kind) => kind switch
    {
        UserKind.EndUser => "end-users",
        UserKind.Agent => "agents",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown user kind."),
    };

    private static string UserPath(UserKind kind, long id) => $"{CollectionPath(kind)}/{id.ToString(CultureInfo.InvariantCulture)}";
}
