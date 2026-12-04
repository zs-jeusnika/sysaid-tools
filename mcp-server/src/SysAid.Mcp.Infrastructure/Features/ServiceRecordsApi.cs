using System.Globalization;
using System.Text.Json;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.Features;

public sealed class ServiceRecordsApi : IServiceRecordsApi
{
    private readonly SysAidHttpClient _client;

    public ServiceRecordsApi(SysAidHttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public Task<Result<PageDto>> ListAsync(ListServiceRecordsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryString queryString = new QueryString()
            .Add("query", query.Query)
            .Add("fields", query.Fields)
            .Add("srType", query.SrTypes)
            .Add("statusClass", query.StatusClass)
            .Add("sort_by", query.SortBy)
            .Add("sort_dir", query.SortDirection)
            .Add("expand", query.Expand)
            .Add("limit", query.Limit)
            .Add("offset", query.Offset);
        foreach ((string field, string value) in query.Filters ?? new Dictionary<string, string>())
        {
            queryString.Add(field, value);
        }

        return _client.GetPageAsync("service-records/search", queryString, query.Offset, query.Limit, cancellationToken);
    }

    public Task<Result<EntityDto>> GetAsync(GetServiceRecordQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryString queryString = new QueryString().Add("fields", query.Fields).Add("expand", query.Expand);
        return _client.GetEntityAsync(RecordPath(query.Id), queryString, cancellationToken);
    }

    public Task<Result<EntityDto>> CreateAsync(CreateServiceRecordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var body = new { type = command.Type, templateId = command.TemplateId, data = command.Data };
        return _client.SendEntityAsync(HttpMethod.Post, "service-records", query: null, body, cancellationToken);
    }

    public Task<Result<EntityDto>> UpdateAsync(UpdateServiceRecordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Dictionary<string, JsonElement> body = new(command.Fields)
        {
            ["version"] = JsonSerializer.SerializeToElement(command.Version),
        };
        return _client.SendEntityAsync(HttpMethod.Patch, RecordPath(command.Id), query: null, body, cancellationToken);
    }

    public Task<Result<PageDto>> ListNotesAsync(ListServiceRecordNotesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryString queryString = new QueryString().Add("limit", query.Limit).Add("offset", query.Offset);
        return _client.GetPageAsync($"{RecordPath(query.Id)}/notes", queryString, query.Offset, query.Limit, cancellationToken);
    }

    public Task<Result<EntityDto>> AddNoteAsync(AddServiceRecordNoteCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var body = new { body = command.Body, sendNotification = command.SendNotification, shareWithRequester = command.ShareWithRequester };
        return _client.SendEntityAsync(HttpMethod.Post, $"{RecordPath(command.Id)}/note", query: null, body, cancellationToken);
    }

    private static string RecordPath(long id) => $"service-records/{id.ToString(CultureInfo.InvariantCulture)}";
}
