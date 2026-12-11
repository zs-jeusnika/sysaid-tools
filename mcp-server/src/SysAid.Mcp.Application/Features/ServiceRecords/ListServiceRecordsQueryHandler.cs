using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.ServiceRecords;

public sealed class ListServiceRecordsQueryHandler : IRequestHandler<ListServiceRecordsQuery, Result<PageDto>>
{
    private readonly IServiceRecordsApi _api;

    public ListServiceRecordsQueryHandler(IServiceRecordsApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<PageDto>> Handle(ListServiceRecordsQuery request, CancellationToken cancellationToken)
    {
        return await _api.ListAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
