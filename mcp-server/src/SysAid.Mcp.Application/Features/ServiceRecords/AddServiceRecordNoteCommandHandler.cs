using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.ServiceRecords;

public sealed class AddServiceRecordNoteCommandHandler : IRequestHandler<AddServiceRecordNoteCommand, Result<EntityDto>>
{
    private readonly IServiceRecordsApi _api;

    public AddServiceRecordNoteCommandHandler(IServiceRecordsApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<EntityDto>> Handle(AddServiceRecordNoteCommand request, CancellationToken cancellationToken)
    {
        return await _api.AddNoteAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
