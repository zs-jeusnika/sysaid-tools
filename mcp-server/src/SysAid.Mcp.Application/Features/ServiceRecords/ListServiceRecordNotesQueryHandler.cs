using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.ServiceRecords;

public sealed class ListServiceRecordNotesQueryHandler : IRequestHandler<ListServiceRecordNotesQuery, Result<PageDto>>
{
    private readonly IServiceRecordsApi _api;

    public ListServiceRecordNotesQueryHandler(IServiceRecordsApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<PageDto>> Handle(ListServiceRecordNotesQuery request, CancellationToken cancellationToken)
    {
        return await _api.ListNotesAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
