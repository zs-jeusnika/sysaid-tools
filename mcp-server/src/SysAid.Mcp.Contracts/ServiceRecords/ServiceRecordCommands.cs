using System.Text.Json;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Contracts.ServiceRecords;

/// <summary>
/// Create a service record (<c>POST /service-records</c>).
/// </summary>
public sealed record CreateServiceRecordCommand : IResultRequest<EntityDto>
{
    /// <summary><c>incident</c>, <c>request</c>, <c>problem</c> or <c>change</c>.</summary>
    public string Type { get; init; } = string.Empty;

    public int? TemplateId { get; init; }

    public IReadOnlyDictionary<string, JsonElement> Data { get; init; } = new Dictionary<string, JsonElement>();
}

/// <summary>
/// Update a service record (<c>PATCH /service-records/{id}</c>) at the version last read.
/// </summary>
public sealed record UpdateServiceRecordCommand : IResultRequest<EntityDto>
{
    public long Id { get; init; }

    public int Version { get; init; }

    public IReadOnlyDictionary<string, JsonElement> Fields { get; init; } = new Dictionary<string, JsonElement>();
}

/// <summary>
/// Add a note to a service record (<c>POST /service-records/{id}/note</c>).
/// </summary>
public sealed record AddServiceRecordNoteCommand : IResultRequest<EntityDto>
{
    public long Id { get; init; }

    public string Body { get; init; } = string.Empty;

    public bool? SendNotification { get; init; }

    public bool? ShareWithRequester { get; init; }
}
