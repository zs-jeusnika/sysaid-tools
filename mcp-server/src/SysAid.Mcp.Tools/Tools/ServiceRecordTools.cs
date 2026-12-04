using System.ComponentModel;
using System.Text.Json;
using Mediator;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Tools.Common;

namespace SysAid.Mcp.Tools.Tools;

[McpServerToolType]
public sealed class ServiceRecordTools
{
    private const string UserFieldsNote =
        "Write values differ from reads: requestUser, assignee, followupUser and responsibleManager take a username and assignedGroup a group name; " +
        "primaryCategory, secondaryCategory, thirdLevelCategory, status, priority, urgency, impact and other list fields take integer ids " +
        "(get_categories lists category ids); dates are ISO 8601 date-times. null clears a field; title cannot be null.";

    private readonly IMediator _mediator;

    public ServiceRecordTools(IMediator mediator)
    {
        ArgumentNullException.ThrowIfNull(mediator);
        _mediator = mediator;
    }

    [McpServerTool(Name = "list_service_records", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Search SysAid service records (incidents, requests, problems, changes). Returns one page; use nextOffset for the next page.")]
    public async Task<CallToolResult> ListServiceRecords(
        [Description("Free text to search for.")] string? query = null,
        [Description("Service record types: incident, request, problem, change (any letter case) or their ids 1, 10, 6, 4.")] string[]? srTypes = null,
        [Description("open, closed or ignore.")] string? statusClass = null,
        [Description("Exact-match filters, SysAid field id to value id(s), e.g. {\"status\":\"1,2\",\"assignee\":\"5\"}.")] Dictionary<string, string>? filters = null,
        [Description("Field ids to return; all when omitted.")] string[]? fields = null,
        [Description("Field ids to sort by.")] string[]? sortBy = null,
        [Description("asc or desc.")] string? sortDirection = null,
        [Description("Related data to include: company, requestUser, ci, asset, category.")] string[]? expand = null,
        [Description("Page size, 1-100.")] int limit = PagingLimits.DefaultLimit,
        [Description("Number of records to skip.")] int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var request = new ListServiceRecordsQuery
        {
            Query = query,
            SrTypes = srTypes,
            StatusClass = statusClass,
            Filters = filters,
            Fields = fields,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Expand = expand,
            Limit = limit,
            Offset = offset,
        };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "get_service_record", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Read one SysAid service record, including its current version for updates.")]
    public async Task<CallToolResult> GetServiceRecord(
        [Description("Service record id.")] long id,
        [Description("Field ids to return; all when omitted.")] string[]? fields = null,
        [Description("Related data to include: company, requestUser, ci, asset, category.")] string[]? expand = null,
        CancellationToken cancellationToken = default)
    {
        var request = new GetServiceRecordQuery { Id = id, Fields = fields, Expand = expand };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "create_service_record", Destructive = false, OpenWorld = true)]
    [Description("Create a SysAid service record. " + UserFieldsNote)]
    public async Task<CallToolResult> CreateServiceRecord(
        [Description("incident, request, problem or change.")] string type,
        [Description("Field values, e.g. {\"title\":\"Printer down\",\"description\":\"...\",\"requestUser\":\"jdoe\"}.")] Dictionary<string, JsonElement> data,
        [Description("Template id; SysAid's default template when omitted.")] int? templateId = null,
        CancellationToken cancellationToken = default)
    {
        var request = new CreateServiceRecordCommand { Type = type, Data = data, TemplateId = templateId };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "update_service_record", Destructive = true, Idempotent = true, OpenWorld = true)]
    [Description("Change fields of a SysAid service record. Send the version from the last read; on a conflict read the record again. " + UserFieldsNote)]
    public async Task<CallToolResult> UpdateServiceRecord(
        [Description("Service record id.")] long id,
        [Description("The record's version from the last read.")] int version,
        [Description("Fields to change, e.g. {\"status\":3,\"assignee\":\"jdoe\"}.")] Dictionary<string, JsonElement> fields,
        CancellationToken cancellationToken = default)
    {
        var request = new UpdateServiceRecordCommand { Id = id, Version = version, Fields = fields };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "list_service_record_notes", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Read the notes of a SysAid service record. Returns one page; use nextOffset for the next page.")]
    public async Task<CallToolResult> ListServiceRecordNotes(
        [Description("Service record id.")] long id,
        [Description("Page size, 1-500.")] int limit = PagingLimits.DefaultLimit,
        [Description("Number of notes to skip.")] int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var request = new ListServiceRecordNotesQuery { Id = id, Limit = limit, Offset = offset };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "add_service_record_note", Destructive = false, OpenWorld = true)]
    [Description("Add a note to a SysAid service record.")]
    public async Task<CallToolResult> AddServiceRecordNote(
        [Description("Service record id.")] long id,
        [Description("Note text, up to 5000 characters.")] string body,
        [Description("Notify the people on the record; SysAid default true.")] bool? sendNotification = null,
        [Description("Show the note to the requester; SysAid default false.")] bool? shareWithRequester = null,
        CancellationToken cancellationToken = default)
    {
        var request = new AddServiceRecordNoteCommand
        {
            Id = id,
            Body = body,
            SendNotification = sendNotification,
            ShareWithRequester = shareWithRequester,
        };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }
}
