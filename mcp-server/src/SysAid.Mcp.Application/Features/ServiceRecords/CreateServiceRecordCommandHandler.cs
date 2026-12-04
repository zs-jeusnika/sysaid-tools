using Mediator;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Features.ServiceRecords;

public sealed class CreateServiceRecordCommandHandler : IRequestHandler<CreateServiceRecordCommand, Result<EntityDto>>
{
    private readonly IServiceRecordsApi _api;

    public CreateServiceRecordCommandHandler(IServiceRecordsApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    public async ValueTask<Result<EntityDto>> Handle(CreateServiceRecordCommand request, CancellationToken cancellationToken)
    {
        return await _api.CreateAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
