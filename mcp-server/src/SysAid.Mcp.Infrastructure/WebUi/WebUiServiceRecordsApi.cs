using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// Service records through the Spaces web UI API. Writes check the edit permission and hold the record's edit lock.
/// Create and update are limited to incidents, the only type verified against the web UI.
/// </summary>
public sealed partial class WebUiServiceRecordsApi : IServiceRecordsApi
{
    private const string IncidentTypeId = "1";

    /// <summary>Search filter fields: status ids, assignee username ('none' for unassigned), group name, requester user id.</summary>
    public static readonly IReadOnlyList<string> FilterFields = ["status", "assignee", "assignedGroup", "requestUser"];

    public static readonly IReadOnlyList<string> CreateFields =
    [
        "title", "description", "requestUser", "primaryCategory", "secondaryCategory", "thirdLevelCategory",
        "assignedGroup", "assignee", "status", "priority", "urgency", "impact", "customColumnsFields",
    ];

    public static readonly IReadOnlyList<string> UpdateFields = ["status", "description", "assignedGroup", "assignee"];

    // Web UI ids of the service record types.
    private static readonly Dictionary<string, string> TypeIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["incident"] = "1", ["request"] = "10", ["problem"] = "6", ["change"] = "4",
        ["1"] = "1", ["10"] = "10", ["6"] = "6", ["4"] = "4",
    };

    private static readonly string[] CategoryLevels = ["primaryCategory", "secondaryCategory", "thirdLevelCategory"];

    // Search columns known to work; the web UI also returns insertTime and srType.
    private static readonly Dictionary<string, Column> Columns = new(StringComparer.Ordinal)
    {
        ["id"] = new("id", 2, null, new FieldType(3, "number")),
        ["status"] = new("status", 8, "customValues", new FieldType(6, "select")),
        ["title"] = new("title", 57, null, new FieldType(1, "text")),
        ["assignedGroup"] = new("assignedGroup", 63, null, new FieldType(6, "select")),
        ["assignee"] = new("assignee", 62, null, new FieldType(6, "select")),
    };

    private static readonly FieldType SetField = new(6, "set");

    private readonly SysAidWebUiHttpClient _client;
    private readonly ILogger<WebUiServiceRecordsApi> _logger;

    public WebUiServiceRecordsApi(SysAidWebUiHttpClient client, ILogger<WebUiServiceRecordsApi> logger)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(logger);
        _client = client;
        _logger = logger;
    }

    public async Task<Result<PageDto>> ListAsync(ListServiceRecordsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Expand is { Count: > 0 })
        {
            return WebUiResults.Unsupported<PageDto>("'expand'");
        }

        if (query.StatusClass == "ignore")
        {
            return WebUiResults.Unsupported<PageDto>("statusClass 'ignore'");
        }

        string? unknown = query.Filters?.Keys.FirstOrDefault(field => !FilterFields.Contains(field))
            ?? query.Fields?.FirstOrDefault(field => !Columns.ContainsKey(field))
            ?? query.SortBy?.FirstOrDefault(field => !Columns.ContainsKey(field));
        if (unknown is not null)
        {
            return WebUiResults.Unsupported<PageDto>(
                $"Field '{unknown}' (filters: {string.Join(", ", FilterFields)}; fields and sortBy: {string.Join(", ", Columns.Keys)})");
        }

        var body = new
        {
            from = query.Offset,
            limit = query.Limit,
            columnConfiguration = (query.Fields is { Count: > 0 } ? query.Fields.Prepend("id").Distinct() : Columns.Keys).Select(field => Columns[field]),
            sorts = SearchSorts(query),
            filters = SearchFilters(query),
        };
        Result<JsonElement> result = await _client.SendAsync(HttpMethod.Post, "sr/_search", body, cancellationToken).ConfigureAwait(false);
        if (result.IsFailed)
        {
            return Result<PageDto>.Failure(result.Error);
        }

        JsonElement response = result.Value;
        if (response.ValueKind != JsonValueKind.Object
            || !response.TryGetProperty("serviceRequests", out JsonElement rows)
            || rows.ValueKind != JsonValueKind.Array)
        {
            return WebUiResults.UnexpectedResponse<PageDto>();
        }

        int? total = response.TryGetProperty("countTotal", out JsonElement countTotal) && countTotal.TryGetInt32(out int value) ? value : null;
        JsonElement items = JsonSerializer.SerializeToElement(rows.EnumerateArray().Select(Flatten).ToList());
        return Result.Success(PageDto.Create(items, query.Offset, query.Limit, total));
    }

    public async Task<Result<EntityDto>> GetAsync(GetServiceRecordQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Expand is { Count: > 0 })
        {
            return WebUiResults.Unsupported<EntityDto>("'expand' (the web UI record already includes requestUser, category and agreement)");
        }

        Result<JsonElement> result = await GetRecordAsync(query.Id, cancellationToken).ConfigureAwait(false);
        if (result.IsFailed || query.Fields is not { Count: > 0 })
        {
            return WebUiResults.ToEntity(result);
        }

        Dictionary<string, JsonElement> selected = result.Value.EnumerateObject()
            .Where(property => property.Name == "id" || query.Fields.Contains(property.Name))
            .ToDictionary(property => property.Name, property => property.Value);
        return Result.Success(new EntityDto(JsonSerializer.SerializeToElement(selected)));
    }

    public async Task<Result<EntityDto>> CreateAsync(CreateServiceRecordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!string.Equals(command.Type, "incident", StringComparison.Ordinal))
        {
            return WebUiResults.Unsupported<EntityDto>($"Creating a '{command.Type}' (only incident is verified)");
        }

        string? unknown = command.Data.Keys.FirstOrDefault(field => !CreateFields.Contains(field));
        if (unknown is not null)
        {
            return WebUiResults.Unsupported<EntityDto>($"Field '{unknown}' (create accepts: {string.Join(", ", CreateFields)})");
        }

        string? missingCategory = CategoryLevels.FirstOrDefault(level => !command.Data.TryGetValue(level, out JsonElement id) || id.ValueKind != JsonValueKind.Number);
        if (missingCategory is not null)
        {
            return Result.Failure<EntityDto>(
                ErrorResponseCodes.ValidationFailed,
                $"'data.{missingCategory}' is required in WebUi mode: the web UI needs all three category level ids ({string.Join(", ", CategoryLevels)}) on new records.");
        }

        Result<bool> allowed = await CheckPermissionAsync($"permission/ticket/create/{IncidentTypeId}", "create incidents", cancellationToken).ConfigureAwait(false);
        if (allowed.IsFailed)
        {
            return Result<EntityDto>.Failure(allowed.Error);
        }

        Result<int> templateId = command.TemplateId is { } id ? Result.Success(id) : await GetDefaultTemplateIdAsync(cancellationToken).ConfigureAwait(false);
        if (templateId.IsFailed)
        {
            return Result<EntityDto>.Failure(templateId.Error);
        }

        var body = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["ticketTemplateId"] = templateId.Value,
            ["type"] = "incident",
            ["srType"] = int.Parse(IncidentTypeId, CultureInfo.InvariantCulture),
        };
        foreach ((string field, JsonElement value) in command.Data)
        {
            if (field != "description")
            {
                body[field] = value;
            }
        }

        if (command.Data.TryGetValue("description", out JsonElement description) && description.ValueKind == JsonValueKind.String)
        {
            string content = JsonSerializer.Serialize(new { text = WebUiResults.Html(description.GetString()!), attachments = Array.Empty<object>(), inlineImages = Array.Empty<object>() });
            body["richTextFields"] = new[] { new { referencedEntityTableName = "SERVICE_REQ", columnName = "description", jsonContent = content } };
        }

        Result<JsonElement> created = await _client.SendAsync(HttpMethod.Post, "sr", body, cancellationToken).ConfigureAwait(false);
        return WebUiResults.ToEntity(WebUiResults.Property(created, "sr"));
    }

    public async Task<Result<EntityDto>> UpdateAsync(UpdateServiceRecordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        string? unknown = command.Fields.Keys.FirstOrDefault(field => !UpdateFields.Contains(field));
        if (unknown is not null)
        {
            return WebUiResults.Unsupported<EntityDto>($"Field '{unknown}' (update accepts: {string.Join(", ", UpdateFields)})");
        }

        var requestParams = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach ((string field, JsonElement value) in command.Fields)
        {
            object? webUiValue = (field, value.ValueKind) switch
            {
                ("assignee", JsonValueKind.Null) => "none",
                ("description", JsonValueKind.String) => WebUiResults.Html(value.GetString()!),
                (_, JsonValueKind.Null) => null,
                _ => value,
            };
            if (webUiValue is null)
            {
                return WebUiResults.Unsupported<EntityDto>($"Clearing '{field}'");
            }

            requestParams[field] = webUiValue;
        }

        Result<JsonElement> updated = await WriteLockedAsync(
            command.Id,
            async record =>
            {
                if (!IsIncident(record))
                {
                    return WebUiResults.Unsupported<JsonElement>("Updating a record that is not an incident (only incident is verified)");
                }

                if (!record.TryGetProperty("version", out JsonElement version)
                    || version.ValueKind != JsonValueKind.Number
                    || !version.TryGetInt32(out int current)
                    || current != command.Version)
                {
                    return Result.Failure<JsonElement>(
                        ErrorResponseCodes.ResourceConflict,
                        "The record changed since it was read. Read it again and retry with its current version.");
                }

                var body = new { id = command.Id, requestParams };
                return WebUiResults.Property(await _client.SendAsync(HttpMethod.Patch, "sr", body, cancellationToken).ConfigureAwait(false), "sr");
            },
            cancellationToken).ConfigureAwait(false);
        return WebUiResults.ToEntity(updated);
    }

    public async Task<Result<PageDto>> ListNotesAsync(ListServiceRecordNotesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<JsonElement> result = await _client.GetAsync($"notes/sr/{Id(query.Id)}", query: null, cancellationToken).ConfigureAwait(false);
        if (result.IsFailed)
        {
            return Result<PageDto>.Failure(result.Error);
        }

        return result.Value.ValueKind == JsonValueKind.Array
            ? Result.Success(WebUiResults.Slice(result.Value.EnumerateArray().ToList(), query.Offset, query.Limit))
            : WebUiResults.UnexpectedResponse<PageDto>();
    }

    public async Task<Result<EntityDto>> AddNoteAsync(AddServiceRecordNoteCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.SendNotification == true)
        {
            return WebUiResults.Unsupported<EntityDto>("'sendNotification' (use shareWithRequester)");
        }

        Result<JsonElement> added = await WriteLockedAsync(
            command.Id,
            async record =>
            {
                if (!record.TryGetProperty("srType", out JsonElement srType) || srType.ValueKind != JsonValueKind.Number)
                {
                    return WebUiResults.UnexpectedResponse<JsonElement>();
                }

                var body = new
                {
                    srId = command.Id,
                    srType,
                    replyTo = 0,
                    noteText = $"<div>{WebUiResults.Html(command.Body)}</div>",
                    attachments = Array.Empty<object>(),
                    inlineImages = Array.Empty<object>(),
                    shareWithReqUser = command.ShareWithRequester ?? false,
                };
                return WebUiResults.Property(await _client.SendAsync(HttpMethod.Post, "notes", body, cancellationToken).ConfigureAwait(false), "note");
            },
            cancellationToken).ConfigureAwait(false);
        return WebUiResults.ToEntity(added);
    }

    private static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);

    private static bool IsIncident(JsonElement record)
        => record.TryGetProperty("srType", out JsonElement srType) && srType.ToString() == IncidentTypeId;

    private static List<SortOrder> SearchSorts(ListServiceRecordsQuery query)
        => query.SortBy is { Count: > 0 }
            ? query.SortBy.Select((field, index) => new SortOrder(field, query.SortDirection ?? "asc", index)).ToList()
            : [new SortOrder("id", "desc", 0)];

    private static List<Filter> SearchFilters(ListServiceRecordsQuery query)
    {
        var filters = new List<Filter>();
        if (!string.IsNullOrEmpty(query.Query))
        {
            filters.Add(new Filter("search", [query.Query]));
        }

        if (query.SrTypes is { Count: > 0 })
        {
            filters.Add(new Filter("equals", query.SrTypes.Select(type => TypeIds[type]).Distinct().ToList(), Field: "srType"));
        }

        if (query.StatusClass is "open" or "closed")
        {
            filters.Add(new Filter(
                "equals",
                [],
                Field: "status",
                FieldType: new FieldType(6, "select"),
                ValueClasses: [query.StatusClass == "open" ? "0" : "1"],
                CustomColumn: false));
        }

        // As in the official API, statusClass takes precedence over an explicit status filter.
        foreach ((string field, string values) in query.Filters ?? new Dictionary<string, string>())
        {
            if (field == "status" && query.StatusClass is "open" or "closed")
            {
                continue;
            }

            List<string> split = values.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
            filters.Add(new Filter("equals", split, Field: field, FieldType: SetField, CustomColumn: false));
        }

        return filters;
    }

    /// <summary>
    /// One search row, a list of cells, as an object of field values. Display values go to <c>{field}Caption</c>.
    /// </summary>
    private static Dictionary<string, JsonElement> Flatten(JsonElement row)
    {
        var item = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonElement cell in row.EnumerateArray())
        {
            if (!cell.TryGetProperty("field", out JsonElement field) || field.GetString() is not { } name)
            {
                continue;
            }

            item[name] = cell.TryGetProperty("value", out JsonElement value) ? value : default;
            if (cell.TryGetProperty("valueCaption", out JsonElement caption)
                && caption.ValueKind == JsonValueKind.String
                && caption.GetString() != value.ToString())
            {
                item[name + "Caption"] = caption;
            }
        }

        return item;
    }

    private Task<Result<JsonElement>> GetRecordAsync(long id, CancellationToken cancellationToken)
        => _client.GetAsync($"sr/{Id(id)}", query: null, cancellationToken);

    private async Task<Result<int>> GetDefaultTemplateIdAsync(CancellationToken cancellationToken)
    {
        Result<JsonElement> template = await _client.GetAsync(
            "sr/incident/default_ticket_template",
            new QueryString().Add("source", "ticket"),
            cancellationToken).ConfigureAwait(false);
        Result<JsonElement> id = WebUiResults.Property(template, "id");
        if (id.IsFailed)
        {
            return Result<int>.Failure(id.Error);
        }

        return id.Value.TryGetInt32(out int value) ? Result.Success(value) : WebUiResults.UnexpectedResponse<int>();
    }

    private async Task<Result<bool>> CheckPermissionAsync(string path, string action, CancellationToken cancellationToken)
    {
        Result<JsonElement> result = await _client.GetAsync(path, query: null, cancellationToken).ConfigureAwait(false);
        if (result.IsFailed)
        {
            return Result<bool>.Failure(result.Error);
        }

        return result.Value.ValueKind == JsonValueKind.True
            ? Result.Success(true)
            : Result.Failure<bool>(ErrorResponseCodes.PermissionDenied, $"The signed-in SysAid user may not {action}.");
    }

    /// <summary>
    /// Checks the edit permission, takes the record's edit lock as the signed-in user, runs <paramref name="write"/>
    /// with the current record, and releases the lock.
    /// </summary>
    private async Task<Result<JsonElement>> WriteLockedAsync(
        long id,
        Func<JsonElement, Task<Result<JsonElement>>> write,
        CancellationToken cancellationToken)
    {
        Result<bool> allowed = await CheckPermissionAsync($"permission/ticket/edit/{Id(id)}", $"edit service record {Id(id)}", cancellationToken).ConfigureAwait(false);
        if (allowed.IsFailed)
        {
            return Result<JsonElement>.Failure(allowed.Error);
        }

        Result<JsonElement> me = await _client.GetAsync("authentication/users/me", query: null, cancellationToken).ConfigureAwait(false);
        Result<JsonElement> sysAidUser = WebUiResults.Property(me, "sysaidUser");
        Result<JsonElement> userName = sysAidUser.IsSuccess ? WebUiResults.Property(sysAidUser, "userName") : sysAidUser;
        if (userName.IsFailed)
        {
            return userName;
        }

        var lockRequest = new { username = userName.Value.GetString(), srId = id, queueLocking = false };
        Result<JsonElement> locked = await _client.SendAsync(HttpMethod.Post, "lockTicket", lockRequest, cancellationToken).ConfigureAwait(false);
        if (locked.IsFailed)
        {
            return locked;
        }

        if (!locked.Value.TryGetProperty("status", out JsonElement status) || status.ValueKind != JsonValueKind.True)
        {
            string holder = locked.Value.TryGetProperty("lockingUsername", out JsonElement user) && user.ValueKind == JsonValueKind.String && user.GetString() is { Length: > 0 } name && !_client.OverlapsSessionCookie(name)
                ? $" by {name}"
                : string.Empty;
            return Result.Failure<JsonElement>(ErrorResponseCodes.ResourceConflict, $"Service record {Id(id)} is locked{holder} for editing. Retry when it is released.");
        }

        try
        {
            Result<JsonElement> record = await GetRecordAsync(id, cancellationToken).ConfigureAwait(false);
            return record.IsFailed ? record : await write(record.Value).ConfigureAwait(false);
        }
        finally
        {
            // Released even when the call was cancelled, so the record does not stay locked.
            Result<JsonElement> unlocked = await _client.SendAsync(HttpMethod.Post, "unlockTicket", lockRequest, CancellationToken.None).ConfigureAwait(false);
            if (unlocked.IsFailed)
            {
                LogUnlockFailed(id, unlocked.Error.Code);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not release the edit lock of service record {Id} ({Code}).")]
    private partial void LogUnlockFailed(long id, string code);

    private sealed record Column(string FieldName, int Id, string? SysaidEntity, FieldType TicketTemplateFieldType)
    {
        public bool CustomColumn => false;
    }

    private sealed record FieldType(int Id, string TypeName);

    private sealed record SortOrder(string ColId, string Sort, int SortIndex);

    private sealed record Filter(
        string Type,
        IReadOnlyList<string> Values,
        string? Field = null,
        FieldType? FieldType = null,
        IReadOnlyList<string>? ValueClasses = null,
        bool? CustomColumn = null);
}
