using System.ComponentModel;
using System.Text.Json;
using Mediator;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Tools.Common;

namespace SysAid.Mcp.Tools.Tools;

[McpServerToolType]
public sealed class UserTools
{
    private const string ListLimit = "Page size, 1-500.";

    private const string ListOffset = "Number of users to skip.";

    private const string ListQuery = "Text to search for.";

    private const string Expand = "Related data to include: groups, company.";

    private const string CreateFields =
        "User fields; userName and firstName are required. Text: userName, firstName (max 64), lastName (max 64), displayName, userEmail, timezone, " +
        "language, workPhone, mobile, jobTitle. true/false: isDisabled, receiveSRNotifications, enablePortalLogin. Ids: companyId, departmentId, " +
        "locationId (or null), managerId. supervisorLevel: none, department or company. customColumnsFields: object.";

    private const string UpdateFields = "Fields to change; same names as on create, except userName.";

    private const string SendPasswordNotification = "Email the user a link to set a password.";

    private readonly IMediator _mediator;

    public UserTools(IMediator mediator)
    {
        ArgumentNullException.ThrowIfNull(mediator);
        _mediator = mediator;
    }

    [McpServerTool(Name = "search_users", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Search SysAid Agents and End Users together. Needs SysAid administrator rights (or users manager for end users only). Returns one page; use nextOffset for the next page.")]
    public async Task<CallToolResult> SearchUsers(
        [Description("Text to search for, 1-500 characters.")] string query,
        [Description("agent or end-user; both when omitted.")] string? userType = null,
        [Description(ListLimit)] int limit = PagingLimits.DefaultLimit,
        [Description(ListOffset)] int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var request = new SearchUsersQuery { Query = query, UserType = userType, Limit = limit, Offset = offset };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "list_end_users", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("List SysAid End Users. Returns one page; use nextOffset for the next page.")]
    public Task<CallToolResult> ListEndUsers(
        [Description(ListQuery)] string? query = null,
        [Description("true for only disabled users; active users when omitted.")] bool? isDisabled = null,
        [Description(Expand)] string[]? expand = null,
        [Description(ListLimit)] int limit = PagingLimits.DefaultLimit,
        [Description(ListOffset)] int offset = 0,
        CancellationToken cancellationToken = default)
        => ListAsync(UserKind.EndUser, query, isDisabled, expand, limit, offset, cancellationToken);

    [McpServerTool(Name = "get_end_user", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Read one SysAid End User, including its current version for updates.")]
    public Task<CallToolResult> GetEndUser(
        [Description("End User id.")] long id,
        [Description(Expand)] string[]? expand = null,
        CancellationToken cancellationToken = default)
        => GetAsync(UserKind.EndUser, id, expand, cancellationToken);

    [McpServerTool(Name = "create_end_user", Destructive = false, OpenWorld = true)]
    [Description("Create a SysAid End User.")]
    public Task<CallToolResult> CreateEndUser(
        [Description(CreateFields)] Dictionary<string, JsonElement> fields,
        [Description(SendPasswordNotification)] bool? sendPasswordNotification = null,
        CancellationToken cancellationToken = default)
        => CreateAsync(UserKind.EndUser, fields, sendPasswordNotification, cancellationToken);

    [McpServerTool(Name = "update_end_user", Destructive = true, Idempotent = true, OpenWorld = true)]
    [Description("Change fields of a SysAid End User. Send the version from the last read; on a conflict read the user again.")]
    public Task<CallToolResult> UpdateEndUser(
        [Description("End User id.")] long id,
        [Description("The user's version from the last read.")] int version,
        [Description(UpdateFields)] Dictionary<string, JsonElement> fields,
        CancellationToken cancellationToken = default)
        => UpdateAsync(UserKind.EndUser, id, version, fields, cancellationToken);

    [McpServerTool(Name = "list_agents", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("List SysAid Agents. Returns one page; use nextOffset for the next page.")]
    public Task<CallToolResult> ListAgents(
        [Description(ListQuery)] string? query = null,
        [Description("true for only disabled agents; active agents when omitted.")] bool? isDisabled = null,
        [Description(Expand)] string[]? expand = null,
        [Description(ListLimit)] int limit = PagingLimits.DefaultLimit,
        [Description(ListOffset)] int offset = 0,
        CancellationToken cancellationToken = default)
        => ListAsync(UserKind.Agent, query, isDisabled, expand, limit, offset, cancellationToken);

    [McpServerTool(Name = "get_agent", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Read one SysAid Agent, including its current version for updates.")]
    public Task<CallToolResult> GetAgent(
        [Description("Agent id.")] long id,
        [Description(Expand)] string[]? expand = null,
        CancellationToken cancellationToken = default)
        => GetAsync(UserKind.Agent, id, expand, cancellationToken);

    [McpServerTool(Name = "create_agent", Destructive = false, OpenWorld = true)]
    [Description("Create a SysAid Agent with SysAid's default permissions.")]
    public Task<CallToolResult> CreateAgent(
        [Description(CreateFields)] Dictionary<string, JsonElement> fields,
        [Description(SendPasswordNotification)] bool? sendPasswordNotification = null,
        CancellationToken cancellationToken = default)
        => CreateAsync(UserKind.Agent, fields, sendPasswordNotification, cancellationToken);

    [McpServerTool(Name = "update_agent", Destructive = true, Idempotent = true, OpenWorld = true)]
    [Description("Change fields of a SysAid Agent. Send the version from the last read; on a conflict read the agent again.")]
    public Task<CallToolResult> UpdateAgent(
        [Description("Agent id.")] long id,
        [Description("The agent's version from the last read.")] int version,
        [Description(UpdateFields)] Dictionary<string, JsonElement> fields,
        CancellationToken cancellationToken = default)
        => UpdateAsync(UserKind.Agent, id, version, fields, cancellationToken);

    private async Task<CallToolResult> ListAsync(
        UserKind kind, string? query, bool? isDisabled, string[]? expand, int limit, int offset, CancellationToken cancellationToken)
    {
        var request = new ListUsersQuery
        {
            Kind = kind,
            Query = query,
            IsDisabled = isDisabled,
            Expand = expand,
            Limit = limit,
            Offset = offset,
        };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    private async Task<CallToolResult> GetAsync(UserKind kind, long id, string[]? expand, CancellationToken cancellationToken)
    {
        var request = new GetUserQuery { Kind = kind, Id = id, Expand = expand };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    private async Task<CallToolResult> CreateAsync(
        UserKind kind, Dictionary<string, JsonElement> fields, bool? sendPasswordNotification, CancellationToken cancellationToken)
    {
        var request = new CreateUserCommand { Kind = kind, Fields = fields, SendPasswordNotification = sendPasswordNotification };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    private async Task<CallToolResult> UpdateAsync(
        UserKind kind, long id, int version, Dictionary<string, JsonElement> fields, CancellationToken cancellationToken)
    {
        var request = new UpdateUserCommand { Kind = kind, Id = id, Version = version, Fields = fields };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }
}
