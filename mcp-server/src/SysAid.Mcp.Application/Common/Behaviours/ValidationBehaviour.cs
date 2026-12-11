using FluentValidation;
using FluentValidation.Results;
using Mediator;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.Common.Behaviours;

/// <summary>
/// Runs the FluentValidation validators of a request and returns <see cref="ErrorResponseCodes.ValidationFailed"/> instead of calling the handler when any fail.
/// </summary>
public sealed class ValidationBehaviour<TMessage, TResponse> : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
    where TResponse : IFailureResult<TResponse>
{
    private readonly IEnumerable<IValidator<TMessage>> _validators;

    public ValidationBehaviour(IEnumerable<IValidator<TMessage>> validators)
    {
        ArgumentNullException.ThrowIfNull(validators);
        _validators = validators;
    }

    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        List<ValidationFailure> failures = [];
        foreach (IValidator<TMessage> validator in _validators)
        {
            ValidationResult result = await validator.ValidateAsync(message, cancellationToken).ConfigureAwait(false);
            failures.AddRange(result.Errors);
        }

        if (failures.Count > 0)
        {
            string details = string.Join(" ", failures.Select(failure => failure.ErrorMessage).Distinct());
            return TResponse.Failure(new Error(ErrorResponseCodes.ValidationFailed, details));
        }

        return await next(message, cancellationToken).ConfigureAwait(false);
    }
}
