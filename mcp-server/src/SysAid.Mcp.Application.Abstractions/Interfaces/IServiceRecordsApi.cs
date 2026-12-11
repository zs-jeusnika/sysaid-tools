using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.ServiceRecords;

namespace SysAid.Mcp.Application.Abstractions.Interfaces;

/// <summary>
/// SysAid service record endpoints, called as the configured SysAid user.
/// </summary>
public interface IServiceRecordsApi
{
    Task<Result<PageDto>> ListAsync(ListServiceRecordsQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> GetAsync(GetServiceRecordQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> CreateAsync(CreateServiceRecordCommand command, CancellationToken cancellationToken);

    Task<Result<EntityDto>> UpdateAsync(UpdateServiceRecordCommand command, CancellationToken cancellationToken);

    Task<Result<PageDto>> ListNotesAsync(ListServiceRecordNotesQuery query, CancellationToken cancellationToken);

    Task<Result<EntityDto>> AddNoteAsync(AddServiceRecordNoteCommand command, CancellationToken cancellationToken);
}
