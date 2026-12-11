using Mediator;
using Microsoft.Extensions.Logging;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Common.Behaviours;

/// <summary>
/// Turns an unexpected exception into <see cref="ErrorResponseCodes.InternalError"/> so the MCP session keeps running.
/// </summary>
public sealed class UnhandledExceptionBehaviour<TMessage, TResponse> : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
    where TResponse : IFailureResult<TResponse>
{
    private readonly ILogger<UnhandledExceptionBehaviour<TMessage, TResponse>> _logger;

    public UnhandledExceptionBehaviour(ILogger<UnhandledExceptionBehaviour<TMessage, TResponse>> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        try
        {
            return await next(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unhandled exception for {RequestName}.", typeof(TMessage).Name);
            return TResponse.Failure(new Error(ErrorResponseCodes.InternalError, $"Unexpected error while handling {typeof(TMessage).Name}."));
        }
    }
}
